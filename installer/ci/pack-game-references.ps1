# Packs the game assemblies the build compiles against into managed.tar.gz, for the private references repository.
# The archive holds the game's own files and must never be committed to this public repository or published.
# Usage: ./pack-game-references.ps1 -Managed "<game>\hollow_knight_Data\Managed" -Output "<folder>"
param(
    [Parameter(Mandatory = $true)] [string] $Managed,
    [Parameter(Mandatory = $true)] [string] $Output
)
$ErrorActionPreference = 'Stop'

$managed = (Resolve-Path -LiteralPath $Managed).Path
foreach ($required in 'Assembly-CSharp.dll', 'MMHOOK_Assembly-CSharp.dll', 'PlayMaker.dll', 'UnityEngine.CoreModule.dll') {
    if (-not (Test-Path -LiteralPath (Join-Path $managed $required))) {
        throw "$required is missing. Point -Managed at a game with the Modding API installed."
    }
}

New-Item -ItemType Directory -Force $Output | Out-Null
$archive = Join-Path (Resolve-Path -LiteralPath $Output).Path 'managed.tar.gz'
# Mods are left out: HKMP comes from the installer payload and the mod itself is what the build produces.
tar -czf $archive -C $managed --exclude=Mods *.dll
if ($LASTEXITCODE -ne 0) { throw 'Packing failed.' }
'{0}  {1}' -f (Get-FileHash $archive -Algorithm SHA256).Hash.ToLower(), $archive
