workspace {

    !script csharp {
        Workspace.Model.AddPerson("Groovy", "");
    }

    !script csharp {
        Workspace.Model.AddPerson("Kotlin", "");
    }

    !script csharp {
        Workspace.Model.AddPerson("Ruby", "");
    }

    model {
        user = person "User" {
            !script csharp {
                Element!.AddTags("Groovy");
            }
        }

        softwareSystem "Software System" {
            user -> this {
                !script csharp {
                    Relationship!.AddTags("Groovy");
                }
            }
        }
    }

    views {
        systemLandscape {
            !script csharp {
                View!.Description = "Groovy";
            }
        }
    }

}
