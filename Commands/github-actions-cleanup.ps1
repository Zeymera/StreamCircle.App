#!/usr/bin/env pwsh

param (
    [int]$Keep = 2,
    [string]$Repo = "hayriozler/StreamCircle.App",
    [string]$Status = "",
    [switch]$Yes
)

$ErrorActionPreference = "Stop"

# -----------------------------
# Resolve repo if not provided
# -----------------------------
if (-not $Repo) {
    try {
        $remoteUrl = git config --get remote.origin.url
    } catch {
        $remoteUrl = $null
    }

    if (-not $remoteUrl) {
        throw "No --Repo provided and no git remote found. Use --Repo owner/name"
    }

    # Convert git@github.com:owner/repo.git OR https://github.com/owner/repo.git
    $Repo = $remoteUrl `
        -replace '^git@github.com:', '' `
        -replace '^https://github.com/', '' `
        -replace '\.git$', ''
}

# -----------------------------
# Check gh CLI
# -----------------------------
if (-not (Get-Command gh -ErrorAction SilentlyContinue)) {
    throw "gh CLI not found. Install: https://cli.github.com/"
}

# -----------------------------
# Auth check
# -----------------------------
try {
    gh auth status | Out-Null
} catch {
    throw "gh is not authenticated. Run: gh auth login"
}

Write-Host "Repo:  $Repo"
Write-Host "Keep:  $Keep newest run(s)"
if ($Status) { Write-Host "Status: $Status" }

# -----------------------------
# Build gh command
# -----------------------------
$listArgs = @(
    "run", "list",
    "--repo", $Repo,
    "--limit", "1000",
    "--json", "databaseId,createdAt,status,conclusion,displayTitle"
)

if ($Status) {
    $listArgs += @("--status", $Status)
}

# -----------------------------
# Get runs sorted (newest first)
# -----------------------------
$runsJson = gh @listArgs | ConvertFrom-Json

$runsSorted = $runsJson | Sort-Object createdAt -Descending

$toDelete = $runsSorted | Select-Object -Skip $Keep

if (-not $toDelete -or $toDelete.Count -eq 0) {
    Write-Host "Nothing to delete."
    exit 0
}

Write-Host ""
Write-Host "About to delete $($toDelete.Count) run(s):"

$toDelete | ForEach-Object {
    Write-Host "  ID=$($_.databaseId)  Created=$($_.createdAt)  Title=$($_.displayTitle)"
}

# -----------------------------
# Confirm
# -----------------------------
if (-not $Yes) {
    $answer = Read-Host "Proceed? [y/N]"
    if ($answer -notmatch '^[Yy]$') {
        Write-Host "Aborted."
        exit 0
    }
}

# -----------------------------
# Delete (parallel)
# -----------------------------
$toDelete | ForEach-Object -Parallel {
    gh run delete --repo $using:Repo $_.databaseId
} -ThrottleLimit 8

Write-Host "Done."