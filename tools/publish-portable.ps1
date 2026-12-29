param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [string]$Version
)

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $PSCommandPath
$repoRoot = Resolve-Path (Join-Path $scriptDir "..")
$projectPath = Join-Path $repoRoot "src\SoundType.App\SoundType.App.csproj"
$artifactsDir = Join-Path $repoRoot "artifacts"
$publishDir = Join-Path $artifactsDir "publish\SoundType"
$appDir = Join-Path $publishDir "App"
$documentationDir = Join-Path $publishDir "Documentation"
$exePath = Join-Path $publishDir "SoundType.exe"
$zipPath = Join-Path $artifactsDir ("SoundType-{0}-{1}-portable.zip" -f $Runtime, $Configuration)
$checksumPath = Join-Path $artifactsDir ("SoundType-{0}-{1}-portable.sha256" -f $Runtime, $Configuration)
$localDotnet = Join-Path $repoRoot ".tools\dotnet\dotnet.exe"
$versionArguments = @()
if ($Version) {
    $parsedVersion = $null
    if (-not [System.Version]::TryParse($Version, [ref]$parsedVersion)) { throw 'Version must be numeric, for example 1.0.1.' }
    $versionArguments = @("-p:Version=$Version")
}

if (Test-Path -LiteralPath $localDotnet) {
    $dotnet = $localDotnet
} else {
    $dotnetCommand = Get-Command dotnet -ErrorAction SilentlyContinue
    if (-not $dotnetCommand) {
        throw "Could not find .tools\dotnet\dotnet.exe or dotnet on PATH."
    }

    $dotnet = $dotnetCommand.Source
}

$workspacePath = [IO.Path]::GetFullPath($repoRoot.Path).TrimEnd('\')
$publishPath = [IO.Path]::GetFullPath($publishDir)
if (-not $publishPath.StartsWith($workspacePath + '\', [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Publish target must be inside the repository.'
}
if (Test-Path -LiteralPath $publishDir) {
    # A locked launcher can make recursive removal fail after deleting packs.
    # Leave the entire running build intact, including its live sound library.
    if (Get-Process -Name SoundType -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exePath }) {
        throw "SoundType is running from $publishDir. Choose Exit in its tray menu before repackaging."
    }
    Remove-Item -LiteralPath $publishDir -Recurse -Force
}

New-Item -ItemType Directory -Path $appDir -Force | Out-Null
New-Item -ItemType Directory -Path $documentationDir -Force | Out-Null
New-Item -ItemType Directory -Path $artifactsDir -Force | Out-Null

& $dotnet publish $projectPath `
    --configuration $Configuration `
    --runtime $Runtime `
    --self-contained true `
    --output $appDir `
    "-p:PortableLauncherPath=$exePath" `
    -p:PublishSingleFile=false `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    @versionArguments

if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

if (-not (Test-Path -LiteralPath $exePath)) {
    throw "Publish completed, but SoundType.exe was not found at $exePath."
}

# Assets stay easy to find, while all runtime/assembly files stay inside App.
$appAssets = [IO.Path]::GetFullPath((Join-Path $appDir 'Assets'))
$releaseAssets = [IO.Path]::GetFullPath((Join-Path $publishDir 'Assets'))
foreach ($path in @($appAssets, $releaseAssets, (Join-Path $appDir 'SoundType.exe'))) {
    if (-not $path.StartsWith($publishPath + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe publish layout path.' }
}
Move-Item -LiteralPath $appAssets -Destination $releaseAssets
Remove-Item -LiteralPath (Join-Path $appDir 'SoundType.exe') -Force

# Each app build gets a separate runtime folder. Updating never overwrites the
# runtime used by the old executable before the new executable is committed.
$runtimeFolder = 'Runtime-' + (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $appDir 'SoundType.dll')).Hash.Substring(0,12).ToLowerInvariant()
$runtimeDir = [IO.Path]::GetFullPath((Join-Path $appDir $runtimeFolder))
if (-not $runtimeDir.StartsWith($publishPath + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe runtime folder.' }
$runtimeFiles = @(Get-ChildItem -LiteralPath $appDir -Force)
New-Item -ItemType Directory -Path $runtimeDir -Force | Out-Null
foreach ($file in $runtimeFiles) {
    if (-not $file.FullName.StartsWith($publishPath + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe runtime move.' }
    Move-Item -LiteralPath $file.FullName -Destination $runtimeDir
}

$releaseDocs = @(
    @{ Source = Join-Path $repoRoot "docs\PORTABLE_README.md"; Destination = Join-Path $documentationDir "README.md" },
    @{ Source = Join-Path $repoRoot "LICENSE"; Destination = Join-Path $documentationDir "LICENSE" },
    @{ Source = Join-Path $repoRoot "CHANGELOG.md"; Destination = Join-Path $documentationDir "CHANGELOG.md" },
    @{ Source = Join-Path $repoRoot "THIRD_PARTY_NOTICES.md"; Destination = Join-Path $documentationDir "THIRD_PARTY_NOTICES.md" },
    @{ Source = Join-Path $repoRoot "docs\PRIVACY.md"; Destination = Join-Path $documentationDir "PRIVACY.md" },
    @{ Source = Join-Path $repoRoot "docs\PACKAGING.md"; Destination = Join-Path $documentationDir "PACKAGING.md" }
)

foreach ($doc in $releaseDocs) {
    Copy-Item -LiteralPath $doc.Source -Destination $doc.Destination -Force
}

$rootFiles = @(Get-ChildItem -LiteralPath $publishDir -File -Force)
if ($rootFiles.Count -ne 1 -or $rootFiles[0].Name -ne 'SoundType.exe') {
    throw 'Only SoundType.exe may be a file at the release root.'
}

# Compress-Archive locks each input exclusively, so a concurrent preview or sync
# can fail the build. ZipFile allows other readers. Keep the last good archive
# until the replacement has closed successfully.
Add-Type -AssemblyName System.IO.Compression.FileSystem
$stagingZip = Join-Path $artifactsDir ("SoundType-" + [Guid]::NewGuid().ToString("N") + ".tmp")
try {
    [IO.Compression.ZipFile]::CreateFromDirectory($publishPath, $stagingZip)
    Move-Item -LiteralPath $stagingZip -Destination $zipPath -Force
}
finally {
    if (Test-Path -LiteralPath $stagingZip) {
        Remove-Item -LiteralPath $stagingZip -Force
    }
}

$zipHash = Get-FileHash -Algorithm SHA256 -LiteralPath $zipPath
"$($zipHash.Hash.ToLowerInvariant())  $(Split-Path -Leaf $zipPath)" | Set-Content -Path $checksumPath -Encoding ascii

Write-Host "Published SoundType portable output:"
Write-Host "  Folder: $publishDir"
Write-Host "  Zip:    $zipPath"
Write-Host "  SHA256: $checksumPath"
