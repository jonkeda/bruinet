// C4022 line 6
workspace {
    model {
        user = person "User" "Uses things."
        system = softwareSystem "System" "Does things."
        usr -> system "Uses"
    }
}
