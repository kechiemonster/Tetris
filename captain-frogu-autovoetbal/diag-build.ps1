# TIJDELIJKE DIAGNOSE: geneste build zonder signing; publiceert bij
# een fout de echte errorregels als ::error::-annotations, omdat de
# volledige Actions-log zonder admin-rechten niet leesbaar is.
$ErrorActionPreference = 'Continue'
& msbuild CaptainFroguAutovoetbal.csproj /p:Configuration=Release /p:Platform=x64 /p:GenerateAppxPackageOnBuild=true /p:AppxBundle=Never /p:UapAppxPackageBuildMode=SideloadOnly /p:AppxPackageSigningEnabled=false /p:CaptainFroguDiagInner=true > diag-build.log 2>&1
$code = $LASTEXITCODE
Get-Content diag-build.log | ForEach-Object { Write-Host $_ }
if ($code -ne 0) {
    $lines = @(Get-Content diag-build.log)
    $errors = @($lines | Where-Object { $_ -match '(?i)\berror\b' } | Select-Object -First 20)
    if ($errors.Count -eq 0) { $errors = @($lines | Select-Object -Last 20) }
    foreach ($line in $errors) {
        $safe = $line.Replace('%', '%25').Replace("`r", '').Replace("`n", '')
        Write-Host "::error::$safe"
    }
    exit $code
}
Write-Host "Diagnose-build geslaagd: compile en packaging zijn in orde."
