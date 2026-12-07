$ErrorActionPreference = "Stop"
Push-Location $PSScriptRoot
try {
    dotnet publish KeyboardLayoutChanger.csproj -c Release -o dist
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    Write-Host ""
    Write-Host "Output: $(Join-Path $PSScriptRoot 'dist\KeyboardLayoutChanger.exe')"
}
finally {
    Pop-Location
}
