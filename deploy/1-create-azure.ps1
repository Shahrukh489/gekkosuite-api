# Guide step 5: creates everything in Azure. Takes 10-20 minutes (the database is the slow part).
#   powershell -ExecutionPolicy Bypass -File .\gekkosuite-api\deploy\1-create-azure.ps1
# Safe to run again: anything that already exists is skipped.

. "$PSScriptRoot\_common.ps1"

Write-Step "Checking you're signed in to Azure"
Assert-AzureSignIn

Write-Step "Turning on the Azure services GekkoSuite uses (first time can take a few minutes)"
foreach ($provider in @("Microsoft.Web", "Microsoft.DBforPostgreSQL")) {
    Invoke-Az provider register --namespace $provider --wait | Out-Null
    Write-Ok $provider
}

Write-Step "Resource group $RG (a folder that holds everything)"
if ((Invoke-Az group exists --name $RG) -eq "true") {
    Write-Ok "already exists"
}
else {
    Invoke-Az group create --name $RG --location $REGION --output none
    Write-Ok "created in $REGION"
}

Write-Step "Database server $DB (PostgreSQL 16, Burstable B1ms, 32 GB): 5-15 minutes, please wait"
$myIp = Get-MyPublicIp
if (Test-AzExists postgres flexible-server show --resource-group $RG --name $DB) {
    Write-Ok "already exists"
}
else {
    Invoke-Az postgres flexible-server create --resource-group $RG --name $DB --location $REGION --version 16 --tier Burstable --sku-name Standard_B1ms --storage-size 32 --admin-user $DB_ADMIN_USER --admin-password $DB_ADMIN_PASSWORD --public-access $myIp --backup-retention 7 --yes --output none
    Write-Ok "created; your computer ($myIp) may connect to it"
}

Write-Step "Database 'gekkosuite' on the server"
if (Test-AzExists postgres flexible-server db show --resource-group $RG --server-name $DB --database-name gekkosuite) {
    Write-Ok "already exists"
}
else {
    Invoke-Az postgres flexible-server db create --resource-group $RG --server-name $DB --database-name gekkosuite --output none
    Write-Ok "created"
}

Write-Step "App Service plan $PLAN (the server the API runs on, Linux B1)"
if (Test-AzExists appservice plan show --resource-group $RG --name $PLAN) {
    Write-Ok "already exists"
}
else {
    Invoke-Az appservice plan create --resource-group $RG --name $PLAN --is-linux --sku B1 --location $REGION --output none
    Write-Ok "created"
}

Write-Step "Web app $API (the API)"
if (Test-AzExists webapp show --resource-group $RG --name $API) {
    Write-Ok "already exists"
}
else {
    Invoke-Az webapp create --resource-group $RG --plan $PLAN --name $API --runtime "DOTNETCORE:10.0" --output none
    Write-Ok "created"
}

Write-Step "Web app security and health check"
Invoke-Az webapp update --resource-group $RG --name $API --https-only true --output none
Invoke-Az webapp config set --resource-group $RG --name $API --always-on true --min-tls-version 1.2 --ftps-state Disabled --generic-configurations "healthCheckPath=/health" --output none
Write-Ok "HTTPS only, always on, health check at /health"

Write-Step "API settings (database, secrets, web addresses)"
Invoke-Az webapp config appsettings set --resource-group $RG --name $API --output none --settings `
    "ASPNETCORE_ENVIRONMENT=Production" `
    "POSTGRES_CONNECTION_STRING=$DB_APP_CONN" `
    "JWT_SECRET=$JWT_SECRET" `
    "DEALER_JWT_SECRET=$DEALER_JWT_SECRET" `
    "SECRETS_ENCRYPTION_KEY=$SECRETS_ENCRYPTION_KEY" `
    "Cors__AllowedOrigins__0=$STAFF_URL" `
    "Cors__AllowedOrigins__1=$DEALER_URL" `
    "ForwardedHeaders__TrustAllProxies=true" `
    "ForwardedHeaders__ForwardLimit=1" `
    "Email__StaffAppUrl=$STAFF_URL" `
    "Email__DealerPortalUrl=$DEALER_URL" `
    "Invoices__TimeZone=America/Chicago" `
    "Invoices__EmailDealerInvoices=true"
Write-Ok "saved"

Write-Step "Letting the API reach the database"
$ips = (Invoke-Az webapp show --resource-group $RG --name $API --query possibleOutboundIpAddresses -o tsv).Split(",") | Where-Object { $_ }
foreach ($ip in $ips) {
    $rule = "api-" + $ip.Trim().Replace(".", "-")
    Invoke-Az postgres flexible-server firewall-rule create --resource-group $RG --name $DB --rule-name $rule --start-ip-address $ip.Trim() --end-ip-address $ip.Trim() --output none
}
Write-Ok "$($ips.Count) API addresses allowed"

Write-Host ""
Write-Host "Step 5 is done. Next: guide step 6 (set up the database)." -ForegroundColor Green
