#!/bin/bash
# Builds Synco for Windows from macOS / Linux / WSL. Output: windows/dist/<rid>/Synco.exe
# Usage: ./build.sh [win-x64|win-arm64]   (default: both)
set -euo pipefail
cd "$(dirname "$0")"
RIDS=("${@:-win-x64 win-arm64}")
for rid in ${RIDS[@]}; do
  echo "▸ Publishing $rid"
  dotnet publish Synco.Windows/Synco.Windows.csproj -c Release -r "$rid" --self-contained true \
    -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true \
    -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none \
    -o "dist/$rid" -v q -nologo
  echo "✓ dist/$rid/Synco.exe ($(du -h "dist/$rid/Synco.exe" | cut -f1))"
done
