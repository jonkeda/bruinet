# The Overdue table's twelve cases, two to a line, then the count. The test names are too long for a slide.
$todo = Resolve-Path "$PSScriptRoot/../../../../.."
$out = dotnet test "$todo/tests/Bruinet.Samples.Todo.UnitTests" --filter "FullyQualifiedName~Display_FollowsTheOverdueTable" --nologo --logger "console;verbosity=normal"
$cases = foreach ($line in $out) {
    if ($line -match '^\s*(Passed|Failed) .*statusKept: "(.*?)", dueDate: "(.*?)", shows: "(.*?)"') {
        $due = if ($Matches[3] -eq "none") { "no due date" } else { "due " + $Matches[3] }
        $mark = if ($Matches[1] -eq "Passed") { "passed" } else { "FAILED" }
        "{0} {1}, {2}: {3}" -f $mark, $Matches[2], $due, $Matches[4]
    }
}
for ($i = 0; $i -lt $cases.Count; $i += 2) { "{0,-52}{1}" -f $cases[$i], ($(if ($i + 1 -lt $cases.Count) { $cases[$i + 1] } else { "" })) }
$passed = @($cases | Where-Object { $_ -like "passed*" }).Count
"$($cases.Count) cases, $passed passed"
