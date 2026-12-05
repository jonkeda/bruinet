using System;
using Shop.Services;

namespace Shop.Orders
{
    public partial class List : System.Web.UI.Page
    {
        public IOrderService Orders { get; set; }

        protected void Page_Load(object sender, EventArgs e)
        {
            orders.DataSource = Orders.All();
            orders.DataBind();
        }
    }
}
