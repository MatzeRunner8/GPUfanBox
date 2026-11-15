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

# 3) Installer: bringt GPUfanBox.exe als Ressource mit; Version aus Program.cs
$m = Select-String -Path "$root\src\Program.cs" -Pattern 'const string Version = "([0-9.]+)"' | Select-Object -First 1
if (-not $m) { throw 'Version in Program.cs nicht gefunden.' }
$ver = $m.Matches[0].Groups[1].Value
$ver4 = (($ver.Split('.') + @('0', '0', '0'))[0..3]) -join '.'
@"
[assembly: System.Reflection.AssemblyVersion("$ver4")]
[assembly: System.Reflection.AssemblyFileVersion("$ver4")]
[assembly: System.Reflection.AssemblyInformationalVersion("$ver")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]
namespace GPUfanBoxSetup { internal static class Info { public const string Version = "$ver"; } }
"@ | Set-Content -Encoding UTF8 "$obj\SetupInfo.cs"
& $csc @common /target:winexe "/win32manifest:$root\installer\setup.manifest" "/win32icon:$obj\app.ico" `
    "/resource:$root\GPUfanBox.exe,GPUfanBox.exe" "/out:$root\GPUfanBox-Setup.exe" `
    "$root\installer\Setup.cs" "$root\src\Icons.cs" "$obj\SetupInfo.cs"
if ($LASTEXITCODE) { throw 'Installer-Build fehlgeschlagen.' }

Write-Host "Fertig: $root\GPUfanBox.exe und $root\GPUfanBox-Setup.exe ($ver)" -ForegroundColor Green
