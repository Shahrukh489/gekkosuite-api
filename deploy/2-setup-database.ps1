# Guide step 6: builds the database (all migrations), gives the API its database login, and creates Lumen Labz.
#   powershell -ExecutionPolicy Bypass -File .\gekkosuite-api\deploy\2-setup-database.ps1
# Also run it after an update that adds a migration (it answers "n" to Lumen Labz the second time).

. "$PSScriptRoot\_common.ps1"

Write-Step "Checking tools"
Assert-AzureSignIn
Assert-Tool "dotnet" "Install it with: winget install Microsoft.DotNet.SDK.10"
Assert-Tool "docker" "Install Docker Desktop and start it."
Assert-Tool "node" "Install it with: winget install OpenJS.NodeJS.LTS"
$previous = $ErrorActionPreference
$ErrorActionPreference = "Continue"
docker info 2>$null | Out-Null
$dockerRunning = ($LASTEXITCODE -eq 0)
$ErrorActionPreference = $previous
if (-not $dockerRunning) {
    Stop-WithError "Docker Desktop isn't running. Open Docker Desktop from the Start menu, wait until it says 'Engine running', then run this script again."
}
Write-Ok "dotnet, docker and node are ready"

Write-Step "Allowing this computer to reach the database"
$myIp = Get-MyPublicIp
Invoke-Az postgres flexible-server firewall-rule create --resource-group $RG --name $DB --rule-name "my-computer" --start-ip-address $myIp --end-ip-address $myIp --output none
Write-Ok "$myIp allowed (rule 'my-computer')"

Write-Step "Running the database migrations"
Set-Clipboard -Value $DB_ADMIN_CONN
Write-Host "    The migration tool asks three questions, on purpose, so a database is never changed by accident:" -ForegroundColor Yellow
Write-Host "      1. 'Confirm the environment'                       -> type  prod   and press Enter" -ForegroundColor Yellow
Write-Host "      2. 'Re-paste the exact connection string'          -> press Ctrl+V (it's already copied for you) and Enter" -ForegroundColor Yellow
Write-Host "      3. 'Please type in ...'                            -> type the sentence exactly as shown, misspellings included, and Enter" -ForegroundColor Yellow
Write-Host "    You'll also see a red PRODUCTION warning. That's expected." -ForegroundColor Yellow
$secretFile = Join-Path $ROOT "gekkosuite-api\sensitive\db_migrate_secret.txt"
if (-not (Test-Path $secretFile)) {
    Stop-WithError "the migration secret file is missing: $secretFile"
}
$secret = (Get-Content $secretFile -Raw).Trim()
Push-Location (Join-Path $ROOT "gekkosuite-api\tools\GekkoSuite.Database")
dotnet run -- migrate --env prod --conn $DB_ADMIN_CONN --secret $secret
$migrated = ($LASTEXITCODE -eq 0)
Pop-Location
Set-Clipboard -Value " "
if (-not $migrated) {
    Stop-WithError "the migrations didn't finish (see the message above)."
}
Write-Ok "database is up to date"

Write-Step "Giving the API its own database login (gekkosuite_app)"
docker run --rm postgres:16 psql $PSQL_ADMIN -v ON_ERROR_STOP=1 -q -c "ALTER ROLE gekkosuite_app LOGIN PASSWORD '$DB_APP_PASSWORD';"
if ($LASTEXITCODE -ne 0) {
    Stop-WithError "couldn't set the API's database password."
}
Write-Ok "done (the first time, Docker downloads a small Postgres image: that's the long list of 'Pull complete' lines)"

Write-Step "Checking the built-in roles and permissions"
$counts = (docker run --rm postgres:16 psql $PSQL_ADMIN -tA -c "select (select count(*) from permission) || ' permissions, ' || (select count(*) from role) || ' roles, ' || (select count(*) from offering) || ' plan'")
Write-Ok "$counts (expected: 40 permissions, 3 roles, 1 plan)"

Write-Step "Lumen Labz organization"
$csv = Join-Path $ROOT "gekkosuite-dealer-portal\docs\lumen-inventory.csv"
$answer = Read-Host "    Create (or update) Lumen Labz now, with admin $LUMEN_ADMIN_EMAIL? Type y or n"
if ($answer.Trim().ToLower() -eq "y") {
    if (-not (Test-Path $csv)) {
        Stop-WithError "the inventory file isn't on this computer: $csv"
    }
    $env:LUMEN_ADMIN_EMAIL = $LUMEN_ADMIN_EMAIL
    $env:STAFF_APP_URL = $STAFF_URL
    # Piped straight into the database: the cost prices never touch a file.
    node (Join-Path $ROOT "gekkosuite-api\local\seed-lumen-labz.mjs") $csv | docker run --rm -i postgres:16 psql $PSQL_ADMIN -v ON_ERROR_STOP=1 --single-transaction -q
    if ($LASTEXITCODE -ne 0) {
        Stop-WithError "creating Lumen Labz failed (see above)."
    }
    Write-Host ""
    Write-Host "    IMPORTANT: copy the 'Set the admin's password' link above and keep it. It works for 48 hours" -ForegroundColor Yellow
    Write-Host "    and only once the staff app is live (step 12). If it expires, use 'Forgot password?' instead." -ForegroundColor Yellow
}
else {
    Write-Ok "skipped"
}

Write-Host ""
Write-Host "Step 6 is done. Next: guide step 7 (put the API online)." -ForegroundColor Green
