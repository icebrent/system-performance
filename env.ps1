$env:DOTNET_CLI_HOME="$PSScriptRoot\.build"
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:NUGET_PACKAGES="$PSScriptRoot\.build\packages"
$dotnet="$PSScriptRoot\.build\dotnet\dotnet.exe"
if (!(Test-Path $dotnet)) {$dotnet='dotnet'}
