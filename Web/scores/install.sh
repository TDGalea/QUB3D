#!/bin/sh
# Installs or updates the leaderboard service on the server (ocv). Run from the repo on the Mac:
#   Web/scores/install.sh
# The signing key is ~/Keys/qub3d-scores.key here (made once, kept out of the repo); the game
# builds read the same file.
set -e
cd "$(dirname "$0")"
KEY="$HOME/Keys/qub3d-scores.key"
[ -f "$KEY" ] || { echo "No $KEY" >&2; exit 1; }
scp -q qub3d_scores.py qub3d-scores.service qub3d-scores ../../Assets/Resources/BlockedNames.txt ocv:/tmp/
scp -q "$KEY" ocv:/tmp/qub3d-scores.key
ssh ocv 'set -e
id qub3d-scores >/dev/null 2>&1 || sudo useradd --system --no-create-home --shell /usr/sbin/nologin qub3d-scores
sudo install -d -o root -g root -m 755 /opt/qub3d-scores
sudo install -o root -g root -m 644 /tmp/qub3d_scores.py /tmp/BlockedNames.txt /opt/qub3d-scores/
sudo install -o root -g root -m 755 /tmp/qub3d-scores /usr/local/bin/qub3d-scores
sudo install -o root -g root -m 644 /tmp/qub3d-scores.service /etc/systemd/system/
sudo install -d -o root -g qub3d-scores -m 750 /etc/qub3d-scores
sudo install -o root -g qub3d-scores -m 640 /tmp/qub3d-scores.key /etc/qub3d-scores/key
sudo install -d -o qub3d-scores -g qub3d-scores -m 750 /var/lib/qub3d-scores
rm -f /tmp/qub3d_scores.py /tmp/BlockedNames.txt /tmp/qub3d-scores /tmp/qub3d-scores.service /tmp/qub3d-scores.key
sudo systemctl daemon-reload
sudo systemctl enable --now qub3d-scores >/dev/null 2>&1
sudo systemctl restart qub3d-scores
sleep 1; systemctl is-active qub3d-scores'
