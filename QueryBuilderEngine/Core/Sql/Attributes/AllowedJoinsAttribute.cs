using QueryBuilderEngine.Core.IR;

namespace QueryBuilderEngine.Core.Sql.Attributes;

[AttributeUsage(AttributeTargets.Class)]
public class AllowedJoinsAttribute : Attribute
{
    public JoinType[] AllowedJoins { get; private set; }

    public AllowedJoinsAttribute(params JoinType[] allowedJoins)
    {
        AllowedJoins = allowedJoins;
    }
}