# Guide step 7 (and every API update later): builds the API and puts it online, then checks it answers.
#   powershell -ExecutionPolicy Bypass -File .\gekkosuite-api\deploy\3-deploy-api.ps1
# If an update adds a database migration, run 2-setup-database.ps1 first.

. "$PSScriptRoot\_common.ps1"

Write-Step "Checking tools"
Assert-AzureSignIn
Assert-Tool "dotnet" "Install it with: winget install Microsoft.DotNet.SDK.10"

$apiFolder = Join-Path $ROOT "gekkosuite-api"
$publishFolder = Join-Path $apiFolder "publish"
$zip = Join-Path $apiFolder "api.zip"

Write-Step "Building the API (Release)"
if (Test-Path $publishFolder) {
    Remove-Item $publishFolder -Recurse -Force
}
dotnet publish (Join-Path $apiFolder "src\GekkoSuite.Api\GekkoSuite.Api.csproj") -c Release -o $publishFolder --nologo -v quiet
if ($LASTEXITCODE -ne 0) {
    Stop-WithError "the API didn't build (see above)."
}
Write-Ok "built"

Write-Step "Packing it"
if (Test-Path $zip) {
    Remove-Item $zip -Force
}
Compress-Archive -Path (Join-Path $publishFolder "*") -DestinationPath $zip
Write-Ok "api.zip"

Write-Step "Uploading to $API (1-3 minutes)"
Invoke-Az webapp deploy --resource-group $RG --name $API --src-path $zip --type zip --output none
Remove-Item $zip -Force
Remove-Item $publishFolder -Recurse -Force
Write-Ok "uploaded"

Write-Step "Waiting for the API to start and reach the database (up to 3 minutes)"
$healthUrl = "https://$API.azurewebsites.net/health"
$healthy = $false
for ($attempt = 1; $attempt -le 18; $attempt++) {
    try {
        $reply = Invoke-WebRequest -Uri $healthUrl -UseBasicParsing -TimeoutSec 20
        if ($reply.Content.Trim() -eq "ok") {
            $healthy = $true
            break
        }
    }
    catch {
    }
    Start-Sleep -Seconds 10
}
if (-not $healthy) {
    Write-Host "    The API didn't answer 'ok' at $healthUrl." -ForegroundColor Yellow
    Write-Host "    See why (Ctrl+C to stop watching):  az webapp log tail --resource-group $RG --name $API" -ForegroundColor Yellow
    Stop-WithError "the API isn't healthy yet."
}
Write-Ok "$healthUrl says ok"

Write-Host ""
Write-Host "The API is online. Next: the step after this one in the guide." -ForegroundColor Green
