# Makes the files of a UILibrary release in artifacts\UILibrary-<version>: the packages, the source code and their checksums. Publishes nothing.
#   powershell -ExecutionPolicy Bypass -File tools\release.ps1 [-SkipTests]
param([switch]$SkipTests)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
Set-Location $root

function Invoke-Checked([string]$what, [scriptblock]$command) {
    & $command
    if ($LASTEXITCODE -ne 0) { throw "$what failed with code $LASTEXITCODE." }
}

# Some paths in the packages are too long for Remove-Item.
function Remove-Folder([string]$folder) {
    if (Test-Path $folder) { cmd /c rd /s /q "\\?\$folder" }
    if (Test-Path $folder) { throw "$folder cannot be deleted." }
}

# The source code in the release has to be that of the packages.
if (git status --porcelain) { throw 'There are changes that are not committed.' }
$version = "$(([xml](Get-Content 'Directory.Build.props')).Project.PropertyGroup.Version)".Trim()
if (-not (Select-String -Path CHANGELOG.md -Pattern "^## $([regex]::Escape($version))\s*$" -Quiet)) { throw "CHANGELOG.md says nothing about $version." }
$output = Join-Path $root "artifacts\UILibrary-$version"
$work = Join-Path $output 'work'
Remove-Folder $output
New-Item -ItemType Directory -Force $work | Out-Null

if (-not $SkipTests) { Invoke-Checked 'The tests' { dotnet test UILibrary.slnx -c Release --artifacts-path "$work\test" } }

# ContinuousIntegrationBuild keeps the folders of this computer out of the files.
$names = 'UILibrary.Data', 'UILibrary.Wpf', 'UILibrary.Pdf'
foreach ($name in $names) {
    Invoke-Checked "Packing $name" { dotnet pack "src\$name" -c Release -p:ContinuousIntegrationBuild=true --artifacts-path "$work\pack" -o $output -v q }
}

# Try the packages in a new app that knows nothing of this folder. Its own package folder keeps an older try with the same number out.
Copy-Item tools\PackageTrial "$work\trial" -Recurse
foreach ($file in 'Directory.Build.props', 'Directory.Build.targets') { Set-Content "$work\trial\$file" '<Project />' }
Set-Content "$work\trial\nuget.config" @"
<configuration>
  <packageSources>
    <clear />
    <add key="release" value="$output" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <clear />
    <packageSource key="release"><package pattern="UILibrary.*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
"@
Invoke-Checked 'Building an app with the packages' { dotnet build "$work\trial\PackageTrial.csproj" -c Release "-p:LibraryVersion=$version" "-p:RestorePackagesPath=$work\packages" -o "$work\app" -v q }
$pictures = Join-Path $output 'trial-pictures'
New-Item -ItemType Directory $pictures | Out-Null
$app = Start-Process "$work\app\PackageTrial.exe" -ArgumentList "`"$pictures`"" -PassThru
$null = $app.Handle
if (-not $app.WaitForExit(90000)) { $app.Kill(); throw 'The app with the packages did not end.' }
if ($app.ExitCode -ne 0 -or -not (Get-ChildItem $pictures -Filter *.png)) { throw "The app with the packages does not work: see $pictures." }

$source = "UILibrary-$version-source"
Invoke-Checked 'The source code' { git archive --format=zip "--prefix=$source/" -o "$output\$source.zip" HEAD }
Remove-Folder $work
$files = Get-ChildItem $output -File | Sort-Object Name
$sums = foreach ($file in $files) { "$((Get-FileHash $file.FullName -Algorithm SHA256).Hash.ToLower())  $($file.Name)" }
# With plain line ends: sha256sum takes others for a part of the name.
[IO.File]::WriteAllText((Join-Path $output 'SHA256SUMS.txt'), ($sums -join "`n") + "`n")
$files | Select-Object Name, @{ n = 'MB'; e = { [Math]::Round($_.Length / 1MB, 1) } } | Format-Table -AutoSize
