$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (!(Test-Path $csc)) { throw '.NET Framework compiler bulunamadi.' }
New-Item -ItemType Directory -Force dist | Out-Null
# scope/package.ps1 writes the real manifest; without it the app runs with the per-client engine unavailable.
if (!(Test-Path scope-manifest.json)) { Set-Content scope-manifest.json '{}' }
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /out:dist/NiyazisugarProxy.exe /win32manifest:app.manifest /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll /reference:System.Core.dll /reference:System.Security.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll /resource:scope-manifest.json,scope-manifest.json Program.cs ProxyItem.cs ScopeBundle.cs ScopeEngine.cs TrafficRates.cs ClientTabs.cs TcpComparison.cs EngineGuard.cs MainForm.cs MainForm.Design.cs MainForm.ProxyProbe.cs ProxyProbe.cs PremiumControls.cs LogBook.cs DesignTests.cs Appearance.cs AppPreferences.cs ProxyVault.cs WindowGeometry.cs SlotRelay.cs LiveRouting.cs EngineLogBuffer.cs ClientFiles.cs NetworkRoutes.cs RoutingConfig.cs EngineBootstrap.cs Diagnostics.cs Updates.cs Version.cs
if ($LASTEXITCODE -ne 0) { throw 'App build failed' }
& $csc /nologo /target:exe /out:dist/Tests.exe /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll /reference:System.Core.dll /reference:System.Security.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll /resource:scope-manifest.json,scope-manifest.json Program.cs ProxyItem.cs ScopeBundle.cs ScopeEngine.cs TrafficRates.cs ClientTabs.cs TcpComparison.cs EngineGuard.cs Updates.cs ClientFiles.cs NetworkRoutes.cs RoutingConfig.cs MainForm.cs MainForm.Design.cs MainForm.ProxyProbe.cs ProxyProbe.cs PremiumControls.cs LogBook.cs DesignTests.cs Appearance.cs AppPreferences.cs ProxyVault.cs WindowGeometry.cs SlotRelay.cs LiveRouting.cs EngineLogBuffer.cs EngineBootstrap.cs Diagnostics.cs Version.cs Tests.cs RelayTests.cs ProbeTests.cs ScopeTests.cs /main:Tests
if ($LASTEXITCODE -ne 0) { throw 'Test build failed' }
& ./dist/Tests.exe
if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }

