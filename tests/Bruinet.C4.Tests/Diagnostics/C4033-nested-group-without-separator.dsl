// C4033 line 5
workspace {
    model {
        group "Outer" {
            group "Inner" {
                a = person "A" "Uses things."
            }
        }
    }
}
