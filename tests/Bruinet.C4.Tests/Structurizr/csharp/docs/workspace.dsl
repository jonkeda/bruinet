workspace {

    !docs ../../dsl/docs/docs/workspace Bruinet.C4.Tests.Examples.ExampleDocumentationImporter

    model {
        user = person "User"
        softwareSystem = softwareSystem "Software System" {
            !docs ../../dsl/docs/docs/softwaresystem {
                exclude "README.md"
            }

            container "Container" {
                !docs ../../dsl/docs/docs/softwaresystem/container {
                    exclude "README.*"
                }

                component "Component" {
                    !docs ../../dsl/docs/docs/softwaresystem/container/component/1.md
                }
            }
        }

        user -> softwareSystem "Uses"
    }

    views {
        systemContext softwareSystem "Diagram1" {
            include *
            autoLayout
        }

        theme default
    }

}