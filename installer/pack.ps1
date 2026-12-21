# Builds the installer and assembles the distribution packages in dist/: the installer and the standalone server.
# -Stage Assemble builds and writes dist/Sincroniza/ and dist/SincronizaServer/. -Stage Archive zips both folders
# and writes SHA256SUMS.txt.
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
$server = Join-Path $dist 'SincronizaServer'
$serverZip = Join-Path $dist 'SincronizaServer.zip'
$serverFiles = Join-Path $root 'server'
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

    # The standalone server: HKMP's console server from the fork, the HKMP build the installer pins, and the
    # Sincroniza server addon, which the server loads from its own folder.
    New-Item -ItemType Directory -Force $server | Out-Null
    Copy-Item (Join-Path $serverFiles 'payload\*') $server
    foreach ($file in @([Sincroniza.Installer.Core.Packages.HkmpPackage]::Files) + @('Sincroniza.Core.dll', 'Sincroniza.Protocol.dll', 'Sincroniza.Server.dll')) {
        Copy-Item (Join-Path $payload $file) $server
    }
    Copy-Item (Join-Path $serverFiles 'packaging\*') $server -Recurse
}

function Archive {
    if (-not (Test-Path -LiteralPath $package)) { throw 'Run the Assemble stage first.' }
    if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip }
    Compress-Archive -Path $package -DestinationPath $zip
    if (-not (Test-Path -LiteralPath $server)) { throw 'Run the Assemble stage first.' }
    if (Test-Path -LiteralPath $serverZip) { Remove-Item -LiteralPath $serverZip }
    Compress-Archive -Path $server -DestinationPath $serverZip

    $lines = @()
    foreach ($folder in $package, $server) {
        $name = Split-Path $folder -Leaf
        $lines += @(Get-ChildItem $folder -Recurse -File | Sort-Object FullName | ForEach-Object {
            '{0}  {1}/{2}' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower(), $name, $_.FullName.Substring($folder.Length + 1).Replace('\', '/')
        })
    }
    foreach ($archive in $zip, $serverZip) {
        $lines += '{0}  {1}' -f (Get-FileHash $archive -Algorithm SHA256).Hash.ToLower(), (Split-Path $archive -Leaf)
    }
    [IO.File]::WriteAllLines($sums, $lines)
    $lines
}

if ($Stage -ne 'Archive') { Assemble }
if ($Stage -ne 'Assemble') { Archive }
