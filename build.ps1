$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root 'src'
$dist = Join-Path $root 'dist'
$release = Join-Path $root 'release'
New-Item -ItemType Directory -Path $dist -Force | Out-Null
New-Item -ItemType Directory -Path $release -Force | Out-Null

$cscCandidates = @(
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
)
$csc = $cscCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $csc) {
    throw 'The .NET Framework 4.x compiler (csc.exe) was not found.'
}

$sources = @(
    'Program.cs','ApplicationRules.cs','AppEditor.cs','Rules.cs','RulesForm.cs','HostList.cs',
    'MainForm.cs',
    'ZapretMonitor.cs',
    'StartupTask.cs',
    'AppSettings.cs',
    'AppLog.cs',
    'UiControls.cs',
    'NativeMethods.cs',
    'AssemblyInfo.cs'
)

$cscArgs = @(
    '/nologo',
    '/target:winexe',
    '/platform:anycpu',
    '/optimize+',
    '/codepage:65001',
    ('/win32icon:' + (Join-Path $src 'app.ico')),
    ('/win32manifest:' + (Join-Path $src 'app.manifest')),
    ('/out:' + (Join-Path $dist 'ZapretHappTray.exe')),
    '/r:System.dll','/r:System.Web.Extensions.dll',
    '/r:System.Core.dll',
    '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll',
    '/r:System.ServiceProcess.dll',
    '/r:System.Management.dll'
)
foreach ($source in $sources) {
    $cscArgs += (Join-Path $src $source)
}

Push-Location $src
try {
    & $csc @cscArgs
    if ($LASTEXITCODE -ne 0) {
        throw "C# compilation failed with exit code $LASTEXITCODE."
    }
}
finally {
    Pop-Location
}

$framework = Split-Path -Parent $csc
& $csc /nologo /target:exe /platform:x64 /optimize+ /codepage:65001 "/out:$dist\VpnBridge21.exe" /r:System.Web.Extensions.dll /r:System.ServiceProcess.dll /r:System.Windows.Forms.dll "/r:$framework\WPF\UIAutomationClient.dll" "/r:$framework\WPF\UIAutomationTypes.dll" "/r:$framework\WPF\WindowsBase.dll" "$root\bridge\Bridge.cs" "$src\Rules.cs" "$src\AppLog.cs"
if ($LASTEXITCODE -ne 0) { throw "Bridge compilation failed." }
& $csc /nologo /target:winexe /main:ZapretHappTray.AppSwitch /platform:x64 /optimize+ /codepage:65001 "/out:$dist\AppSwitch.exe" /r:System.Web.Extensions.dll /r:System.ServiceProcess.dll /r:System.Windows.Forms.dll "/r:$framework\WPF\UIAutomationClient.dll" "/r:$framework\WPF\UIAutomationTypes.dll" "/r:$framework\WPF\WindowsBase.dll" "$root\bridge\Bridge.cs" "$src\Rules.cs" "$src\AppLog.cs" "$root\bridge\AppSwitch.cs"
if ($LASTEXITCODE -ne 0) { throw "AppSwitch compilation failed." }
$isccCandidates = @((Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'))
if (${env:ProgramFiles(x86)}) {
    $isccCandidates += (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe')
}
if ($env:ProgramFiles) {
    $isccCandidates += (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
}
$isccCommand = Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue
if ($isccCommand) {
    $isccCandidates += $isccCommand.Source
}
$iscc = $isccCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $iscc) {
    throw 'Inno Setup 6 (ISCC.exe) was not found.'
}

$iss = Join-Path $root 'installer\ZapretHappTray.iss'
& $iscc $iss
if ($LASTEXITCODE -ne 0) {
    throw "Installer build failed with exit code $LASTEXITCODE."
}

$installer = Join-Path $release 'ZapretHappTray-Setup-2.1.0.exe'
if (-not (Test-Path -LiteralPath $installer)) {
    throw "Installer was not created: $installer"
}
$hash = (Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash
Write-Host ''
Write-Host "Built: $installer"
Write-Host "SHA256: $hash"
