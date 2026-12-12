using Shop.Data;

namespace Shop.Services;

/// <summary>Places an order and keeps it in the <see cref="T:Shop.Data.IOrderRepository"/>.</summary>
[Service]
public sealed class OrderService(IOrderRepository repository) : IOrderService
{
    public int Place(string item) => repository.Add(new Order(item));
}
