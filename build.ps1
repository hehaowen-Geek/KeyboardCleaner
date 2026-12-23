param([switch]$Test)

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

$options = @(
    '/nologo', '/noconfig', '/nostdlib', '/langversion:5', '/codepage:65001'
    '/platform:anycpu', '/optimize+', "/win32manifest:$src\app.manifest"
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
