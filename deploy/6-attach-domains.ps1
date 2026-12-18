# Guide step 9: attaches api., app. and dealers. on your domain, with free HTTPS certificates.
#   powershell -ExecutionPolicy Bypass -File .\gekkosuite-api\deploy\6-attach-domains.ps1
# Run it after the DNS records from 5-show-dns-records.ps1 are in place. If DNS isn't ready yet it stops;
# wait 15 minutes and run it again (it skips what's already attached).

. "$PSScriptRoot\_common.ps1"

Assert-AzureSignIn

$apiHost = "api.$DOMAIN"
$staffHost = "app.$DOMAIN"
$dealerHost = "dealers.$DOMAIN"

Write-Step "Checking the DNS records can be seen yet"
foreach ($name in @($apiHost, $staffHost, $dealerHost)) {
    try {
        Resolve-DnsName -Name $name -Type CNAME -ErrorAction Stop | Out-Null
        Write-Ok "$name is set up"
    }
    catch {
        Stop-WithError "$name isn't visible on the internet yet. Check the record at your registrar (5-show-dns-records.ps1 lists them), wait 15 minutes, and run this again."
    }
}

Write-Step "API: $apiHost"
$attached = Invoke-Az webapp config hostname list --resource-group $RG --webapp-name $API --query "[].name" -o tsv
if ($attached -contains $apiHost) {
    Write-Ok "already attached"
}
else {
    Invoke-Az webapp config hostname add --resource-group $RG --webapp-name $API --hostname $apiHost --output none
    Write-Ok "attached"
}
$thumbprint = Invoke-Az webapp config ssl list --resource-group $RG --query "[?subjectName=='$apiHost'].thumbprint | [0]" -o tsv
if (-not $thumbprint) {
    Write-Host "    Creating the free HTTPS certificate (a few minutes)..."
    $thumbprint = Invoke-Az webapp config ssl create --resource-group $RG --name $API --hostname $apiHost --query thumbprint -o tsv
}
Invoke-Az webapp config ssl bind --resource-group $RG --name $API --certificate-thumbprint $thumbprint --ssl-type SNI --output none
Write-Ok "https://$apiHost has its certificate"

foreach ($pair in @(@{ Site = $STAFF_SITE; Host = $staffHost }, @{ Site = $DEALER_SITE; Host = $dealerHost })) {
    Write-Step "Site: $($pair.Host)"
    $existing = Invoke-Az staticwebapp hostname list --resource-group $RG --name $pair.Site --query "[].domainName" -o tsv
    if ($existing -contains $pair.Host) {
        Write-Ok "already attached"
    }
    else {
        Write-Host "    Attaching and creating the free certificate (can take several minutes)..."
        Invoke-Az staticwebapp hostname set --resource-group $RG --name $pair.Site --hostname $pair.Host --output none
        Write-Ok "attached"
    }
}

Write-Host ""
Write-Host "Your addresses:" -ForegroundColor Green
Write-Host "  Staff app:     $STAFF_URL"
Write-Host "  Dealer portal: $DEALER_URL"
Write-Host "  API check:     $API_URL/health   (should show: ok)"
Write-Host "Certificates can take up to an hour to appear; a browser warning before then is normal." -ForegroundColor Yellow
