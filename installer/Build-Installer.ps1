param(
    [Parameter(Mandatory)][string]$CompilerPath,
    [Parameter(Mandatory)][string]$WebViewBootstrapper,
    [ValidateSet('win-x64','win-x86','win-arm64')][string]$Runtime = 'win-x64',
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\..\CopilotPulse-Installer'),
    [string]$BuildDirectory = (Join-Path $PSScriptRoot '..\..\..\work\installer-build'),
    [string]$PackageCache,
    [switch]$TestPackage,
    [string]$SignToolPath,
    [string]$CertificateThumbprint,
    [string]$CertificateFile,
    [string]$CertificatePassword,
    [string]$TimestampUrl = 'http://timestamp.digicert.com'
)
$ErrorActionPreference = 'Stop'
$arch = if ($Runtime -eq 'win-arm64') { 'arm64' } elseif ($Runtime -eq 'win-x86') { 'x86' } else { 'x64' }
$compiler = (Resolve-Path -LiteralPath $CompilerPath).Path
$bootstrapper = (Resolve-Path -LiteralPath $WebViewBootstrapper).Path
if ([IO.Path]::GetFileName($bootstrapper) -ne 'MicrosoftEdgeWebview2Setup.exe') {
    throw 'Use the official bootstrapper named MicrosoftEdgeWebview2Setup.exe.'
}
$signature = Get-AuthenticodeSignature -LiteralPath $bootstrapper
if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation') {
    throw 'WebView2 bootstrapper must have a valid Microsoft Corporation signature.'
}
$shouldSign = -not [string]::IsNullOrWhiteSpace($CertificateThumbprint) -or -not [string]::IsNullOrWhiteSpace($CertificateFile)
$resolvedSignTool = $null
if ($shouldSign) {
    if (-not [string]::IsNullOrWhiteSpace($SignToolPath) -and (Test-Path -LiteralPath $SignToolPath)) {
        $resolvedSignTool = (Resolve-Path -LiteralPath $SignToolPath).Path
    }
    if (-not $resolvedSignTool) {
        $cmd = Get-Command signtool.exe -ErrorAction SilentlyContinue
        if ($cmd) { $resolvedSignTool = $cmd.Source }
    }
    if (-not $resolvedSignTool) {
        $kitRoot = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
        if (Test-Path -LiteralPath $kitRoot) {
            $resolvedSignTool = Get-ChildItem -LiteralPath $kitRoot -Filter 'signtool.exe' -Recurse -ErrorAction SilentlyContinue |
                Where-Object { $_.FullName -match '\\x64\\' } |
                Sort-Object FullName -Descending |
                Select-Object -First 1 -ExpandProperty FullName
        }
    }
    if (-not $resolvedSignTool) { throw 'signtool.exe not found. Specify -SignToolPath or install Windows SDK Signing Tools.' }
}
function Invoke-CodeSign([string]$TargetPath) {
    if (-not $shouldSign) { return }
    $signArgs = @('sign', '/fd', 'SHA256', '/tr', $TimestampUrl, '/td', 'SHA256')
    if (-not [string]::IsNullOrWhiteSpace($CertificateFile)) {
        $signArgs += '/f', (Resolve-Path -LiteralPath $CertificateFile).Path
        if (-not [string]::IsNullOrWhiteSpace($CertificatePassword)) {
            $signArgs += '/p', $CertificatePassword
        }
    } else {
        $signArgs += '/sha1', $CertificateThumbprint.Trim()
    }
    $signArgs += $TargetPath
    & $resolvedSignTool @signArgs
    if ($LASTEXITCODE -ne 0) { throw "Authenticode signing failed for $TargetPath." }
}
$version = $null
foreach ($propsFile in @('..\Directory.Build.props', '..\CopilotPulse.csproj')) {
    $propsPath = Join-Path $PSScriptRoot $propsFile
    if (Test-Path -LiteralPath $propsPath) {
        [xml]$propsXml = Get-Content -LiteralPath $propsPath
        $node = $propsXml.SelectSingleNode('//Project/PropertyGroup/Version')
        if ($node -and -not [string]::IsNullOrWhiteSpace($node.InnerText)) {
            $version = $node.InnerText.Trim()
            break
        }
    }
}
if (-not $version) { throw 'Application version not found in Directory.Build.props or CopilotPulse.csproj.' }
$build = [IO.Path]::GetFullPath($BuildDirectory)
$output = [IO.Path]::GetFullPath($OutputDirectory)
# Every build gets a fresh payload; never package files from an installed/user-data directory.
$payload = Join-Path $build ('payload-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $payload,$output | Out-Null
$arguments = @('publish',(Join-Path $PSScriptRoot '..\CopilotPulse.csproj'),'-c','Release','-r',$Runtime,'--self-contained','true','-o',$payload,'-p:NuGetAudit=false','-p:DebugType=None','-p:DebugSymbols=false')
if ($PackageCache) { $arguments += '-p:RestorePackagesPath=' + [IO.Path]::GetFullPath($PackageCache) }
& dotnet @arguments
if ($LASTEXITCODE -ne 0) { throw 'Application publish failed.' }
Copy-Item -LiteralPath (Join-Path $PSScriptRoot '..\Assets\pulse-usage-v4-c.ico') -Destination $payload
Copy-Item -LiteralPath (Join-Path $PSScriptRoot '分享与安装说明.txt') -Destination (Join-Path $payload '使用说明.txt')
$forbidden = Get-ChildItem -LiteralPath $payload -Recurse -File | Where-Object {
    $_.Name -match '^(preferences|consumption|connection|migration|smoke-result)\.json$|\.jsonl$|^errors\.log$' -or
    $_.FullName -match '[\\/](history|WebView2|migration-backups)[\\/]'
}
if ($forbidden) { throw 'User data found in payload; packaging stopped.' }
Invoke-CodeSign (Join-Path $payload 'CopilotPulse.exe')
Invoke-CodeSign (Join-Path $payload 'CopilotPulse.dll')
$zipPackage = Join-Path $output ('CopilotPulse-' + $version + '-' + $arch + '.zip')
if (Test-Path -LiteralPath $zipPackage) { Remove-Item -LiteralPath $zipPackage -Force }
Compress-Archive -Path (Join-Path $payload '*') -DestinationPath $zipPackage -CompressionLevel Optimal
Get-FileHash -LiteralPath $zipPackage -Algorithm SHA256 | ForEach-Object {
    ($_.Hash.ToLowerInvariant() + '  ' + [IO.Path]::GetFileName($_.Path)) | Set-Content -LiteralPath ($zipPackage + '.sha256') -Encoding ascii
}
$compileArgs = @('/Qp', ('/DAppVersion=' + $version), ('/DAppArch=' + $arch), ('/DPayloadDir=' + $payload), ('/DOutputPath=' + $output), ('/DBootstrapper=' + $bootstrapper))
if ($TestPackage) {
    $compileArgs += '/DPackageId=CopilotPulse.Installer.Validation'
    $compileArgs += '/DProductName=Copilot Pulse Installer Test'
    $compileArgs += '/DApplicationMutex=Local\CopilotPulse.Installer.Validation'
}
& $compiler @compileArgs (Join-Path $PSScriptRoot 'CopilotPulse.iss')
if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed.' }
$setup = Join-Path $output ('CopilotPulse-Setup-' + $version + '-' + $arch + '.exe')
Invoke-CodeSign $setup
Get-FileHash -LiteralPath $setup -Algorithm SHA256 | ForEach-Object {
    ($_.Hash.ToLowerInvariant() + '  ' + [IO.Path]::GetFileName($_.Path)) | Set-Content -LiteralPath ($setup + '.sha256') -Encoding ascii
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot '分享与安装说明.txt') -Destination $output
Get-Item -LiteralPath $setup | Select-Object FullName,Length
