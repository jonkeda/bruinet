namespace Shop.Web;

/// <summary>What every controller of the shop is.</summary>
public abstract class ControllerBase
{
}

[System.AttributeUsage(System.AttributeTargets.Class, AllowMultiple = true)]
public sealed class TagAttribute(string tag) : System.Attribute
{
    public string Tag { get; } = tag;
}
