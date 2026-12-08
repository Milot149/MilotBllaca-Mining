@echo off
setlocal
cd /d "%~dp0"
set MINUTES=%1
if "%MINUTES%"=="" set MINUTES=60

echo Building...
dotnet build MiningBelt.sln -c Release -v q -nologo
if errorlevel 1 goto failed

echo.
echo Running the C# parallel LNS for %MINUTES% minutes.
echo Every improvement is saved at once to ..\results\solution_lns.json
echo You can stop it any time with Ctrl+C or by closing this window.
echo.
dotnet run --project src\MiningBelt.Cli -c Release --no-build -- lns --minutes %MINUTES%
goto end

:failed
echo BUILD FAILED - run build-and-test.cmd and check logs\2-build.txt

:end
echo.
pause
