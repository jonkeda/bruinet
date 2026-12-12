using Shop.Services;

namespace Shop.Web;

/// <summary>Takes the orders of the shop's customers. Answers with the order's number.</summary>
[Tag("Web")]
public sealed class OrdersController(IOrderService orders) : ControllerBase
{
    public int Post(string item) => orders.Place(item);
}
