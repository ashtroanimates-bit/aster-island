# Package the release from a clean staging folder, excluding user settings and logs.
$ErrorActionPreference = 'Stop'
$dist = Join-Path $PSScriptRoot 'dist'
$stage = Join-Path $dist 'AshtroDesktop'
New-Item -ItemType Directory -Force -Path $stage | Out-Null
dotnet publish "$PSScriptRoot\src" -c Release -r win-x64 -p:SelfContained=true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o $stage -v q --nologo
if ($LASTEXITCODE) { throw 'Publish failed' }
$exe = Join-Path $stage 'AshtroDesktop.exe'
$readme = Join-Path $stage 'README.txt'
Copy-Item -LiteralPath "$PSScriptRoot\README.md" -Destination $readme
$zip = Join-Path $dist 'AshtroDesktop.zip'
Compress-Archive -LiteralPath $exe,$readme -DestinationPath $zip -Force
Get-Item -LiteralPath $zip | Select-Object FullName,Length
