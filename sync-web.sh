#!/bin/bash
# Copies the iPhone / iPad web app from the Mac project (its source of truth) into windows/Web,
# which is embedded into Synco.exe. Run after changing ../mac/Web.
set -euo pipefail
cd "$(dirname "$0")"
SRC="${1:-../mac/Web}"
[ -f "$SRC/index.html" ] || { echo "Web app not found at $SRC (clone synco-mac next to synco-windows, or pass its Web path)"; exit 1; }
rm -rf Web && cp -R "$SRC" Web
echo "✓ Web/ updated from $SRC"
