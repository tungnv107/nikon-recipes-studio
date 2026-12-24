#requires -Version 7
param(
    [ValidateSet('win-x64', 'osx-arm64', 'osx-x64')][string[]] $Targets = @('win-x64', 'osx-arm64', 'osx-x64'),
    [string] $RcCodesign = 'rcodesign',
    [string] $Vpk,
    [string] $MacSigningIdentity,
    [string] $OutputDirectory
)
$ErrorActionPreference = 'Stop'
if ($MacSigningIdentity -and !$IsMacOS) { throw 'Developer ID signing requires this script to run on macOS.' }
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$project = Join-Path $root 'src/ZfRecipe/ZfRecipe.csproj'
if (!$OutputDirectory) { $OutputDirectory = Join-Path $root 'dist' }
$dist = [IO.Directory]::CreateDirectory($OutputDirectory).FullName
$build = [IO.Directory]::CreateDirectory((Join-Path $root '.build')).FullName
dotnet restore $project --locked-mode
if ($LASTEXITCODE) { throw 'NuGet restore failed.' }
foreach ($rid in $Targets) {
    $stage = [IO.Directory]::CreateDirectory((Join-Path $build ([guid]::NewGuid().ToString('N')))).FullName
    $isMac = $rid.StartsWith('osx')
    $iconName = if ($isMac) { 'app-icon.icns' } else { 'app-icon.ico' }
    $iconPath = Join-Path $root "src/ZfRecipe/Branding/$iconName"
    $appFolder = Join-Path $stage 'Zf Recipe Studio.app/Contents'
    $payload = if ($isMac) { Join-Path $appFolder 'MacOS' } else { Join-Path $stage 'Zf Recipe Studio' }
    $version = ([xml](Get-Content -Raw $project)).Project.PropertyGroup.Version
    $archive = Join-Path $dist "ZfRecipeStudio-$version-$rid.zip"
    $tempZip = Join-Path $stage 'package.tmp'
    try {
        $publishOptions = if ($isMac) { @('-p:PublishSingleFile=true', '-p:EnableSingleFileAnalyzer=false') } else { @() }
        dotnet publish $project -c Release -r $rid --self-contained true --no-restore -o $payload -p:DebugType=None -p:DebugSymbols=false @publishOptions
        if ($LASTEXITCODE) { throw "Publish failed for $rid." }
        if ($isMac) {
            Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Info.plist') -Destination $appFolder
            $resources = [IO.Directory]::CreateDirectory((Join-Path $appFolder 'Resources')).FullName
            Copy-Item -LiteralPath $iconPath -Destination $resources
            Move-Item -LiteralPath (Join-Path $payload 'PresetCredits') -Destination $resources
            Move-Item -LiteralPath (Join-Path $payload 'Native/licenses') -Destination $resources
            Move-Item -LiteralPath (Join-Path $payload 'Native/osx/dcraw_emu') -Destination $payload
            # Only remove empty staging directories. Unexpected new payload files are a packaging error.
            [IO.Directory]::Delete((Join-Path $payload 'Native/osx'))
            [IO.Directory]::Delete((Join-Path $payload 'Native'))
            $bundle = [IO.Path]::GetDirectoryName($appFolder)
            if ($IsMacOS) {
                $identity = if ($MacSigningIdentity) { $MacSigningIdentity } else { '-' }
                $timestamp = if ($MacSigningIdentity) { '--timestamp' } else { '--timestamp=none' }
                foreach ($binary in Get-ChildItem -File -LiteralPath $payload) {
                    chmod 755 $binary.FullName
                    if ($LASTEXITCODE) { throw "chmod failed for $binary." }
                    if ($binary.Name -eq 'ZfRecipe') { continue }
                    codesign --force --sign $identity $timestamp --options runtime $binary.FullName
                    if ($LASTEXITCODE) { throw "Signing failed for $binary." }
                }
                codesign --force --sign $identity $timestamp --options runtime --entitlements (Join-Path $PSScriptRoot 'macos.entitlements') $bundle
                if ($LASTEXITCODE) { throw 'Bundle signing failed.' }
                codesign --verify --deep --strict --verbose=2 $bundle
                if ($LASTEXITCODE) { throw 'Bundle verification failed.' }
            } else {
                & $RcCodesign sign --timestamp-url none $bundle
                if ($LASTEXITCODE) { throw "Ad-hoc signing failed for $rid." }
            }
        }
        if ($Vpk -and (!$isMac -or $IsMacOS)) {
            $releaseDir = Join-Path $dist "updates-$rid"
            $packDir = if ($isMac) { $bundle } else { $payload }
            $entryPoint = if ($isMac) { 'ZfRecipe' } else { 'ZfRecipe.exe' }
            $repeat = Test-Path (Join-Path $releaseDir "ZfRecipeStudio-$version-$rid-full.nupkg")
            $vpkOutput = if ($repeat) { Join-Path $stage 'installer' } else { $releaseDir }
            $prereqs = if ($isMac) { @() } else { @('--framework','vcredist143-x64') }
            & $Vpk pack --packId ZfRecipeStudio --packTitle 'Zf Recipe Studio' --packVersion $version --packDir $packDir --mainExe $entryPoint --icon $iconPath --channel $rid --runtime $rid --outputDir $vpkOutput @prereqs
            if ($LASTEXITCODE) { throw "Velopack failed for $rid." }
            if ($repeat) {
                foreach ($package in Get-ChildItem -File -LiteralPath $vpkOutput) {
                    [IO.File]::Move($package.FullName,(Join-Path $releaseDir $package.Name),$true)
                }
            }
        }
        if ($isMac -and $IsMacOS) {
            ditto -c -k --keepParent $bundle $tempZip
            if ($LASTEXITCODE) { throw 'Mac ZIP creation failed.' }
            [IO.File]::Move($tempZip, $archive, $true)
            Write-Output $archive
            continue
        }
        $files = @(Get-ChildItem -File -Recurse -LiteralPath $stage)
        $zip = [IO.Compression.ZipFile]::Open($tempZip, [IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($file in $files) {
                $name = [IO.Path]::GetRelativePath($stage, $file.FullName).Replace('\', '/')
                $entry = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file.FullName, $name, [IO.Compression.CompressionLevel]::Optimal)
                if ($isMac) {
                    $mode = if ($file.Name -in 'ZfRecipe', 'createdump', 'dcraw_emu' -or $file.Extension -in '.dylib', '.so') { 33261 } else { 33188 }
                    $entry.ExternalAttributes = $mode -shl 16
                }
            }
        } finally { $zip.Dispose() }
        # ZIP extractors on macOS use Unix modes only when the central directory identifies Unix as the creator.
        if ($isMac) {
            $bytes = [IO.File]::ReadAllBytes($tempZip)
            $end = $bytes.Length - 22
            if ([BitConverter]::ToUInt32($bytes, $end) -ne 0x06054b50) { throw 'Unexpected ZIP footer.' }
            $offset = [int][BitConverter]::ToUInt32($bytes, $end + 16)
            for ($i = 0; $i -lt $files.Count; $i++) {
                if ([BitConverter]::ToUInt32($bytes, $offset) -ne 0x02014b50) { throw 'Invalid ZIP directory.' }
                $bytes[$offset + 5] = 3
                $offset += 46 + [BitConverter]::ToUInt16($bytes, $offset + 28) + [BitConverter]::ToUInt16($bytes, $offset + 30) + [BitConverter]::ToUInt16($bytes, $offset + 32)
            }
            [IO.File]::WriteAllBytes($tempZip, $bytes)
        }
        [IO.File]::Move($tempZip, $archive, $true)
        Write-Output $archive
    } finally {
        $actualStage = (Resolve-Path -LiteralPath $stage).Path
        if ([IO.Path]::GetDirectoryName($actualStage) -eq $build -and [IO.Path]::GetFileName($actualStage) -match '^[0-9a-f]{32}$') {
            Remove-Item -LiteralPath $actualStage -Recurse -Force
        }
    }
}
