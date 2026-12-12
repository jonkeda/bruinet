// C4203 line 11
workspace {
    model {
        a = person "A" "Uses things."
        s = softwareSystem "S" "Does things."
        t = softwareSystem "T" "Does other things."
        a -> s "Asks" "HTTPS"
        a -> t "Asks too" "HTTPS"
    }
    views {
        dynamic * "Parallel" {
            {
                a -> s "Asks"
            }
            {
                a -> t "Asks too"
            }
        }
    }
}
