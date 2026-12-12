// C4121 line 4
workspace {
    model {
        s = softwareSystem "S" "Sells things." {
            !decisions decisions
            web = container "Web" "Takes orders." "ASP.NET"
        }
    }
}
