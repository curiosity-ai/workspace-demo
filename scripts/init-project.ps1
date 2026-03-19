# init-project.ps1 — Rename the Curiosity Workspace template to your project name.
# Run once after cloning the template.
$ErrorActionPreference = "Stop"

$RootDir = Split-Path -Parent $PSScriptRoot

# Detect current name from the .sln file
$slnFile = Get-ChildItem -Path $RootDir -Filter "*.sln" | Select-Object -First 1
if (-not $slnFile) {
    Write-Error "No .sln file found in $RootDir"
    exit 1
}

$CurrentName = [System.IO.Path]::GetFileNameWithoutExtension($slnFile.Name)

Write-Host ""
Write-Host "Curiosity Workspace - Project Initializer"
Write-Host "========================================="
Write-Host "Current project name : $CurrentName"
Write-Host ""
$NewName = Read-Host "Enter new project name (PascalCase, e.g. AcmeMedDB)"

$NewName = $NewName -replace '\s', ''

if (-not $NewName) {
    Write-Error "Name cannot be empty."
    exit 1
}

if ($NewName -eq $CurrentName) {
    Write-Host "New name matches the current name - nothing to do."
    exit 0
}

if ($NewName -notmatch '^[A-Za-z][A-Za-z0-9.]*$') {
    Write-Error "Name must start with a letter and contain only letters, digits, and dots."
    exit 1
}

Write-Host ""
Write-Host "Renaming '$CurrentName' -> '$NewName' ..."

# 1. Replace content in all text files
$extensions = @("*.sln", "*.csproj", "*.cs", "*.sh", "*.ps1", "*.md", "*.json")
foreach ($ext in $extensions) {
    Get-ChildItem -Path $RootDir -Filter $ext -Recurse -File |
        Where-Object { $_.FullName -notmatch '[\\/](\.git|bin|obj)[\\/]' } |
        ForEach-Object {
            $content = Get-Content $_.FullName -Raw
            if ($content -match [regex]::Escape($CurrentName)) {
                $newContent = $content -replace [regex]::Escape($CurrentName), $NewName
                Set-Content -Path $_.FullName -Value $newContent -NoNewline
                $rel = $_.FullName.Substring($RootDir.Length + 1)
                Write-Host "  updated  $rel"
            }
        }
}

# 2. Rename files whose names contain the old project name
Get-ChildItem -Path $RootDir -Recurse -File |
    Where-Object { $_.Name -match [regex]::Escape($CurrentName) -and $_.FullName -notmatch '[\\/]\.git[\\/]' -and ($_.Extension -eq ".sln" -or $_.Extension -eq ".csproj") } |
    ForEach-Object {
        $newFileName = $_.Name -replace [regex]::Escape($CurrentName), $NewName
        if ($newFileName -ne $_.Name) {
            $newPath = Join-Path $_.DirectoryName $newFileName
            Rename-Item -Path $_.FullName -NewName $newFileName
            Write-Host "  renamed  $($_.Name) -> $newFileName"
        }
    }

Write-Host ""
Write-Host "Done. Project is now '$NewName'."
