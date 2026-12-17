param(
    [switch]$IncludeOfficeIntegration
)

$ErrorActionPreference = "Stop"
$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
Push-Location $repoRoot

try {
    if ($IncludeOfficeIntegration) {
        Write-Host "[SavePop] Running ALL unit + Office 2021 integration tests..." -ForegroundColor Cyan
        dotnet test SavePop.slnx -c Release --verbosity normal
    } else {
        Write-Host "[SavePop] Running fast unit tests (excluding live Office integration)..." -ForegroundColor Cyan
        dotnet test SavePop.slnx -c Release --filter "Category!=OfficeIntegration" --verbosity normal
    }
} finally {
    Pop-Location
}
