// C4117 line 6
workspace {
    model {
        a = person "A" "Uses things."
        s = softwareSystem "S" "Does things."
        a -> s "Uses"
    }
}
