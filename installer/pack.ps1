# Builds the installer and assembles the distribution package in dist/.
# -Stage Assemble builds and writes dist/Sincroniza/. -Stage Archive zips that folder and writes SHA256SUMS.txt.
# The default runs both. The release workflow signs the assembled files between the two stages.
# Local packages are for testing only and are never committed or distributed.
param(
    [ValidateSet('All', 'Assemble', 'Archive')]
    [string] $Stage = 'All'
)
$ErrorActionPreference = 'Stop'

$root = [IO.Path]::GetFullPath($PSScriptRoot)
$output = Join-Path $root 'src\Sincroniza.Installer.App\bin\Release\net472'
$dist = Join-Path $root 'dist'
$package = Join-Path $dist 'Sincroniza'
$zip = Join-Path $dist 'Sincroniza.zip'
$sums = Join-Path $dist 'SHA256SUMS.txt'

function Assemble {
    dotnet build (Join-Path $root 'src\Sincroniza.Installer.App') -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

    $payload = Join-Path $output 'payload'
    [void][Reflection.Assembly]::LoadFrom((Join-Path $output 'Sincroniza.Installer.Core.dll'))
    $hkmp = [Sincroniza.Installer.Core.Packages.HkmpPackage]::new($payload)
    $mod = [Sincroniza.Installer.Core.Packages.ModPackage]::new($payload)
    foreach ($file in [Sincroniza.Installer.Core.Packages.HkmpPackage]::Files) { $hkmp.Open($file).Dispose() }
    foreach ($file in [Sincroniza.Installer.Core.Packages.ModPackage]::Files) { $mod.Open($file).Dispose() }

    $resolvedDist = [IO.Path]::GetFullPath($dist)
    if ($resolvedDist -ne [IO.Path]::Combine($root, 'dist')) { throw 'Unexpected distribution folder.' }
    if ((Test-Path -LiteralPath $resolvedDist) -and ((Get-Item -LiteralPath $resolvedDist).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'The distribution folder must not be a link.'
    }
    if (Test-Path -LiteralPath $resolvedDist) { Remove-Item -LiteralPath $resolvedDist -Recurse -Force }
    New-Item -ItemType Directory -Force (Join-Path $package 'payload') | Out-Null

    # Only the files the executable needs; the extra Mono.Cecil assemblies and debug symbols are left out.
    foreach ($file in 'Sincroniza.exe', 'Sincroniza.exe.config', 'Sincroniza.Installer.Core.dll', 'Mono.Cecil.dll') {
        Copy-Item (Join-Path $output $file) $package
    }
    # Keep the package restricted to the declared binaries; game assemblies and development mods never belong here.
    foreach ($file in @([Sincroniza.Installer.Core.Packages.HkmpPackage]::Files) + @([Sincroniza.Installer.Core.Packages.ModPackage]::Files)) {
        Copy-Item (Join-Path $payload $file) (Join-Path $package 'payload')
    }
    Copy-Item (Join-Path $root 'packaging\*') $package -Recurse
}

function Archive {
    if (-not (Test-Path -LiteralPath $package)) { throw 'Run the Assemble stage first.' }
    if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip }
    Compress-Archive -Path $package -DestinationPath $zip

    $lines = @(Get-ChildItem $package -Recurse -File | Sort-Object FullName | ForEach-Object {
        '{0}  Sincroniza/{1}' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower(), $_.FullName.Substring($package.Length + 1).Replace('\', '/')
    })
    $lines += '{0}  {1}' -f (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower(), (Split-Path $zip -Leaf)
    [IO.File]::WriteAllLines($sums, $lines)
    $lines
}

if ($Stage -ne 'Archive') { Assemble }
if ($Stage -ne 'Assemble') { Archive }
