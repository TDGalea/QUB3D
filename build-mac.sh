#!/bin/sh
# Builds the universal (Apple silicon + Intel) Mac app and zips it for release.
set -e
cd "$(dirname "$0")"
OUT="Builds/Mac/QUB3D.app"
rm -rf "$OUT"
"$HOME/.unity/bin/unity" build --target StandaloneOSX --execute-method QubBuild.BuildMac --output "$OUT" --allow-dirty-build
# The unity CLI drops its build record inside the bundle, which would break the signature: keep it beside.
[ -f "$OUT/unity-build.provenance.json" ] && mv "$OUT/unity-build.provenance.json" "Builds/Mac/QUB3D.provenance.json"
codesign --force --deep --sign - "$OUT"          # ad-hoc signature: required to run on Apple silicon
VERSION=$(sed -n 's/.*Version = "\(.*\)";.*/\1/p' Assets/Editor/AppIdentity.cs)
ZIP="Builds/QUB3D-$VERSION-mac.zip"
rm -f "$ZIP"
ditto -c -k --keepParent "$OUT" "$ZIP"
echo "Built $OUT and $ZIP"
