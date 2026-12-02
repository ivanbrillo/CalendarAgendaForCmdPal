# Builds Calendar Agenda as MSIX packages (one per architecture) and, optionally, an .msixbundle.
#
#   .\build-msix.ps1                                   # x64 + arm64 + bundle, unsigned (for the Store)
#   .\build-msix.ps1 -Platforms x64 -NoBundle          # quick local check
#   .\build-msix.ps1 -IdentityName 12345Me.CalendarAgenda -Publisher 'CN=ABCD-...' -PublisherDisplayName 'Me'
#   .\build-msix.ps1 -CertificatePath cert.pfx -CertificatePassword ...   # signed, for sideloading/WinGet
#
# The Microsoft Store signs packages itself, so Store uploads can stay unsigned. The identity values
# must match the ones Partner Center shows for the app (Product management > Product identity).
#
# Requires the .NET 10 SDK. The packaging tools (makeappx, makepri, signtool) come from Microsoft's
# Microsoft.Windows.SDK.BuildTools NuGet package, so the full Windows SDK isn't needed.

param(
    [string]$Version,
    [ValidateSet('x64', 'arm64')][string[]]$Platforms = @('x64', 'arm64'),
    [switch]$NoBundle,
    [string]$IdentityName,
    [string]$Publisher,
    [string]$PublisherDisplayName,
    [string]$CertificatePath,
    [string]$CertificatePassword,
    [string]$OutDir = (Join-Path $PSScriptRoot 'artifacts')
)

$ErrorActionPreference = 'Stop'
$projectDir = Join-Path $PSScriptRoot 'CalendarAgenda'
$project = Join-Path $projectDir 'CalendarAgenda.csproj'
$work = Join-Path ([IO.Path]::GetTempPath()) 'calendar-agenda-msix'

$manifestTemplate = Get-Content (Join-Path $projectDir 'Package.appxmanifest') -Raw
if (-not $Version) {
    $Version = [regex]::Match($manifestTemplate, '<Identity[^>]*\sVersion="([^"]+)"').Groups[1].Value
}
if ($Version -notmatch '^\d+\.\d+\.\d+(\.0)?$') { throw "Version must look like 1.2.3 or 1.2.3.0 (the Store needs the last part to be 0): $Version" }
if ($Version -match '^\d+\.\d+\.\d+$') { $Version += '.0' }

# --- Packaging tools -----------------------------------------------------------------------------
function Get-SdkTool([string]$name) {
    $packages = Get-Content (Join-Path $PSScriptRoot 'Directory.Packages.props') -Raw
    $toolsVersion = [regex]::Match($packages, 'Include="Microsoft\.Windows\.SDK\.BuildTools" Version="([^"]+)"').Groups[1].Value
    $cache = Join-Path ([IO.Path]::GetTempPath()) "sdk-buildtools-$toolsVersion"
    if (-not (Test-Path (Join-Path $cache 'bin'))) {
        Write-Host "Downloading Microsoft.Windows.SDK.BuildTools $toolsVersion from nuget.org..."
        $zip = "$cache.zip"
        $url = "https://api.nuget.org/v3-flatcontainer/microsoft.windows.sdk.buildtools/$toolsVersion/microsoft.windows.sdk.buildtools.$toolsVersion.nupkg"
        Invoke-WebRequest $url -OutFile $zip -UseBasicParsing
        Expand-Archive $zip $cache -Force
        Remove-Item $zip
    }
    $hostArch = if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'arm64' } else { 'x64' }
    $tool = Get-ChildItem (Join-Path $cache 'bin') -Recurse -Filter "$name.exe" |
        Where-Object { $_.Directory.Name -eq $hostArch } | Select-Object -First 1
    if (-not $tool) { throw "$name.exe not found in Microsoft.Windows.SDK.BuildTools." }
    return $tool.FullName
}

$makeappx = Get-SdkTool 'makeappx'
$makepri = Get-SdkTool 'makepri'
$signtool = if ($CertificatePath) { Get-SdkTool 'signtool' } else { $null }

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
$dotnet = if ($dotnet) { $dotnet.Source } else { Join-Path $env:ProgramFiles 'dotnet\dotnet.exe' }

function Invoke-Tool([string]$exe, [string[]]$arguments) {
    # Quiet unless something goes wrong.
    $output = & $exe @arguments 2>&1
    if ($LASTEXITCODE -ne 0) {
        $output | Out-Host
        throw "$(Split-Path $exe -Leaf) failed with exit code $LASTEXITCODE."
    }
}

function Invoke-Sign([string]$path) {
    if (-not $signtool) { return }
    $signArgs = @('sign', '/fd', 'SHA256', '/f', $CertificatePath, '/tr', 'http://timestamp.digicert.com', '/td', 'SHA256')
    if ($CertificatePassword) { $signArgs += @('/p', $CertificatePassword) }
    Invoke-Tool $signtool ($signArgs + $path)
}

# --- Build ---------------------------------------------------------------------------------------
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory -Force $OutDir, $work | Out-Null
$packageDir = Join-Path $work 'packages'
New-Item -ItemType Directory -Force $packageDir | Out-Null
$baseName = 'CalendarAgenda'

foreach ($arch in $Platforms) {
    Write-Host "`n=== $arch ===" -ForegroundColor Cyan
    $layout = Join-Path $work "layout-$arch"
    $platform = if ($arch -eq 'arm64') { 'ARM64' } else { 'x64' }

    # 1. Self-contained build. MSIX tooling and resource indexing are done below instead.
    Invoke-Tool $dotnet @('publish', $project, '-c', 'Release', '-r', "win-$arch", "-p:Platform=$platform", '--self-contained',
        '-p:EnableMsixTooling=false', '-p:EnableCoreMrtTooling=false', '-p:AppxGeneratePriEnabled=false', '-o', $layout)

    # 2. Package content: logos and the extension's public folder.
    Copy-Item (Join-Path $projectDir 'Assets') $layout -Recurse -Force
    New-Item -ItemType Directory -Force (Join-Path $layout 'Public') | Out-Null
    Set-Content (Join-Path $layout 'Public\README.txt') 'Calendar Agenda for Command Palette' -Encoding UTF8
    Get-ChildItem (Join-Path $layout '*.pdb') | Remove-Item

    # 3. AppxManifest.xml from Package.appxmanifest.
    $manifest = $manifestTemplate.Replace('$targetnametoken$', $baseName).Replace('$targetentrypoint$', 'Windows.FullTrustApplication')
    $manifest = $manifest.Replace('<Resource Language="x-generate"/>', '<Resource Language="en-us"/>')
    $manifest = [regex]::Replace($manifest, '(<Identity\s[^>]*?\sVersion=")[^"]+(")', "`${1}$Version`${2}")
    $manifest = [regex]::Replace($manifest, '(<Identity\s[^>]*?)(\s*/>)', "`$1 ProcessorArchitecture=`"$arch`"`$2")
    if ($IdentityName) { $manifest = [regex]::Replace($manifest, '(<Identity\s[^>]*?\sName=")[^"]+(")', "`${1}$IdentityName`${2}") }
    if ($Publisher) { $manifest = [regex]::Replace($manifest, '(<Identity\s[^>]*?\sPublisher=")[^"]+(")', "`${1}$Publisher`${2}") }
    if ($PublisherDisplayName) { $manifest = [regex]::Replace($manifest, '<PublisherDisplayName>[^<]*</PublisherDisplayName>', "<PublisherDisplayName>$PublisherDisplayName</PublisherDisplayName>") }
    [IO.File]::WriteAllText((Join-Path $layout 'AppxManifest.xml'), $manifest, (New-Object Text.UTF8Encoding($false)))

    # 4. resources.pri, so Windows picks the right logo size (indexes the logos only).
    $priRoot = Join-Path $work "pri-$arch"
    New-Item -ItemType Directory -Force $priRoot | Out-Null
    Copy-Item (Join-Path $layout 'Assets') $priRoot -Recurse
    Copy-Item (Join-Path $layout 'AppxManifest.xml') $priRoot
    $priConfig = Join-Path $work "priconfig-$arch.xml"
    Invoke-Tool $makepri @('createconfig', '/cf', $priConfig, '/dq', 'en-US', '/pv', '10.0.0', '/o')
    # Keep every logo size in the one resources.pri (no per-scale resource packs).
    $config = [xml](Get-Content $priConfig -Raw)
    $config.SelectNodes('//packaging') | ForEach-Object { [void]$_.ParentNode.RemoveChild($_) }
    $config.Save($priConfig)
    Invoke-Tool $makepri @('new', '/pr', $priRoot, '/cf', $priConfig, '/mn', (Join-Path $priRoot 'AppxManifest.xml'), '/of', (Join-Path $layout 'resources.pri'), '/o')

    # 5. Pack (and sign).
    $msix = Join-Path $packageDir "${baseName}_${Version}_$arch.msix"
    Invoke-Tool $makeappx @('pack', '/d', $layout, '/p', $msix, '/o')
    Invoke-Sign $msix
}

if (-not $NoBundle -and $Platforms.Count -gt 0) {
    $bundle = Join-Path $OutDir "${baseName}_$Version.msixbundle"
    Invoke-Tool $makeappx @('bundle', '/d', $packageDir, '/p', $bundle, '/bv', $Version, '/o')
    Invoke-Sign $bundle
}
Copy-Item (Join-Path $packageDir '*.msix') $OutDir -Force

Write-Host "`nPackages:" -ForegroundColor Green
Get-ChildItem $OutDir -File | Where-Object Name -like "${baseName}_$Version*" |
    Select-Object Name, @{ n = 'MB'; e = { [Math]::Round($_.Length / 1MB, 1) } } | Format-Table -AutoSize | Out-Host
if (-not $CertificatePath) {
    Write-Host 'Unsigned: fine for the Microsoft Store, which signs packages itself.'
}
