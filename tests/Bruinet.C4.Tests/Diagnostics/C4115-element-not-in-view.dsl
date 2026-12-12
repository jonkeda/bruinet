// C4115 line 4
workspace {
    model {
        a = person "A" "Uses things."
        s = softwareSystem "S" "Does things."
        a -> s "Uses" "HTTPS"
    }
    views {
        systemContext s "Context" {
            include s
        }
    }
}
