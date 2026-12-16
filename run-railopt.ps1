# RailOpt One-Click Setup & Run Script
$ErrorActionPreference = "Stop"
$RootDir = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $RootDir

function Refresh-SessionPath {
    $machinePath = [System.Environment]::GetEnvironmentVariable("Path", "Machine")
    $userPath = [System.Environment]::GetEnvironmentVariable("Path", "User")
    $combined = @($machinePath, $userPath) | Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
    $parts = New-Object System.Collections.Generic.List[string]
    foreach ($segment in ($combined -join ";").Split(";")) {
        $trimmed = $segment.Trim()
        if ($trimmed -and -not ($parts -contains $trimmed)) {
            $parts.Add($trimmed)
        }
    }
    foreach ($candidate in @(
        (Join-Path $env:ProgramFiles "dotnet"),
        (Join-Path $env:USERPROFILE ".dotnet\tools")
    )) {
        if ((Test-Path $candidate) -and -not ($parts -contains $candidate)) {
            $parts.Add($candidate)
        }
    }
    $env:Path = $parts -join ";"
}

function Invoke-NativeQuiet {
    param(
        [Parameter(Mandatory = $true)][string]$FilePath,
        [string[]]$Arguments = @()
    )
    $prevPreference = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    $output = ""
    $code = 1
    try {
        $raw = & $FilePath @Arguments 2>&1
        $code = if ($null -ne $LASTEXITCODE) { $LASTEXITCODE } else { 0 }
        $output = ($raw | Out-String)
    } catch {
        $code = 1
        $output = $_.Exception.Message
    } finally {
        $ErrorActionPreference = $prevPreference
    }
    return [PSCustomObject]@{
        ExitCode = $code
        Output   = $output
    }
}

function Test-DotNet10Sdk {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        return $false
    }
    $res = Invoke-NativeQuiet "dotnet" @("--list-sdks")
    return ($res.ExitCode -eq 0 -and $res.Output -match "(?m)^10\.")
}

Write-Host "=== RailOpt One-Click Setup & Launcher ===" -ForegroundColor Cyan

# 1. Check .NET 10 SDK
Write-Host "`n[1/6] Checking .NET 10 SDK..." -ForegroundColor Yellow
Refresh-SessionPath
if (-not (Test-DotNet10Sdk)) {
    Write-Host ".NET 10 SDK not found. Attempting installation via winget..." -ForegroundColor DarkYellow
    if (Get-Command winget -ErrorAction SilentlyContinue) {
        winget install --id Microsoft.DotNet.SDK.10 --exact --accept-package-agreements --accept-source-agreements
        Refresh-SessionPath
        if (-not (Test-DotNet10Sdk)) {
            throw ".NET 10 SDK installation did not make 'dotnet' (10.x) available in this session. Reopen the window or download it from https://dotnet.microsoft.com/download/dotnet/10.0"
        }
        Write-Host "OK: .NET 10 SDK installed." -ForegroundColor Green
    } else {
        throw ".NET 10 SDK is required. Download it from https://dotnet.microsoft.com/download/dotnet/10.0"
    }
} else {
    Write-Host "OK: .NET 10 SDK found." -ForegroundColor Green
}

# 2. Check dotnet-ef tool
Write-Host "`n[2/6] Checking dotnet-ef CLI tool..." -ForegroundColor Yellow
$efCheck = Invoke-NativeQuiet "dotnet" @("ef", "--version")
if ($efCheck.ExitCode -ne 0) {
    Write-Host "Installing dotnet-ef globally..." -ForegroundColor DarkYellow
    dotnet tool install --global dotnet-ef
    if ($LASTEXITCODE -ne 0) { throw "Failed to install dotnet-ef global tool." }
    Refresh-SessionPath
} else {
    Write-Host "OK: dotnet-ef is installed." -ForegroundColor Green
}

# 3. Check SQL Server Express service
Write-Host "`n[3/6] Checking SQL Server (SQLEXPRESS)..." -ForegroundColor Yellow
$sqlService = $null
try {
    $sqlService = Get-Service -Name "MSSQL`$SQLEXPRESS" -ErrorAction SilentlyContinue
} catch {
    $sqlService = $null
}
if ($null -eq $sqlService) {
    Write-Host "Warning: MSSQL`$SQLEXPRESS service not found or inaccessible. Ensure SQL Server is installed or update ConnectionStrings:DefaultConnection in src/RailOpt.Web/appsettings.json." -ForegroundColor DarkYellow
} elseif ($sqlService.Status -ne "Running") {
    Write-Host "Starting MSSQL`$SQLEXPRESS service..." -ForegroundColor DarkYellow
    try {
        Start-Service -Name "MSSQL`$SQLEXPRESS"
    } catch {
        throw "Failed to start MSSQL`$SQLEXPRESS. Try running as Administrator or start SQL Server Express manually. Details: $($_.Exception.Message)"
    }
    Write-Host "OK: MSSQL`$SQLEXPRESS started." -ForegroundColor Green
} else {
    Write-Host "OK: MSSQL`$SQLEXPRESS is running." -ForegroundColor Green
}

# 4. Configure local development User Secrets if missing
Write-Host "`n[4/6] Checking development seed credentials (User Secrets)..." -ForegroundColor Yellow
$webProj = Join-Path $RootDir "src\RailOpt.Web\RailOpt.Web.csproj"
$secretsCheck = Invoke-NativeQuiet "dotnet" @("user-secrets", "list", "--project", $webProj)
if ($secretsCheck.ExitCode -ne 0 -or -not ($secretsCheck.Output -match "Seed:AdminEmail")) {
    Write-Host "Initializing local User Secrets for development Admin & Demo Customer..." -ForegroundColor DarkYellow
    dotnet user-secrets init --project $webProj | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "dotnet user-secrets init failed." }
    $adminPass = Read-Host "Enter a development Admin password (min 8 chars, upper, lower, digit, symbol) [Press Enter for default: RailOpt@Admin2026!]"
    if ([string]::IsNullOrWhiteSpace($adminPass)) { $adminPass = "RailOpt@Admin2026!" }
    dotnet user-secrets set "Seed:AdminEmail" "admin@railopt.local" --project $webProj | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Failed to set Seed:AdminEmail user secret." }
    dotnet user-secrets set "Seed:AdminPassword" $adminPass --project $webProj | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Failed to set Seed:AdminPassword user secret." }
    dotnet user-secrets set "Seed:CustomerEmail" "customer@railopt.local" --project $webProj | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Failed to set Seed:CustomerEmail user secret." }
    dotnet user-secrets set "Seed:CustomerPassword" "RailOpt@User2026!" --project $webProj | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Failed to set Seed:CustomerPassword user secret." }
    Write-Host "OK: User Secrets configured (Admin: admin@railopt.local | Customer: customer@railopt.local)." -ForegroundColor Green
} else {
    Write-Host "OK: User Secrets already configured." -ForegroundColor Green
}

# 5. Restore, Build, and Apply Migrations
Write-Host "`n[5/6] Restoring packages, building solution, and updating database..." -ForegroundColor Yellow
dotnet restore
if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed." }

dotnet build --no-restore
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed." }

dotnet ef database update --project src/RailOpt.Infrastructure --startup-project src/RailOpt.Web --no-build
if ($LASTEXITCODE -ne 0) { throw "EF Core database migration failed." }
Write-Host "OK: Build and database migration succeeded." -ForegroundColor Green

# 6. Run RailOpt.Web
Write-Host "`n[6/6] Starting RailOpt Web Application..." -ForegroundColor Cyan
Write-Host "Press Ctrl+C to stop the server." -ForegroundColor Gray
dotnet run --project src/RailOpt.Web --no-build --launch-profile https
