$ErrorActionPreference = "Stop"
$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$distDir = Join-Path $repoRoot "dist"

Push-Location $repoRoot
try {
    if (Test-Path $distDir) {
        Get-ChildItem -Path $distDir -Force | Remove-Item -Recurse -Force
    } else {
        New-Item -ItemType Directory -Path $distDir -Force | Out-Null
    }

    Write-Host "[SavePop] Publishing win-x64 self-contained single-file EXE..." -ForegroundColor Cyan

    dotnet publish src\SavePop.App\SavePop.App.csproj `
        -c Release `
        -r win-x64 `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -p:PublishTrimmed=false `
        -p:DebugType=none `
        -p:DebugSymbols=false `
        -o $distDir

    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed with exit code $LASTEXITCODE"
    }

    $exePath = Join-Path $distDir "SavePop.exe"
    if (-not (Test-Path $exePath)) {
        throw "Expected output not found: $exePath"
    }

    $files = Get-ChildItem -Path $distDir -File
    Write-Host "[SavePop] Publish completed. Output files in dist/:" -ForegroundColor Green
    $files | Select-Object Name, @{Name="SizeMB";Expression={[math]::Round($_.Length / 1MB, 2)}} | Format-Table -AutoSize
} finally {
    Pop-Location
}
