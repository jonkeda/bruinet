workspace {

    !adrs ../../dsl/decisions/adrtools Bruinet.C4.Tests.Examples.ExampleDecisionImporter {
        exclude "README.md"
    }

    model {
        softwareSystem = softwareSystem "Software System" {
            !decisions ../../dsl/decisions/adrtools {
                exclude "README.md"
            }

            container "Container" {
                !decisions ../../dsl/decisions/madr madr {
                    exclude "README.*"
                }

                component "Component" {
                    !decisions ../../dsl/decisions/log4brains log4brains {
                        exclude "README.md"
                    }
                }
            }
        }
    }

}