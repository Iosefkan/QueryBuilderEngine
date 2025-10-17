using System.Diagnostics.CodeAnalysis;
using MinimalResult;
using QueryBuilderEngine.Core.IR;

namespace QueryBuilderEngine.Core.Parser;

public interface IQueryParser
{
    Result<QueryModel> Parse([StringSyntax(StringSyntaxAttribute.Json)] string json);
    Result<MergeQueryModel> ParseMerge([StringSyntax(StringSyntaxAttribute.Json)] string json);
}