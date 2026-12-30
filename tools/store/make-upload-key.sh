#!/usr/bin/env bash
# For the owner: makes Friendvale's upload key in Google Cloud Shell, which works in a phone's browser, or on a computer.
# Nothing is sent anywhere. It leaves two files in the folder it runs in:
#   friendvale-upload.p12   the key itself: keep it with its password in a safe place, never in this repository
#   friendvale-upload.txt   the same key as text, to paste into GitHub's secret FRIENDVALE_UPLOAD_KEY; delete it afterwards
set -euo pipefail
[ ! -e friendvale-upload.p12 ] || { echo "friendvale-upload.p12 is already here. Nothing was changed."; exit 1; }
umask 077
printf 'Choose a password for the key (12 characters or more, nothing shows while you type): '; read -rs one; echo
printf 'The same password again: '; read -rs two; echo
[ "$one" = "$two" ] || { echo "The two don't match. Run it again."; exit 1; }
[ ${#one} -ge 12 ] || { echo "That is too short. Run it again."; exit 1; }
work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT
export FV_PASS="$one"
openssl req -x509 -newkey rsa:4096 -sha256 -days 10950 -nodes -subj "/CN=Friendvale upload" -keyout "$work/k.pem" -out "$work/c.pem" 2>/dev/null
openssl pkcs12 -export -name upload -inkey "$work/k.pem" -in "$work/c.pem" -out friendvale-upload.p12 -passout env:FV_PASS
base64 < friendvale-upload.p12 | tr -d '\n' > friendvale-upload.txt
echo "Done: friendvale-upload.p12 (keep it safe) and friendvale-upload.txt (paste into GitHub, then delete)."
