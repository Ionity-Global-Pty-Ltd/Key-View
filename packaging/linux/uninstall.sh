#!/bin/sh
# Key-View by Ionity Global - Linux uninstaller.
# Removes /opt/keyview, /usr/local/bin/keyview, icons and the desktop entry
# (or the per-user copies when run from a --user installation folder).
DIR=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
if [ -f "$DIR/install.sh" ]; then
  exec sh "$DIR/install.sh" --uninstall "$@"
fi
if [ -f /opt/keyview/install.sh ]; then
  exec sh /opt/keyview/install.sh --uninstall "$@"
fi
APPDIR=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
if [ -f "$APPDIR/keyview" ] && [ -f "$APPDIR/install.sh" ]; then
  exec sh "$APPDIR/install.sh" --uninstall "$@"
fi
echo "install.sh not found. Remove /opt/keyview and /usr/local/bin/keyview manually." >&2
exit 1
