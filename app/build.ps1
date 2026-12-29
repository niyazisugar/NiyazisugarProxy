param([string]$OutputDirectory = (Join-Path $PSScriptRoot 'out'))
$ErrorActionPreference='Stop'
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$references=@('System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll','System.Security.dll','System.Net.Http.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll')
$arguments=@('/nologo','/target:winexe','/platform:x64','/optimize+','/debug-',('/out:'+(Join-Path $OutputDirectory 'NiyazisugarProxy.exe')),('/win32manifest:'+(Join-Path $PSScriptRoot 'app.manifest')))
$arguments+= ('/win32icon:'+(Join-Path $PSScriptRoot 'Socks.ico'))
$arguments+= ('/resource:'+(Join-Path $PSScriptRoot 'Socks.ico')+',NeviSocks.Socks.ico')
$arguments+= ('/resource:'+(Join-Path $PSScriptRoot 'Logo.png')+',NeviSocks.Logo.png')
$arguments+= $references | ForEach-Object { '/reference:'+$_ }
$arguments+= Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | ForEach-Object { $_.FullName }
& $compiler @arguments
if($LASTEXITCODE -ne 0){throw 'Native build failed'}
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'version.txt'),'2.1.0'+[Environment]::NewLine,(New-Object Text.UTF8Encoding($false)))


