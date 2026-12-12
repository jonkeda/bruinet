// C4028 line 7
workspace {
    model {
        s = softwareSystem "S" "Does things." {
            c = container "C" "Holds things." "Postgres"
        }
        c -> s "Reports to"
    }
}
