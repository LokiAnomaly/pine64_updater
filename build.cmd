@echo off
rem Needs the .NET 11 SDK. The first build downloads dfu-util into tools\.
rem Use "build.cmd standalone" to bundle the Avalonia app and .NET runtime.
if /i "%~1"=="standalone" (
  dotnet publish "%~dp0PinecilUpdater.csproj" -c Release -r win-x64 --self-contained true -o "%~dp0publish\standalone"
) else (
  dotnet publish "%~dp0PinecilUpdater.csproj" -c Release -r win-x64 --self-contained false -o "%~dp0publish\framework"
)
