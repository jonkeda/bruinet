// C4123 line 3
workspace {
    !docs docs
    model {
        s = softwareSystem "S" "Sells things."
    }
    views {
        systemContext s {
            include *
        }
    }
}
