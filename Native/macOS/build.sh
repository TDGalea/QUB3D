#!/bin/sh
# Builds the QubMac plugin (Apple silicon + Intel) into Assets/Plugins/macOS/QubMac.bundle.
set -e
cd "$(dirname "$0")"
OUT="../../Assets/Plugins/macOS/QubMac.bundle"
mkdir -p "$OUT/Contents/MacOS"
clang -bundle -fobjc-arc -O2 -arch arm64 -arch x86_64 -mmacosx-version-min=11.0 \
      -framework Foundation -framework AppKit -framework GameController -framework CoreHaptics -o "$OUT/Contents/MacOS/QubMac" QubMac.m
cat > "$OUT/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
	<key>CFBundleExecutable</key><string>QubMac</string>
	<key>CFBundleIdentifier</key><string>uk.co.tdgalea.qubmac</string>
	<key>CFBundlePackageType</key><string>BNDL</string>
	<key>CFBundleInfoDictionaryVersion</key><string>6.0</string>
</dict>
</plist>
PLIST
echo "Built $OUT"
