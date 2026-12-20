Set-Location $PSScriptRoot

Write-Host '1) Starting PostgreSQL & Redis (Docker)...' -ForegroundColor Cyan
$prevPref = $ErrorActionPreference
$ErrorActionPreference = 'Continue'
docker compose up -d 2>&1 | ForEach-Object { Write-Host $_ }
$dockerExit = $LASTEXITCODE
$ErrorActionPreference = $prevPref
if ($dockerExit -ne 0) {
    Write-Host 'Warning: docker compose returned non-zero exit code. Checking running containers...' -ForegroundColor Yellow
}

$adb = Get-Command adb -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -First 1
if (-not $adb) {
    $sdkAdb = Join-Path $env:LOCALAPPDATA 'Android\Sdk\platform-tools\adb.exe'
    if (Test-Path $sdkAdb) { $adb = $sdkAdb }
}

if ($adb) {
    Write-Host '2) Setting up USB reverse tunnel (tcp:5013 -> tcp:5013)...' -ForegroundColor Cyan
    $devices = & $adb devices
    if ($devices -match '\tdevice\b') {
        & $adb reverse tcp:5013 tcp:5013
        & $adb reverse --list
    } else {
        Write-Host 'No Android USB device currently attached; skipping adb reverse.' -ForegroundColor Yellow
    }
} else {
    Write-Host 'Warning: adb.exe not found; use PC Wi-Fi IP on physical Android devices.' -ForegroundColor Yellow
}

Write-Host '3) Stopping any stale ClinicFlow.Server instance...' -ForegroundColor Cyan
Get-Process -Name ClinicFlow.Server -ErrorAction SilentlyContinue | Stop-Process -Force

Write-Host '4) Building ClinicFlow.Server (API only, fast)...' -ForegroundColor Cyan
dotnet build .\ClinicFlow.Server\ClinicFlow.Server.csproj -p:BuildProjectReferences=false
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host '5) Starting ClinicFlow.Server on http://0.0.0.0:5013 ...' -ForegroundColor Green
dotnet run --no-build --project .\ClinicFlow.Server\ClinicFlow.Server.csproj --launch-profile api
