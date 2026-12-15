# Builds the same simulation-only exe that the GitHub workflow produces.
# Needs the .NET 8 SDK. Run from the repository root:  .\build.ps1
$ErrorActionPreference = 'Stop'
dotnet publish src/ProTradingApp/ProTradingApp.csproj `
  -c Release -r win-x64 --self-contained true `
  -p:SimulationOnly=true `
  -p:PublishSingleFile=true `
  -p:EnableCompressionInSingleFile=true `
  -p:IncludeAllContentForSelfExtract=true `
  -p:PublishReadyToRun=false `
  -o out
if (-not (Test-Path out/proamer.exe)) { throw 'proamer.exe was not produced' }
$f = Get-Item out/proamer.exe
Write-Host ("OK  out/proamer.exe  {0:N0} bytes" -f $f.Length)
