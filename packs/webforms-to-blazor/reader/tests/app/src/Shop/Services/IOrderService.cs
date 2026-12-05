using System.Collections.Generic;
using Shop.Models;

namespace Shop.Services
{
    public interface IOrderService
    {
        IEnumerable<Order> All();

        void Save(Order order);
    }
}
