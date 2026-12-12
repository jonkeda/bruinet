// C4027 line 7
workspace {
    model {
        a = softwareSystem "A" "Does things."
        b = softwareSystem "B" "Does other things."
        a -> b "Sends data to"
        a -> b "Sends data to"
    }
}
