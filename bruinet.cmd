@echo off
rem bruinet from this checkout's source, run from a copy of its build that a build of Bruinet does not lock
rem (`bruinet run-copy`, docs/run/cli.md). Builds the command line first only when it was never built: after a
rem change, `dotnet build tools\Bruinet.Cli`, which goes through while this runs.
rem
rem   bruinet\bruinet migrate status --migration examples\eshop
setlocal
set "built=%~dp0tools\Bruinet.Cli\bin\Debug\net10.0\bruinet.dll"
if not exist "%built%" (
  pushd "%~dp0"
  dotnet build tools\Bruinet.Cli -nologo -v q -clp:ErrorsOnly 1>&2
  popd
  if not exist "%built%" exit /b 2
)
set "copy="
for /f "usebackq delims=" %%c in (`dotnet "%built%" run-copy`) do set "copy=%%c"
if not defined copy exit /b 2
dotnet "%copy%" %*
exit /b %ERRORLEVEL%
