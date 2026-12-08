@echo off
setlocal
cd /d "%~dp0"

where git >nul 2>nul
if errorlevel 1 goto nogit

if exist .git goto haverepo
git init -b main
:haverepo

git config user.email >nul 2>nul
if not errorlevel 1 goto haveuser
set /p GITNAME=Your name for the commits:
set /p GITMAIL=Your GitHub email:
git config user.name "%GITNAME%"
git config user.email "%GITMAIL%"
:haveuser

git add -A
git commit -m "Mine the Belt: Python solver, C# solver and API, React dashboard"

git remote get-url origin >nul 2>nul
if not errorlevel 1 goto push
echo.
echo First create an EMPTY repository on github.com: no README, no .gitignore, no license.
set /p REPO=Paste the repository URL, for example https://github.com/yourname/mine-the-belt.git :
git remote add origin %REPO%

:push
echo.
echo Pushing. If a GitHub sign-in window opens, sign in there.
git push -u origin main
if errorlevel 1 goto pushfailed
echo.
echo Done. Your code is on GitHub.
goto end

:nogit
echo Git was not found. Install it from https://git-scm.com/download/win and run this file again.
goto end

:pushfailed
echo.
echo The push failed - see the message above.

:end
pause
