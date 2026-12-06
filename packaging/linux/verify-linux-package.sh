#!/bin/bash
set -uo pipefail

# Structural checks for the linux-x64 and linux-arm64 tarballs from build-linux.sh; no Linux host needed.
# Usage: verify-linux-package.sh <out-dir> <version>   (exits 1 on any failure; CI requires the validators)

OUT_DIR="${1:?usage: verify-linux-package.sh <out-dir> <version>}"
VERSION="${2:?usage: verify-linux-package.sh <out-dir> <version>}"

FAILURES=0
CHECK=0
fail() { CHECK=$((CHECK + 1)); echo "[$CHECK] FAIL: $1"; FAILURES=$((FAILURES + 1)); }
pass() { CHECK=$((CHECK + 1)); echo "[$CHECK] PASS: $1"; }
need_tool() {
  if command -v "$1" > /dev/null 2>&1; then return 0; fi
  if [ -n "${CI:-}" ]; then fail "$1 is required in CI but not installed"; else echo "skipped: $1 not installed"; fi
  return 1
}

APP_ID="io.idksome.foreman2.unspoilt"
LAUNCHER="foreman2"
EXECUTABLE="Foreman.App"
ICON_SIZES="16 32 48 64 128 256 512"

EXTRACT_DIR="$(mktemp -d)"
trap 'rm -rf "$EXTRACT_DIR"' EXIT

check_arch() {
  local arch="$1" elf_pattern="$2"
  local tar_path="$OUT_DIR/Foreman2-$VERSION-linux-$arch.tar.gz" root="Foreman2-linux-$arch" dest="$EXTRACT_DIR/$arch"
  echo "== linux-$arch"

  if [ ! -f "$tar_path" ]; then fail "$arch tarball missing at $tar_path"; return; fi
  pass "$arch tarball present"
  mkdir -p "$dest"
  if tar -xzf "$tar_path" -C "$dest" 2> /dev/null; then pass "$arch tarball extracts cleanly"; else fail "$arch tarball failed to extract"; return; fi
  local stage="$dest/$root"

  [ -f "$stage/$EXECUTABLE" ] && pass "$arch holds $EXECUTABLE" || fail "$arch is missing $EXECUTABLE"
  [ -x "$stage/$LAUNCHER" ] && pass "$arch holds an executable $LAUNCHER launcher" || fail "$arch launcher missing or not executable"
  grep -q "exec \"\$DIR/$EXECUTABLE\"" "$stage/$LAUNCHER" 2> /dev/null && pass "$arch launcher execs $EXECUTABLE" || fail "$arch launcher does not exec $EXECUTABLE"

  local f
  for f in "$stage/$EXECUTABLE" "$stage/highs.so"; do
    if file "$f" 2> /dev/null | grep -q "$elf_pattern"; then pass "$arch $(basename "$f") is $elf_pattern"; else fail "$arch $(basename "$f") is not $elf_pattern ($(file "$f" 2>&1))"; fi
  done

  local d
  for d in Graphics Presets Mods; do
    [ -d "$stage/$d" ] && pass "$arch $d/ present" || fail "$arch $d/ missing"
  done
  [ -f "$stage/baseCustom.json" ] && pass "$arch baseCustom.json present" || fail "$arch baseCustom.json missing"
  local mod
  for mod in foremanexport_2.0.0 foremansavereader_2.0.0 foremanexport_2.1.0 foremansavereader_2.1.0; do
    [ -f "$stage/Mods/$mod/info.json" ] && pass "$arch Mods/$mod/info.json present" || fail "$arch Mods/$mod/info.json missing"
  done

  for f in "$APP_ID.desktop" "$APP_ID.xml" install-desktop-entry.sh; do
    [ -f "$stage/$f" ] && pass "$arch holds $f" || fail "$arch is missing $f"
  done
  [ -x "$stage/install-desktop-entry.sh" ] && pass "$arch install-desktop-entry.sh is executable" || fail "$arch install-desktop-entry.sh is not executable"
  local n
  for n in $ICON_SIZES; do
    [ -f "$stage/icons/$n.png" ] && pass "$arch icons/$n.png present" || fail "$arch icons/$n.png missing"
  done

  if need_tool xmllint; then
    if xmllint --noout "$stage/$APP_ID.xml" 2> /dev/null; then pass "$arch MIME XML parses"; else fail "$arch MIME XML does not parse"; fi
  fi

  local home="$EXTRACT_DIR/home-$arch" share
  mkdir -p "$home"
  share="$home/.local/share"
  if [ -f "$stage/install-desktop-entry.sh" ] && env -u XDG_DATA_HOME HOME="$home" "$stage/install-desktop-entry.sh" > "$EXTRACT_DIR/install-$arch.log" 2>&1; then
    pass "$arch install-desktop-entry.sh runs"
  else
    fail "$arch install-desktop-entry.sh failed"
  fi
  [ -f "$share/applications/$APP_ID.desktop" ] && pass "$arch desktop entry installed" || fail "$arch desktop entry not installed"
  [ -f "$share/mime/packages/$APP_ID.xml" ] && pass "$arch MIME XML installed" || fail "$arch MIME XML not installed"
  for n in $ICON_SIZES; do
    [ -f "$share/icons/hicolor/${n}x${n}/apps/$APP_ID.png" ] && pass "$arch ${n}x${n} icon installed" || fail "$arch ${n}x${n} icon not installed"
  done
  grep -qxF "Exec=\"$stage/$LAUNCHER\" %F" "$share/applications/$APP_ID.desktop" 2> /dev/null && pass "$arch installed Exec points at the launcher" || fail "$arch installed Exec does not point at the launcher"
  if env -u XDG_DATA_HOME HOME="$home" "$stage/install-desktop-entry.sh" > /dev/null 2>&1; then pass "$arch install-desktop-entry.sh is re-runnable"; else fail "$arch install-desktop-entry.sh failed on a second run"; fi

  local spaced="$EXTRACT_DIR/with space/$arch" spaced_share
  spaced_share="$spaced/data home"
  mkdir -p "$spaced"
  cp -R "$stage" "$spaced/app dir"
  if XDG_DATA_HOME="$spaced_share" "$spaced/app dir/install-desktop-entry.sh" > /dev/null 2>&1 \
    && grep -qxF "Exec=\"$spaced/app dir/$LAUNCHER\" %F" "$spaced_share/applications/$APP_ID.desktop"; then
    pass "$arch installs with spaces in the install and data paths"
  else
    fail "$arch install with spaces in the install and data paths failed"
  fi

  if need_tool desktop-file-validate; then
    if [ -f "$spaced_share/applications/$APP_ID.desktop" ] && desktop-file-validate "$spaced_share/applications/$APP_ID.desktop"; then pass "$arch spaced desktop entry validates"; else fail "$arch spaced desktop entry fails desktop-file-validate"; fi
    if [ -f "$share/applications/$APP_ID.desktop" ] && desktop-file-validate "$share/applications/$APP_ID.desktop"; then pass "$arch desktop entry validates"; else fail "$arch desktop entry fails desktop-file-validate"; fi
  fi
}

check_arch x64 "ELF 64-bit LSB.*x86-64"
check_arch arm64 "ELF 64-bit LSB.*ARM aarch64"

echo "----"
if [ "$FAILURES" -eq 0 ]; then
  echo "all checks passed"
  exit 0
else
  echo "$FAILURES check(s) failed"
  exit 1
fi
