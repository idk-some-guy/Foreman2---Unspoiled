#!/bin/sh
# Installs the desktop entry, MIME type and icons for this extracted tarball under $XDG_DATA_HOME; safe to re-run.
set -eu

APP_ID="io.idksome.foreman2.unspoilt"
DIR="$(cd "$(dirname "$0")" && pwd)"
DATA_HOME="${XDG_DATA_HOME:-$HOME/.local/share}"

mkdir -p "$DATA_HOME/applications" "$DATA_HOME/mime/packages"
INSTALL_DIR="$DIR" awk '
BEGIN {
  d = ENVIRON["INSTALL_DIR"]; q = ""
  for (i = 1; i <= length(d); i++) {
    c = substr(d, i, 1)
    if (c == "\\") q = q "\\\\\\\\"
    else if (c == "\"" || c == "`" || c == "$") q = q "\\\\" c
    else if (c == "%") q = q "%%"
    else q = q c
  }
}
{ i = index($0, "@INSTALL_DIR@"); if (i) $0 = substr($0, 1, i - 1) q substr($0, i + 13); print }
' "$DIR/$APP_ID.desktop" > "$DATA_HOME/applications/$APP_ID.desktop"
cp "$DIR/$APP_ID.xml" "$DATA_HOME/mime/packages/$APP_ID.xml"

for n in 16 32 48 64 128 256 512; do
  mkdir -p "$DATA_HOME/icons/hicolor/${n}x${n}/apps"
  cp "$DIR/icons/$n.png" "$DATA_HOME/icons/hicolor/${n}x${n}/apps/$APP_ID.png"
done

if command -v update-mime-database > /dev/null 2>&1; then update-mime-database "$DATA_HOME/mime"; fi
if command -v update-desktop-database > /dev/null 2>&1; then update-desktop-database "$DATA_HOME/applications"; fi

echo "installed $APP_ID under $DATA_HOME"
