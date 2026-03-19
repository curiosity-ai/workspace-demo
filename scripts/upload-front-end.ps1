# upload-front-end.ps1 — Build and upload the custom front-end without touching the data connector.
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

function Assert-Command($cmd, $hint) {
    if (-not (Get-Command $cmd -ErrorAction SilentlyContinue)) {
        Write-Error "Missing required command: $cmd. $hint"
        exit 1
    }
}

Assert-Command "dotnet" "Install .NET SDK 10+ from: https://dotnet.microsoft.com/download"

if (-not $env:INTERFACE_UPLOAD_TOKEN -or $env:INTERFACE_UPLOAD_TOKEN -eq "replace-with-interface-upload-token") {
    Write-Error "Missing INTERFACE_UPLOAD_TOKEN. Set it in $RootDir\.env`nGenerate one in the workspace admin UI: Settings > Tokens > New > Interface Upload"
    exit 1
}

# Detect project name from .sln
$slnFile = Get-ChildItem -Path $RootDir -Filter "*.sln" | Select-Object -First 1
$ProjectName = [System.IO.Path]::GetFileNameWithoutExtension($slnFile.Name)

Write-Host "Building front-end..."
dotnet build "$RootDir\custom-front-end\$ProjectName.FrontEnd.csproj" -c Release

$frontendOutput = Join-Path $RootDir "custom-front-end\bin\Release\netstandard2.0\h5"

Assert-Command "curiosity-cli" "Install Curiosity CLI: dotnet tool install --global Curiosity.CLI"
Write-Host "Uploading front-end to $CuriosityUrl ..."
curiosity-cli upload-front-end -s $CuriosityUrl -t $env:INTERFACE_UPLOAD_TOKEN -p $frontendOutput
Write-Host "Done. Front-end uploaded."

if ($env:CURIOSITY_API_TOKEN -and $env:CURIOSITY_API_TOKEN -ne "replace-with-api-token") {
    Write-Host "Uploading workspace definitions (endpoints + chat-ai-tools)..."
    curiosity-cli import-workspace-definitions -s $CuriosityUrl -t $env:CURIOSITY_API_TOKEN --import-path "$RootDir\workspace-definitions" --zip true
} else {
    Write-Host "Skipping workspace definitions upload (CURIOSITY_API_TOKEN not set)."
}
