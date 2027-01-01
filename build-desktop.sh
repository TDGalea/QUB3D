#!/bin/sh
# Builds the Windows (x64) and Linux (x64) players and zips each for release.
# Usage: ./build-desktop.sh [windows] [linux]   (both if none given)
set -e
cd "$(dirname "$0")"
VERSION=$(sed -n 's/.*Version = "\(.*\)";.*/\1/p' Assets/Editor/AppIdentity.cs)
TARGETS="${*:-windows linux}"
for t in $TARGETS; do
    case "$t" in
    windows) TARGET=StandaloneWindows64; METHOD=BuildWindows; DIR=Builds/Windows; EXE=QUB3D.exe ;;
    linux)   TARGET=StandaloneLinux64;   METHOD=BuildLinux;   DIR=Builds/Linux;   EXE=QUB3D.x86_64 ;;
    *) echo "Unknown target $t" >&2; exit 1 ;;
    esac
    rm -rf "$DIR"
    "$HOME/.unity/bin/unity" build --target $TARGET --execute-method QubBuild.$METHOD --output "$DIR/$EXE" --allow-dirty-build
    # The unity CLI's build record and the debug symbols aren't for players.
    rm -rf "$DIR"/*provenance.json "$DIR"/*_BurstDebugInformation_DoNotShip "$DIR"/*_BackUpThisFolder_ButDontShipItWithYourGame
    ZIP="Builds/QUB3D-$VERSION-$t.zip"
    rm -f "$ZIP"
    ( cd "$DIR" && zip -qr -X "../../$ZIP" . )
    echo "Built $DIR and $ZIP"
done
