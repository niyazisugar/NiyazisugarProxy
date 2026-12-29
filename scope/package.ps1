# Builds, tests and packages the per-client engine, then writes the manifest that build.ps1 embeds in the app.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
Set-Location $root
$out = Join-Path $root 'scope-out'
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
dotnet build scope/NiyazisugarScope.csproj -c Release -o $out
if ($LASTEXITCODE -ne 0) { throw 'Engine build failed' }
& "$out/NiyazisugarScope.exe" --ownership-test
$code = $LASTEXITCODE
$report = Get-Content "$out/ownership-results.txt" -Raw
Write-Host $report
if ($code -ne 0) { throw "Process ownership test failed: $report" }

# Official, signed and unmodified WinDivert 2.2.2; the archive hash is pinned.
Invoke-WebRequest 'https://github.com/basil00/WinDivert/releases/download/v2.2.2/WinDivert-2.2.2-A.zip' -OutFile divert.zip
if ((Get-FileHash divert.zip -Algorithm SHA256).Hash -ne '63cb41763bb4b20f600b6de04e991a9c2be73279e317d4d82f237b150c5f3f15') { throw 'WinDivert archive checksum mismatch' }
Expand-Archive divert.zip divert -Force
$divert = 'divert/WinDivert-2.2.2-A'
Copy-Item "$divert/x64/WinDivert.dll","$divert/x64/WinDivert64.sys" $out
if ((Get-AuthenticodeSignature "$out/WinDivert64.sys").Status -ne 'Valid') { throw 'WinDivert driver signature is not valid' }
Copy-Item "$divert/LICENSE" "$out/WinDivert-LICENSE.txt"
Copy-Item scope/THIRD-PARTY.txt $out

Get-ChildItem $out -Directory | Remove-Item -Recurse -Force
Get-ChildItem $out -File | Where-Object { $_.Extension -in '.pdb','.xml' -or $_.Name -eq 'ownership-results.txt' } | Remove-Item
if (Test-Path NiyazisugarScope.zip) { Remove-Item NiyazisugarScope.zip }
Compress-Archive -Path (Get-ChildItem $out -File).FullName -DestinationPath NiyazisugarScope.zip
$files = [ordered]@{}
foreach ($file in Get-ChildItem $out -File | Sort-Object Name) { $files[$file.Name] = (Get-FileHash $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant() }
$manifest = [ordered]@{ sha256 = (Get-FileHash NiyazisugarScope.zip -Algorithm SHA256).Hash.ToLowerInvariant(); files = $files }
[IO.File]::WriteAllText((Join-Path $root 'scope-manifest.json'), ($manifest | ConvertTo-Json))
Write-Host "Packaged $($files.Count) files."
