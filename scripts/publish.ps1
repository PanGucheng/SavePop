$ErrorActionPreference = "Stop"
$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$distDir = Join-Path $repoRoot "dist"

Push-Location $repoRoot
try {
    # Stop any running dist/SavePop.exe so we can overwrite it cleanly
    Get-Process -Name "SavePop" -ErrorAction SilentlyContinue | ForEach-Object {
        try {
            if ($_.Path -and ($_.Path -ieq (Join-Path $distDir "SavePop.exe"))) {
                Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue
                Start-Sleep -Milliseconds 300
            }
        } catch {}
    }

    if (Test-Path $distDir) {
        Get-ChildItem -Path $distDir -Force | Remove-Item -Recurse -Force
    } else {
        New-Item -ItemType Directory -Path $distDir -Force | Out-Null
    }

    Write-Host "[SavePop] Building .NET Framework 4.8 x64 true single-file SavePop.exe..." -ForegroundColor Cyan

    dotnet build src\SavePop.App\SavePop.App.csproj `
        -c Release `
        -p:DebugType=none `
        -p:DebugSymbols=false `
        -p:GenerateRuntimeConfigurationFiles=false

    if ($LASTEXITCODE -ne 0) {
        throw "dotnet build failed with exit code $LASTEXITCODE"
    }

    $builtExe = Join-Path $repoRoot "src\SavePop.App\bin\Release\net48\SavePop.exe"
    if (-not (Test-Path $builtExe)) {
        throw "Expected output not found: $builtExe"
    }

    Copy-Item -Path $builtExe -Destination (Join-Path $distDir "SavePop.exe") -Force

    $files = Get-ChildItem -Path $distDir -File
    Write-Host "[SavePop] Publish completed. Output files in dist/:" -ForegroundColor Green
    $files | Select-Object Name, @{Name="SizeKB";Expression={[math]::Round($_.Length / 1KB, 1)}} | Format-Table -AutoSize
} finally {
    Pop-Location
}
