# Builds the Caster Pro shader pack (dist\casterpro.shaders) with Unity 6000.2.9f1, the game's exact version.
# Install that editor from Unity Hub first (Installs > Install Editor > Archive > 6000.2.9f1, Windows Build Support is built in).
# Then run:  powershell -ExecutionPolicy Bypass -File ShaderKit\build-shaders.ps1
param([string]$Unity = "")

$version = "6000.2.9f1"
if (-not $Unity) {
    $candidates = @(
        "C:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe",
        "$env:ProgramFiles\Unity $version\Editor\Unity.exe"
    )
    $Unity = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $Unity -or -not (Test-Path $Unity)) {
    Write-Host "Unity $version (the game's exact version) wasn't found. A newer editor makes a pack the game can't load." -ForegroundColor Yellow
    Write-Host "Install it with this link (it opens Unity Hub): unityhub://6000.2.9f1/e0c4e791ab71" -ForegroundColor Yellow
    Write-Host "Or pass -Unity 'C:\path\to\6000.2.9f1\Editor\Unity.exe'." -ForegroundColor Yellow
    exit 1
}

$project = $PSScriptRoot
$log = Join-Path $project "build.log"
Write-Host "Building the shader pack with $Unity (the first run imports URP and takes a few minutes)..."
& $Unity -batchmode -nographics -quit -projectPath $project -executeMethod CasterProShaderBuild.Build -logFile $log | Out-Null
if ($LASTEXITCODE -ne 0) {
    Write-Host "The build failed. See $log" -ForegroundColor Red
    Get-Content $log -Tail 40
    exit $LASTEXITCODE
}
$pack = Join-Path $project "..\dist\casterpro.shaders"
if (Test-Path $pack) {
    Write-Host "Done: $((Resolve-Path $pack).Path)" -ForegroundColor Green
    Write-Host "Put it next to CasterProLauncher.exe and press Install (or copy it to <game>\BepInEx\Devicular\)."
} else {
    Write-Host "Unity finished but the pack wasn't written. See $log" -ForegroundColor Red
    exit 1
}
