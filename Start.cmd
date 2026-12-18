@echo off
cd /d "%~dp0"
dotnet build Market4.sln || goto fail
start "Market API" /D "%~dp0Server" cmd /k dotnet run --no-build --launch-profile Market
powershell -NoProfile -Command "for($i=0;$i -lt 45;$i++){try{Invoke-RestMethod http://localhost:5184/ -TimeoutSec 1 -ErrorAction Stop | Out-Null; exit 0}catch{Start-Sleep -Seconds 1}};exit 1"
if errorlevel 1 goto fail
dotnet run --project Client --no-build
exit /b
:fail
echo Check .NET 8 SDK, NuGet and the API window.
pause
