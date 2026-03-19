# upload-endpoints.ps1 — Upload workspace definitions (endpoints + ChatAI tools).
$ErrorActionPreference = "Stop"

$RootDir = Split-Path -Parent $PSScriptRoot

# Load .env if present
$envFile = Join-Path $RootDir ".env"
if (Test-Path $envFile) {
    Get-Content $envFile | ForEach-Object {
        $line = $_.Trim()
        if ($line -and -not $line.StartsWith("#")) {
            $eq = $line.IndexOf("=")
            if ($eq -ge 0) {
                $key = $line.Substring(0, $eq).Trim()
                $val = $line.Substring($eq + 1).Trim().Trim('"').Trim("'")
                if (-not [Environment]::GetEnvironmentVariable($key)) {
                    [Environment]::SetEnvironmentVariable($key, $val, "Process")
                }
            }
        }
    }
}

$CuriosityUrl = if ($env:CURIOSITY_URL) { $env:CURIOSITY_URL } else { "http://localhost:8080/" }

if (-not $env:CURIOSITY_API_TOKEN -or $env:CURIOSITY_API_TOKEN -eq "replace-with-api-token") {
    Write-Error "Missing CURIOSITY_API_TOKEN. Set it in $RootDir\.env`nSee $RootDir\docs\API-KEYS.md"
    exit 1
}

if (-not (Get-Command "curiosity-cli" -ErrorAction SilentlyContinue)) {
    Write-Error "Missing required command: curiosity-cli. Install Curiosity CLI: dotnet tool install --global Curiosity.CLI"
    exit 1
}

Write-Host "Uploading workspace definitions (endpoints + chat-ai-tools) to $CuriosityUrl ..."
curiosity-cli import-workspace-definitions -s $CuriosityUrl -t $env:CURIOSITY_API_TOKEN --import-path "$RootDir\workspace-definitions" --zip true
Write-Host "Done. Workspace definitions uploaded."
