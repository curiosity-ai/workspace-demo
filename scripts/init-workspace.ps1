# init-workspace.ps1 — Start or verify local Curiosity Workspace Docker container.
$ErrorActionPreference = "Stop"

$RootDir = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if (-not $RootDir) { $RootDir = Split-Path -Parent $PSScriptRoot }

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

$CuriosityUrl       = if ($env:CURIOSITY_URL)                    { $env:CURIOSITY_URL }                    else { "http://localhost:8080/" }
$ContainerName      = if ($env:CURIOSITY_CONTAINER_NAME)         { $env:CURIOSITY_CONTAINER_NAME }         else { "curiosity-init" }
$StorageDir         = if ($env:CURIOSITY_STORAGE_DIR)            { $env:CURIOSITY_STORAGE_DIR }            else { Join-Path $RootDir "storage" }
$Image              = if ($env:CURIOSITY_IMAGE)                  { $env:CURIOSITY_IMAGE }                  else { "curiosityai/curiosity" }
$TimeoutSeconds     = if ($env:CURIOSITY_STARTUP_TIMEOUT_SECONDS){ [int]$env:CURIOSITY_STARTUP_TIMEOUT_SECONDS } else { 600 }

function Test-Command($cmd) {
    return [bool](Get-Command $cmd -ErrorAction SilentlyContinue)
}

function Test-WorkspaceReady {
    try {
        $response = Invoke-WebRequest -Uri $CuriosityUrl -UseBasicParsing -TimeoutSec 5 -ErrorAction Stop
        return $response.StatusCode -eq 200
    } catch {
        return $false
    }
}

if (-not (Test-Command "docker")) {
    Write-Error "Missing required command: docker. Install Docker Desktop and ensure docker is running."
    exit 1
}

Write-Host "Checking workspace availability at $CuriosityUrl"
if (Test-WorkspaceReady) {
    Write-Host "Workspace is already responding."
} else {
    Write-Host "Workspace is not responding. Starting local Docker workspace..."

    if (-not (Test-Path $StorageDir)) { New-Item -ItemType Directory -Path $StorageDir -Force | Out-Null }

    $existing = docker ps -a --format "{{.Names}}" 2>$null | Where-Object { $_ -eq $ContainerName }
    if ($existing) {
        $running = docker inspect -f "{{.State.Running}}" $ContainerName 2>$null
        if ($running -ne "true") {
            Write-Host "Starting existing container ($ContainerName)..."
            docker start $ContainerName | Out-Null
        } else {
            Write-Host "Container ($ContainerName) is already running."
        }
    } else {
        Write-Host "Creating and starting container ($ContainerName)..."
        docker run -d `
            --name $ContainerName `
            -p 8080:8080 `
            -v "${StorageDir}:/data/" `
            -e "storage=/data/curiosity" `
            $Image | Out-Null
    }

    $maxAttempts = [math]::Max(1, [math]::Floor($TimeoutSeconds / 2))
    Write-Host "Waiting for workspace to become ready (timeout: ${TimeoutSeconds}s)..."
    $ready = $false
    for ($i = 1; $i -le $maxAttempts; $i++) {
        if (Test-WorkspaceReady) {
            $ready = $true
            break
        }
        $containerRunning = docker inspect -f "{{.State.Running}}" $ContainerName 2>$null
        if ($containerRunning -ne "true") {
            Write-Host "Container $ContainerName stopped before workspace became ready."
            Write-Host "Recent container logs:"
            docker logs --tail 60 $ContainerName 2>$null
            exit 1
        }
        Start-Sleep -Seconds 2
    }

    if (-not $ready) {
        Write-Error "Workspace did not become reachable in time at $CuriosityUrl."
        exit 1
    }
}

Write-Host ""
Write-Host "Workspace is running at: $CuriosityUrl"
Write-Host ""
Write-Host "Next steps:"
Write-Host "1. Open the workspace in your browser and sign in (default: admin/admin for fresh local setup)."
Write-Host "2. Finish the initial workspace setup wizard."
Write-Host "3. Generate API tokens in the admin UI:"
Write-Host "   - API token -> set CURIOSITY_API_TOKEN in .env"
Write-Host "   - Interface upload token (optional) -> set INTERFACE_UPLOAD_TOKEN in .env"
Write-Host "4. If .env does not exist, create it:"
Write-Host "   Copy-Item .env.example .env"
Write-Host "5. Run the deploy script:"
Write-Host "   .\scripts\run-demo.ps1"
Write-Host ""
Write-Host "Token guide: $RootDir\docs\API-KEYS.md"
