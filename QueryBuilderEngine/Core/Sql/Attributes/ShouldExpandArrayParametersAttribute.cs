namespace QueryBuilderEngine.Core.Sql.Attributes;

[AttributeUsage(AttributeTargets.Class)]
public class ShouldExpandArrayParametersAttribute : Attribute
{
    public bool ShouldExpand { get; private set; }

    public ShouldExpandArrayParametersAttribute(bool shouldExpand)
    {
        ShouldExpand = shouldExpand;
    }
}