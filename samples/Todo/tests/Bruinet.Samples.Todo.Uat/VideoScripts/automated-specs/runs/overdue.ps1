# The Overdue table's cases, one short line each, then the count. The test names are too long for a slide.
$todo = Resolve-Path "$PSScriptRoot/../../../../.."
$out = dotnet test "$todo/tests/Bruinet.Samples.Todo.UnitTests" --filter "FullyQualifiedName~Display_FollowsTheOverdueTable" --nologo --logger "console;verbosity=normal"
foreach ($line in $out) {
    if ($line -match '^\s*(Passed|Failed) .*statusKept: "(.*?)", dueDate: "(.*?)", shows: "(.*?)"') {
        $due = if ($Matches[3] -eq "none") { "no due date" } else { "due " + $Matches[3] }
        "{0,-7} {1}, {2}: {3}" -f $Matches[1].ToLower(), $Matches[2], $due, $Matches[4]
    }
}
$out | Where-Object { $_ -match '^\s*(Total tests|Passed|Failed):\s*\d' } | ForEach-Object { $_.Trim() }
