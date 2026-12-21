@echo off
cd /d "%~dp0"
where dotnet >nul 2>&1 || (echo Install the x64 .NET 8 SDK first. & pause & exit /b 1)
dotnet build Desktop\Desktop.csproj -c Release --source ".\vendor\WebView2" || goto fail
set "APP=Desktop\bin\Release\net8.0-windows"
dotnet publish Worker\Worker.csproj -c Release --source ".\vendor\WebView2" -o "%APP%\MPI" || goto fail
start "" "%APP%\DataFlow.exe"
exit /b 0
:fail
echo Build failed. Check the error above.
pause
exit /b 1
