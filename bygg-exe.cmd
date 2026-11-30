@echo off
REM Builds a standalone .exe that can run without .NET being installed.
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
echo.
echo Done! The exe file is in the "publish" folder.
pause
