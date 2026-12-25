@echo off
rem Needs the .NET 10 SDK. Put dfu-util.exe and libusb-1.0.dll in tools\ first.
dotnet publish "%~dp0PinecilUpdater.csproj" -c Release -r win-x64 --self-contained true -o "%~dp0publish"
