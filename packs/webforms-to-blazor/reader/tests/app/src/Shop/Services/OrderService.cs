using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Linq;
using Shop.Models;

namespace Shop.Services
{
    public class OrderService : IOrderService
    {
        private readonly ShopContext _db = new ShopContext();

        public IEnumerable<Order> All()
        {
            var mock = ConfigurationManager.AppSettings["UseMock"];
            var seed = File.ReadAllText(@"Models\order_seq.sql");
            return _db.Orders.ToList();
        }

        public void Save(Order order)
        {
            order.Id = (int)_db.Database.SqlQuery<long>("SELECT NEXT VALUE FOR order_hilo;").Single();
            _db.Orders.Add(order);
            _db.SaveChanges();
        }
    }
}
