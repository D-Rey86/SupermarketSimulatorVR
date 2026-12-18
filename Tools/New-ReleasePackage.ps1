[CmdletBinding()]
param(
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string] $Version = '1.0.0',

    [string] $NativeBridgePath,

    [string] $BepInExArchivePath,

    [string] $OutputDirectory
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repositoryRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($NativeBridgePath)) {
    $NativeBridgePath = Join-Path $repositoryRoot 'Builds\SupermarketSimulatorVR.OpenXR.dll'
}
if ([string]::IsNullOrWhiteSpace($BepInExArchivePath)) {
    $BepInExArchivePath = Join-Path $repositoryRoot 'Builds\ThirdPartyCache\BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.785+6abdba4.zip'
}
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $repositoryRoot 'Releases'
}

$nativeBridgePathResolved = [System.IO.Path]::GetFullPath($NativeBridgePath)
$bepInExArchivePathResolved = [System.IO.Path]::GetFullPath($BepInExArchivePath)
$outputDirectoryResolved = [System.IO.Path]::GetFullPath($OutputDirectory)
$managedProject = Join-Path $repositoryRoot 'ModPlugin\SupermarketSimulatorVR\SupermarketSimulatorVR.csproj'
$managedOutput = Join-Path $repositoryRoot 'ModPlugin\SupermarketSimulatorVR\bin\Release\net6.0\SupermarketSimulatorVR.dll'
$loaderPath = Join-Path $repositoryRoot 'NativeOpenXR\ThirdParty\OpenXR\openxr_loader.dll'
$loaderLicensePath = Join-Path $repositoryRoot 'NativeOpenXR\ThirdParty\OpenXR\LICENSE.txt'
$controlsGuidePath = Join-Path $repositoryRoot 'Docs\Supermarket Simulator VR Controls Guide.docx'
$licensePath = Join-Path $repositoryRoot 'LICENSE'
$readmePath = Join-Path $repositoryRoot 'README.md'
$noticesPath = Join-Path $repositoryRoot 'THIRD-PARTY-NOTICES.md'
$changelogPath = Join-Path $repositoryRoot 'CHANGELOG.md'
$bepInExLicensePath = Join-Path $repositoryRoot 'Builds\ThirdPartyCache\BepInEx-source-metadata\LICENSE'
$bepInExArchiveUrl = 'https://builds.bepinex.dev/projects/bepinex_be/785/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.785%2B6abdba4.zip'
$bepInExLicenseUrl = 'https://raw.githubusercontent.com/BepInEx/BepInEx/6abdba47eeebe08552282e7a58ef0f4a9ab60b62/LICENSE'

if (-not (Test-Path -LiteralPath $bepInExArchivePathResolved -PathType Leaf)) {
    New-Item -ItemType Directory -Path (Split-Path -Parent $bepInExArchivePathResolved) -Force | Out-Null
    Invoke-WebRequest -Uri $bepInExArchiveUrl -OutFile $bepInExArchivePathResolved
}
if (-not (Test-Path -LiteralPath $bepInExLicensePath -PathType Leaf)) {
    New-Item -ItemType Directory -Path (Split-Path -Parent $bepInExLicensePath) -Force | Out-Null
    Invoke-WebRequest -Uri $bepInExLicenseUrl -OutFile $bepInExLicensePath
}

$requiredFiles = @(
    $nativeBridgePathResolved,
    $bepInExArchivePathResolved,
    $bepInExLicensePath,
    $loaderPath,
    $loaderLicensePath,
    $controlsGuidePath,
    $licensePath,
    $readmePath,
    $noticesPath,
    $changelogPath
)
foreach ($requiredFile in $requiredFiles) {
    if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
        throw "Required release input is missing: $requiredFile"
    }
}

$pluginVersionMatch = Select-String -LiteralPath (Join-Path $repositoryRoot 'ModPlugin\SupermarketSimulatorVR\Plugin.cs') -Pattern 'PluginVersion\s*=\s*"([^"]+)"'
if ($null -eq $pluginVersionMatch -or $pluginVersionMatch.Matches[0].Groups[1].Value -ne $Version) {
    throw "Plugin.cs does not declare release version $Version."
}

[xml] $managedProjectXml = Get-Content -LiteralPath $managedProject -Raw
$projectVersion = [string]$managedProjectXml.Project.PropertyGroup.Version
if ($projectVersion -ne $Version) {
    throw "The managed project version '$projectVersion' does not match requested version '$Version'."
}

$expectedNativeBridgeHash = 'C87FED9C67FB4ADA160FB86A962F0B36647BC0962891BE7256AF62E937E06797'
$expectedLoaderHash = '66946EA6E9CC2649E299EC412521C5EAFE56C635D05055097FE4DB81E11932DF'
$expectedBepInExArchiveHash = '2A7CBF74D26ABE4765C3E662DB1721B923BAC39849EBFEF2CA5DC7DE7E2D9B7F'
$expectedBepInExLicenseHash = 'F2CECA48AF033D8ADF337A8F9453E633CFAD10A1F8C9FEC2E5AE55A2D8FFE952'
$actualNativeBridgeHash = (Get-FileHash -LiteralPath $nativeBridgePathResolved -Algorithm SHA256).Hash
$actualLoaderHash = (Get-FileHash -LiteralPath $loaderPath -Algorithm SHA256).Hash
$actualBepInExArchiveHash = (Get-FileHash -LiteralPath $bepInExArchivePathResolved -Algorithm SHA256).Hash
$actualBepInExLicenseHash = (Get-FileHash -LiteralPath $bepInExLicensePath -Algorithm SHA256).Hash
if ($actualNativeBridgeHash -ne $expectedNativeBridgeHash) {
    throw "Native bridge is not the headset-tested 0.1.0 binary. Expected $expectedNativeBridgeHash, got $actualNativeBridgeHash."
}
if ($actualLoaderHash -ne $expectedLoaderHash) {
    throw "OpenXR loader hash mismatch. Expected $expectedLoaderHash, got $actualLoaderHash."
}
if ($actualBepInExArchiveHash -ne $expectedBepInExArchiveHash) {
    throw "BepInEx archive hash mismatch. Expected $expectedBepInExArchiveHash, got $actualBepInExArchiveHash."
}
if ($actualBepInExLicenseHash -ne $expectedBepInExLicenseHash) {
    throw "BepInEx license hash mismatch. Expected $expectedBepInExLicenseHash, got $actualBepInExLicenseHash."
}

Push-Location $repositoryRoot
try {
    & dotnet build $managedProject --configuration Release --no-restore
    if ($LASTEXITCODE -ne 0) {
        throw "Managed Release build failed with exit code $LASTEXITCODE."
    }

    & git diff --check
    if ($LASTEXITCODE -ne 0) {
        throw "git diff --check failed with exit code $LASTEXITCODE."
    }
}
finally {
    Pop-Location
}

if (-not (Test-Path -LiteralPath $managedOutput -PathType Leaf)) {
    throw "Managed build output is missing: $managedOutput"
}

$stagingRoot = Join-Path $outputDirectoryResolved "SupermarketSimulatorVR-$Version"
$pluginDirectory = Join-Path $stagingRoot 'BepInEx\plugins\SupermarketSimulatorVR'
$docsDirectory = Join-Path $stagingRoot 'Docs'
$thirdPartyDirectory = Join-Path $stagingRoot 'ThirdPartyLicenses'
$archivePath = Join-Path $outputDirectoryResolved "SupermarketSimulatorVR-$Version.zip"
$archiveHashPath = Join-Path $outputDirectoryResolved "SupermarketSimulatorVR-$Version-SHA256.txt"

$outputRoot = [System.IO.Path]::GetPathRoot($outputDirectoryResolved)
if ($outputDirectoryResolved.TrimEnd('\') -eq $outputRoot.TrimEnd('\')) {
    throw 'OutputDirectory must not be a filesystem root.'
}
if ([System.IO.Path]::GetDirectoryName($stagingRoot) -ne $outputDirectoryResolved.TrimEnd('\')) {
    throw 'The computed staging directory escaped OutputDirectory.'
}

if (Test-Path -LiteralPath $stagingRoot) {
    throw "Staging directory already exists; move or remove it before packaging: $stagingRoot"
}
if (Test-Path -LiteralPath $archivePath) {
    throw "Release archive already exists; move or remove it before packaging: $archivePath"
}
if (Test-Path -LiteralPath $archiveHashPath) {
    throw "Archive checksum already exists; move or remove it before packaging: $archiveHashPath"
}
New-Item -ItemType Directory -Path $stagingRoot -Force | Out-Null
Expand-Archive -LiteralPath $bepInExArchivePathResolved -DestinationPath $stagingRoot
New-Item -ItemType Directory -Path $pluginDirectory,$docsDirectory,$thirdPartyDirectory -Force | Out-Null

$bepInExRequiredFiles = @(
    (Join-Path $stagingRoot 'winhttp.dll'),
    (Join-Path $stagingRoot 'doorstop_config.ini'),
    (Join-Path $stagingRoot 'BepInEx\core\BepInEx.Core.dll'),
    (Join-Path $stagingRoot 'BepInEx\core\BepInEx.Unity.IL2CPP.dll')
)
foreach ($bepInExRequiredFile in $bepInExRequiredFiles) {
    if (-not (Test-Path -LiteralPath $bepInExRequiredFile -PathType Leaf)) {
        throw "The verified BepInEx archive did not stage an expected file: $bepInExRequiredFile"
    }
}

Copy-Item -LiteralPath $managedOutput -Destination $pluginDirectory
Copy-Item -LiteralPath $nativeBridgePathResolved -Destination $pluginDirectory
Copy-Item -LiteralPath $loaderPath -Destination $pluginDirectory
Copy-Item -LiteralPath $controlsGuidePath -Destination $docsDirectory
Copy-Item -LiteralPath $loaderLicensePath -Destination (Join-Path $thirdPartyDirectory 'OpenXR-Loader-Apache-2.0.txt')
Copy-Item -LiteralPath $bepInExLicensePath -Destination (Join-Path $thirdPartyDirectory 'BepInEx-LGPL-2.1.txt')
Copy-Item -LiteralPath $readmePath,$licensePath,$noticesPath,$changelogPath -Destination $stagingRoot

$runtimeFiles = Get-ChildItem -LiteralPath $pluginDirectory -File | Sort-Object Name
if ($runtimeFiles.Count -ne 3) {
    throw 'The staged plugin directory must contain exactly three runtime files.'
}

$hashLines = foreach ($runtimeFile in $runtimeFiles) {
    $hash = (Get-FileHash -LiteralPath $runtimeFile.FullName -Algorithm SHA256).Hash
    "$hash  BepInEx/plugins/SupermarketSimulatorVR/$($runtimeFile.Name)"
}
$hashLines | Set-Content -LiteralPath (Join-Path $stagingRoot 'SHA256SUMS.txt') -Encoding ascii

Compress-Archive -Path (Join-Path $stagingRoot '*') -DestinationPath $archivePath -CompressionLevel Optimal
$archiveHash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash
"$archiveHash  $(Split-Path $archivePath -Leaf)" | Set-Content -LiteralPath $archiveHashPath -Encoding ascii

Write-Output "Created release archive: $archivePath"
Write-Output "Created archive checksum: $archiveHashPath"
Write-Output "Staging directory: $stagingRoot"
Write-Output "Archive SHA-256: $archiveHash"
