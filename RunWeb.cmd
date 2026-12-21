@echo off
cd /d "%~dp0"
dotnet publish Web -c Release --source vendor\WebView2 -o Build\Web || goto fail
dotnet publish Worker -c Release --source vendor\WebView2 -o Build\Web\MPI || goto fail
cd Build\Web
echo Open http://localhost:7860 in your browser. Keep this window open.
dotnet Web.dll --urls http://localhost:7860
exit /b
:fail
pause
