namespace Shop.Data;

[System.AttributeUsage(System.AttributeTargets.Class, AllowMultiple = true)]
public sealed class PropertyAttribute(string name, string value) : System.Attribute
{
    public string Name { get; } = name;

    public string Value { get; } = value;
}
