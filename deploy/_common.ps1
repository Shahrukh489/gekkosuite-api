# Shared by the deploy scripts (handouts/GekkoSuite-Azure-Hosting-Guide.pdf). Not run on its own.
# Loads your settings file and provides small helpers that stop with a clear message when something fails.
# Works in Windows PowerShell 5.1 and PowerShell 7.

$ErrorActionPreference = "Stop"

$script:ValuesFile = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path + "\sensitive\azure-values.ps1"
if (-not (Test-Path $script:ValuesFile)) {
    Write-Host ""
    Write-Host "Your settings file doesn't exist yet:" -ForegroundColor Red
    Write-Host "  $script:ValuesFile"
    Write-Host "Create it first (guide step 3):" -ForegroundColor Red
    Write-Host "  powershell -ExecutionPolicy Bypass -File .\gekkosuite-api\deploy\new-azure-values.ps1"
    # exit here would only leave this shared file, not the script that loaded it.
    [Environment]::Exit(1)
}
. $script:ValuesFile

# Text sent to and read from programs (node, docker, az) as UTF-8, so names with accents survive.
$OutputEncoding = New-Object System.Text.UTF8Encoding $false
[Console]::OutputEncoding = $OutputEncoding

function Write-Step([string]$text) {
    Write-Host ""
    Write-Host "==> $text" -ForegroundColor Cyan
}

function Write-Ok([string]$text) {
    Write-Host "    OK: $text" -ForegroundColor Green
}

function Stop-WithError([string]$text) {
    Write-Host ""
    Write-Host "STOPPED: $text" -ForegroundColor Red
    Write-Host "Nothing after this point was done. Fix the problem above (see the guide's Troubleshooting) and run this script again: it skips what's already done." -ForegroundColor Red
    exit 1
}

# Runs an az command; stops the script if it fails. Returns its output.
function Invoke-Az {
    param([Parameter(ValueFromRemainingArguments = $true)][string[]]$AzArgs)
    $output = & az @AzArgs
    if ($LASTEXITCODE -ne 0) {
        Stop-WithError "the Azure command 'az $($AzArgs[0]) $($AzArgs[1]) $($AzArgs[2])' failed (the red text above says why)."
    }
    return $output
}

# True when an az "show" command finds the thing (used to skip creating what already exists).
function Test-AzExists {
    param([Parameter(ValueFromRemainingArguments = $true)][string[]]$AzArgs)
    $previous = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    & az @AzArgs 2>$null | Out-Null
    $found = ($LASTEXITCODE -eq 0)
    $ErrorActionPreference = $previous
    return $found
}

# Stops unless a command-line tool is installed.
function Assert-Tool([string]$name, [string]$installHint) {
    if (-not (Get-Command $name -ErrorAction SilentlyContinue)) {
        Stop-WithError "'$name' isn't installed (or this window was opened before it was). $installHint Then close this window, open a new PowerShell window, and try again."
    }
}

# Stops unless you're signed in to Azure.
function Assert-AzureSignIn {
    Assert-Tool "az" "Install it with: winget install Microsoft.AzureCLI"
    $previous = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    $account = & az account show --query name -o tsv 2>$null
    $ErrorActionPreference = $previous
    if ($LASTEXITCODE -ne 0 -or -not $account) {
        Stop-WithError "you're not signed in to Azure. Run:  az login"
    }
    Write-Ok "signed in to Azure, subscription: $account"
}

# Your computer's public IP address (for the database firewall).
function Get-MyPublicIp {
    try {
        return (Invoke-RestMethod -Uri "https://api.ipify.org" -TimeoutSec 20).ToString().Trim()
    }
    catch {
        Stop-WithError "couldn't find your public IP address (is the internet connected?)."
    }
}
