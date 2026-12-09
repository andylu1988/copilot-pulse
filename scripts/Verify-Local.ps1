param(
    [switch]$RunReviewHarness,
    [switch]$RunWebViewSmoke,
    [switch]$RunSsoCheck,
    [switch]$RunInstallerValidation,
    [string]$IsccPath,
    [string]$OutputRoot = (Join-Path ([IO.Path]::GetTempPath()) 'CopilotPulse-LocalVerify')
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$runRoot = Join-Path ([IO.Path]::GetFullPath($OutputRoot)) ([DateTimeOffset]::UtcNow.ToString('yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Force -Path $runRoot | Out-Null

function Invoke-Checked([string]$Label, [scriptblock]$Action) {
    Write-Host "==> $Label" -ForegroundColor Cyan
    & $Action
    if ($LASTEXITCODE -ne 0) {
        throw "Step failed ($LASTEXITCODE): $Label"
    }
}

function Resolve-InnoSetupCompiler([string]$ExplicitPath) {
    function Try-IsccFromDir([string]$Dir) {
        if ([string]::IsNullOrWhiteSpace($Dir)) { return $null }
        $trimmed = $Dir.Trim().Trim('"')
        if (-not $trimmed) { return $null }
        $exe = Join-Path $trimmed 'ISCC.exe'
        if (Test-Path -LiteralPath $exe -PathType Leaf) {
            return (Resolve-Path -LiteralPath $exe).Path
        }
        return $null
    }

    if (-not [string]::IsNullOrWhiteSpace($ExplicitPath)) {
        $candidate = if (Test-Path -LiteralPath $ExplicitPath -PathType Container) {
            Join-Path $ExplicitPath 'ISCC.exe'
        } else {
            $ExplicitPath
        }
        if (Test-Path -LiteralPath $candidate -PathType Leaf) {
            return (Resolve-Path -LiteralPath $candidate).Path
        }
        throw "Specified -IsccPath does not exist: $ExplicitPath"
    }

    $candidates = [Collections.Generic.List[string]]::new()
    $candidates.Add('C:\Program Files (x86)\Inno Setup 6\ISCC.exe')
    $candidates.Add('C:\Program Files\Inno Setup 6\ISCC.exe')
    if (${env:ProgramFiles(x86)}) { $candidates.Add((Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe')) }
    if ($env:ProgramFiles) { $candidates.Add((Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')) }
    if ($env:LOCALAPPDATA) { $candidates.Add((Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')) }
    if ($env:USERPROFILE) { $candidates.Add((Join-Path $env:USERPROFILE 'scoop\apps\innosetup\current\ISCC.exe')) }
    if ($env:ProgramData) { $candidates.Add((Join-Path $env:ProgramData 'chocolatey\lib\InnoSetup\tools\ISCC.exe')) }

    foreach ($p in ($candidates | Select-Object -Unique)) {
        if (Test-Path -LiteralPath $p -PathType Leaf) {
            return (Resolve-Path -LiteralPath $p).Path
        }
    }

    $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($cmd -and $cmd.Source -and (Test-Path -LiteralPath $cmd.Source -PathType Leaf)) {
        return $cmd.Source
    }

    $uninstallRoots = @(
        'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall',
        'HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall',
        'HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall'
    )
    foreach ($root in $uninstallRoots) {
        if (-not (Test-Path -LiteralPath $root)) { continue }
        $keysToCheck = [Collections.Generic.List[string]]::new()
        $direct = Join-Path $root 'Inno Setup 6_is1'
        if (Test-Path -LiteralPath $direct) { $keysToCheck.Add($direct) }
        Get-ChildItem -LiteralPath $root -ErrorAction SilentlyContinue | ForEach-Object {
            if ($_.PSChildName -ne 'Inno Setup 6_is1') { $keysToCheck.Add($_.PSPath) }
        }
        foreach ($keyPath in $keysToCheck) {
            $props = Get-ItemProperty -LiteralPath $keyPath -ErrorAction SilentlyContinue
            if (-not $props) { continue }
            $isDirect = ($keyPath -eq $direct)
            $dnProp = $props.PSObject.Properties['DisplayName']
            $displayName = if ($dnProp) { $dnProp.Value } else { $null }
            if (-not $isDirect -and ($displayName -notlike 'Inno Setup 6*')) { continue }
            foreach ($propName in @('InstallLocation', 'Inno Setup: App Path')) {
                $locProp = $props.PSObject.Properties[$propName]
                if ($locProp) {
                    $found = Try-IsccFromDir ([string]$locProp.Value)
                    if ($found) { return $found }
                }
            }
            $iconProp = $props.PSObject.Properties['DisplayIcon']
            if ($iconProp -and -not [string]::IsNullOrWhiteSpace([string]$iconProp.Value)) {
                $iconPath = (([string]$iconProp.Value).Trim() -replace ',\s*\d+$', '').Trim('"')
                if ($iconPath) {
                    $found = Try-IsccFromDir (Split-Path -Path $iconPath -Parent)
                    if ($found) { return $found }
                }
            }
        }
    }

    foreach ($classKey in @(
        'HKCU:\Software\Classes\InnoSetupScriptFile\shell\compile\command',
        'HKLM:\Software\Classes\InnoSetupScriptFile\shell\compile\command',
        'HKCU:\Software\Classes\InnoSetupScriptFile\shell\open\command',
        'HKLM:\Software\Classes\InnoSetupScriptFile\shell\open\command'
    )) {
        if (-not (Test-Path -LiteralPath $classKey)) { continue }
        $classProps = Get-ItemProperty -LiteralPath $classKey -ErrorAction SilentlyContinue
        $defProp = if ($classProps) { $classProps.PSObject.Properties['(default)'] } else { $null }
        $cmdLine = if ($defProp) { [string]$defProp.Value } else { '' }
        if ([string]::IsNullOrWhiteSpace($cmdLine)) { continue }
        $exePath = $null
        if ($cmdLine -match '^\s*"([^"]+)"') {
            $exePath = $Matches[1]
        } elseif ($cmdLine -match '^\s*(\S+\.exe)\b') {
            $exePath = $Matches[1]
        }
        if ($exePath) {
            $found = Try-IsccFromDir (Split-Path -Path $exePath -Parent)
            if ($found) { return $found }
        }
    }

    return $null
}

$arch = if ([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture -eq [System.Runtime.InteropServices.Architecture]::Arm64) { 'win-arm64' } else { 'win-x64' }
Write-Host "Repo: $repoRoot"
Write-Host "Host arch: $arch"
Write-Host "Output: $runRoot"

$iscc = $null
if ($RunInstallerValidation) {
    $iscc = Resolve-InnoSetupCompiler -ExplicitPath $IsccPath
    if (-not $iscc) {
        throw 'Inno Setup 6 (ISCC.exe) not found in standard paths, PATH, or Windows Registry. Pass -IsccPath "C:\path\to\ISCC.exe" to specify its location.'
    }
    Write-Host "Inno Setup: $iscc"
}

Push-Location $repoRoot
try {
    Invoke-Checked 'JS parser tests' { node --test tests/parser.test.cjs }
    Invoke-Checked 'xUnit unit tests (Release)' { dotnet test tests/CopilotPulse.Tests/CopilotPulse.Tests.csproj -c Release --verbosity normal }
    Invoke-Checked 'Build Release (win-x64)' { dotnet build CopilotPulse.csproj -c Release -r win-x64 --self-contained false }
    Invoke-Checked 'Build Release (win-arm64)' { dotnet build CopilotPulse.csproj -c Release -r win-arm64 --self-contained false }
    Invoke-Checked 'Build Debug (win-x64 / Review Harness)' { dotnet build CopilotPulse.csproj -c Debug -r win-x64 --self-contained false }

    $releaseExe = Join-Path $repoRoot "bin\Release\net8.0-windows\$arch\CopilotPulse.exe"
    $debugExe = Join-Path $repoRoot "bin\Debug\net8.0-windows\win-x64\CopilotPulse.exe"
    if (-not (Test-Path -LiteralPath $releaseExe)) { throw "Missing executable: $releaseExe" }

    $demoCapture = Join-Path $runRoot 'demo-capture.png'
    Write-Host "==> Demo GUI capture ($releaseExe)" -ForegroundColor Cyan
    $demoProc = Start-Process -FilePath $releaseExe -ArgumentList @('--demo', '--capture', $demoCapture) -PassThru
    if (-not $demoProc.WaitForExit(30000) -or $demoProc.ExitCode -ne 0) {
        throw "Demo GUI capture failed (exit code: $($demoProc.ExitCode))."
    }
    if (-not (Test-Path -LiteralPath $demoCapture) -or (Get-Item -LiteralPath $demoCapture).Length -le 0) {
        throw "Demo screenshot was not generated at $demoCapture."
    }
    Write-Host "PASS demo capture -> $demoCapture" -ForegroundColor Green

    if ($RunReviewHarness) {
        $reviewDir = Join-Path $runRoot 'review'
        foreach ($mode in @('--review-menus', '--review-settings', '--review-history', '--review-tasks', '--review-workspace', '--review-appearance')) {
            $sub = Join-Path $reviewDir ($mode.TrimStart('-'))
            Write-Host "==> Running Debug review harness: $mode" -ForegroundColor Cyan
            $proc = Start-Process -FilePath $debugExe -ArgumentList @($mode, $sub) -PassThru
            if (-not $proc.WaitForExit(180000) -or $proc.ExitCode -ne 0) {
                $errFile = Join-Path $sub 'review-error.txt'
                if (Test-Path -LiteralPath $errFile) {
                    Write-Host (Get-Content -LiteralPath $errFile -Raw) -ForegroundColor Red
                }
                throw "Review harness failed for $mode (exit code: $($proc.ExitCode))."
            }
        }
        Write-Host "PASS review harness -> $reviewDir" -ForegroundColor Green
    }

    if ($RunWebViewSmoke -or $RunSsoCheck) {
        $smokeDir = Join-Path $runRoot 'smoke'
        New-Item -ItemType Directory -Force -Path $smokeDir | Out-Null
        $smokeCapture = Join-Path $smokeDir 'smoke.png'
        $smokeArgs = if ($RunSsoCheck) {
            $ssoProfile = Join-Path $smokeDir 'sso-profile'
            @('--sso-check', $ssoProfile, '--capture', $smokeCapture)
        } else {
            @('--smoke', '--capture', $smokeCapture)
        }
        Write-Host "==> Running WebView2 smoke test ($($smokeArgs -join ' '))" -ForegroundColor Cyan
        Push-Location $smokeDir
        try {
            $proc = Start-Process -FilePath $releaseExe -ArgumentList $smokeArgs -WorkingDirectory $smokeDir -PassThru
            if (-not $proc.WaitForExit(60000) -or $proc.ExitCode -ne 0) {
                throw "WebView2 smoke test failed (exit code: $($proc.ExitCode))."
            }
        } finally {
            Pop-Location
        }
        $resultPath = Join-Path $smokeDir 'smoke-result.json'
        if (-not (Test-Path -LiteralPath $resultPath)) { throw "Missing smoke-result.json at $resultPath" }
        Write-Host (Get-Content -LiteralPath $resultPath -Raw)
        Write-Host "PASS WebView2 smoke test" -ForegroundColor Green
    }

    if ($RunInstallerValidation) {
        $instWork = Join-Path $runRoot 'installer'
        New-Item -ItemType Directory -Force -Path $instWork | Out-Null
        $bootstrapper = Join-Path $instWork 'MicrosoftEdgeWebview2Setup.exe'
        Write-Host '==> Downloading official Microsoft Edge WebView2 Bootstrapper' -ForegroundColor Cyan
        Invoke-WebRequest -Uri 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' -OutFile $bootstrapper -UseBasicParsing

        $outDir = Join-Path $instWork 'out'
        $buildDir = Join-Path $instWork 'build'
        & .\installer\Build-Installer.ps1 `
            -CompilerPath $iscc `
            -WebViewBootstrapper $bootstrapper `
            -Runtime $arch `
            -OutputDirectory $outDir `
            -BuildDirectory $buildDir `
            -TestPackage

        $setupExe = Get-ChildItem -LiteralPath $outDir -Filter 'CopilotPulse-Setup-*.exe' | Select-Object -First 1 -ExpandProperty FullName
        $payloadDir = Get-ChildItem -LiteralPath $buildDir -Directory -Filter 'payload-*' | Select-Object -First 1 -ExpandProperty FullName
        $valDir = Join-Path $instWork 'validation'
        & .\installer\Validate-Installer.ps1 `
            -TestSetupPath $setupExe `
            -PayloadDirectory $payloadDir `
            -ValidationDirectory $valDir

        Write-Host (Get-Content -LiteralPath (Join-Path $valDir 'validation.json') -Raw)
        Write-Host "PASS installer validation -> $valDir" -ForegroundColor Green
    }

    Write-Host "`nAll requested local verifications PASSED." -ForegroundColor Green
}
finally {
    Pop-Location
}
