# TIJDELIJKE DIAGNOSE: geneste build zonder signing; schrijft bij een
# fout de echte errorregels naar de GitHub job summary en als
# ::error::-annotations, omdat de volledige Actions-log zonder
# admin-rechten niet leesbaar is.
$ErrorActionPreference = 'Continue'
if ($env:GITHUB_STEP_SUMMARY) {
    Add-Content -Path $env:GITHUB_STEP_SUMMARY -Value "Diagnose-script gestart in $PWD"
}
cmd /c "msbuild CaptainFroguAutovoetbal.csproj /p:Configuration=Release /p:Platform=x64 /p:GenerateAppxPackageOnBuild=true /p:AppxBundle=Never /p:UapAppxPackageBuildMode=SideloadOnly /p:AppxPackageSigningEnabled=false /p:CaptainFroguDiagInner=true > diag-build.log 2>&1"
$code = $LASTEXITCODE
$lines = @(Get-Content diag-build.log)
$lines | ForEach-Object { Write-Host $_ }
if ($env:GITHUB_STEP_SUMMARY) {
    Add-Content -Path $env:GITHUB_STEP_SUMMARY -Value "## Diagnose-build autovoetbal (exit $code)"
    Add-Content -Path $env:GITHUB_STEP_SUMMARY -Value '```'
    $tail = @($lines | Select-Object -Last 80)
    foreach ($line in $tail) {
        Add-Content -Path $env:GITHUB_STEP_SUMMARY -Value $line
    }
    Add-Content -Path $env:GITHUB_STEP_SUMMARY -Value '```'
}
if ($code -ne 0) {
    $errors = @($lines | Where-Object { $_ -match '(?i)\berror\b' } | Select-Object -First 20)
    if ($errors.Count -eq 0) { $errors = @($lines | Select-Object -Last 20) }
    foreach ($line in $errors) {
        $safe = $line.Replace('%', '%25').Replace("`r", '').Replace("`n", '')
        Write-Host "::error::$safe"
    }
    exit $code
}
Write-Host "Diagnose-build geslaagd: compile en packaging zijn in orde."
