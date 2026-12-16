#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
if [[ "$(uname -s)" != Darwin ]]; then
  echo '请在 macOS 13 或更高版本上构建。' >&2
  exit 1
fi
if ! xcrun -f swiftc >/dev/null 2>&1; then
  echo '请先安装 Xcode 命令行工具。运行 xcode-select --install 后重试。' >&2
  exit 1
fi
export MACOSX_DEPLOYMENT_TARGET=13.0
root="$PWD"
mkdir -p build
work=$(mktemp -d "$root/build/work.XXXXXXXX")
app="$work/Starfolio.app"
resources="$app/Contents/Resources"
mkdir -p "$app/Contents/MacOS" "$resources" "$work/Starfolio.iconset"
cp Info.plist "$app/Contents/Info.plist"
/usr/bin/plutil -lint "$app/Contents/Info.plist"
for role in Pro Plus; do
  cp "../src/$role.png" "../src/$(printf '%sBody' "$role").png" "$resources/"
  cp "../src/HomeArt/$role.png" "$resources/Home$role.png"
done
cp ../src/fonts/Yozai/Yozai-Medium.ttf ../src/fonts/Yozai/OFL.txt "$resources/"
for size in 16 32 128 256 512; do
  sips -z "$size" "$size" ../src/Pro.png --out "$work/Starfolio.iconset/icon_$(printf '%sx%s' "$size" "$size").png" >/dev/null
  sips -z "$((size*2))" "$((size*2))" ../src/Pro.png --out "$work/Starfolio.iconset/icon_$(printf '%sx%s' "$size" "$size")@2x.png" >/dev/null
done
iconutil -c icns "$work/Starfolio.iconset" -o "$resources/Starfolio.icns"
xcrun swiftc -swift-version 5 -parse-as-library Sources/Core.swift Sources/Local.swift Tests/Check.swift -o "$work/check"
"$work/check"
xcrun swiftc -swift-version 5 -parse-as-library -O -whole-module-optimization Sources/*.swift -o "$app/Contents/MacOS/Starfolio"
codesign --force --sign - --identifier app.starfolio.desktop "$app"
codesign --verify --strict "$app"
if [[ -e build/Starfolio.app || -L build/Starfolio.app ]]; then
  mv build/Starfolio.app "$work/Previous.app"
fi
mv "$app" build/Starfolio.app
echo "完成。请打开 macOS/build/Starfolio.app"
