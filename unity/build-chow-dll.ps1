# Builds Chow for .NET Standard 2.0 and copies it into the Unity package's Plugins folder.
# Run this after changing anything under src/Chow, then let Unity reimport.
$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repo 'src\Chow\Chow.csproj'
$output = Join-Path $repo 'src\Chow\bin\Release\netstandard2.0'
$plugins = Join-Path $PSScriptRoot 'com.sebastianbathrick.chow\Runtime\Plugins'

dotnet build $project -c Release -p:GeneratePackageOnBuild=false --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Building Chow failed.' }

New-Item -ItemType Directory -Force $plugins | Out-Null

foreach ($file in 'Chow.dll', 'Chow.xml', 'Chow.pdb') {
    $source = Join-Path $output $file
    if (Test-Path $source) { Copy-Item $source $plugins -Force }
}

$version = [System.Reflection.AssemblyName]::GetAssemblyName((Join-Path $plugins 'Chow.dll')).Version
Write-Host "Copied Chow $version to $plugins"
