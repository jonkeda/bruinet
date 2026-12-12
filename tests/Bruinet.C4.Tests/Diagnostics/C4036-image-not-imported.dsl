// C4036 line 5
workspace {
    views {
        image * "diagram" {
            plantuml """
                @startuml
                Bob -> Alice : hello
                @enduml
            """
        }
    }
}
