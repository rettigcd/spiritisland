# Builds, deploys and starts the packaged (MSIX) Windows MAUI app from the command line,
# the way Visual Studio's "Windows Machine" profile does. Windows runs packaged because
# unpackaged apps can't load MauiImage/MauiFont files (https://github.com/dotnet/maui/issues/26441).
#
#   pwsh SpiritIsland.Maui\run-windows.ps1 [-Configuration Release] [-NoLaunch]
#
# Needs Windows Developer Mode (Settings > System > For developers).

param(
	[string]$Configuration = 'Debug',
	[switch]$NoLaunch
)
$ErrorActionPreference = 'Stop'

$tfm = 'net10.0-windows10.0.19041.0'
$project = Join-Path $PSScriptRoot 'SpiritIsland.Maui.csproj'

dotnet build $project -f $tfm -c $Configuration -nologo -v q
if($LASTEXITCODE -ne 0) { throw "Build failed." }

# The build writes a recipe listing every file of the package and where it goes in the layout.
$recipePath = Get-ChildItem (Join-Path $PSScriptRoot "bin\$Configuration\$tfm") -Recurse -Filter '*.build.appxrecipe' |
	Sort-Object LastWriteTime -Descending | Select-Object -First 1
if(-not $recipePath) { throw "No .build.appxrecipe found under bin\$Configuration\$tfm." }
[xml]$recipe = Get-Content $recipePath.FullName
$ns = @{ m = 'http://schemas.microsoft.com/developer/msbuild/2003' }
$layoutDir = (Select-Xml -Xml $recipe -XPath '//m:LayoutDir' -Namespace $ns).Node.InnerText
$packageName = (Select-Xml -Xml $recipe -XPath '//m:PackageIdentityName' -Namespace $ns).Node.InnerText

# Copy changed files into the layout.
$copied = 0
$items = Select-Xml -Xml $recipe -XPath '//m:AppxPackagedFile | //m:AppXManifest' -Namespace $ns
foreach($item in $items) {
	$src = $item.Node.Include
	$dst = Join-Path $layoutDir $item.Node.PackagePath
	$dstItem = Get-Item $dst -ErrorAction SilentlyContinue
	if($dstItem -and $dstItem.LastWriteTimeUtc -ge (Get-Item $src).LastWriteTimeUtc) { continue }
	New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null
	Copy-Item $src $dst -Force
	$copied++
}
Write-Host "Layout: $layoutDir ($copied of $($items.Count) files updated)"

# Register the layout. A registration from another folder (e.g. an old Visual Studio
# deploy of a different target framework) must be removed first; that also deletes
# the app's local data, so it is left to you.
$installed = Get-AppxPackage -Name $packageName
if($installed -and $installed.InstallLocation -ne $layoutDir) {
	throw "$packageName is registered from $($installed.InstallLocation).`nRemove it first: Get-AppxPackage $packageName | Remove-AppxPackage   (this deletes its local app data)"
}
Add-AppxPackage -Register (Join-Path $layoutDir 'AppxManifest.xml') -ForceApplicationShutdown

if(-not $NoLaunch) {
	$familyName = (Get-AppxPackage -Name $packageName).PackageFamilyName
	Start-Process "shell:AppsFolder\$familyName!App"
}
