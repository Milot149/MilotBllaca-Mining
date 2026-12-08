@echo off
setlocal
cd /d "%~dp0"

where npm >nul 2>nul
if errorlevel 1 goto nonode

start "MiningBelt API" cmd /k "cd /d %~dp0csharp && dotnet run --project src\MiningBelt.Api -c Release"

cd /d "%~dp0web"
if exist node_modules goto run
echo Installing the dashboard packages, first time only, about a minute...
call npm install
if errorlevel 1 goto installfailed

:run
echo Starting the dashboard at http://localhost:5173 ...
start "" http://localhost:5173
call npm run dev
goto end

:nonode
echo Node.js was not found. Install the LTS version from https://nodejs.org and run this file again.
goto end

:installfailed
echo npm install failed - see the messages above.

:end
pause
