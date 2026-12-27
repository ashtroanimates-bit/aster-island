# Build the portable Windows ZIP and NuGet tool payload from the same executable.
$ErrorActionPreference = 'Stop'
[xml]$project = Get-Content -Raw -LiteralPath "$PSScriptRoot\src\Aster.csproj"
$version = $project.Project.PropertyGroup.Version
if ($env:GITHUB_REF_TYPE -eq 'tag' -and $env:GITHUB_REF_NAME -ne "v$version") {
    throw "Release tag must match the project version v$version"
}

$dist = Join-Path $PSScriptRoot 'dist'
$stage = Join-Path $dist 'AsterIsland'
New-Item -ItemType Directory -Force -Path $stage | Out-Null
dotnet publish "$PSScriptRoot\src" -c Release -r win-x64 -p:SelfContained=true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o $stage -v q --nologo
if ($LASTEXITCODE) { throw 'Publish failed' }

# Only include the two named files even if a previous run left settings in this folder.
$exe = Join-Path $stage 'AsterIsland.exe'
$readme = Join-Path $stage 'README.txt'
Copy-Item -LiteralPath "$PSScriptRoot\packaging\Portable.txt" -Destination $readme
$zip = Join-Path $dist 'AsterIsland.zip'
Compress-Archive -LiteralPath $exe,$readme -DestinationPath $zip -Force
dotnet pack "$PSScriptRoot\packaging\Aster.Island.nuspec" --version $version --output $dist
if ($LASTEXITCODE) { throw 'NuGet packaging failed' }

$package = Join-Path $dist "Aster.Island.$version.nupkg"
$files = Get-Item -LiteralPath $zip,$package
$files | ForEach-Object {
    $sha = (Get-FileHash -Algorithm SHA256 -LiteralPath $_.FullName).Hash.ToLowerInvariant()
    "$sha  $($_.Name)"
} | Set-Content -Encoding ascii -LiteralPath "$dist\SHA256SUMS.txt"
$files | Select-Object Name,Length
