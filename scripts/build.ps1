param(
    [string]$DotNet = "dotnet"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$env:APPDATA = Join-Path $root ".appdata"
$env:NUGET_PACKAGES = Join-Path $root ".nuget\packages"
$env:DOTNET_CLI_HOME = Join-Path $root ".dotnet-home"
$solution = Join-Path $root "SnipTex.slnx"
$config = Join-Path $root "NuGet.Config"

& $DotNet restore $solution --configfile $config
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& $DotNet run --project (Join-Path $root "tests\SnipTex.Tests\SnipTex.Tests.csproj") --no-restore --configuration Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& $DotNet build $solution --no-restore --configuration Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& $DotNet restore (Join-Path $root "src\SnipTex\SnipTex.csproj") --runtime win-x64 --configfile $config
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& $DotNet publish (Join-Path $root "src\SnipTex\SnipTex.csproj") --configuration Release --runtime win-x64 --self-contained true --no-restore --output (Join-Path $root "artifacts\publish\win-x64")
exit $LASTEXITCODE

