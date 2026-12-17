@echo off
title RailOpt - Generate ^& Bulk Import 100k Trips
cd /d "%~dp0.."

echo [1/2] Generating 100,000 random trips CSV using Python...
python "%~dp0generate_100k_trips.py"
if %ERRORLEVEL% neq 0 (
    echo [ERROR] Python CSV generation failed.
    pause
    exit /b 1
)

echo.
echo [2/2] Importing CSV into SQL Server via C# SqlBulkCopy...
dotnet run --project src\RailOpt.Web -- --import-csv "%cd%\data\railopt_100k_trips.csv"
if %ERRORLEVEL% neq 0 (
    echo [ERROR] Bulk import failed.
    pause
    exit /b 1
)

echo.
echo Done!
pause
