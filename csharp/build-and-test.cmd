@echo off
setlocal
cd /d "%~dp0"
if not exist logs mkdir logs
del /q logs\*.txt 2>nul

echo [1/4] Checking .NET SDK...
dotnet --list-sdks > logs\1-sdks.txt 2>&1
if errorlevel 1 (
  echo .NET SDK not found. Install the .NET 10 SDK from https://dotnet.microsoft.com/download
  goto end
)

echo [2/4] Building (first time also downloads the test packages)...
dotnet build MiningBelt.sln -c Release > logs\2-build.txt 2>&1
if errorlevel 1 (
  echo BUILD FAILED - details in logs\2-build.txt
  goto end
)

echo [3/4] Running the tests...
dotnet test MiningBelt.sln -c Release --no-build > logs\3-test.txt 2>&1
if errorlevel 1 (echo Some tests failed - details in logs\3-test.txt) else (echo All tests passed.)

echo [4/4] Running the console demo (validation + beam search, about a minute)...
dotnet run --project src\MiningBelt.Cli -c Release --no-build -- demo > logs\4-demo.txt 2>&1
type logs\4-demo.txt | findstr /c:"VALIDATED" /c:"CHECK FAILED" /c:"beam search finished" /c:"saved"

:end
echo.
echo Done. Logs are in %~dp0logs
pause
