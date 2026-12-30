@echo off
rem Needs the .NET 11 SDK. Put dfu-util.exe and libusb-1.0.dll in tools\ first.
rem Use "build.cmd standalone" to bundle the Avalonia app and .NET runtime.
if /i "%~1"=="standalone" (
  dotnet publish "%~dp0PinecilUpdater.csproj" -c Release -r win-x64 --self-contained true -o "%~dp0publish\standalone"
) else (
  dotnet publish "%~dp0PinecilUpdater.csproj" -c Release -r win-x64 --self-contained false -o "%~dp0publish\framework"
)
