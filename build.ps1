param(
    [switch]$Test,
    [string]$ReleaseTag
)

$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'The Windows .NET Framework C# compiler was not found.'
}

$framework = Split-Path -Parent $compiler
$src = Join-Path $PSScriptRoot 'src'
$bin = Join-Path $PSScriptRoot 'bin'
$icon = Join-Path $PSScriptRoot 'assets\KeyboardCleaner.ico'
$sources = @(Get-ChildItem -LiteralPath $src -Filter '*.cs' -File | Sort-Object Name | Select-Object -ExpandProperty FullName)
if (!$sources.Count) { throw 'No application sources found.' }
[void][System.IO.Directory]::CreateDirectory($bin)

# Use the same version for the Windows manifest, assembly and file properties.
# Keep generated files out of src so that a tagged build leaves the tree clean.
$manifest = [xml](Get-Content -LiteralPath (Join-Path $src 'app.manifest') -Raw -Encoding UTF8)
$version = $manifest.assembly.assemblyIdentity.version
if ($PSBoundParameters.ContainsKey('ReleaseTag')) {
    if ($ReleaseTag -cnotmatch '\Av(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\z') {
        throw 'Expected a release tag like v1.2.3.'
    }
    $parts = $ReleaseTag.Substring(1).Split('.')
    foreach ($part in $parts) {
        if ([int]$part -gt 65534) { throw 'Version components cannot exceed 65534.' }
    }
    $version = $ReleaseTag.Substring(1) + '.0'
}
$manifest.assembly.assemblyIdentity.version = $version
$manifestPath = Join-Path $bin 'app.manifest'
$manifest.Save($manifestPath)
$versionFile = Join-Path $bin 'Version.g.cs'
[IO.File]::WriteAllText($versionFile, ('[assembly: System.Reflection.AssemblyVersion("{0}")]' -f $version))
$sources += $versionFile

$options = @(
    '/nologo', '/noconfig', '/nostdlib', '/langversion:5', '/codepage:65001'
    '/platform:anycpu', '/optimize+', "/win32manifest:$manifestPath"
    "/resource:$PSScriptRoot\LICENSE,KeyboardCleaner.LICENSE"
    "/reference:$framework\mscorlib.dll", "/reference:$framework\System.dll"
    "/reference:$framework\System.Core.dll", "/reference:$framework\System.Drawing.dll"
    "/reference:$framework\System.Windows.Forms.dll"
)
if (Test-Path -LiteralPath $icon -PathType Leaf) { $options += "/win32icon:$icon" }

$app = Join-Path $bin 'KeyboardCleaner.exe'
& $compiler @options /target:winexe "/out:$app" @sources
if ($LASTEXITCODE -ne 0) { throw "Application compilation failed ($LASTEXITCODE)." }
Write-Host "Built $app"
if ((Get-Item -LiteralPath $app).VersionInfo.FileVersion -ne $version) {
    throw 'Compiled EXE version does not match the requested version.'
}

if ($Test) {
    $tests = Join-Path $PSScriptRoot 'tests'
    $testSources = @(Get-ChildItem -LiteralPath $tests -Filter '*.cs' -File | Sort-Object Name | Select-Object -ExpandProperty FullName)
    if (!$testSources.Count) { throw 'No safe test sources found.' }
    $runner = Join-Path $bin 'KeyboardCleaner.Tests.exe'
    & $compiler @options /target:exe /define:SAFE_TESTS /main:KeyboardCleaner.Tests "/out:$runner" @sources @testSources
    if ($LASTEXITCODE -ne 0) { throw "Test compilation failed ($LASTEXITCODE)." }
    & $runner
    if ($LASTEXITCODE -ne 0) { throw "Safe tests failed ($LASTEXITCODE)." }
}

$hash = (Get-FileHash -LiteralPath $app -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText((Join-Path $bin 'SHA256SUMS.txt'), "$hash  KeyboardCleaner.exe`n", [Text.Encoding]::ASCII)
Write-Host "KeyboardCleaner $version SHA-256 $hash"
