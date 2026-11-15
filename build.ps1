# Baut GPUfanBox.exe (.NET Framework 4.8, in Windows 10/11 enthalten – keine Installation nötig).
# Benötigt den Roslyn-C#-Compiler aus Visual Studio bzw. den VS Build Tools.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

$csc = $null
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
if (Test-Path $vswhere) {
    $csc = & $vswhere -latest -products * -find 'MSBuild\**\Bin\Roslyn\csc.exe' | Select-Object -First 1
}
if (-not $csc) { throw 'Roslyn-Compiler (csc.exe) nicht gefunden. Bitte Visual Studio oder die "Build Tools for Visual Studio" installieren.' }

$fw  = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$obj = Join-Path $root 'obj'
New-Item -ItemType Directory -Force $obj | Out-Null

$common = @('/nologo', '/noconfig', '/nostdlib', '/platform:x64', '/optimize+', '/utf8output', "/lib:$fw",
            '/r:mscorlib.dll', '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll')

# 1) Programmsymbol erzeugen
& $csc @common /target:exe /define:ICONTOOL "/out:$obj\icontool.exe" "$root\src\Icons.cs"
if ($LASTEXITCODE) { throw 'Icon-Werkzeug konnte nicht gebaut werden.' }
& "$obj\icontool.exe" "$obj\app.ico"
if ($LASTEXITCODE) { throw 'Icon konnte nicht erzeugt werden.' }

# 2) Programm bauen (Ko-fi-Knopf als eingebettetes Bild)
$sources = (Get-ChildItem "$root\src\*.cs").FullName
& $csc @common /target:winexe "/win32manifest:$root\src\app.manifest" "/win32icon:$obj\app.ico" `
    "/resource:$root\src\kofi.png,GPUfanBox.kofi.png" "/out:$root\GPUfanBox.exe" @sources
if ($LASTEXITCODE) { throw 'Build fehlgeschlagen.' }

Write-Host "Fertig: $root\GPUfanBox.exe" -ForegroundColor Green
