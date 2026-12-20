#!/bin/sh
# Key-View by Ionity Global - Linux installer for the portable tar.gz archive.
# Usage:
#   ./install.sh              install system-wide (/opt/keyview + /usr/local/bin/keyview)
#   ./install.sh --user       install for the current user only (~/.local)
#   ./install.sh --uninstall  remove the installed files
set -eu

SRC_DIR=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
MODE="system"
ACTION="install"
for arg in "$@"; do
  case "$arg" in
    --user) MODE="user" ;;
    --system) MODE="system" ;;
    --uninstall) ACTION="uninstall" ;;
    -h|--help)
      echo "Usage: $0 [--user|--system] [--uninstall]"
      exit 0
      ;;
    *) echo "Unknown option: $arg" >&2; exit 2 ;;
  esac
done

if [ "$MODE" = "user" ]; then
  APP_DIR="${XDG_DATA_HOME:-$HOME/.local/share}/keyview"
  BIN_DIR="$HOME/.local/bin"
  ICON_ROOT="${XDG_DATA_HOME:-$HOME/.local/share}/icons/hicolor"
  APPS_DIR="${XDG_DATA_HOME:-$HOME/.local/share}/applications"
  SUDO=""
else
  APP_DIR="/opt/keyview"
  BIN_DIR="/usr/local/bin"
  ICON_ROOT="/usr/local/share/icons/hicolor"
  APPS_DIR="/usr/local/share/applications"
  if [ "$(id -u)" -ne 0 ]; then SUDO="sudo"; else SUDO=""; fi
fi

DESKTOP_ICON_ROOT="$ICON_ROOT"

do_uninstall() {
  echo "Removing Key-View..."
  $SUDO rm -rf "$APP_DIR"
  $SUDO rm -f "$BIN_DIR/keyview"
  $SUDO rm -f "$APPS_DIR/keyview.desktop"
  for size in 16 24 32 48 64 128 256 512 1024; do
    $SUDO rm -f "$ICON_ROOT/${size}x${size}/apps/keyview.png"
  done
  $SUDO rm -f "$ICON_ROOT/scalable/apps/keyview.svg" "$ICON_ROOT/symbolic/apps/keyview-symbolic.svg"
  command -v gtk-update-icon-cache >/dev/null 2>&1 && $SUDO gtk-update-icon-cache -q -t -f "$ICON_ROOT" 2>/dev/null || true
  command -v update-desktop-database >/dev/null 2>&1 && $SUDO update-desktop-database -q "$APPS_DIR" 2>/dev/null || true
  echo "Key-View removed."
}

if [ "$ACTION" = "uninstall" ]; then
  do_uninstall
  exit 0
fi

if [ ! -f "$SRC_DIR/keyview" ]; then
  echo "ERROR: 'keyview' binary not found next to install.sh" >&2
  exit 1
fi

echo "Installing Key-View by Ionity Global..."
$SUDO mkdir -p "$APP_DIR" "$BIN_DIR" "$APPS_DIR"
$SUDO cp -f "$SRC_DIR/keyview" "$APP_DIR/keyview"
$SUDO chmod 755 "$APP_DIR/keyview"
for doc in LICENSE OPEN-SOURCE-CERTIFICATE.md README.md; do
  [ -f "$SRC_DIR/$doc" ] && $SUDO cp -f "$SRC_DIR/$doc" "$APP_DIR/$doc"
done
[ -f "$SRC_DIR/uninstall.sh" ] && $SUDO cp -f "$SRC_DIR/uninstall.sh" "$APP_DIR/uninstall.sh"
[ -f "$SRC_DIR/install.sh" ] && $SUDO cp -f "$SRC_DIR/install.sh" "$APP_DIR/install.sh"

# Launcher command
$SUDO sh -c "printf '#!/bin/sh\nexec \"%s/keyview\" \"\$@\"\n' '$APP_DIR' > '$BIN_DIR/keyview'"
$SUDO chmod 755 "$BIN_DIR/keyview"

# Icon pack (hicolor, every size + scalable + symbolic)
for size in 16 24 32 48 64 128 256 512 1024; do
  src="$SRC_DIR/icons/hicolor/${size}x${size}/apps/keyview.png"
  if [ -f "$src" ]; then
    $SUDO mkdir -p "$ICON_ROOT/${size}x${size}/apps"
    $SUDO cp -f "$src" "$ICON_ROOT/${size}x${size}/apps/keyview.png"
  fi
done
for variant in scalable/apps/keyview.svg symbolic/apps/keyview-symbolic.svg; do
  src="$SRC_DIR/icons/hicolor/$variant"
  if [ -f "$src" ]; then
    $SUDO mkdir -p "$ICON_ROOT/$(dirname "$variant")"
    $SUDO cp -f "$src" "$ICON_ROOT/$variant"
  fi
done

# Desktop entry (rewrite Exec to the installed launcher path)
$SUDO sh -c "sed 's|^Exec=.*|Exec=$BIN_DIR/keyview|; s|^TryExec=.*|TryExec=$BIN_DIR/keyview|' '$SRC_DIR/keyview.desktop' > '$APPS_DIR/keyview.desktop'"
$SUDO chmod 644 "$APPS_DIR/keyview.desktop"

command -v gtk-update-icon-cache >/dev/null 2>&1 && $SUDO gtk-update-icon-cache -q -t -f "$ICON_ROOT" 2>/dev/null || true
command -v update-desktop-database >/dev/null 2>&1 && $SUDO update-desktop-database -q "$APPS_DIR" 2>/dev/null || true

echo ""
echo "Key-View installed."
echo "  Run:      keyview            (or launch Key-View from your applications menu)"
echo "  App dir:  $APP_DIR"
echo "  Icons:    $ICON_ROOT (hicolor: 16-1024 px + scalable + symbolic)"
if [ "$MODE" = "user" ] && ! echo ":$PATH:" | grep -q ":$BIN_DIR:"; then
  echo "  NOTE: $BIN_DIR is not on your PATH - add it to run 'keyview' from a terminal."
fi
