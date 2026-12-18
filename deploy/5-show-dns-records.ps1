# Guide step 9: prints the exact DNS records to add at your domain registrar (GoDaddy, Namecheap, Cloudflare...).
#   powershell -ExecutionPolicy Bypass -File .\gekkosuite-api\deploy\5-show-dns-records.ps1
# It changes nothing.

. "$PSScriptRoot\_common.ps1"

Assert-AzureSignIn

$verificationId = Invoke-Az webapp show --resource-group $RG --name $API --query customDomainVerificationId -o tsv
$staffHost = Invoke-Az staticwebapp show --resource-group $RG --name $STAFF_SITE --query defaultHostname -o tsv
$dealerHost = Invoke-Az staticwebapp show --resource-group $RG --name $DEALER_SITE --query defaultHostname -o tsv

Write-Host ""
Write-Host "Add these 4 records in your domain's DNS settings for $DOMAIN :" -ForegroundColor Green
Write-Host ""
Write-Host ("  {0,-6} {1,-12} {2}" -f "Type", "Name (Host)", "Value (Points to)")
Write-Host ("  {0,-6} {1,-12} {2}" -f "----", "-----------", "-----------------")
Write-Host ("  {0,-6} {1,-12} {2}" -f "CNAME", "api", "$API.azurewebsites.net")
Write-Host ("  {0,-6} {1,-12} {2}" -f "TXT", "asuid.api", $verificationId)
Write-Host ("  {0,-6} {1,-12} {2}" -f "CNAME", "app", $staffHost)
Write-Host ("  {0,-6} {1,-12} {2}" -f "CNAME", "dealers", $dealerHost)
Write-Host ""
Write-Host "  - 'Name' is only the part before $DOMAIN (some registrars show it as 'Host' or '@' fields)." -ForegroundColor Yellow
Write-Host "  - Leave TTL at its default. Some registrars add a dot at the end of the value: that's fine." -ForegroundColor Yellow
Write-Host "  - Changes usually take 5-30 minutes to work (sometimes a few hours)." -ForegroundColor Yellow
Write-Host ""
Write-Host "When they're added, run the next script (6-attach-domains.ps1)." -ForegroundColor Green
