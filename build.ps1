param([switch]$Offline)
$ErrorActionPreference="Stop"
Push-Location $PSScriptRoot
try {
    . ./env.ps1
    $shared="../common-spec/monitor-series/design-tokens.json"
    if((Test-Path $shared) -and (Get-FileHash $shared).Hash -ne (Get-FileHash assets/design-tokens.json).Hash){
        throw 'Monitor Series snapshot differs. Review and update assets/design-tokens.json first.'
    }
    ./icon.ps1
    if(!$Offline){
        & $dotnet restore --locked-mode --source https://api.nuget.org/v3/index.json
        if($LASTEXITCODE){throw 'Restore failed'}
    }
    & $dotnet publish --disable-build-servers --no-restore -c Release -o dist/SystemPerformance -p:DebugType=None
    if($LASTEXITCODE){throw 'Publish failed'}
} finally {Pop-Location}
