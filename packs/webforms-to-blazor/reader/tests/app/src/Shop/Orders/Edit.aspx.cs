using System;
using Shop.Models;
using Shop.Services;

namespace Shop.Orders
{
    public partial class Edit : System.Web.UI.Page
    {
        public IOrderService Orders { get; set; }

        protected void Save_Click(object sender, EventArgs e)
        {
            Orders.Save(new Order { Customer = Customer.Text });
            Response.Redirect("~");
        }
    }
}
