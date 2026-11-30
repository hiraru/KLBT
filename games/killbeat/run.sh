#!/usr/bin/env bash
# One-click launcher for running the KILLBEAT source project.
# Needs Godot 4.7.2 Mono in PATH (godot-mono or godot) and the .NET 10 SDK.
set -euo pipefail

HERE="$(cd "$(dirname "$0")" && pwd)"
GAME="$HERE/../killbeat"
BIN="$(command -v godot-mono || command -v godot4 || command -v godot || true)"
if [ -z "$BIN" ]; then
  echo "Godot Mono not found in PATH. Install Godot 4.7 .NET and put it on PATH." >&2
  exit 1
fi

# dotnet wants writable home/temp dirs; keep them inside the workspace so the
# game runs even when $HOME is read-only.
mkdir -p "$HERE/home" "$HERE/tmp"
export HOME="$HERE/home"
export XDG_RUNTIME_DIR="$HERE/home"
export TMPDIR="$HERE/tmp"
export NUGET_PACKAGES="$HERE/nuget"
mkdir -p "$NUGET_PACKAGES"

echo "== building C#"
dotnet build "$GAME/KILLBEAT.sln" -v q --nologo >/dev/null

echo "== starting KILLBEAT ($BIN)"
exec "$BIN" --path "$GAME" "$@"
