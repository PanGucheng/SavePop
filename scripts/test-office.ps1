param(
    [switch]$IncludeOfficeIntegration,
    [switch]$IncludeWpsIntegration
)

$ErrorActionPreference = "Stop"
$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
Push-Location $repoRoot

try {
    if ($IncludeOfficeIntegration -and $IncludeWpsIntegration) {
        Write-Host "[SavePop] Running ALL unit + Office 2021 + WPS 12.1 integration tests..." -ForegroundColor Cyan
        dotnet test SavePop.slnx -c Release --verbosity normal
    } elseif ($IncludeOfficeIntegration) {
        Write-Host "[SavePop] Running unit + Office 2021 integration tests..." -ForegroundColor Cyan
        dotnet test SavePop.slnx -c Release --filter "Category!=WpsIntegration" --verbosity normal
    } elseif ($IncludeWpsIntegration) {
        Write-Host "[SavePop] Running unit + WPS 12.1 integration tests..." -ForegroundColor Cyan
        dotnet test SavePop.slnx -c Release --filter "Category!=OfficeIntegration" --verbosity normal
    } else {
        Write-Host "[SavePop] Running fast unit tests..." -ForegroundColor Cyan
        dotnet test SavePop.slnx -c Release --filter "Category!=OfficeIntegration&Category!=WpsIntegration" --verbosity normal
    }
} finally {
    Pop-Location
}
