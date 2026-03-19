# run-demo.ps1 — Full deploy: connector + build + upload.
Write-Host "Starting Curiosity Workspace Starter..."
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
Assert-Command "h5"     "Install h5 compiler: dotnet tool install --global h5-compiler"

if (-not $env:CURIOSITY_API_TOKEN -or $env:CURIOSITY_API_TOKEN -eq "replace-with-api-token") {
    Write-Error "Missing CURIOSITY_API_TOKEN. Set it in $RootDir\.env`nSee $RootDir\docs\API-KEYS.md"
    exit 1
}

try {
    Invoke-WebRequest -Uri $CuriosityUrl -UseBasicParsing -TimeoutSec 5 -ErrorAction Stop | Out-Null
} catch {
    Write-Error "Workspace is not reachable at $CuriosityUrl`nRun .\scripts\init-workspace.ps1 first."
    exit 1
}

# Detect project name from .sln
$slnFile = Get-ChildItem -Path $RootDir -Filter "*.sln" | Select-Object -First 1
$ProjectName = [System.IO.Path]::GetFileNameWithoutExtension($slnFile.Name)

Write-Host "Running data connector..."
dotnet run --project "$RootDir\data-connector\$ProjectName.DataConnector.csproj"

Write-Host "Building front-end..."
dotnet build "$RootDir\custom-front-end\$ProjectName.FrontEnd.csproj" -c Release

$frontendOutput = Join-Path $RootDir "custom-front-end\bin\Release\netstandard2.0\h5"

if ($env:INTERFACE_UPLOAD_TOKEN -and $env:INTERFACE_UPLOAD_TOKEN -ne "replace-with-interface-upload-token") {
    Assert-Command "curiosity-cli" "Install Curiosity CLI: dotnet tool install --global Curiosity.CLI"
    Write-Host "Uploading front-end..."
    curiosity-cli upload-front-end -s $CuriosityUrl -t $env:INTERFACE_UPLOAD_TOKEN -p $frontendOutput
} else {
    Write-Host "Skipping front-end upload (INTERFACE_UPLOAD_TOKEN not set)."
    Write-Host "You can upload manually from: $frontendOutput"
}

if ($env:CURIOSITY_API_TOKEN -and $env:CURIOSITY_API_TOKEN -ne "replace-with-api-token") {
    Assert-Command "curiosity-cli" "Install Curiosity CLI: dotnet tool install --global Curiosity.CLI"
    Write-Host "Uploading workspace definitions (endpoints + chat-ai-tools)..."
    curiosity-cli import-workspace-definitions -s $CuriosityUrl -t $env:CURIOSITY_API_TOKEN --import-path "$RootDir\workspace-definitions" --zip true
} else {
    Write-Host "Skipping workspace definitions upload (CURIOSITY_API_TOKEN not set)."
}

Write-Host "Done. Workspace starter is ready."
