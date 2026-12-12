// C4023 line 7
workspace {
    model {
        s = softwareSystem "S" "Does things."
        deploymentEnvironment "Live" {
            deploymentNode "Server" "Runs things." "Linux" {
                containerInstance s
            }
        }
    }
}
