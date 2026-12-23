$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
function Invoke-DotnetStep {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed: $args" }
}
Invoke-DotnetStep restore FinanceManager.sln
Invoke-DotnetStep build FinanceManager.sln --no-restore -c Release
Invoke-DotnetStep test Tests --no-build -c Release --logger 'console;verbosity=detailed'
Invoke-DotnetStep run --project WindowsCheck --no-build -c Release
$folder = "artifacts/win-$(Get-Date -Format yyyyMMddHHmmss)"
Invoke-DotnetStep publish Desktop -c Release -r win-x64 --self-contained true --no-restore -o $folder
Copy-Item scripts/Demo.cmd $folder
Copy-Item README.md $folder
Compress-Archive -Path "$folder/*" -DestinationPath artifacts/FinanceManager-win-x64.zip -Force
