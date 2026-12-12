workspace "Shop" "The shop as its makers mean it: what each component may use, held to the code by bruinet c4 archunit." {

    model {
        customer = person "Customer" "Buys things."
        shop = softwareSystem "Shop" "Sells things." {
            web = container "Web" "Takes orders." "ASP.NET Core" {
                properties {
                    "code" "../../Bruinet.C4.Shop/Bruinet.C4.Shop.csproj"
                }

                orders = component "Orders Controller" "Takes the orders of the shop's customers." "Controller" {
                    properties {
                        "component.type" "Shop.Web.OrdersController"
                        "component.types" "Shop.Web.ControllerBase"
                    }
                }
                service = component "Order Service" "Places orders." "Service" {
                    properties {
                        "component.type" "Shop.Services.OrderService"
                        "component.types" "Shop.Services.IOrderService"
                    }
                }
                repository = component "Order Repository" "Keeps orders in a SQL database." "Repository" {
                    properties {
                        "component.type" "Shop.Data.SqlOrderRepository"
                        "component.types" "Shop.Data.IOrderRepository, Shop.Data.Repository"
                    }
                }
                payments = component "Payments" "Not built yet." "Service"
            }
        }

        customer -> orders "Orders with"
        orders -> service "Places orders with"
        service -> repository "Keeps orders in"
        orders -> payments "Charges with"
    }

    views {
        component web "Components" {
            include *
        }
    }

}
