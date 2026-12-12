workspace "Shop" {

    model {
        customer = person "Customer" "Buys things."
        shop = softwareSystem "Shop" "Sells things." {
            web = container "Web" "Takes orders." "ASP.NET Core" {
                !components {
                    source shop
                    filter exclude fqn-regex .*Attribute
                    strategy {
                        technology "Controller"
                        matcher name-suffix Controller
                        filter exclude fqn-regex .*Base
                        description first-sentence
                        url prefix-src https://example.com/shop/
                    }
                    strategy {
                        technology "Service"
                        matcher annotation Shop.Services.Service
                        supportingTypes referenced-in-package
                        name type-name
                    }
                    strategy {
                        technology "Repository"
                        matcher extends Shop.Data.Repository
                        supportingTypes referenced-in-package
                        forEach {
                            tag "Store"
                        }
                    }
                }
            }
        }
        customer -> OrdersController "Orders with"
    }

    views {
        component web "Components" {
            include *
        }
    }

}
