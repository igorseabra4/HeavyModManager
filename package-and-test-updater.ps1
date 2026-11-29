$Version = [DateTime]::UtcNow.ToString('yyyy.MM.dd') + '-beta'
$Zip = Join-Path $PWD "HeavyModManager_v$Version.zip"

dotnet restore .\HeavyModManager.sln
if ($LASTEXITCODE -ne 0) { throw 'Restore failed.' }

dotnet build .\HeavyModManager.sln -c Release --no-restore -m:1 "-p:HMMBuildVersion=$Version"
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

.\.github\scripts\package-release.ps1 `
    -OutputDirectory .\HeavyModManager\bin\Release\net10.0-windows `
    -DestinationZip $Zip

.\.github\scripts\test-update.ps1 -ZipPath $Zip -Version $Version