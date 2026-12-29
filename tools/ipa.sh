#!/bin/bash
# On a Mac: builds build/OmnigraveNext-VERSION.BUILD.ipa without a signature. Sideloadly signs it on the way to the device.
# tools/ipa.sh BUILD
set -euo pipefail
cd "$(dirname "$0")/.."
number=${1:-1} base=https://github.com/godotengine/godot/releases/download/4.8-stable
get() { # NAME SHA512
  curl -fsSL --retry 3 -o "build/get/$1" "$base/$1"
  echo "$2  build/get/$1" | shasum -a 512 -c -
}
mkdir -p build/get build/ios
get Godot_v4.8-stable_mono_macos.arm64.zip bc0f45b37ae5ba971d2d679f6094801ed7dce044e8fe83d09079fc2d4ab5b0263a22b642e5a55c57ba5922b18028d0e52f60c13b9355bbcd8de11cf65961ef11 &
one=$!
get Godot_v4.8-stable_mono_export_templates.tpz 50110c0834c8a5bd183aba85842d6836798084f22f25874d8289f2a4605e2192b732aba35d9298deb46314765f36f8461526fa655f0660fc58495535b130992c &
two=$!
wait $one; wait $two
unzip -q build/get/Godot_v4.8-stable_mono_macos.arm64.zip -d build/get/godot
templates="$HOME/Library/Application Support/Godot/export_templates/4.8.stable.mono"
mkdir -p "$templates"
unzip -q -o -j build/get/Godot_v4.8-stable_mono_export_templates.tpz templates/ios.zip templates/version.txt -d "$templates"
rm build/get/*.zip build/get/*.tpz
godot=$(find build/get/godot -path '*/Contents/MacOS/Godot' | head -1)

sed -i '' "s|application/version=\"1\"|application/version=\"$number\"|" export_presets.cfg
sed -i '' "s|config/version=\"\(.*\)\"|config/version=\"\1.$number\"|" project.godot
"$godot" --headless --path . --import
dotnet build -v q 2>&1 | tail -3
tools/looks.sh "$godot"
# With a window: only then the export makes the shaders ready for the device.
"$godot" --path . --rendering-method mobile --rendering-driver metal --audio-driver Dummy --export-release iOS build/ios/OmnigraveNext.ipa > build/export.txt 2>&1 &
export=$!
# Each shader goes through Apple's compiler, which takes long; how far it is, every five minutes.
(for i in $(seq 12); do sleep 300; kill -0 $export 2>/dev/null || exit 0; date; grep -c '\.metal:' build/export.txt || true; du -sh .godot/exported 2>/dev/null || true; done; kill $export 2>/dev/null) &
wait $export || true
grep -c "Baking\|\.metal:" build/export.txt || true
grep -v "Baking\.\.\.\|savepack\|Storing" build/export.txt | tail -20
find .godot/exported -name '*.cache' | wc -l
test -d build/ios/OmnigraveNext.xcodeproj || "$godot" --headless --path . --export-release iOS build/ios/OmnigraveNext.ipa
test -d build/ios/OmnigraveNext.xcodeproj

xcodebuild -project build/ios/OmnigraveNext.xcodeproj -scheme OmnigraveNext -configuration Release -sdk iphoneos \
  -destination 'generic/platform=iOS' -derivedDataPath build/data -quiet CODE_SIGNING_ALLOWED=NO build
app=$(find build/data/Build/Products/Release-iphoneos -maxdepth 1 -name '*.app')
version=$(/usr/libexec/PlistBuddy -c 'Print CFBundleShortVersionString' "$app/Info.plist")
rm -rf build/Payload && mkdir build/Payload && cp -R "$app" build/Payload/
(cd build && zip -qry "OmnigraveNext-$version.$number.ipa" Payload)
ls -l build/*.ipa; find "$app" | head -60; plutil -p "$app/Info.plist"
