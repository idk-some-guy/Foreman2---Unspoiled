#!/bin/bash
set -euo pipefail

# Publishes Foreman.App self-contained for linux-x64 and linux-arm64, adds the launcher and desktop
# integration files, tars each as Foreman2-<version>-linux-<arch>.tar.gz, then runs verify-linux-package.sh.
# Usage: build-linux.sh [output-dir]  (default: packaging/out, gitignored)

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
OUT_DIR="${1:-$SCRIPT_DIR/../out}"

APP_NAME="Foreman2"
LAUNCHER_NAME="foreman2"
APP_ID="io.idksome.foreman2.unspoilt"

VERSION="$(dotnet msbuild "$REPO_ROOT/src/Foreman.App/Foreman.App.csproj" -getProperty:Version | tail -1 | tr -d '[:space:]')"

mkdir -p "$OUT_DIR"

for ARCH in x64 arm64; do
  STAGE_DIR="$OUT_DIR/$APP_NAME-linux-$ARCH"
  rm -rf "$STAGE_DIR"
  mkdir -p "$STAGE_DIR"

  dotnet publish "$REPO_ROOT/src/Foreman.App/Foreman.App.csproj" \
    -c Release -r "linux-$ARCH" --self-contained true \
    -p:PublishSingleFile=false -o "$STAGE_DIR"

  cat > "$STAGE_DIR/$LAUNCHER_NAME" <<'LAUNCHER'
#!/bin/sh
DIR="$(cd "$(dirname "$0")" && pwd)"
exec "$DIR/Foreman.App" "$@"
LAUNCHER
  chmod +x "$STAGE_DIR/$LAUNCHER_NAME"

  cp "$SCRIPT_DIR/$APP_ID.desktop" "$SCRIPT_DIR/$APP_ID.xml" "$STAGE_DIR/"
  cp "$SCRIPT_DIR/install-desktop-entry.sh" "$STAGE_DIR/"
  chmod +x "$STAGE_DIR/install-desktop-entry.sh"
  mkdir -p "$STAGE_DIR/icons"
  cp "$SCRIPT_DIR"/icons/*.png "$STAGE_DIR/icons/"

  TAR_PATH="$OUT_DIR/$APP_NAME-$VERSION-linux-$ARCH.tar.gz"
  rm -f "$TAR_PATH"
  tar -czf "$TAR_PATH" -C "$OUT_DIR" "$(basename "$STAGE_DIR")"
  echo "built $TAR_PATH (version $VERSION)"
done

"$SCRIPT_DIR/verify-linux-package.sh" "$OUT_DIR" "$VERSION"
