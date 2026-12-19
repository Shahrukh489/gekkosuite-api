# Guide steps 10 and 11: sends your SendGrid and Stripe values from the settings file to the API, then restarts it.
#   powershell -ExecutionPolicy Bypass -File .\gekkosuite-api\deploy\7-email-and-payments.ps1
# Fill in $SENDGRID_API_KEY and/or the three $STRIPE_ values in gekkosuite-api\sensitive\azure-values.ps1 first.
# Blank values are skipped, so you can run it after email and again after Stripe.

. "$PSScriptRoot\_common.ps1"

Assert-AzureSignIn

$settings = @()

# Lets emails show each organization's uploaded logo (served by the API at /branding/{id}/logo).
$settings += "Email__ApiPublicUrl=$API_URL"

Write-Step "Email (SendGrid)"
if ($SENDGRID_API_KEY) {
    if (-not $SENDGRID_API_KEY.StartsWith("SG.")) {
        Stop-WithError "`$SENDGRID_API_KEY doesn't look like a SendGrid key (they start with SG.). Check the settings file."
    }
    $settings += "Email__Mode=Smtp", "Email__SmtpHost=smtp.sendgrid.net", "Email__SmtpPort=587", "Email__SmtpUsername=apikey", "EMAIL_SMTP_PASSWORD=$SENDGRID_API_KEY", "Email__FromAddress=$EMAIL_FROM_ADDRESS", "Email__FromName=$EMAIL_FROM_NAME", "Email__OnboardingFromAddress=$EMAIL_ONBOARDING_FROM_ADDRESS"
    Write-Ok "will send from $EMAIL_FROM_NAME <$EMAIL_FROM_ADDRESS>"
}
else {
    Write-Host "    Skipped: `$SENDGRID_API_KEY is empty in the settings file." -ForegroundColor Yellow
}

Write-Step "Online payments (Stripe)"
$stripeValues = @($STRIPE_SECRET_KEY, $STRIPE_WEBHOOK_SECRET, $STRIPE_CONNECT_CLIENT_ID) | Where-Object { $_ }
if ($stripeValues.Count -eq 3) {
    if (-not ($STRIPE_SECRET_KEY -match "^(sk|rk)_(live|test)_") -or -not $STRIPE_WEBHOOK_SECRET.StartsWith("whsec_") -or -not $STRIPE_CONNECT_CLIENT_ID.StartsWith("ca_")) {
        Stop-WithError "a Stripe value looks wrong: the secret key starts with sk_live_ (or sk_test_), the webhook secret with whsec_, the client ID with ca_."
    }
    $settings += "STRIPE_SECRET_KEY=$STRIPE_SECRET_KEY", "STRIPE_WEBHOOK_SECRET=$STRIPE_WEBHOOK_SECRET", "Stripe__ConnectClientId=$STRIPE_CONNECT_CLIENT_ID"
    $mode = if ($STRIPE_SECRET_KEY -match "_live_") { "LIVE: real money" } else { "TEST: no real money" }
    Write-Ok "all three set ($mode)"
}
elseif ($stripeValues.Count -eq 0) {
    Write-Host "    Skipped: the Stripe values are empty in the settings file." -ForegroundColor Yellow
}
else {
    Stop-WithError "fill in all three Stripe values (or none): `$STRIPE_SECRET_KEY, `$STRIPE_WEBHOOK_SECRET, `$STRIPE_CONNECT_CLIENT_ID."
}

if ($settings.Count -eq 0) {
    Write-Host ""
    Write-Host "Nothing to send. Fill in the values in gekkosuite-api\sensitive\azure-values.ps1, save, and run this again." -ForegroundColor Yellow
    exit 0
}

Write-Step "Saving to the API and restarting it"
Invoke-Az webapp config appsettings set --resource-group $RG --name $API --output none --settings @settings
Invoke-Az webapp restart --resource-group $RG --name $API --output none
Write-Ok "saved; the API restarts in about a minute"
