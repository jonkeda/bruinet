# The shot "Checked": runs the Todo sample's journey coverage test, then prints the TOD.02 rows of the report it
# wrote, one line each: the subtask, its layer and how many tests cover it. The report's folder is new on each run,
# so the newest is read.
$ErrorActionPreference = 'Stop'
$root = Resolve-Path "$PSScriptRoot/../../.."
$run = dotnet test "$root/samples/Todo/tests/Bruinet.Samples.Todo.JourneyCoverage" --nologo -v:q 2>&1
$run | Where-Object { $_ -match '^(Passed|Failed)!' } | ForEach-Object { $_ -replace ', Duration.*$', '' }
$report = Get-ChildItem "$root/TestResults" -Recurse -Filter journey-coverage.md |
    Sort-Object LastWriteTime | Select-Object -Last 1
''
Get-Content $report.FullName | Where-Object { $_ -like '| TOD.02.*' } | ForEach-Object {
    $cells = $_.Split('|')
    $tests = ($cells[4] -split '<br>').Count
    '{0,-10} {1,-11} {2} {3}' -f $cells[1].Trim(), $cells[3].Trim(), $tests, $(if ($tests -eq 1) { 'test' } else { 'tests' })
}
