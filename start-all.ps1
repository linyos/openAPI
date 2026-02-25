# start-all.ps1
# 一次啟動所有微服務 + Gateway
# 用法：.\start-all.ps1

param(
    [switch]$NoWait,
    [switch]$StopExisting
)

$root = $PSScriptRoot

$services = @(
    @{ Name = "ApiVersioningDemo"; Port = 5200; Dir = "ApiVersioningDemo" },
    @{ Name = "OrderService";      Port = 5201; Dir = "OrderService" },
    @{ Name = "UserService";       Port = 5202; Dir = "UserService" }
)

$jobs = @()

if ($StopExisting) {
    Write-Host "Stopping existing openAPI dotnet processes..." -ForegroundColor DarkYellow
    $existing = Get-CimInstance Win32_Process |
        Where-Object { $_.Name -eq "dotnet.exe" -and $_.CommandLine -like "*$root*" }

    foreach ($proc in $existing) {
        Stop-Process -Id $proc.ProcessId -Force -ErrorAction SilentlyContinue
    }
}

# 先建置所有專案
Write-Host "Building all projects..." -ForegroundColor Cyan
dotnet build "$root\openAPI.sln" --nologo -v:m
if ($LASTEXITCODE -ne 0) { Write-Error "Build failed"; exit 1 }

# 啟動三個微服務（背景視窗）
foreach ($svc in $services) {
    $path = Join-Path $root $svc.Dir
    Write-Host "Starting $($svc.Name) on port $($svc.Port)..." -ForegroundColor Green
    $job = Start-Process -FilePath "dotnet" `
        -ArgumentList "run --project `"$path`" --no-build" `
        -WorkingDirectory $path `
        -PassThru `
        -WindowStyle Normal
    $jobs += $job
}

# 等待微服務就緒（簡單延遲）
Write-Host "Waiting for services to start..." -ForegroundColor Yellow
Start-Sleep -Seconds 4

# 最後啟動 Gateway
$gatewayPath = Join-Path $root "OcelotGateway"
Write-Host "Starting OcelotGateway on port 5000..." -ForegroundColor Magenta
$gatewayJob = Start-Process -FilePath "dotnet" `
    -ArgumentList "run --project `"$gatewayPath`" --no-build" `
    -WorkingDirectory $gatewayPath `
    -PassThru `
    -WindowStyle Normal
$jobs += $gatewayJob

Write-Host ""
Write-Host "All services started!" -ForegroundColor Cyan
Write-Host "  Product API v1 : http://localhost:5200/swagger" -ForegroundColor White
Write-Host "  Order Service  : http://localhost:5201/swagger" -ForegroundColor White
Write-Host "  User Service   : http://localhost:5202/swagger" -ForegroundColor White
Write-Host "  Gateway UI     : http://localhost:5000/swagger  <-- 主入口" -ForegroundColor Yellow
Write-Host ""

if ($NoWait) {
    Write-Host "NoWait mode: services will keep running." -ForegroundColor Green
    Write-Host "Use Stop-Process / Task Manager to stop them manually." -ForegroundColor Gray
    exit 0
}

Write-Host "Press Enter to stop all services..." -ForegroundColor Red
Read-Host | Out-Null

# 停止所有服務
foreach ($job in $jobs) {
    if (-not $job.HasExited) {
        Stop-Process -Id $job.Id -Force -ErrorAction SilentlyContinue
    }
}
Write-Host "All services stopped." -ForegroundColor Gray
