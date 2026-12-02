# Builds Calendar Agenda from source and registers it with Windows so that
# Command Palette loads it (for development; most people should install it from the Store). Re-run after changing the code; your settings are kept.
# Requires: .NET 10 SDK, Windows Developer Mode (Settings > System > For developers).

param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\CalendarAgendaForCmdPal')
)

$ErrorActionPreference = 'Stop'
$packageName = 'CalendarAgendaForCmdPal'
$project = Join-Path $PSScriptRoot 'CalendarAgenda\CalendarAgenda.csproj'
$arch = if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'arm64' } else { 'x64' }
$platform = if ($arch -eq 'arm64') { 'ARM64' } else { 'x64' }

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
$dotnet = if ($dotnet) { $dotnet.Source } else { Join-Path $env:ProgramFiles 'dotnet\dotnet.exe' }

# 1. Build a self-contained copy into a staging folder. MSIX packaging and resource
#    indexing are turned off: they need the full Windows SDK, and step 4 builds the
#    package manifest by hand instead.
$staging = Join-Path $env:LOCALAPPDATA 'Temp\calendar-agenda-build\publish'
if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
& $dotnet publish $project -c Release -r "win-$arch" -p:Platform=$platform --self-contained `
    -p:EnableMsixTooling=false -p:EnableCoreMrtTooling=false -p:AppxGeneratePriEnabled=false -o $staging
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

# 2. Stop the running extension and unregister the old copy (keeping its settings).
Get-Process CalendarAgenda -ErrorAction SilentlyContinue | Stop-Process -Force
$existing = Get-AppxPackage -Name $packageName
if ($existing) {
    Remove-AppxPackage -Package $existing.PackageFullName -PreserveApplicationData
}

# 3. Copy into the install folder.
if (Test-Path $InstallDir) { Remove-Item $InstallDir -Recurse -Force }
New-Item -ItemType Directory -Force $InstallDir | Out-Null
Copy-Item (Join-Path $staging '*') $InstallDir -Recurse
New-Item -ItemType Directory -Force (Join-Path $InstallDir 'Public') | Out-Null

# Logos, also under their plain names (this hand-made layout has no resources.pri).
Copy-Item (Join-Path $PSScriptRoot 'CalendarAgenda\Assets') $InstallDir -Recurse -Force
Get-ChildItem (Join-Path $InstallDir 'Assets\*.scale-200.png') | ForEach-Object {
    Copy-Item $_.FullName (Join-Path $_.DirectoryName ($_.Name -replace '\.scale-200', '')) -Force
}

# 4. Turn Package.appxmanifest into the final AppxManifest.xml.
$manifest = Get-Content (Join-Path $PSScriptRoot 'CalendarAgenda\Package.appxmanifest') -Raw
$manifest = $manifest.Replace('$targetnametoken$', 'CalendarAgenda')
$manifest = $manifest.Replace('$targetentrypoint$', 'Windows.FullTrustApplication')
$manifest = $manifest.Replace('<Resource Language="x-generate"/>', '<Resource Language="en-us"/>')
$manifest = $manifest -replace '(<Identity\s[^>]*?)(\s*/>)', "`$1 ProcessorArchitecture=`"$arch`"`$2"
[System.IO.File]::WriteAllText((Join-Path $InstallDir 'AppxManifest.xml'), $manifest, (New-Object System.Text.UTF8Encoding($false)))

# 5. Register the folder as a package (needs Developer Mode).
Add-AppxPackage -Register (Join-Path $InstallDir 'AppxManifest.xml')

# 6. Restart Command Palette. It doesn't drop the old copy of a re-registered extension,
#    so without this each reinstall leaves a dead duplicate entry.
$cmdPal = Get-AppxPackage Microsoft.CommandPalette
if ($cmdPal -and (Get-Process Microsoft.CmdPal.UI -ErrorAction SilentlyContinue)) {
    $appId = (Get-AppxPackageManifest $cmdPal).Package.Applications.Application | Select-Object -First 1 -ExpandProperty Id
    Get-Process Microsoft.CmdPal.UI -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Seconds 2
    Start-Process "shell:AppsFolder\$($cmdPal.PackageFamilyName)!$appId"
    Write-Host 'Restarted Command Palette.'
}

Get-AppxPackage -Name $packageName | Select-Object Name, Version, Architecture, InstallLocation
Write-Host "`nInstalled."
