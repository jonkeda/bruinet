// C4031 line 9
workspace {
    model {
        a = softwareSystem "A" "Does things."
        b = softwareSystem "B" "Does other things."
    }
    views {
        dynamic * "Steps" {
            a -> b "Sends data to"
        }
    }
}
