// C4206 line 7
workspace {
    views {
        properties {
            "plantuml.url" "http://localhost:7777"
        }
        image * "sequence" {
            plantuml """
                @startuml
                Bob -> Alice : hello
                @enduml
            """
        }
    }
}
