#!/usr/bin/env bash
# Builds the iPhone and iPad app, signed for the App Store: build/iphone/Nmf.ipa (spec 2026-12-25-touch-ui-tips-design §8).
#   tools/iphone.sh --build 6 [--version 1.0]        builds and checks
#   tools/iphone.sh --build 6 --upload               sends it to TestFlight as well
# The version goes up with the build (build 6 is 0.6), so that trial versions can be told apart; --version gives another.
# Needs a Mac with Xcode, Godot's iOS export templates, and the certificate and the profile named in the preset "iPhone".
# --upload reads ASC_KEY_ID, ASC_ISSUER_ID and ASC_KEY_PATH from ~/code/appstoreconnect.env (or $ASC_ENV): never from this repo.
set -euo pipefail
cd "$(dirname "$0")/.."
GODOT="${GODOT:-godot-mono}"
VERSION="" BUILD="" UPLOAD=""
while [ $# -gt 0 ]; do
  case $1 in
    --build) BUILD=$2; shift 2 ;;
    --version) VERSION=$2; shift 2 ;;
    --upload) UPLOAD=1; shift ;;
    *) echo "unknown option: $1" >&2; exit 2 ;;
  esac
done
[[ "$BUILD" =~ ^[0-9]+$ ]] || { echo "--build N is needed: a number larger than that of any build sent before" >&2; exit 2; }
VERSION="${VERSION:-0.$BUILD}"
OUT=build/iphone
APP=$OUT/Nmf.xcarchive/Products/Applications/Nmf.app
rm -rf "$OUT"; mkdir -p "$OUT"

# What only fails on the device: the content and the saves without reflection. A few seconds here, a crash there.
echo "1/5 ahead-of-time check"
LIBS="$(brew --prefix 2>/dev/null || echo /opt/homebrew)/opt"
LIBRARY_PATH="$LIBS/openssl@3/lib:$LIBS/brotli/lib" dotnet publish tools/aot-check -c Release -r osx-arm64 -o build/aot-check -v q -nologo > "$OUT/aot.txt" 2>&1 \
  || { grep -m 10 error "$OUT/aot.txt" >&2; exit 1; }
build/aot-check/AotCheck content

echo "2/5 Godot export"
dotnet build src/Nmf.Game/Nmf.Game.csproj -v q -nologo
"$GODOT" --headless --path src/Nmf.Game --export-release iPhone "../../$OUT/Nmf.ipa" > "$OUT/export.txt" 2>&1 || { tail -20 "$OUT/export.txt" >&2; exit 1; }
# The engine's project asks for the camera, the microphone and the photos; the game uses none of them.
for key in NSCameraUsageDescription NSMicrophoneUsageDescription NSPhotoLibraryUsageDescription; do
  /usr/libexec/PlistBuddy -c "Delete :$key" "$OUT/Nmf/Nmf-Info.plist" 2>/dev/null || true
done
for icon in "$OUT"/Nmf/Images.xcassets/AppIcon.appiconset/*.png; do
  side=$(sips -g pixelWidth "$icon" | awk '/pixelWidth/{print $2}')
  sips -z "$side" "$side" tools/art/icon-1024.png --out "$icon" > /dev/null
done

echo "3/5 archive"
xcodebuild -project "$OUT/Nmf.xcodeproj" -scheme Nmf -configuration Release -destination 'generic/platform=iOS' -archivePath "$OUT/Nmf.xcarchive" \
  MARKETING_VERSION="$VERSION" CURRENT_PROJECT_VERSION="$BUILD" archive > "$OUT/archive.txt" 2>&1 || { grep -m 10 error: "$OUT/archive.txt" >&2; exit 1; }
# Missions, maps, art and sounds lie beside the executable as on the other systems; signing comes after this.
cp -R content "$APP/content"
find "$APP/content" -name .DS_Store -delete

echo "4/5 signing"
option() { sed -n "s|^application/$1=\"\(.*\)\"|\1|p" src/Nmf.Game/export_presets.cfg | tail -1; }
BUNDLE=fi.inetor.nomansforest
cat > "$OUT/options.plist" <<P
<?xml version="1.0" encoding="UTF-8"?><!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>method</key><string>app-store-connect</string><key>destination</key><string>export</string>
<key>teamID</key><string>$(option app_store_team_id)</string>
<key>signingStyle</key><string>manual</string><key>signingCertificate</key><string>$(option code_sign_identity_release)</string>
<key>manageAppVersionAndBuildNumber</key><false/>
<key>provisioningProfiles</key><dict><key>$BUNDLE</key><string>$(option provisioning_profile_specifier_release)</string></dict>
</dict></plist>
P
xcodebuild -exportArchive -archivePath "$OUT/Nmf.xcarchive" -exportOptionsPlist "$OUT/options.plist" -exportPath "$OUT/signed" > "$OUT/sign.txt" 2>&1 \
  || { tail -20 "$OUT/sign.txt" >&2; exit 1; }
mv "$OUT"/signed/*.ipa "$OUT/Nmf.ipa"

echo "5/5 the package"
rm -rf "$OUT/look"; mkdir "$OUT/look"; unzip -q "$OUT/Nmf.ipa" -d "$OUT/look"
IN=$OUT/look/Payload/Nmf.app
codesign --verify --deep --strict "$IN"
diff -rq -x .DS_Store content "$IN/content"
plist() { /usr/libexec/PlistBuddy -c "Print :$1" "$IN/Info.plist"; }
[ "$(plist CFBundleIdentifier)" = "$BUNDLE" ] && [ "$(plist CFBundleVersion)" = "$BUILD" ] && [ "$(plist CFBundleShortVersionString)" = "$VERSION" ] \
  || { echo "the package has another name or number" >&2; exit 1; }
rm -rf "$OUT/look"
echo "ready: $OUT/Nmf.ipa, version $VERSION ($BUILD), $(du -h "$OUT/Nmf.ipa" | cut -f1 | tr -d ' ')"

if [ -n "$UPLOAD" ]; then
  set -a; . "${ASC_ENV:-$HOME/code/appstoreconnect.env}"; set +a
  echo "uploading to App Store Connect (some minutes)"
  API_PRIVATE_KEYS_DIR="$(dirname "$ASC_KEY_PATH")" xcrun altool --upload-app --type ios -f "$OUT/Nmf.ipa" --apiKey "$ASC_KEY_ID" --apiIssuer "$ASC_ISSUER_ID"
fi
