param(
    [string]$DotNet = "dotnet"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$env:APPDATA = Join-Path $root ".appdata"
$env:NUGET_PACKAGES = Join-Path $root ".nuget\packages"
$env:DOTNET_CLI_HOME = Join-Path $root ".dotnet-home"

& $DotNet restore (Join-Path $root "SnipTex.slnx") --configfile (Join-Path $root "NuGet.Config")
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& $DotNet run --project (Join-Path $root "tests\SnipTex.Tests\SnipTex.Tests.csproj") --no-restore
exit $LASTEXITCODE

