param(
    [switch]$Test,
    [switch]$Package,
    [switch]$Deploy
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
$srcDir = Join-Path $root "src"
$distDir = Join-Path $root "dist"
$testsDir = Join-Path $root "tests"
$dllOut = Join-Path $distDir "AutoImeSwitcher.dll"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

if (-not (Test-Path $distDir)) {
    New-Item -ItemType Directory -Path $distDir | Out-Null
}

$srcFiles = Get-ChildItem -Path $srcDir -Filter "*.cs" | ForEach-Object { $_.FullName }
Write-Host "[build] Compiling AutoImeSwitcher.dll..."
& $csc /nologo /target:library /optimize+ /platform:anycpu `
    /out:$dllOut `
    /reference:System.dll `
    /reference:System.Windows.Forms.dll `
    /reference:System.Drawing.dll `
    @srcFiles

if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}
Write-Host "[build] Built: $dllOut"

if ($Test) {
    $testBinDir = Join-Path $testsDir "bin"
    if (-not (Test-Path $testBinDir)) {
        New-Item -ItemType Directory -Path $testBinDir | Out-Null
    }
    $testExe = Join-Path $testBinDir "AutoImeSwitcher.Tests.exe"
    $testFile = Join-Path $testsDir "AutoImeSwitcher.Tests.cs"
    Write-Host "[test] Compiling test runner..."
    & $csc /nologo /target:exe /platform:anycpu `
        /out:$testExe `
        /reference:System.dll `
        /reference:System.Windows.Forms.dll `
        /reference:System.Drawing.dll `
        @srcFiles $testFile

    if ($LASTEXITCODE -ne 0) {
        throw "Test compilation failed with exit code $LASTEXITCODE"
    }

    Write-Host "[test] Running tests..."
    & $testExe
    if ($LASTEXITCODE -ne 0) {
        throw "Tests failed with exit code $LASTEXITCODE"
    }
}

if ($Package) {
    $readmeTxt = Join-Path $root "README.txt"
    if (-not (Test-Path $readmeTxt)) {
        throw "README.txt not found at $readmeTxt"
    }
    $ver = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($dllOut)
    $verTag = "$($ver.FileMajorPart).$($ver.FileMinorPart)"
    $zipPath = Join-Path $distDir "AutoImeSwitcher-v$verTag.zip"
    if (Test-Path $zipPath) {
        Remove-Item $zipPath -Force
    }
    Compress-Archive -Path @($dllOut, $readmeTxt) -DestinationPath $zipPath -CompressionLevel Optimal
    Write-Host "[package] Created: $zipPath"
}

if ($Deploy) {
    $pluginsDir = Join-Path $env:APPDATA "Subtitle Edit\Plugins"
    if (-not (Test-Path $pluginsDir)) {
        New-Item -ItemType Directory -Path $pluginsDir | Out-Null
    }
    $targetDll = Join-Path $pluginsDir "AutoImeSwitcher.dll"
    Copy-Item -Path $dllOut -Destination $targetDll -Force
    Write-Host "[deploy] Deployed to: $targetDll"
}
