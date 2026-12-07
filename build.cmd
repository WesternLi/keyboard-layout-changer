@echo off
setlocal
pushd "%~dp0"
dotnet publish KeyboardLayoutChanger.csproj -c Release -o dist
set "RESULT=%errorlevel%"
popd
if not "%RESULT%"=="0" exit /b %RESULT%
echo.
echo Output: %~dp0dist\KeyboardLayoutChanger.exe
