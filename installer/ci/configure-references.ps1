# Points the mod build at unpacked game assemblies, as LocalBuildProperties.props does on a developer machine.
# HKMP comes from the installer payload, so the build compiles against the exact fork it ships.
# Usage: ./configure-references.ps1 -Managed "<folder with the game assemblies>"
param(
    [Parameter(Mandatory = $true)] [string] $Managed
)
$ErrorActionPreference = 'Stop'

$repository = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$managed = (Resolve-Path -LiteralPath $Managed).Path
$hkmp = Join-Path $repository 'installer\src\Sincroniza.Installer.Core\Payload'
$properties = Join-Path $repository 'mod\LocalBuildProperties.props'

$content = @"
<Project>
  <PropertyGroup>
    <HollowKnightManaged>$managed</HollowKnightManaged>
    <HkmpDir>$hkmp</HkmpDir>
  </PropertyGroup>
</Project>
"@
[IO.File]::WriteAllText($properties, $content)
"References: $managed; HKMP: $hkmp"
