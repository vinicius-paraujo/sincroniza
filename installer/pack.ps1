# Builds the installer and assembles the local distribution package in dist/.
# The package is for local testing; it is never committed.
$ErrorActionPreference = 'Stop'

$root = $PSScriptRoot
$output = Join-Path $root 'src\Sincroniza.Installer.App\bin\Release\net472'
$dist = Join-Path $root 'dist'
$package = Join-Path $dist 'Sincroniza'
$zip = Join-Path $dist 'Sincroniza-HKMP-3.0.0.zip'

dotnet build (Join-Path $root 'src\Sincroniza.Installer.App') -c Release
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
New-Item -ItemType Directory -Force (Join-Path $package 'payload') | Out-Null

# Only the files the executable needs; the extra Mono.Cecil assemblies and debug symbols are left out.
foreach ($file in 'Sincroniza.exe', 'Sincroniza.exe.config', 'Sincroniza.Installer.Core.dll', 'Mono.Cecil.dll') {
    Copy-Item (Join-Path $output $file) $package
}
Copy-Item (Join-Path $output 'payload\*') (Join-Path $package 'payload')
Copy-Item (Join-Path $root 'packaging\*') $package -Recurse

Compress-Archive -Path $package -DestinationPath $zip

Get-ChildItem $package -Recurse -File | ForEach-Object {
    '{0}  {1}' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower(), $_.FullName.Substring($package.Length + 1)
}
'{0}  {1}' -f (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower(), (Split-Path $zip -Leaf)
