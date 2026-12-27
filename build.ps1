# Rebuilds app\AshtroDesktop.exe (needs the .NET 10 SDK). Exit the app first.
dotnet publish "$PSScriptRoot\src" -c Release -r win-x64 -p:SelfContained=false -p:PublishSingleFile=true -p:DebugType=none -o "$PSScriptRoot\app"
