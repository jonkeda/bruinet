// C4205 line 18
workspace {
    model {
        s = softwareSystem "S" "Does things." {
            db = container "Database" "Holds things." "Postgres"
        }
        live = deploymentEnvironment "Live" {
            primary = deploymentNode "Primary" "Holds the data." "Linux" {
                containerInstance db
            }
            secondary = deploymentNode "Secondary" "Holds a copy." "Linux" {
                containerInstance db
            }
            primary -> secondary "Replicates to" "Streaming"
        }
    }
    views {
        deployment s live "Live" {
            include *
        }
    }
}
