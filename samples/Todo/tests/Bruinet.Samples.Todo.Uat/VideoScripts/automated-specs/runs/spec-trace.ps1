# The trace of TOD.02, cut to its last lines for a slide: how many rules a test reaches, and the one it does not.
$root = Resolve-Path "$PSScriptRoot/../../../../../../.."
Push-Location $root
try { & ./bruinet.cmd spec trace samples/Todo/specs/TOD.02.spec.md samples/Todo/tests | Select-Object -Last 2 }
finally { Pop-Location }
