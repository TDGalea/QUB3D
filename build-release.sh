#!/bin/sh
# Builds a release APK signed with your own key. The key and its password live outside the repo:
#   ~/Keys/qub3d-release.keystore   (alias "qub3d")
#   ~/Keys/qub3d-release.pass
# Back both up. Every future release must be signed with this same key, or Android
# refuses to install it over the previous version.
# Override the locations with QUB3D_KEYSTORE / QUB3D_KEYSTORE_PASS_FILE.
set -e
cd "$(dirname "$0")"
QUB3D_KEYSTORE="${QUB3D_KEYSTORE:-$HOME/Keys/qub3d-release.keystore}"
PASS_FILE="${QUB3D_KEYSTORE_PASS_FILE:-$HOME/Keys/qub3d-release.pass}"
[ -f "$QUB3D_KEYSTORE" ] || { echo "No keystore at $QUB3D_KEYSTORE" >&2; exit 1; }
[ -f "$PASS_FILE" ] || { echo "No password file at $PASS_FILE" >&2; exit 1; }
QUB3D_KEYSTORE_PASS="$(cat "$PASS_FILE")"
export QUB3D_KEYSTORE QUB3D_KEYSTORE_PASS
OUT="Builds/QUB3D-release.apk"
"$HOME/.unity/bin/unity" build --target Android --execute-method QubBuild.BuildAndroid --output "$OUT" --allow-dirty-build
echo "Built $OUT"
