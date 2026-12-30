@echo off
rem ============================================================
rem  National Waste Exchange - LocalDB bootstrap
rem  Creates + starts a SQL Server LocalDB instance so the site
rem  can create its database automatically on first run.
rem
rem  Edit the instance name below to match Web.config
rem  (default is "v11.0" = SQL Server 2012 LocalDB).
rem ============================================================
setlocal
set INSTANCE=v11.0

echo Checking for LocalDB (%INSTANCE%)...
sqllocaldb info %INSTANCE% >nul 2>&1
if errorlevel 1 (
    echo Creating LocalDB instance %INSTANCE%...
    sqllocaldb create %INSTANCE%
    if errorlevel 1 (
        echo.
        echo ERROR: Could not create LocalDB instance. Install it from:
        echo   https://www.microsoft.com/en-us/download/details.aspx?id=29062
        echo Or use a different SQL Server instance - see Database\setup.sql
        exit /b 1
    )
)

echo Starting LocalDB instance %INSTANCE%...
sqllocaldb start %INSTANCE%
sqllocaldb info %INSTANCE%

echo.
echo ============================================================
echo  Done. Now start the website with IIS Express / Visual
echo  Studio. The database NationalWasteExchangeDb is created
echo  and migrated automatically on first request.
echo ============================================================
endlocal