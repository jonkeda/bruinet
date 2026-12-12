// C4029 line 10
workspace {
    model {
        s = softwareSystem "S" "Does things."
    }
    views {
        systemContext s "Context" {
            include *
        }
        systemContext s "Context" {
            include *
        }
    }
}
