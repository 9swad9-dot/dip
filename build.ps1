param([switch]$SkipTests, [switch]$NoArchive)

$ErrorActionPreference = 'Stop'

$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

$projectRoot = [IO.Path]::GetFullPath($PSScriptRoot)

$releaseDir = [IO.Path]::GetFullPath((Join-Path $projectRoot 'release/KII'))

if (!$releaseDir.StartsWith($projectRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Release path must remain in the project.' }

if (!$SkipTests) {

    & dotnet run --project (Join-Path $projectRoot 'Kii.Tests/Kii.Tests.csproj') -c Release --disable-build-servers -- (Join-Path $projectRoot 'test-results')

    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }

}

# Rename the existing portable folder as a whole so its working data stays together.

$legacyReleaseDir = [IO.Path]::GetFullPath((Join-Path $projectRoot 'release/KiiContour'))

if (!$legacyReleaseDir.StartsWith($projectRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Legacy release path must remain in the project.' }

if ((Test-Path -LiteralPath $legacyReleaseDir) -and !(Test-Path -LiteralPath $releaseDir)) {

    Move-Item -LiteralPath $legacyReleaseDir -Destination $releaseDir

}

# These are obsolete generated host files, never working data or attachments.

foreach ($obsolete in @('Kii.Desktop.exe','Kii.Desktop.dll','Kii.Desktop.pdb','Kii.Desktop.deps.json','Kii.Desktop.runtimeconfig.json')) {

    $obsoletePath = Join-Path $releaseDir $obsolete

    if (Test-Path -LiteralPath $obsoletePath -PathType Leaf) { Remove-Item -LiteralPath $obsoletePath -Force }

}

# Regenerate the native launcher: incremental builds can retain a previous

# AppHostRelativeDotNet value used by an isolated UI preview.

& dotnet build (Join-Path $projectRoot 'Kii.Desktop/Kii.Desktop.csproj') -c Release --no-restore --nologo --disable-build-servers -t:Rebuild -p:AppHostRelativeDotNet=runtime -p:AppHostDotNetSearch=AppRelative

if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

& dotnet publish (Join-Path $projectRoot 'Kii.Desktop/Kii.Desktop.csproj') -c Release --self-contained false --nologo --disable-build-servers -p:AppHostRelativeDotNet=runtime -p:AppHostDotNetSearch=AppRelative -o $releaseDir

if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }

# Bundle a private .NET installation. The published apphost searches only ./runtime.

# This permits offline deployment without changing the machine's installed runtimes.

$dotnetRoot = Split-Path (Get-Command dotnet.exe).Source

$runtimeVersion = '11.0.0'

$paths = @(('host/fxr/' + $runtimeVersion), ('shared/Microsoft.NETCore.App/' + $runtimeVersion), ('shared/Microsoft.WindowsDesktop.App/' + $runtimeVersion))

foreach ($relative in $paths) {

    $source = Join-Path $dotnetRoot $relative

    if (!(Test-Path -LiteralPath $source)) { throw "Required runtime is not installed: $source" }

    $destination = Join-Path $releaseDir ('runtime/' + $relative)

    New-Item -ItemType Directory -Force -Path $destination | Out-Null

    Get-ChildItem -LiteralPath $source | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $destination -Recurse -Force }

}

Set-Content -LiteralPath (Join-Path $releaseDir 'portable.mode') -Value 'Data is stored in ./data. Remove this marker to use LocalAppData.' -Encoding utf8

Copy-Item -LiteralPath (Join-Path $projectRoot 'README.md') -Destination (Join-Path $releaseDir 'README.md') -Force

Copy-Item -LiteralPath (Join-Path $projectRoot 'sources/Паспорт нормативного пакета.md') -Destination (Join-Path $releaseDir 'Паспорт нормативного пакета.md') -Force

Copy-Item -LiteralPath (Join-Path $projectRoot 'sources/catalog-report.json') -Destination (Join-Path $releaseDir 'catalog-report.json') -Force

Copy-Item -LiteralPath (Join-Path $projectRoot 'sources/Оценка соответствия — источники.md') -Destination (Join-Path $releaseDir 'Оценка соответствия — источники.md') -Force

Copy-Item -LiteralPath (Join-Path $projectRoot 'sources/compliance-pack-report.json') -Destination (Join-Path $releaseDir 'compliance-pack-report.json') -Force

Copy-Item -LiteralPath (Join-Path $projectRoot 'sources/automatic-selection-check.json') -Destination (Join-Path $releaseDir 'automatic-selection-check.json') -Force

New-Item -ItemType Directory -Force -Path (Join-Path $releaseDir 'industry360-originals') | Out-Null

foreach ($name in @('360-official.pdf','1237-official.pdf')) {

    Copy-Item -LiteralPath (Join-Path $projectRoot ('sources/raw/industry360/' + $name)) -Destination (Join-Path $releaseDir ('industry360-originals/' + $name)) -Force

}

Copy-Item -LiteralPath (Join-Path $projectRoot 'sources/industry360-sources.json') -Destination (Join-Path $releaseDir 'industry360-sources.json') -Force

Copy-Item -LiteralPath (Join-Path $projectRoot 'sources/raw/industry360/pravo-body-1.html') -Destination (Join-Path $releaseDir 'industry360-originals/pravo-body-1.html') -Force

Copy-Item -LiteralPath (Join-Path $projectRoot 'Kii.Desktop/ReferenceData/industry360.json') -Destination (Join-Path $releaseDir 'industry360-catalog.json') -Force

Copy-Item -LiteralPath (Join-Path $projectRoot 'sources/industry360-catalog-check.json') -Destination (Join-Path $releaseDir 'industry360-catalog-check.json') -Force

Copy-Item -LiteralPath (Join-Path $projectRoot 'sources/industry360-comparison.json') -Destination (Join-Path $releaseDir 'industry360-comparison.json') -Force

Copy-Item -LiteralPath (Join-Path $projectRoot 'sources/information-systems-check.json') -Destination (Join-Path $releaseDir 'information-systems-check.json') -Force

Copy-Item -LiteralPath (Join-Path $projectRoot 'sources/categorization-sources.json') -Destination (Join-Path $releaseDir 'categorization-sources.json') -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'sources/Категорирование — порядок и источники.md') -Destination (Join-Path $releaseDir 'Категорирование — порядок и источники.md') -Force
New-Item -ItemType Directory -Force -Path (Join-Path $releaseDir 'categorization-originals') | Out-Null
foreach ($name in @('1762.html','58-current.html','calendar-2026.html','calendar-2027.html')) {
    Copy-Item -LiteralPath (Join-Path $projectRoot ('sources/raw/categorization/' + $name)) -Destination (Join-Path $releaseDir ('categorization-originals/' + $name)) -Force
}


$compliance = Get-Content -LiteralPath (Join-Path $projectRoot 'Kii.Desktop/ReferenceData/compliance-pack.json') -Raw -Encoding utf8 | ConvertFrom-Json

ConvertTo-Json -InputObject $compliance.Sources -Depth 10 | Set-Content -LiteralPath (Join-Path $releaseDir 'compliance-sources.json') -Encoding utf8

New-Item -ItemType Directory -Force -Path (Join-Path $releaseDir 'compliance-originals') | Out-Null

foreach ($source in $compliance.Sources) {

    Copy-Item -LiteralPath (Join-Path $projectRoot ('sources/raw/compliance/' + $source.File)) -Destination (Join-Path $releaseDir ('compliance-originals/' + $source.File)) -Force

}

New-Item -ItemType Directory -Force -Path (Join-Path $releaseDir 'document-sources') | Out-Null

Get-ChildItem -LiteralPath (Join-Path $projectRoot 'sources/report-templates') -File | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $releaseDir 'document-sources') -Force }

$pack = Get-Content -LiteralPath (Join-Path $projectRoot 'Kii.Desktop/ReferenceData/reference-pack.json') -Raw -Encoding utf8 | ConvertFrom-Json

ConvertTo-Json -InputObject $pack.Sources -Depth 10 | Set-Content -LiteralPath (Join-Path $releaseDir 'reference-sources.json') -Encoding utf8

New-Item -ItemType Directory -Force -Path (Join-Path $releaseDir 'reference-originals') | Out-Null

Copy-Item -LiteralPath (Join-Path $projectRoot 'sources/raw/thrlist.xlsx') -Destination (Join-Path $releaseDir 'reference-originals/thrlist.xlsx') -Force

foreach ($source in $pack.Sources | Where-Object { $_.Id.StartsWith('bdu2-official-') }) {

    $target = Join-Path $releaseDir ('reference-originals/' + $source.File)

    New-Item -ItemType Directory -Force -Path (Split-Path $target) | Out-Null

    Copy-Item -LiteralPath (Join-Path $projectRoot ('sources/raw/' + $source.File)) -Destination $target -Force

}

Copy-Item -LiteralPath (Join-Path $projectRoot 'sources/raw/official-bdu/negatives-api.json') -Destination (Join-Path $releaseDir 'reference-originals/official-bdu/negatives-list.json') -Force

Copy-Item -LiteralPath (Join-Path $projectRoot 'sources/official-bdu-check/Сверка официального БДУ.md') -Destination (Join-Path $releaseDir 'Сверка официального БДУ.md') -Force

Copy-Item -LiteralPath (Join-Path $projectRoot 'sources/official-bdu-check/comparison.json') -Destination (Join-Path $releaseDir 'official-bdu-comparison.json') -Force

Get-ChildItem -LiteralPath $projectRoot -Filter '*.txt' -File | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $releaseDir -Force }

Copy-Item -LiteralPath (Join-Path $projectRoot 'sources/sector-categorization-sources.json') -Destination $releaseDir -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'sources/Отраслевые особенности — порядок и источники.md') -Destination $releaseDir -Force
$sectorOriginals = Join-Path $releaseDir 'sector-originals'
New-Item -ItemType Directory -Force -Path $sectorOriginals | Out-Null
foreach ($sourceFile in Get-ChildItem -LiteralPath (Join-Path $projectRoot 'sources/raw/sector') -File | Where-Object { $_.Extension -eq '.html' -or $_.Name -eq '246-web.txt' }) { Copy-Item -LiteralPath $sourceFile.FullName -Destination $sectorOriginals -Force }

$certificateDir = Join-Path $releaseDir 'certificate-registers'
New-Item -ItemType Directory -Force -Path $certificateDir | Out-Null
foreach ($name in @('fstec-registry.html','fstec-0.dat','fstec-1.dat','fsb-registry.html','fsb-list.doc')) {
    Copy-Item -LiteralPath (Join-Path $projectRoot ('sources/raw/certificate-registers/' + $name)) -Destination $certificateDir -Force
}
Copy-Item -LiteralPath (Join-Path $projectRoot 'sources/fetch-requests-certificate-register-files.json') -Destination (Join-Path $certificateDir 'provenance.json') -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'sources/security-solution-certificate-check.json') -Destination (Join-Path $certificateDir 'check.json') -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'Kii.Desktop/ReferenceData/security-solution-audit.json') -Destination (Join-Path $certificateDir 'catalog.json') -Force

if (!$NoArchive) {

    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

    $archive = Join-Path $projectRoot 'release/KII-Windows-x64.zip'

    $temporaryArchive = $archive + '.' + [Guid]::NewGuid().ToString('N') + '.tmp'

    $zip = [IO.Compression.ZipFile]::Open($temporaryArchive, [IO.Compression.ZipArchiveMode]::Create)

    try {

        foreach ($file in Get-ChildItem -LiteralPath $releaseDir -Recurse -File) {

            $relative = $file.FullName.Substring($releaseDir.Length + 1).Replace('\', '/')

            # Never include a user's working database in the distributable archive.

            if ($relative.StartsWith('data/')) { continue }

            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file.FullName, ('KII/' + $relative), [IO.Compression.CompressionLevel]::Optimal) | Out-Null

        }

    } finally { $zip.Dispose() }

    Move-Item -LiteralPath $temporaryArchive -Destination $archive -Force

    Copy-Item -LiteralPath $archive -Destination (Join-Path $projectRoot 'release/KiiContour-Windows-x64.zip') -Force

}

Write-Output "Ready: $releaseDir/KII.exe"

