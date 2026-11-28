# Builds Synco for Windows on Windows. Output: windows\dist\<rid>\Synco.exe
# Usage: .\build.ps1 [-Rid win-x64]
param([string]$Rid = "win-x64")
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
dotnet publish Synco.Windows\Synco.Windows.csproj -c Release -r $Rid --self-contained true `
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none `
  -o "dist\$Rid" -nologo
Write-Host "Done: dist\$Rid\Synco.exe"
