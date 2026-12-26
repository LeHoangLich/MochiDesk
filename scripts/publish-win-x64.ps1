$ErrorActionPreference = "Stop"

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$outputDir = Join-Path $repoRoot "dist\win-x64"

Push-Location $repoRoot
try {
    Write-Host "[1/3] Running Release test suite..."
    dotnet test MochiDesk.sln --configuration Release
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    if (Test-Path $outputDir) {
        Remove-Item -Path $outputDir -Recurse -Force
    }

    Write-Host "[2/3] Publishing Single-File Self-Contained win-x64..."
    dotnet publish "src\MochiDesk.App\MochiDesk.App.csproj" `
        -c Release `
        -r win-x64 `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -p:DebugType=None `
        -p:DebugSymbols=false `
        -o $outputDir

    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    Write-Host "[3/3] Publish output:"
    Get-ChildItem $outputDir | ForEach-Object {
        $sizeMb = [math]::Round($_.Length / 1MB, 2)
        Write-Host (" - {0} ({1} MB)" -f $_.Name, $sizeMb)
    }
}
finally {
    Pop-Location
}
