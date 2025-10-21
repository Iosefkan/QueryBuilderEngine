using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace MinimalResultAnalyzer;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class ResultValueUsageAnalyzer : DiagnosticAnalyzer
{
    private const string DiagnosticId = "MR0001";
    private const string Category = "Usage";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Accessing Result<T>.Value without IsSuccess check",
        messageFormat: "Access 'Value' only when the corresponding 'IsSuccess' was checked",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Access to MinimalResult.Result<T>.Value must be guarded by an IsSuccess check.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(AnalyzePropertyAccess, OperationKind.PropertyReference);
    }

    private static void AnalyzePropertyAccess(OperationAnalysisContext context)
    {
        if (context.Operation is not IPropertyReferenceOperation propertyReference)
            return;

        var propertySymbol = propertyReference.Property;
        if (propertySymbol.Name != "Value")
            return;

        if (propertySymbol.ContainingType is not INamedTypeSymbol containingType)
            return;

        // Must be MinimalResult.Result<T>
        if (!IsMinimalResultGeneric(containingType))
            return;

        // Identify the receiver symbol (local/parameter/field/property) for matching in conditions
        var receiverSymbol = TryGetReceiverSymbol(propertyReference.Instance);
        if (receiverSymbol is null)
        {
            // If we cannot confidently identify the receiver, be conservative and report
            Report(context, propertyReference);
            return;
        }

        // Safe if inside if (r.IsSuccess) { ... }
        if (IsWithinPositiveIsSuccessBranch(propertyReference.Syntax, receiverSymbol, propertyReference))
            return;

        // Safe if inside else { ... } of if (!r.IsSuccess) { return/throw; } pattern
        if (IsWithinNegativeElseBranch(propertyReference.Syntax, receiverSymbol, propertyReference))
            return;

		// Safe if within switch/switch-expression true branch on r.IsSuccess
		if (IsWithinIsSuccessSwitchTrueBranch(propertyReference.Syntax, receiverSymbol, propertyReference))
			return;

		// Safe if guarded earlier in the same block: if (!r.IsSuccess) return;
        if (IsGuardedByEarlyReturn(propertyReference.Syntax, receiverSymbol, propertyReference))
            return;

        Report(context, propertyReference);
    }

    private static void Report(OperationAnalysisContext context, IPropertyReferenceOperation propertyReference)
    {
        var diagnostic = Diagnostic.Create(Rule, propertyReference.Syntax.GetLocation());
        context.ReportDiagnostic(diagnostic);
    }

    private static bool IsMinimalResultGeneric(INamedTypeSymbol type)
    {
        if (!type.IsGenericType)
            return false;
        if (type.Name != "Result")
            return false;
        var ns = type.ContainingNamespace?.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        // Expecting global::MinimalResult
        return ns is not null && (ns.EndsWith("MinimalResult") || ns.EndsWith(".MinimalResult"));
    }

    private static ISymbol? TryGetReceiverSymbol(IOperation? instance)
    {
        return instance switch
        {
            ILocalReferenceOperation local => local.Local,
            IParameterReferenceOperation param => param.Parameter,
            IFieldReferenceOperation field => field.Field,
            IPropertyReferenceOperation prop => prop.Property,
            _ => null
        };
    }

    private static bool IsWithinPositiveIsSuccessBranch(SyntaxNode valueAccessNode, ISymbol receiverSymbol, IPropertyReferenceOperation propertyReference)
    {
        var ifAncestor = valueAccessNode.AncestorsAndSelf().OfType<IfStatementSyntax>().FirstOrDefault();
        if (ifAncestor is null)
            return false;

        // Access must be in the 'then' branch
        if (!IsNodeWithin(valueAccessNode, ifAncestor.Statement))
            return false;

        return ConditionHasIsSuccessForReceiver(ifAncestor.Condition, receiverSymbol, propertyReference, expectNegation: false);
    }

    private static bool IsWithinNegativeElseBranch(SyntaxNode valueAccessNode, ISymbol receiverSymbol, IPropertyReferenceOperation propertyReference)
    {
        var ifAncestor = valueAccessNode.AncestorsAndSelf().OfType<IfStatementSyntax>().FirstOrDefault();
        if (ifAncestor?.Else is null)
            return false;

        if (!IsNodeWithin(valueAccessNode, ifAncestor.Else.Statement))
            return false;

        return ConditionHasIsSuccessForReceiver(ifAncestor.Condition, receiverSymbol, propertyReference, expectNegation: true);
    }

    private static bool ConditionHasIsSuccessForReceiver(ExpressionSyntax condition, ISymbol receiverSymbol, IPropertyReferenceOperation propertyReference, bool expectNegation)
    {
        // Common simple forms: r.IsSuccess, !r.IsSuccess, optionally with parentheses, or combined with &&/||
        // We search for any MemberAccessExpressionSyntax whose name is IsSuccess and whose receiver resolves to the same symbol.
        foreach (var node in condition.DescendantNodesAndSelf())
        {
            if (node is MemberAccessExpressionSyntax member && member.Name.Identifier.Text == "IsSuccess")
            {
                if (!ReceiverMatchesSymbol(member.Expression, receiverSymbol, propertyReference))
                    continue;

                // Determine if negated directly by a unary ! applied to this access
                var negated = member.Parent is PrefixUnaryExpressionSyntax p && p.IsKind(SyntaxKind.LogicalNotExpression);
                if (expectNegation == negated)
                    return true;
            }
        }

        return false;
    }

    private static bool IsGuardedByEarlyReturn(SyntaxNode valueAccessNode, ISymbol receiverSymbol, IPropertyReferenceOperation propertyReference)
    {
        // Look for pattern earlier in the same block: if (!r.IsSuccess) return; (or throw;)
        var currentStatement = valueAccessNode.AncestorsAndSelf().OfType<StatementSyntax>().FirstOrDefault();
        if (currentStatement?.Parent is not BlockSyntax block)
            return false;

        var statements = block.Statements;
        var index = statements.IndexOf(currentStatement);
        if (index <= 0)
            return false;

        for (var i = index - 1; i >= 0; i--)
        {
            var stmt = statements[i];
            if (stmt is IfStatementSyntax ifStmt)
            {
                var hasNegatedCheck = ConditionHasIsSuccessForReceiver(ifStmt.Condition, receiverSymbol, propertyReference, expectNegation: true);
                if (!hasNegatedCheck)
                    continue;

                // Ensure the if-body exits the current flow
                if (IsImmediateExit(ifStmt.Statement))
                    return true;
            }

            // Stop scanning if we meet another write to the same receiver symbol (very rough heuristic)
            if (ReferencesReceiverSymbol(stmt, receiverSymbol, propertyReference))
                break;
        }

        return false;
    }

    private static bool IsImmediateExit(StatementSyntax statement)
    {
        return statement switch
        {
            ReturnStatementSyntax => true,
            ThrowStatementSyntax => true,
            BlockSyntax block => block.Statements.Count == 1 && (block.Statements[0] is ReturnStatementSyntax || block.Statements[0] is ThrowStatementSyntax),
            _ => false
        };
    }

	private static bool IsWithinIsSuccessSwitchTrueBranch(SyntaxNode valueAccessNode, ISymbol receiverSymbol, IPropertyReferenceOperation propertyReference)
	{
		// Check switch statement branches (switch on bool or on the result object)
		var section = valueAccessNode.AncestorsAndSelf().OfType<SwitchSectionSyntax>().FirstOrDefault();
		if (section is not null && section.Parent is SwitchStatementSyntax switchStmt)
		{
			// Case A: switch (r.IsSuccess)
			if (TryGetIsSuccessReceiverFromExpression(switchStmt.Expression, propertyReference, out var symbol, out var isNegated) &&
				SymbolEqualityComparer.Default.Equals(symbol, receiverSymbol))
			{
				// Safe if this section has a label matching the truth branch for IsSuccess, or it's a default that implies it
				var safeTruthValue = !isNegated; // when negated, false branch corresponds to IsSuccess==true
				if (SectionMatchesBoolean(section, safeTruthValue) || SectionIsDefaultImplyingBoolean(switchStmt, section, safeTruthValue))
					return true;
			}
			else if (ReceiverMatchesSymbol(switchStmt.Expression, receiverSymbol, propertyReference))
			{
				// Case B: switch (r) with property pattern { IsSuccess: true }
				if (SectionMatchesIsSuccessPropertyPattern(section, expectedTrue: true) || SectionDefaultImpliesIsSuccessTrue(switchStmt))
					return true;
			}
		}

		// Check switch expression arms (switch on bool or on the result object)
		var arm = valueAccessNode.AncestorsAndSelf().OfType<SwitchExpressionArmSyntax>().FirstOrDefault();
		if (arm is not null)
		{
            if (arm.Parent is SwitchExpressionSyntax switchExpr &&
                TryGetIsSuccessReceiverFromExpression(switchExpr.GoverningExpression, propertyReference, out var symbol, out var isNegated) &&
                SymbolEqualityComparer.Default.Equals(symbol, receiverSymbol))
			{
				var safeTruthValue = !isNegated;
				if (ArmMatchesBoolean(arm, safeTruthValue) || ArmIsDefaultImplyingBoolean(switchExpr, arm, safeTruthValue))
					return true;
			}
			else if (arm.Parent is SwitchExpressionSyntax switchExpr2 && ReceiverMatchesSymbol(switchExpr2.GoverningExpression, receiverSymbol, propertyReference))
			{
				// switch (r) with property pattern { IsSuccess: true }
				if (ArmMatchesIsSuccessPropertyPattern(arm, expectedTrue: true) || ArmDefaultImpliesIsSuccessTrue(switchExpr2))
					return true;
			}
		}

		return false;
	}

	private static bool TryGetIsSuccessReceiverFromExpression(ExpressionSyntax expr, IPropertyReferenceOperation propertyReference, out ISymbol? receiverSymbol, out bool isNegated)
	{
		receiverSymbol = null;
		isNegated = false;

		ExpressionSyntax candidate = expr;
		if (expr is PrefixUnaryExpressionSyntax prefix && prefix.IsKind(SyntaxKind.LogicalNotExpression))
		{
			isNegated = true;
			candidate = prefix.Operand;
		}

		if (candidate is MemberAccessExpressionSyntax member && member.Name.Identifier.Text == "IsSuccess")
		{
			if (propertyReference.SemanticModel is null)
				return false;
			var op = propertyReference.SemanticModel.GetOperation(member.Expression);
			receiverSymbol = op switch
			{
				ILocalReferenceOperation l => l.Local,
				IParameterReferenceOperation p => p.Parameter,
				IFieldReferenceOperation f => f.Field,
				IPropertyReferenceOperation pr => pr.Property,
				_ => null
			};
			return receiverSymbol is not null;
		}

		return false;
	}

	private static bool SectionMatchesBoolean(SwitchSectionSyntax section, bool value)
	{
		foreach (var label in section.Labels)
		{
			if (label is CaseSwitchLabelSyntax { Value: LiteralExpressionSyntax lit })
			{
				if (lit.IsKind(value ? SyntaxKind.TrueLiteralExpression : SyntaxKind.FalseLiteralExpression))
					return true;
			}
			else if (label is CasePatternSwitchLabelSyntax { Pattern: ConstantPatternSyntax { Expression: LiteralExpressionSyntax lit2 } })
			{
				if (lit2.IsKind(value ? SyntaxKind.TrueLiteralExpression : SyntaxKind.FalseLiteralExpression))
					return true;
			}
		}
		return false;
	}

	private static bool SectionIsDefaultImplyingBoolean(SwitchStatementSyntax switchStmt, SwitchSectionSyntax section, bool value)
	{
		// Default is safe only if the opposite boolean is explicitly handled somewhere else
		var isDefaultSection = section.Labels.Any(l => l is DefaultSwitchLabelSyntax);
		if (!isDefaultSection)
			return false;

		var oppositeHandled = switchStmt.Sections
			.SelectMany(s => s.Labels)
			.Any(l => l is CaseSwitchLabelSyntax { Value: LiteralExpressionSyntax lit } && lit.IsKind(value ? SyntaxKind.FalseLiteralExpression : SyntaxKind.TrueLiteralExpression)
				   || l is CasePatternSwitchLabelSyntax { Pattern: ConstantPatternSyntax { Expression: LiteralExpressionSyntax lit2 } } && lit2.IsKind(value ? SyntaxKind.FalseLiteralExpression : SyntaxKind.TrueLiteralExpression));

		return oppositeHandled;
	}

	private static bool ArmMatchesBoolean(SwitchExpressionArmSyntax arm, bool value)
	{
		if (arm.Pattern is ConstantPatternSyntax { Expression: LiteralExpressionSyntax lit })
		{
			return lit.IsKind(value ? SyntaxKind.TrueLiteralExpression : SyntaxKind.FalseLiteralExpression);
		}
		return false;
	}

	private static bool SectionMatchesIsSuccessPropertyPattern(SwitchSectionSyntax section, bool expectedTrue)
	{
		foreach (var label in section.Labels)
		{
			if (label is CasePatternSwitchLabelSyntax { Pattern: RecursivePatternSyntax { PropertyPatternClause: { } p } })
			{
				foreach (var sp in p.Subpatterns)
				{
					if (sp.NameColon?.Name is IdentifierNameSyntax { Identifier.Text: "IsSuccess" } &&
						sp.Pattern is ConstantPatternSyntax { Expression: LiteralExpressionSyntax lit } &&
						lit.IsKind(expectedTrue ? SyntaxKind.TrueLiteralExpression : SyntaxKind.FalseLiteralExpression))
					{
						return true;
					}
				}
			}
		}
		return false;
	}

	private static bool SectionDefaultImpliesIsSuccessTrue(SwitchStatementSyntax switchStmt)
	{
		// Default implies true only if a label explicitly handles IsSuccess: false
		var hasDefaultSection = switchStmt.Sections.Any(s => s.Labels.Any(l => l is DefaultSwitchLabelSyntax));
		if (!hasDefaultSection)
			return false;

		var hasFalsePattern = switchStmt.Sections
			.SelectMany(s => s.Labels)
			.Any(l => l is CasePatternSwitchLabelSyntax { Pattern: RecursivePatternSyntax { PropertyPatternClause: { } p } } &&
				      p.Subpatterns.Any(sp => sp.NameColon?.Name is IdentifierNameSyntax { Identifier.Text: "IsSuccess" } &&
				      sp.Pattern is ConstantPatternSyntax { Expression: LiteralExpressionSyntax lit } && lit.IsKind(SyntaxKind.FalseLiteralExpression)));

		return hasFalsePattern;
	}

	private static bool ArmMatchesIsSuccessPropertyPattern(SwitchExpressionArmSyntax arm, bool expectedTrue)
	{
		if (arm.Pattern is RecursivePatternSyntax { PropertyPatternClause: { } p })
		{
			foreach (var sp in p.Subpatterns)
			{
				if (sp.NameColon?.Name is IdentifierNameSyntax { Identifier.Text: "IsSuccess" } &&
					sp.Pattern is ConstantPatternSyntax { Expression: LiteralExpressionSyntax lit } &&
					lit.IsKind(expectedTrue ? SyntaxKind.TrueLiteralExpression : SyntaxKind.FalseLiteralExpression))
				{
					return true;
				}
			}
		}
		return false;
	}

	private static bool ArmDefaultImpliesIsSuccessTrue(SwitchExpressionSyntax switchExpr)
	{
		var hasDefault = switchExpr.Arms.Any(a => a.Pattern is DiscardPatternSyntax);
		if (!hasDefault)
			return false;

		var hasFalsePattern = switchExpr.Arms.Any(a => a.Pattern is RecursivePatternSyntax { PropertyPatternClause: { } p } &&
			p.Subpatterns.Any(sp => sp.NameColon?.Name is IdentifierNameSyntax { Identifier.Text: "IsSuccess" } &&
			sp.Pattern is ConstantPatternSyntax { Expression: LiteralExpressionSyntax lit } && lit.IsKind(SyntaxKind.FalseLiteralExpression)));

		return hasFalsePattern;
	}

	private static bool ArmIsDefaultImplyingBoolean(SwitchExpressionSyntax switchExpr, SwitchExpressionArmSyntax arm, bool value)
	{
		// Default (_) is safe only if the opposite boolean is explicitly handled in another arm
		var isDefaultArm = arm.Pattern is DiscardPatternSyntax;
		if (!isDefaultArm)
			return false;

		var oppositeHandled = switchExpr.Arms.Any(a => a.Pattern is ConstantPatternSyntax { Expression: LiteralExpressionSyntax lit } && lit.IsKind(value ? SyntaxKind.FalseLiteralExpression : SyntaxKind.TrueLiteralExpression));
		return oppositeHandled;
	}

    private static bool IsNodeWithin(SyntaxNode node, SyntaxNode container)
    {
        return node.AncestorsAndSelf().Any(n => n == container);
    }

    private static bool ReceiverMatchesSymbol(ExpressionSyntax receiverExpression, ISymbol receiverSymbol, IPropertyReferenceOperation propertyReference)
    {
        // Try to get an operation for the expression to compare symbols
        var model = propertyReference.SemanticModel;
        if (model is null)
            return false;

        var op = model.GetOperation(receiverExpression);
        var sym = op switch
        {
            ILocalReferenceOperation l => (ISymbol)l.Local,
            IParameterReferenceOperation p => p.Parameter,
            IFieldReferenceOperation f => f.Field,
            IPropertyReferenceOperation pr => pr.Property,
            _ => null
        };

        return SymbolEqualityComparer.Default.Equals(sym, receiverSymbol);
    }

    private static bool ReferencesReceiverSymbol(StatementSyntax statement, ISymbol receiverSymbol, IPropertyReferenceOperation propertyReference)
    {
        var model = propertyReference.SemanticModel;
        if (model is null)
            return false;

        foreach (var id in statement.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            var op = model.GetOperation(id);
            var sym = op switch
            {
                ILocalReferenceOperation l => (ISymbol)l.Local,
                IParameterReferenceOperation p => p.Parameter,
                IFieldReferenceOperation f => f.Field,
                IPropertyReferenceOperation pr => pr.Property,
                _ => null
            };
            if (SymbolEqualityComparer.Default.Equals(sym, receiverSymbol))
                return true;
        }

        return false;
    }
}