#!/bin/sh
# Builds the web player into Builds/Web and zips it as Builds/QUB3D-<version>-web.zip.
# Serve it with Web/nginx-qub3d.conf (the .gz files need their Content-Encoding header).
# ./build-web.sh deploy  also copies it to the server (ssh host ocv, /var/www/qub3d/play).
set -e
cd "$(dirname "$0")"
VERSION=$(sed -n 's/.*Version = "\(.*\)";.*/\1/p' Assets/Editor/AppIdentity.cs)
DIR=Builds/Web
rm -rf "$DIR"
"$HOME/.unity/bin/unity" build --target WebGL --execute-method QubBuild.BuildWeb --output "$DIR" --allow-dirty-build
rm -rf "$DIR"/*provenance.json "$DIR"/*_BurstDebugInformation_DoNotShip "$DIR"/*_BackUpThisFolder_ButDontShipItWithYourGame
ZIP="Builds/QUB3D-$VERSION-web.zip"
rm -f "$ZIP"
( cd "$DIR" && zip -qr -X "../../$ZIP" . )
echo "Built $DIR and $ZIP"
if [ "$1" = deploy ]; then
    rsync -rlpt --delete --exclude .well-known "$DIR/" ocv:/var/www/qub3d/play/
    echo "Deployed to ocv:/var/www/qub3d/play"
fi
