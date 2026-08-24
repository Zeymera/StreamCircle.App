<#
.SYNOPSIS
    Provisions Azure Communication Services (ACS) Email as code, for the
    Resend -> ACS migration (see Program.cs Email:Provider switch).

.DESCRIPTION
    Creates (idempotently — safe to re-run; each step checks whether its
    resource already exists and skips creation if so) the resources needed
    to send mail via Azure.Communication.Email, using your own custom domain
    (no Azure Managed Domain support here):
      1. Resource group (skipped if -ResourceGroup already exists)
      2. EmailService resource (skipped if it already exists)
      3. Customer-managed email Domain (skipped if it already exists; prints
         the TXT/CNAME records you must add at your DNS provider — the
         domain has to be fully verified before it can send, and before it
         can be linked below)
      4. A MailFrom sender username + display name on that domain (skipped
         if it already exists)
      5. CommunicationService resource (skipped if it already exists),
         created unlinked (a domain can't be linked until it's fully
         DNS-verified) — the follow-up `az communication update
         --linked-domains` command is printed for you to run once
         verification completes
    Then prints the connection string to feed into:
      - Local dev:  dotnet user-secrets set "Parameters:acs-connection-string" "<value>"  (in StreamCircle.App.AppHost)
      - Deploy:     GitHub secret ACS_CONNECTION_STRING (see .github/workflows/deploy.yml)

    Registered az CLI commands here are from the 'communication' extension
    (auto-installed on first use) and are current as of Azure CLI's
    'communication' extension docs (several are still in Preview — command
    shapes can change; re-check `az communication email --help` if a step
    errors).

.EXAMPLE
    ./Commands/azure-acs-email-provision.ps1

.EXAMPLE
    ./Commands/azure-acs-email-provision.ps1 -DomainName streamcircle.app -SenderUsername noreply -SenderDisplayName "Stream Circle"
#>
[CmdletBinding()]
param(
    [string]$ResourceGroup         = "streamcircle-rg",
    [string]$ResourceGroupLocation = "germanywestcentral",   # only used if the RG doesn't exist yet; ACS resources themselves are location=global
    [string]$Location              = "global",
    [string]$DataLocation          = "europe",
    [string]$EmailServiceName      = "streamcircle-email-services",
    [string]$DomainName            = "streamcircle.app",
    [string]$SenderUsername        = "noreply",
    [string]$SenderDisplayName     = "Stream Circle",
    [string]$CommunicationName     = "streamcircle-acs"
)

$ErrorActionPreference = "Stop"
# Restore classic behavior (set $LASTEXITCODE, don't throw) for native-command
# non-zero exits — PowerShell 7.3+ defaults to throwing on these, which would
# break the exit-code-based existence checks below.
$PSNativeCommandUseErrorActionPreference = $false

function Test-AzResourceExists {
    param([Parameter(Mandatory)][string[]]$ArgList)
    & az @ArgList *> $null
    return $LASTEXITCODE -eq 0
}

Write-Host "==> Ensuring 'communication' az CLI extension is installed" -ForegroundColor Cyan
az extension add --name communication --upgrade --only-show-errors | Out-Null

Write-Host "==> Registering Microsoft.Communication resource provider (no-op if already registered)" -ForegroundColor Cyan
az provider register --namespace Microsoft.Communication --wait

Write-Host "==> Checking resource group '$ResourceGroup'" -ForegroundColor Cyan
if ((az group exists --name $ResourceGroup) -eq "true") {
    Write-Host "    already exists — skipping" -ForegroundColor DarkGray
}
else {
    Write-Host "    creating in $ResourceGroupLocation" -ForegroundColor Cyan
    az group create --name $ResourceGroup --location $ResourceGroupLocation | Out-Null
}

Write-Host "==> Checking EmailService '$EmailServiceName'" -ForegroundColor Cyan
if (Test-AzResourceExists @("communication", "email", "show", "--name", $EmailServiceName, "--resource-group", $ResourceGroup)) {
    Write-Host "    already exists — skipping" -ForegroundColor DarkGray
}
else {
    Write-Host "    creating" -ForegroundColor Cyan
    az communication email create `
        --name $EmailServiceName `
        --resource-group $ResourceGroup `
        --location $Location `
        --data-location $DataLocation `
        --only-show-errors | Out-Null
}

Write-Host "==> Checking domain '$DomainName'" -ForegroundColor Cyan
if (Test-AzResourceExists @("communication", "email", "domain", "show", "--domain-name", $DomainName, "--email-service-name", $EmailServiceName, "--resource-group", $ResourceGroup)) {
    Write-Host "    already exists — skipping" -ForegroundColor DarkGray
}
else {
    Write-Host "    creating (customer-managed)" -ForegroundColor Cyan
    az communication email domain create `
        --domain-name $DomainName `
        --email-service-name $EmailServiceName `
        --resource-group $ResourceGroup `
        --domain-management CustomerManaged `
        --only-show-errors | Out-Null
}

Write-Host ""
Write-Host "==> Add these DNS records at your provider (if not already added), THEN run" -ForegroundColor Yellow
Write-Host "    'az communication email domain initiate-verification' for each type to verify:" -ForegroundColor Yellow
az communication email domain show `
    --domain-name $DomainName `
    --email-service-name $EmailServiceName `
    --resource-group $ResourceGroup `
    --query "verificationRecords" -o json

Write-Host ""
Write-Host "==> Checking MailFrom sender '$SenderUsername@$DomainName'" -ForegroundColor Cyan
if (Test-AzResourceExists @("communication", "email", "domain", "sender-username", "show", "--domain-name", $DomainName, "--email-service-name", $EmailServiceName, "--resource-group", $ResourceGroup, "--sender-username", $SenderUsername)) {
    Write-Host "    already exists — skipping" -ForegroundColor DarkGray
}
else {
    Write-Host "    creating (display name: $SenderDisplayName)" -ForegroundColor Cyan
    az communication email domain sender-username create `
        --domain-name $DomainName `
        --email-service-name $EmailServiceName `
        --resource-group $ResourceGroup `
        --sender-username $SenderUsername `
        --username $SenderUsername `
        --display-name $SenderDisplayName `
        --only-show-errors | Out-Null
}

Write-Host ""
Write-Host "!! Domain verification is asynchronous. Once DNS records propagate, run:" -ForegroundColor Yellow
Write-Host "     az communication email domain initiate-verification --domain-name $DomainName --email-service-name $EmailServiceName -g $ResourceGroup --verification-type Domain" -ForegroundColor Yellow
Write-Host "   (repeat with --verification-type SPF / DKIM / DKIM2 as needed) before mail will actually deliver." -ForegroundColor Yellow

$subscriptionId = az account show --query id -o tsv
$domainResourceId = "/subscriptions/$subscriptionId/resourceGroups/$ResourceGroup/providers/Microsoft.Communication/emailServices/$EmailServiceName/domains/$DomainName"
# linked-domains takes a JSON array of resource IDs
$linkedDomainsJson = (@($domainResourceId) | ConvertTo-Json -Compress -AsArray)

Write-Host ""
Write-Host "==> Checking CommunicationService '$CommunicationName'" -ForegroundColor Cyan
if (Test-AzResourceExists @("communication", "show", "--name", $CommunicationName, "--resource-group", $ResourceGroup)) {
    Write-Host "    already exists — skipping (won't touch its linked-domains automatically)" -ForegroundColor DarkGray
}
else {
    # A custom domain must be fully DNS-verified (Domain + SPF + DKIM + DKIM2) before it can be
    # linked, so this always creates the CommunicationService unlinked — check verification status
    # yourself (`az communication email domain show ... -o json`, look for "Verified" against each
    # record) and run the printed command once everything is green.
    Write-Host "    creating (not linked yet)" -ForegroundColor Cyan
    az communication create `
        --name $CommunicationName `
        --resource-group $ResourceGroup `
        --data-location $DataLocation `
        --location $location `
        --only-show-errors | Out-Null
}

Write-Host ""
Write-Host "!! Once '$DomainName' shows fully verified (check with the command below), link it:" -ForegroundColor Yellow
Write-Host "     az communication email domain show --domain-name $DomainName --email-service-name $EmailServiceName -g $ResourceGroup -o json" -ForegroundColor Yellow
Write-Host "     az communication update --name $CommunicationName -g $ResourceGroup --linked-domains '$linkedDomainsJson'" -ForegroundColor Yellow

Write-Host ""
Write-Host "==> Fetching connection string" -ForegroundColor Cyan
$connectionString = az communication list-key `
    --name $CommunicationName `
    --resource-group $ResourceGroup `
    --query "primaryConnectionString" -o tsv

Write-Host ""
Write-Host "=================================================================" -ForegroundColor Green
Write-Host " Done. Sender address to use in code / OutboxEmailService.From:"    -ForegroundColor Green
Write-Host "   $SenderUsername@$DomainName"                                   -ForegroundColor Green
Write-Host ""
Write-Host " Connection string (store as a secret — do not commit):"          -ForegroundColor Green
Write-Host "   $connectionString"                                             -ForegroundColor Green
Write-Host ""
Write-Host " Next steps:"                                                     -ForegroundColor Green
Write-Host "   Local dev (run from StreamCircle.App.AppHost):"
Write-Host "     dotnet user-secrets set `"Parameters:acs-connection-string`" `"<connection-string>`""
Write-Host "     dotnet user-secrets set `"Parameters:email-provider`" `"Acs`"          # to actually switch over locally"
Write-Host "   Deploy (GitHub):"
Write-Host "     gh secret set ACS_CONNECTION_STRING --body `"<connection-string>`""
Write-Host "     gh variable set EMAIL_PROVIDER --body Acs                              # once verified, to switch prod over"
Write-Host "=================================================================" -ForegroundColor Green
