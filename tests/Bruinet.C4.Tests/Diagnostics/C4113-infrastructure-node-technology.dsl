// C4113 line 6
workspace {
    model {
        deploymentEnvironment "Live" {
            deploymentNode "Server" "Runs things." "Linux" {
                infrastructureNode "Router" "Routes things."
            }
        }
    }
}
