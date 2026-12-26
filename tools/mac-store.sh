#!/usr/bin/env bash
# Builds the Mac App Store package: build/mac-store/NoMansForest.pkg (spec 2026-12-26-tips-design §6).
#   tools/mac-store.sh --build 11 --version 1.0.2          signed for the store
#   tools/mac-store.sh --build 11 --version 1.0.2 --trial  the same program to run on this Mac: in the sandbox, without the store's signature
#   … --upload                                             sends it to App Store Connect as well (not to review)
# Needs Xcode, Godot's macOS export template, the two Inetor certificates in the keychain and the profile in $PROFILE.
# --upload reads the key from ~/code/appstoreconnect.env (or $ASC_ENV): never from this repo.
set -euo pipefail
cd "$(dirname "$0")/.."
GODOT="${GODOT:-godot-mono}"
PROFILE="${PROFILE:-$HOME/Documents/keystores/nomansforest-mac.provisionprofile}"
VERSION="" BUILD="" TRIAL="" UPLOAD=""
while [ $# -gt 0 ]; do
  case $1 in
    --build) BUILD=$2; shift 2 ;;
    --version) VERSION=$2; shift 2 ;;
    --trial) TRIAL=1; shift ;;
    --upload) UPLOAD=1; shift ;;
    *) echo "unknown option: $1" >&2; exit 2 ;;
  esac
done
[[ "$BUILD" =~ ^[0-9]+$ && -n "$VERSION" ]] || { echo "--build N and --version X.Y.Z are needed" >&2; exit 2; }
[ -n "$TRIAL" ] && UPLOAD=""
OUT=build/mac-store; [ -n "$TRIAL" ] && OUT=build/mac-trial
APP="$OUT/No Man's Forest.app" PL="$OUT/No Man's Forest.app/Contents/Info.plist"
rm -rf "$OUT"; mkdir -p "$OUT"

echo "1/4 Godot export"
dotnet build src/Nmf.Game/Nmf.Game.csproj -c Release -v q -nologo
"$GODOT" --headless --path src/Nmf.Game --import > /dev/null 2>&1 || true
"$GODOT" --headless --path src/Nmf.Game --export-release "macOS store" "../../$APP" > "$OUT/export.txt" 2>&1 || { tail -20 "$OUT/export.txt" >&2; exit 1; }
find "$APP" -name Nmf.Game.dll | grep -q . || { echo "no Nmf.Game.dll in the app" >&2; exit 1; }

echo "2/4 content and tips"
mkdir -p "$APP/Contents/Resources" "$APP/Contents/Frameworks"
cp -R content "$APP/Contents/Resources/content"
cp LICENSE "$APP/Contents/Resources/LICENSE.txt"
for arch in arm64 x86_64; do
  swiftc -O -emit-library -module-name NmfShop -target $arch-apple-macos12.0 src/Nmf.Shop/Shop.swift \
    -o "$OUT/$arch.dylib" -Xlinker -install_name -Xlinker @rpath/libNmfShop.dylib
done
lipo -create "$OUT/arm64.dylib" "$OUT/x86_64.dylib" -output "$APP/Contents/Frameworks/libNmfShop.dylib"
rm "$OUT/arm64.dylib" "$OUT/x86_64.dylib"
# .NET's crash dump tool is a program of its own outside the sandbox, which the store refuses; the game does not need it.
find "$APP" -name createdump -delete
find "$APP" -name .DS_Store -delete

P() { /usr/libexec/PlistBuddy -c "$1" "$PL"; }
P "Set :CFBundleShortVersionString $VERSION"
P "Set :CFBundleVersion $BUILD"
P "Set :NSHumanReadableCopyright © 2026 Tero Rönkkö"
P "Set :LSApplicationCategoryType public.app-category.strategy-games"
P "Delete :LSMinimumSystemVersionByArchitecture" 2> /dev/null || true
P "Delete :LSMinimumSystemVersion" 2> /dev/null || true
P "Add :LSMinimumSystemVersion string 12.0"
P "Add :ITSAppUsesNonExemptEncryption bool false"
P "Set :CFBundleDevelopmentRegion en"
P "Delete :CFBundleLocalizations" 2> /dev/null || true
P "Add :CFBundleLocalizations array"; P "Add :CFBundleLocalizations:0 string en"; P "Add :CFBundleLocalizations:1 string fi"
# The engine's template asks for the camera, the microphone and so on; the game uses none of them.
for key in $(plutil -convert json -o - "$PL" | python3 -c "import json,sys; print(*[k for k in json.load(sys.stdin) if k.endswith('UsageDescription')])"); do P "Delete :$key"; done

echo "3/4 signing"
RIGHTS=src/Nmf.Shop/mac.entitlements ID="Apple Distribution: Inetor oy (TTND84D98U)"
if [ -n "$TRIAL" ]; then
  ID="-"; P "Set :CFBundleIdentifier fi.inetor.nomansforest.trial"
  grep -v 'application-identifier\|team-identifier' src/Nmf.Shop/mac.entitlements > "$OUT/rights.plist"; RIGHTS="$OUT/rights.plist"
else
  cp "$PROFILE" "$APP/Contents/embedded.provisionprofile"
fi
xattr -cr "$APP"
find "$APP" -name '*.dylib' -print0 | xargs -0 codesign -f --timestamp=none -s "$ID" 2> "$OUT/sign.txt"
codesign -f --timestamp=none -s "$ID" --entitlements "$RIGHTS" "$APP" 2>> "$OUT/sign.txt"

echo "4/4 the package"
codesign --verify --strict --deep "$APP"
diff -rq -x .DS_Store content "$APP/Contents/Resources/content"
for file in "$APP"/Contents/MacOS/* "$APP"/Contents/Frameworks/*.dylib; do
  [ "$(lipo -archs "$file" | wc -w)" -eq 2 ] || { echo "not for both processors: $file" >&2; exit 1; }
done
for f in $(sed -n 's/^@_cdecl("\([a-z_]*\)").*/\1/p' src/Nmf.Shop/Shop.swift); do
  nm -gU "$APP/Contents/Frameworks/libNmfShop.dylib" | grep -qw "_$f" || { echo "the shop lacks $f" >&2; exit 1; }
done
if [ -n "$TRIAL" ]; then echo "ready: $APP, version $VERSION ($BUILD), a trial for this Mac"; exit; fi
productbuild --component "$APP" /Applications --sign "3rd Party Mac Developer Installer: Inetor oy (TTND84D98U)" "$OUT/NoMansForest.pkg" > "$OUT/package.txt"
echo "ready: $OUT/NoMansForest.pkg, version $VERSION ($BUILD), $(du -h "$OUT/NoMansForest.pkg" | cut -f1 | tr -d ' ')"

if [ -n "$UPLOAD" ]; then
  set -a; . "${ASC_ENV:-$HOME/code/appstoreconnect.env}"; set +a
  echo "uploading to App Store Connect (some minutes)"
  API_PRIVATE_KEYS_DIR="$(dirname "$ASC_KEY_PATH")" xcrun altool --upload-app --type macos -f "$OUT/NoMansForest.pkg" --apiKey "$ASC_KEY_ID" --apiIssuer "$ASC_ISSUER_ID"
fi
