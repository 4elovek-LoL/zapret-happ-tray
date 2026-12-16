param([switch]$Render,[switch]$Probe)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$src = Get-ChildItem -LiteralPath "$root\src" -Filter '*.cs' | Select-Object -ExpandProperty FullName
New-Item -ItemType Directory -Path "$root\dist" -Force | Out-Null
& "$framework\csc.exe" /nologo /define:TESTS /target:exe /platform:x64 /codepage:65001 /main:ZapretHappTray.Tests "/out:$root\dist\Tests.exe" /r:System.Drawing.dll /r:System.Management.dll /r:System.Web.Extensions.dll /r:System.ServiceProcess.dll /r:System.Windows.Forms.dll "/r:$framework\WPF\UIAutomationClient.dll" "/r:$framework\WPF\UIAutomationTypes.dll" "/r:$framework\WPF\WindowsBase.dll" "$root\bridge\Bridge.cs" "$PSScriptRoot\Tests.cs" @src
if ($LASTEXITCODE -ne 0) { throw "Test compilation failed" }
$options = @()
if ($Render) { $options += '--render' }
if ($Probe) { $options += '--probe' }
& "$root\dist\Tests.exe" @options
if ($LASTEXITCODE -ne 0) { throw "Tests failed" }
