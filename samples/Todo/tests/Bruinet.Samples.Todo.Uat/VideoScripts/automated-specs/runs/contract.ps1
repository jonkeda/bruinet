# The Todo contract tests: the same requests to the real Todo.Api and to the fake the tests use. Only the count.
$todo = Resolve-Path "$PSScriptRoot/../../../../.."
$out = dotnet test "$todo/tests/Bruinet.Samples.Todo.IntegrationTests" --filter "Pyramid=Contract" --nologo
$line = $out | Where-Object { $_ -match 'Passed!|Failed!' } | Select-Object -Last 1
if ($line -match 'Failed:\s*(\d+), Passed:\s*(\d+)') { "Contract tests passed: $($Matches[2]), failed: $($Matches[1])" } else { $out | Select-Object -Last 5 }
