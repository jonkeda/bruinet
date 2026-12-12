// C4202 line 10
workspace {
    model {
        a = person "A" "Uses things."
        s = softwareSystem "S" "Does things."
        a -> s "Reads" "HTTPS"
        a -> s "Writes" "HTTPS"
    }
    views {
        systemContext s "Context" {
            include *
        }
    }
}
