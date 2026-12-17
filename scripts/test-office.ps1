param(
    [switch]$IncludeOfficeIntegration,
    [switch]$IncludeWpsIntegration,
    [switch]$IncludeEdgeIntegration
)

$ErrorActionPreference = "Stop"
$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
Push-Location $repoRoot

try {
    $filters = @()
    if (-not $IncludeOfficeIntegration) { $filters += "Category!=OfficeIntegration" }
    if (-not $IncludeWpsIntegration) { $filters += "Category!=WpsIntegration" }
    if (-not $IncludeEdgeIntegration) { $filters += "Category!=EdgeIntegration" }

    if ($filters.Count -eq 0) {
        Write-Host "[SavePop] Running ALL unit + Office + WPS + Edge integration tests..." -ForegroundColor Cyan
        dotnet test SavePop.slnx -c Release --verbosity normal
    } else {
        $filterExpr = $filters -join "&"
        Write-Host "[SavePop] Running tests with filter: $filterExpr" -ForegroundColor Cyan
        dotnet test SavePop.slnx -c Release --filter $filterExpr --verbosity normal
    }
} finally {
    Pop-Location
}
