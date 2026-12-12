// C4030 line 12
workspace {
    model {
        s = softwareSystem "S" "Does things." {
            web = container "Web" "Shows things." "React"
            api = container "API" "Serves things." "C#"
        }
        web -> api "Calls" "HTTPS"
    }
    views {
        dynamic * "Calls" {
            web -> api
        }
    }
}
