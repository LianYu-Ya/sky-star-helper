$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$stage = Join-Path $PSScriptRoot "stage"
$dotnet = "C:\Users\Administrator\.dotnet10\dotnet.exe"
if (-not (Test-Path $dotnet)) { $dotnet = "dotnet" }

if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage | Out-Null

& $dotnet publish (Join-Path $root "src\SkyBadge\SkyBadge.csproj") `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -o $stage
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

foreach ($name in @("sky_hook.dll", "config.json", "badges.txt", "使用说明.txt")) {
    $source = Join-Path $root $name
    if (Test-Path $source) { Copy-Item $source (Join-Path $stage $name) -Force }
}
$assets = Join-Path $stage "Assets"
New-Item -ItemType Directory -Path $assets -Force | Out-Null
Copy-Item (Join-Path $root "src\SkyBadge\Assets\app.ico") (Join-Path $assets "app.ico") -Force
$icons = Join-Path $assets "BadgeIcons"
New-Item -ItemType Directory -Path $icons -Force | Out-Null
Copy-Item (Join-Path $root "src\SkyBadge\Assets\BadgeIcons\*") $icons -Force

Write-Output "staged: $stage"
