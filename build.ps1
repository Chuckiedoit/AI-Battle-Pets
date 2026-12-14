[CmdletBinding()]
param([switch]$Test, [switch]$Package, [switch]$VaultTest, [switch]$LoopbackTest)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Push-Location -LiteralPath $PSScriptRoot
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (-not (Test-Path -LiteralPath $compiler)) { throw 'Windows x64 with .NET Framework 4.8 is required.' }
    $run = Join-Path $PSScriptRoot ('build\' + [guid]::NewGuid().ToString('N'))
    $stage = Join-Path $run 'AI-Battle-Pets'
    $null = New-Item -ItemType Directory -Path $stage -Force
    $exe = Join-Path $stage 'AI-Battle-Pets.exe'
    $files = @(Get-ChildItem -LiteralPath src -File -Recurse -Filter '*.cs' | Sort-Object FullName | ForEach-Object { $_.FullName })
    $flags = @('/nologo','/noconfig','/optimize+','/warnaserror+','/platform:x64','/codepage:65001','/langversion:5',
        '/r:System.dll','/r:System.Core.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll',
        '/r:System.Web.Extensions.dll','/r:System.Net.Http.dll','/r:System.Xml.dll',
        '/win32icon:assets\app.ico','/win32manifest:src\app.manifest')

    # Use an explicit allowlist and verify hashes before invoking the compiler.
    $allow = @{}
    foreach ($line in (Get-Content -LiteralPath ASSETS.sha256)) {
        if ($line -cnotmatch '^([a-f0-9]{64})  (assets/(?:app\.ico|(?:tidebell|kilnkin)/(?:pet\.json|hit\.wav|(?:idle|attack|down|hurt)[1-9][0-9]?\.png))|docs/images/(?:settings|battle|bubble)\.png)$') {
            throw 'Invalid asset inventory entry.'
        }
        $hash = $Matches[1]
        $relative = $Matches[2]
        if ($allow.ContainsKey($relative) -or (Get-FileHash -LiteralPath $relative -Algorithm SHA256).Hash -ne $hash) {
            throw "Asset hash or duplicate check failed for $relative"
        }
        $allow[$relative] = $hash
        if ($relative -eq 'assets/app.ico') { continue }
        $target = Join-Path $stage $relative
        $null = New-Item -Path (Split-Path -Parent $target) -ItemType Directory -Force
        Copy-Item -LiteralPath $relative -Destination $target
    }
    if (@(Get-ChildItem -LiteralPath assets,docs\images -File -Recurse -Force).Count -ne $allow.Count -or $allow.Count -ne 54) {
        throw 'Unexpected assets. Review provenance and update the inventory before building.'
    }

    & $compiler @flags /target:winexe "/out:$exe" @files
    if ($LASTEXITCODE -ne 0) { throw 'Application compilation failed.' }
    Copy-Item -LiteralPath src\app.config -Destination "$exe.config"
    Write-Host "Application $exe"
    if ($Test -or $Package -or $VaultTest -or $LoopbackTest) {
        $suite = Join-Path $run 'Tests.exe'
        $checks = @(Get-ChildItem -LiteralPath tests -File -Recurse -Filter '*.cs' | Sort-Object FullName | ForEach-Object { $_.FullName })
        & $compiler @flags /target:exe /main:BattlePets.TestRunner "/out:$suite" @files @checks
        if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
        Copy-Item -LiteralPath src\app.config -Destination "$suite.config"
        & $suite $stage $VaultTest.IsPresent $LoopbackTest.IsPresent
        if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
        $check = Start-Process -FilePath $exe -ArgumentList '--check' -Wait -PassThru -WindowStyle Hidden
        if ($check.ExitCode -ne 0) { throw 'Portable application smoke check failed.' }
        Write-Host 'PASS  Portable application --check'
    }
    if ($Package) {
        foreach ($file in @('README.md','README.zh-CN.md','THIRD_PARTY_NOTICES.md','ASSET_LICENSES.md','ASSETS.sha256',
            'docs\ART.md','docs\PROVIDERS.md','docs\ARCHITECTURE.md','docs\PRIVACY.md','docs\WEEKLY.md',
            'examples\config.example.json','examples\plugin-example.json','assets\app.ico')) {
            $target = Join-Path $stage $file
            $null = New-Item -Path (Split-Path -Parent $target) -ItemType Directory -Force
            Copy-Item -LiteralPath $file -Destination $target
        }
        $null = New-Item -Path dist -ItemType Directory -Force
        $out = Join-Path $PSScriptRoot 'dist\AI-Battle-Pets-0.3.5-windows-x64.zip'
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $tempZip = Join-Path $run 'portable.zip'
        [IO.Compression.ZipFile]::CreateFromDirectory($stage, $tempZip, [IO.Compression.CompressionLevel]::Optimal, $true)
        Copy-Item -LiteralPath $tempZip -Destination $out -Force
        $sum = (Get-FileHash -LiteralPath $out -Algorithm SHA256).Hash.ToLowerInvariant()
        ($sum + '  ' + [IO.Path]::GetFileName($out)) | Set-Content -LiteralPath "$out.sha256" -Encoding ASCII
        Write-Host "Built $out  SHA256 $sum"
    }
}
finally { Pop-Location }
