param(
	[Parameter(Mandatory = $true)][string]$OutputDirectory,
	[Parameter(Mandatory = $true)][string]$DestinationZip
)

$ErrorActionPreference = 'Stop'
$output = (Resolve-Path -LiteralPath $OutputDirectory).Path
$destination = [IO.Path]::GetFullPath($DestinationZip)
if (Test-Path -LiteralPath $destination) { throw "Package already exists: $destination" }

$stage = Join-Path ([IO.Path]::GetTempPath()) ("HeavyModManager_package_" + [guid]::NewGuid().ToString('N'))
try {
	New-Item -ItemType Directory -Path $stage | Out-Null

	Get-ChildItem -LiteralPath $output -File | ForEach-Object {
		if ($_.Extension -ieq '.pdb' -or $_.Name -ieq 'settings.json') { return }
		Copy-Item -LiteralPath $_.FullName -Destination $stage
	}

	foreach ($name in @('HeavyModManager.exe', 'HeavyModManager.dll', 'HeavyModManager.deps.json', 'HeavyModManager.runtimeconfig.json', 'Updater.exe', 'Updater.dll', 'Updater.deps.json', 'Updater.runtimeconfig.json', 'Octokit.dll')) {
		if (-not (Test-Path -LiteralPath (Join-Path $stage $name) -PathType Leaf)) {
			throw "Required package file is missing: $name"
		}
	}

	Get-ChildItem -LiteralPath $output -Directory | ForEach-Object {
		if ($_.Name -eq 'runtimes') {
			$runtimeStage = Join-Path $stage 'runtimes'
			New-Item -ItemType Directory -Path $runtimeStage | Out-Null
			Get-ChildItem -LiteralPath $_.FullName -File | Copy-Item -Destination $runtimeStage
			Get-ChildItem -LiteralPath $_.FullName -Directory |
				Where-Object { $_.Name -eq 'any' -or $_.Name -match '^win(\d+(\.\d+)*)?(-|$)' } |
				Copy-Item -Destination $runtimeStage -Recurse
		}
		elseif ($_.Name -eq 'Resources' -or
			(Test-Path -LiteralPath (Join-Path $_.FullName 'HeavyModManager.resources.dll') -PathType Leaf)) {
			Copy-Item -LiteralPath $_.FullName -Destination $stage -Recurse
		}
	}
	Get-ChildItem -LiteralPath $stage -Filter '*.pdb' -File -Recurse | Remove-Item
	Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $destination
}
finally {
	if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
