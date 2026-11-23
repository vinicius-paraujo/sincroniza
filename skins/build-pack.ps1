# Builds the Skin Pack from the archives the authors published. The artwork never enters this repository: the
# pack goes to the releases, and removing a skin is publishing a new pack without it.
param(
    [Parameter(Mandatory = $true)] [string] $Sources,
    # realesrgan-ncnn-vulkan.exe from https://github.com/xinntao/Real-ESRGAN/releases, kept outside the repository.
    [Parameter(Mandatory = $true)] [string] $Upscaler,
    [string] $Output = (Join-Path $PSScriptRoot 'dist')
)

$ErrorActionPreference = 'Stop'
# .NET resolves relative paths against the process folder, not the PowerShell location.
$Sources = (Resolve-Path $Sources).Path
$Upscaler = (Resolve-Path $Upscaler).Path
$Output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$definition = Get-Content (Join-Path $PSScriptRoot 'pack.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$ids = @($definition.skins | ForEach-Object { [int]$_.id })
if (($ids | Sort-Object -Unique).Count -ne $ids.Count) { throw 'Two skins share an id.' }
foreach ($id in $ids) {
    if ($id -lt 3 -or $id -gt 255) { throw "Skin id $id is outside 3 to 255." }
    # A retired id stays reserved, or players with an old pack would see the wrong skin.
    if ($definition.retired -contains $id) { throw "Skin id $id was retired and cannot be reused." }
}

$stage = Join-Path ([System.IO.Path]::GetTempPath()) ("sincroniza-skins-" + [guid]::NewGuid())
$root = Join-Path $stage 'Skins'
New-Item -ItemType Directory -Force $root | Out-Null
$credits = @("Sincroniza Skin Pack $($definition.version)", '', 'Each skin belongs to its author. They were gathered from HKSkins (https://hkskins.art/).',
    'Authors who want a skin removed can ask on the Sincroniza Discord: https://discord.gg/HVKdkHvQ9t', '',
    'Cada skin pertence ao seu autor. Elas foram reunidas a partir do HKSkins (https://hkskins.art/).',
    'Autores que queiram uma skin retirada podem pedir no Discord do Sincroniza: https://discord.gg/HVKdkHvQ9t', '')

try {
    foreach ($skin in $definition.skins) {
        $folder = Join-Path $root $skin.folder
        New-Item -ItemType Directory -Force $folder | Out-Null
        $archive = [System.IO.Compression.ZipFile]::OpenRead((Join-Path $Sources $skin.archive))
        try {
            foreach ($sheet in 'Knight.png', 'Sprint.png') {
                $entry = $archive.GetEntry($skin.path + $sheet)
                if ($null -eq $entry) { throw "$($skin.archive) has no $($skin.path)$sheet." }
                [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $folder $sheet))
            }
        }
        finally { $archive.Dispose() }
        # The menu shows this portrait instead of stretching the small frame of the sheet.
        & py -I (Join-Path $PSScriptRoot 'preview.py') $Upscaler (Join-Path $folder 'Knight.png') (Join-Path $folder 'Preview.png')
        if ($LASTEXITCODE -ne 0) { throw "Could not draw the preview of $($skin.folder)." }
        $manifest = [ordered]@{ id = [int]$skin.id; name = $skin.name; author = $skin.author; source = $skin.source; via = $skin.via }
        if ($skin.family) { $manifest.family = $skin.family; $manifest.familyName = $skin.familyName; $manifest.variant = $skin.variant }
        [System.IO.File]::WriteAllText((Join-Path $folder 'skin.json'), ($manifest | ConvertTo-Json -Depth 4), (New-Object System.Text.UTF8Encoding $false))
        $credits += "$($skin.name.en): $($skin.author) - $($skin.source)"
    }
    [System.IO.File]::WriteAllLines((Join-Path $root 'CREDITS.txt'), $credits, (New-Object System.Text.UTF8Encoding $false))
    [System.IO.File]::WriteAllText((Join-Path $root 'pack.json'), (@{ version = $definition.version } | ConvertTo-Json), (New-Object System.Text.UTF8Encoding $false))

    New-Item -ItemType Directory -Force $Output | Out-Null
    $zip = Join-Path $Output ("Sincroniza-Skins-" + $definition.version + ".zip")
    if (Test-Path $zip) { Remove-Item $zip }
    # Entries are added one by one because Windows PowerShell writes backslashes in archive paths otherwise.
    $writer = [System.IO.Compression.ZipFile]::Open($zip, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        # A fixed order and date make the same sources produce the same archive, so its hash can be pinned.
        $files = Get-ChildItem $root -Recurse -File | Sort-Object { $_.FullName.Substring($root.Length + 1).Replace('\', '/') } -CaseSensitive
        foreach ($file in $files) {
            $name = 'Skins/' + $file.FullName.Substring($root.Length + 1).Replace('\', '/')
            $entry = $writer.CreateEntry($name, [System.IO.Compression.CompressionLevel]::Optimal)
            $entry.LastWriteTime = [DateTimeOffset]::new(2026, 1, 1, 0, 0, 0, [TimeSpan]::Zero)
            $target = $entry.Open()
            $source = [System.IO.File]::OpenRead($file.FullName)
            try { $source.CopyTo($target) } finally { $source.Dispose(); $target.Dispose() }
        }
    }
    finally { $writer.Dispose() }
    $hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -Path "$zip.sha256" -Value "$hash  $(Split-Path $zip -Leaf)" -Encoding ascii
    Write-Output "$zip ($($definition.skins.Count) skins, SHA-256 $hash)"
}
finally { Remove-Item -Recurse -Force $stage }
