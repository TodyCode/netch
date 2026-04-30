Set-Location (Split-Path $MyInvocation.MyCommand.Path -Parent)

Write-Host "Downloading hysteria.exe..."
$url = "https://github.com/apernet/hysteria/releases/latest/download/hysteria-windows-amd64.exe"
$outPath = "..\release\hysteria.exe"

if (-Not (Test-Path "..\release")) {
    New-Item -ItemType Directory -Path "..\release" | Out-Null
}

Invoke-WebRequest -Uri $url -OutFile $outPath

exit $lastExitCode
