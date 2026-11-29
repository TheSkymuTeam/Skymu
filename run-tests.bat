@echo off

setlocal
cd /d "%~dp0"
dotnet test Skytest\Skytest.csproj
set exitcode=%ERRORLEVEL%
endlocal & exit /b %exitcode%
