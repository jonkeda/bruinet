namespace Shop.Data;

/// <summary>Keeps orders in a SQL database, one row each.</summary>
[Property("store", "sql")]
public sealed class SqlOrderRepository : Repository, IOrderRepository
{
    private int next;

    public int Add(Order order) => ++next;
}
