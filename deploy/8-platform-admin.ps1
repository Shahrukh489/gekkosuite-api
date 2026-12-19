# Creates your platform-console login (docs/platform-console.md) on the LIVE database, or gives an existing one a
# fresh set-password link (e.g. you forgot the password). Run it after 2-setup-database.ps1 has applied 1_0_32.
#   powershell -ExecutionPolicy Bypass -File .\gekkosuite-api\deploy\8-platform-admin.ps1
# It only touches the platform_admin table: no client organization is read or changed.

. "$PSScriptRoot\_common.ps1"

Write-Step "Checking tools"
Assert-AzureSignIn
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
Write-Ok "docker and node are ready"

Write-Step "Allowing this computer to reach the database"
$myIp = Get-MyPublicIp
Invoke-Az postgres flexible-server firewall-rule create --resource-group $RG --server-name $DB --name "my-computer" --start-ip-address $myIp --end-ip-address $myIp --output none
Write-Ok "$myIp allowed (rule 'my-computer')"

Write-Step "Checking the platform console is in the database"
$hasTable = (docker run --rm postgres:16 psql $PSQL_ADMIN -tA -c "select to_regclass('public.platform_admin') is not null")
if ($hasTable.Trim() -ne "t") {
    Stop-WithError "the platform_admin table isn't there yet. Run 2-setup-database.ps1 first (answer n at the Lumen Labz question), then this script again."
}
Write-Ok "migration 1_0_32 is applied"

Write-Step "Platform admin"
$email = (Read-Host "    Your console login email (e.g. info@gekko-ai.com)").Trim()
$name = (Read-Host "    Your name, as the console shows it").Trim()
if (-not $email -or -not $name) {
    Stop-WithError "both the email and the name are needed."
}

$env:STAFF_APP_URL = $STAFF_URL
node (Join-Path $ROOT "gekkosuite-api\local\new-platform-admin.mjs") $email $name | docker run --rm -i postgres:16 psql $PSQL_ADMIN -v ON_ERROR_STOP=1 --single-transaction -q
if ($LASTEXITCODE -ne 0) {
    Stop-WithError "creating the platform admin failed (see above)."
}

Write-Host ""
Write-Host "    Open the 'Set the platform admin's password' link above within 24 hours and choose a password" -ForegroundColor Yellow
Write-Host "    (12+ characters). Then sign in at $STAFF_URL/platform/login" -ForegroundColor Yellow
Write-Host ""
Write-Host "Done." -ForegroundColor Green
