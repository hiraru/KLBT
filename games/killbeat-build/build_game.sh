#!/usr/bin/env bash
# Build a standalone Linux x86_64 release of KILLBEAT.
#
# Needs: Godot 4.7.2 Mono (godot-mono), .NET 10 SDK, and the Mono export
# templates. Godot expects "$HOME/.local/share/godot/export_templates/4.7.2.stable.mono/";
# if that path is read-only, this script uses a writable HOME inside the build dir.
#
#   ./build_game.sh            # build + pack dist/killbeat-linux-x86_64.tar.gz
#   TEMPLATES=/path/to/dir ./build_game.sh   # reuse an installed template dir
set -euo pipefail

HERE="$(cd "$(dirname "$0")" && pwd)"
GAME="$HERE/../killbeat"
BUILD="$HERE"
DIST="$BUILD/dist"
TPL_VER="4.7.2.stable.mono"
URL="https://github.com/godotengine/godot/releases/download/4.7.2-stable/Godot_v4.7.2-stable_mono_export_templates.tpz"

mkdir -p "$BUILD/tmp" "$BUILD/home" "$BUILD/nuget" "$DIST/linux"
export TMPDIR="$BUILD/tmp"
export TMP="$BUILD/tmp"
export DOTNET_CLI_HOME="$BUILD/home"
export NUGET_PACKAGES="$BUILD/nuget"
# dotnet wants a writable XDG_RUNTIME_DIR for its first-run shm lock
export XDG_RUNTIME_DIR="$BUILD/home"

TPL_SRC="${TEMPLATES:-$HOME/.local/share/godot/export_templates/$TPL_VER}"
TPL_DIR="$BUILD/home/.local/share/godot/export_templates/$TPL_VER"

if [ ! -f "$TPL_SRC/linux_release.x86_64" ] && [ ! -f "$TPL_DIR/linux_release.x86_64" ]; then
  if [ ! -f "$BUILD/templates.tpz" ]; then
    echo "== downloading export templates (1.2 GB, one time)"
    curl -L -o "$BUILD/templates.tpz" "$URL"
  fi
  echo "== extracting linux_release.x86_64"
  unzip -o -q "$BUILD/templates.tpz" 'templates/linux_release.x86_64' -d "$BUILD/tmpx"
  mkdir -p "$TPL_DIR"
  cp "$BUILD/tmpx/templates/linux_release.x86_64" "$TPL_DIR/"
  # debug preset reuses the same template for a smoke test
  cp "$TPL_DIR/linux_release.x86_64" "$TPL_DIR/linux_debug.x86_64"
  printf '%s' "$TPL_VER" > "$TPL_DIR/version.txt"
  rm -rf "$BUILD/tmpx"
fi

# Godot exports both the engine binary + PCK and the .NET assemblies; the
# assemblies are published here first so the sandboxed Godot export can reuse them.
echo "== dotnet publish (self-contained .NET runtime)"
dotnet publish "$GAME/KILLBEAT.csproj" -c ExportRelease -r linux-x64 --self-contained true \
  -p:GodotTargetPlatform=linuxbsd -o "$DIST/linux/KILLBEAT" >/dev/null

echo "== godot export"
HOME="$BUILD/home" godot-mono --headless --path "$GAME" \
  --export-release "Linux" "$DIST/linux/KILLBEAT.x86_64"

# The published folder is merged into data_KILLBEAT_linuxbsd_x86_64/ by Godot;
# drop it if it survived as a duplicate.
rm -rf "$DIST/linux/KILLBEAT"

echo "== packing"
tar czf "$DIST/killbeat-linux-x86_64.tar.gz" -C "$DIST" linux

echo
echo "Done: $DIST/killbeat-linux-x86_64.tar.gz"
echo "Run:  tar xzf killbeat-linux-x86_64.tar.gz && ./linux/KILLBEAT.x86_64"
