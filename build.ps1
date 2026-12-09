# Builds WallPopup.exe next to this script with the .NET Framework 4.8 compiler.
# No Visual Studio, no MSBuild, no NuGet.

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$src = Join-Path $PSScriptRoot 'src\WallPopup.cs'
$out = Join-Path $PSScriptRoot 'WallPopup.exe'
$manifest = Join-Path $PSScriptRoot 'app.manifest'

& $csc /nologo /target:winexe /optimize+ /out:$out `
    /win32manifest:$manifest `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll $src

if ($LASTEXITCODE -ne 0) {
    throw "build failed"
}

"built $out"
