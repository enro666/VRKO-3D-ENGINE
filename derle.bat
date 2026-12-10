@echo off
cd /d "%~dp0"
where dotnet >nul 2>nul || (
  echo .NET 10 SDK bulunamadi. https://dotnet.microsoft.com/download adresinden kurun.
  pause
  exit /b 1
)
dotnet publish VRKO_3D_ENGINE.csproj -c Release -r win-x64 -o yayin\windows || goto hata
dotnet publish VRKO_3D_ENGINE.csproj -c Release -r linux-x64 -o yayin\linux || goto hata
echo.
echo Hazir: yayin\windows\VRKO_3D_ENGINE.exe  ve  yayin\linux\VRKO_3D_ENGINE
pause
exit /b 0
:hata
echo.
echo Derleme basarisiz. Yukaridaki hata metnini kopyalayin.
pause
exit /b 1
