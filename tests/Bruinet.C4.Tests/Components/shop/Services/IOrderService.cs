namespace Shop.Services;

/// <summary>Places orders.</summary>
public interface IOrderService
{
    int Place(string item);
}

[System.AttributeUsage(System.AttributeTargets.Class)]
public sealed class ServiceAttribute : System.Attribute
{
}
