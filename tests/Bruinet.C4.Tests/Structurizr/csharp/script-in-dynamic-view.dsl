workspace {

    model {
        user = person "User"
        softwareSystem = softwareSystem "Software System"
    }

    views {
        dynamic * "key" {
            !script csharp {
                View!.Description = "Groovy";
            }
        }
    }

}
