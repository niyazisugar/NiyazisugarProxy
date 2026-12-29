# Runs the packaged engine against two local test proxies. Needs administrator rights.
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:exe /out:dist/ScopeFixture.exe scope/fixture/Fixture.cs
if ($LASTEXITCODE -ne 0) { throw 'Fixture build failed' }
function Network { (Get-NetRoute | Sort-Object InterfaceIndex,DestinationPrefix | Select-Object InterfaceIndex,DestinationPrefix,NextHop,RouteMetric | ConvertTo-Json -Compress) + (Get-DnsClientServerAddress | Select-Object InterfaceIndex,AddressFamily,ServerAddresses | ConvertTo-Json -Compress) }
$before = Network
$output = & ./dist/Tests.exe --scope-test (Join-Path $PWD 'scope-out/NiyazisugarScope.exe') (Join-Path $PWD 'dist/ScopeFixture.exe') 2>&1 | Out-String
$code = $LASTEXITCODE
Write-Host $output
Remove-Item dist/ScopeFixture.exe -ErrorAction SilentlyContinue
if ($code -ne 0) { throw "Per-client engine test failed: $($output.Substring([Math]::Max(0, $output.Length - 3000)))" }
if ((Network) -ne $before) { throw 'Routes or DNS changed' }
