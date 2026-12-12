namespace Shop.Data;

/// <summary>An order: one item.</summary>
public sealed record Order(string Item);

/// <summary>Keeps orders.</summary>
public interface IOrderRepository
{
    int Add(Order order);
}

/// <summary>What every repository of the shop is.</summary>
public abstract class Repository
{
}
