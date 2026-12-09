param(
    [switch]$RunReviewHarness,
    [switch]$RunWebViewSmoke,
    [switch]$RunSsoCheck,
    [switch]$RunInstallerValidation,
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

$arch = if ([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture -eq [System.Runtime.InteropServices.Architecture]::Arm64) { 'win-arm64' } else { 'win-x64' }
Write-Host "Repo: $repoRoot"
Write-Host "Host arch: $arch"
Write-Host "Output: $runRoot"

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
        $iscc = @('C:\Program Files (x86)\Inno Setup 6\ISCC.exe', 'C:\Program Files\Inno Setup 6\ISCC.exe') | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
        if (-not $iscc) {
            $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
            if ($cmd) { $iscc = $cmd.Source }
        }
        if (-not $iscc) { throw 'Inno Setup 6 (ISCC.exe) not found. Install Inno Setup 6 to run -RunInstallerValidation.' }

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
