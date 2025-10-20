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

        var op = model.GetOperation(receiverExpression, default);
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