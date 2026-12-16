#!/bin/bash
# Builds the Mac app and zips it for sharing -> Builds/Dreamscape-mac.zip
P="$(cd "$(dirname "$0")/.." && pwd)"
# SKIP_BUILD=1 packages the app already in Builds/macOS (use it while the Unity editor has the project open)
[ "$SKIP_BUILD" = 1 ] || bash "$P/Tools/build_mac.sh" || exit 1
APP="$P/Builds/macOS/Dreamscape.app"
[ -d "$APP" ] || { echo "PACKAGE_FAILED no app"; exit 1; }
STAGE="$P/Builds/share/Dreamscape"
rm -rf "$P/Builds/share" "$P/Builds/Dreamscape-mac.zip"
mkdir -p "$STAGE"
cp -R "$APP" "$STAGE/"
codesign --force --deep -s - "$STAGE/Dreamscape.app" 2>/dev/null
cat > "$STAGE/How to open.txt" <<'TXT'
DREAMSCAPE

The app is not signed with an Apple developer account, so macOS blocks it the first time.

1. Move the Dreamscape folder out of Downloads if you like, then double-click Dreamscape.
2. macOS says it could not verify the app. Click Done.
3. Open System Settings > Privacy & Security, scroll down to "Dreamscape was blocked", and click Open Anyway.
4. Double-click Dreamscape again and choose Open Anyway.

If that does not work, open Terminal and run (with the path to where you put it):
    xattr -cr ~/Downloads/Dreamscape/Dreamscape.app

CONTROLS
Level 1:  W A S D steer    SHIFT fall faster
Level 2:  A / D move       W jump     S slide     SPACE run faster
ESC pauses. Quit from the pause menu or with Cmd+Q.
TXT
(cd "$P/Builds/share" && ditto -c -k --sequesterRsrc --keepParent Dreamscape "$P/Builds/Dreamscape-mac.zip")
rm -rf "$P/Builds/share"
echo "ARCHS=$(lipo -archs "$APP/Contents/MacOS/Dreamscape")"
echo "ZIP=$(du -h "$P/Builds/Dreamscape-mac.zip" | cut -f1)"
echo PACKAGE_DONE
