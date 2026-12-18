# Guide step 8 (and every front-end update later): builds the staff app and the dealer portal and puts them online.
#   powershell -ExecutionPolicy Bypass -File .\gekkosuite-api\deploy\4-deploy-apps.ps1

. "$PSScriptRoot\_common.ps1"

Write-Step "Checking tools"
Assert-AzureSignIn
Assert-Tool "node" "Install it with: winget install OpenJS.NodeJS.LTS"
Assert-Tool "npm" "It comes with Node.js: winget install OpenJS.NodeJS.LTS"

# Static Web Apps only exist in a few regions; Central US is one, and the sites are served worldwide anyway.
$siteRegion = "centralus"

$apps = @(
    @{ Site = $STAFF_SITE; Folder = "gekkosuite-ui"; Label = "staff app" },
    @{ Site = $DEALER_SITE; Folder = "gekkosuite-dealer-portal"; Label = "dealer portal" }
)

foreach ($app in $apps) {
    Write-Step "The $($app.Label): site $($app.Site)"
    if (Test-AzExists staticwebapp show --resource-group $RG --name $app.Site) {
        Write-Ok "site already exists"
    }
    else {
        Invoke-Az staticwebapp create --resource-group $RG --name $app.Site --location $siteRegion --sku Free --output none
        Write-Ok "site created"
    }

    $folder = Join-Path $ROOT $app.Folder
    Push-Location $folder
    try {
        Write-Host "    Building (installing packages the first time takes a few minutes)..."
        # The API's address is baked in at build time. This file is git-ignored.
        Set-Content -Path ".env.production.local" -Value "VITE_API_URL=$API_URL" -Encoding ASCII
        npm ci --no-audit --no-fund --loglevel=error
        if ($LASTEXITCODE -ne 0) {
            Stop-WithError "installing the $($app.Label)'s packages failed."
        }
        npm run build --silent
        if ($LASTEXITCODE -ne 0) {
            Stop-WithError "the $($app.Label) didn't build (see above)."
        }
        Write-Ok "built for $API_URL"

        Write-Host "    Uploading..."
        $token = Invoke-Az staticwebapp secrets list --resource-group $RG --name $app.Site --query properties.apiKey -o tsv
        npx --yes @azure/static-web-apps-cli deploy ./dist --deployment-token $token --env production
        if ($LASTEXITCODE -ne 0) {
            Stop-WithError "uploading the $($app.Label) failed (see above)."
        }
        $hostName = Invoke-Az staticwebapp show --resource-group $RG --name $app.Site --query defaultHostname -o tsv
        Write-Ok "online at https://$hostName (it works properly once your own domain is attached)"
    }
    finally {
        Pop-Location
    }
}

Write-Host ""
Write-Host "Both apps are online. Next: the step after this one in the guide." -ForegroundColor Green
