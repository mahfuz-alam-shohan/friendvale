#!/usr/bin/env bash
# Signs an app bundle with the owner's upload key, if the key is in GitHub's secrets; otherwise says what is missing.
# usage: sign.sh <file.aab> <folder of a JDK's programs>   (UPLOAD_KEY = the key file as base64 text, UPLOAD_PASSWORD = its password)
# The key only ever lies in the runner's own temporary folder and is deleted at the end. Nothing of it is printed.
set -euo pipefail
aab="$1"; jdk="$2"
if [ -z "${UPLOAD_KEY:-}" ] || [ -z "${UPLOAD_PASSWORD:-}" ]; then
  echo "[Friendvale] Store build isn't signed yet: the secrets FRIENDVALE_UPLOAD_KEY and FRIENDVALE_UPLOAD_PASSWORD are not both set."
  mv "$aab" "${aab%.aab}-NOT-SIGNED.aab"
  exit 0
fi
key="$(mktemp)"; trap 'rm -f "$key"' EXIT
printf '%s' "$UPLOAD_KEY" | tr -d ' \r\n' | base64 -d > "$key" || { echo "FRIENDVALE_UPLOAD_KEY is not the text the key maker shows"; exit 1; }
alias="$("$jdk/keytool" -list -keystore "$key" -storepass:env UPLOAD_PASSWORD 2>/dev/null | grep PrivateKeyEntry | head -1 | cut -d, -f1 || true)"
[ -n "$alias" ] || { echo "The key can't be opened: the password doesn't fit, or the key's text isn't whole"; exit 1; }
zip -q -d "$aab" 'META-INF/*.SF' 'META-INF/*.RSA' 'META-INF/*.DSA' 'META-INF/*.EC' 'META-INF/MANIFEST.MF' >/dev/null 2>&1 || true
"$jdk/jarsigner" -keystore "$key" -storetype PKCS12 -storepass:env UPLOAD_PASSWORD -sigalg SHA256withRSA -digestalg SHA-256 "$aab" "$alias" >/dev/null
"$jdk/jarsigner" -verify "$aab" | grep -q "jar verified" || { echo "The signature doesn't hold"; exit 1; }
echo "[Friendvale] Store build signed with the upload key. Its public fingerprint:"
"$jdk/keytool" -printcert -jarfile "$aab" | grep "SHA256:" | head -1
