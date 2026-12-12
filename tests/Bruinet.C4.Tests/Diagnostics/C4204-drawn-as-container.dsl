// C4204 line 16
workspace {
    model {
        s = softwareSystem "S" "Does things." {
            c = container "C" "Holds things." "C#"
        }
        live = deploymentEnvironment "Live" {
            deploymentNode "Server" "Runs things." "Linux" {
                dns = infrastructureNode "DNS" "Routes things." "Route 53"
                containerInstance c
            }
        }
        dns -> c "Routes to" "HTTPS"
    }
    views {
        deployment s live "Live" {
            include *
        }
    }
}
