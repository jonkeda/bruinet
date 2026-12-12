// C4122 line 4
workspace {
    model {
        s = softwareSystem "S" "Sells things." {
            !docs docs
            web = container "Web" "Takes orders." "ASP.NET"
        }
    }
}
