# The shot "Run it": runs the Todo sample's two lowest layers, unit then integration, and prints one line for each:
# its count and its time. Only those lines, so no folder of the machine is shown.
$ErrorActionPreference = 'Stop'
$tests = Resolve-Path "$PSScriptRoot/../../../samples/Todo/tests"
foreach ($layer in 'Unit', 'Integration') {
    $run = dotnet test "$tests/Bruinet.Samples.Todo.${layer}Tests" --nologo -v:q 2>&1
    $run | Where-Object { $_ -match '^(Passed|Failed)!.*Total:\s*(\d+), Duration: ([^-]+?) -' } | ForEach-Object {
        '{0,-12} {1} tests {2} in {3}' -f $layer, $Matches[2], $Matches[1].ToLowerInvariant(), $Matches[3].Trim()
    }
}
