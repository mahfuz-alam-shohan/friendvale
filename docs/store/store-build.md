# The store build

The file Google Play takes is an app bundle (`.aab`), not the test APK. It is made by the same check as every other build, on GitHub, for free.

| | Test app | Store build |
|---|---|---|
| File | `friendvale-test-0.1.N.apk` | `friendvale-store-0.1.N.aab` |
| Test buttons, frame timer, speed test | yes | no |
| Signed with | a new random key each run | the owner's upload key, then Google's own key |
| Version number for Android | N | 1000 + N |

## How to make one

Run **Unity check** by hand with "Make the Google Play file" on (`build_store`). Only one run can wait at a time, so look for a running one first.
The run makes the bundle (`StoreBuild.cs`), runs all tests, holds the bundle against Google's rules (`tools/store/check_bundle.py`: Android 16, 64-bit ARM,
16 KB pages, no test build, permissions, download size) and signs it. The file is under Artifacts on the run's page, as `friendvale-google-play-N`, for 30 days.

The owner tries the game on their own phone. A pretend phone on GitHub is no stand-in (**Phone check**, tried on Dec 30, 2026, stopped at the owner's word): Unity 6.7
makes no PC chip code for Android, only Android 15's pretend phone runs the ARM code, and without a graphics chip the game stops there before the menu.

Only the branch's own code is in it. A finished store build says nothing about speed: only a real phone can.

## The upload key: the owner's, made once

Friendvale's key exists since Dec 30, 2026. The owner has it, and their own Claude Code session signs and uploads (branch `claude/awesome-johnson-hem1xx`, pull request 2).
Don't make another. The steps below are only for signing on GitHub instead.

The owner has only a phone, so every step here works in a phone's browser. Write new steps for him the same way.

1. Open https://shell.cloud.google.com in the browser and sign in. It is a free computer in the browser, no card needed. Type:

   ```
   curl -fsSLO https://raw.githubusercontent.com/mahfuz-alam-shohan/friendvale/main/tools/store/make-upload-key.sh
   bash make-upload-key.sh
   cloudshell download friendvale-upload.p12
   cloudshell download friendvale-upload.txt
   ```

   (Until this branch is merged, `store-build` stands in place of `main` in the address.) The script asks for a new password.
2. Keep `friendvale-upload.p12` and the password in a safe place. **Never put them in this repository or in a chat.** It is public.
3. On github.com in the browser (not GitHub's app): the repository's Settings, Secrets and variables, Actions, New repository secret. Two of them:
   - `FRIENDVALE_UPLOAD_KEY`: everything in `friendvale-upload.txt`.
   - `FRIENDVALE_UPLOAD_PASSWORD`: the password.
4. When the key file is safe on the phone, delete the text file there, and clear the browser computer with `rm friendvale-upload.p12 friendvale-upload.txt`.

Without the key the file is named `...-NOT-SIGNED.aab`, and Google won't take it. Once the key is there, nothing has to be built again: run **Unity check** by hand
with the finished run's number in "Only sign" (`sign_run`, the long number in the run's address). It takes about a minute and leaves `friendvale-google-play-signed`.

If the upload key is ever lost or seen by somebody else, Google can swap it, because Google keeps the key that players' phones trust (Play App Signing).

## Putting it on internal testing

`tools/store/publish.py` sends the signed file to Google Play. It needs the key file of the Google service account (`play-key.json`), which the owner keeps
with the upload key in one private zip (`friendvale-play-keys.zip`, made December 30, 2026). Neither may ever be in this repository.

```
python3 tools/store/publish.py play-key.json status
UPLOAD_KEY="$(cat friendvale-upload.txt)" UPLOAD_PASSWORD="..." tools/store/sign.sh friendvale-store-0.1.N.aab /usr/bin
python3 tools/store/publish.py play-key.json friendvale-store-0.1.N.aab --notes "What's new"
```

It only reaches the test tracks; the public release is made by the owner in Play Console. While the app has never been released, Google may take only
a draft: then add `--draft` and finish it in Play Console.

## Google's rules it was held against

Read on Google's own pages, December 30, 2026: new apps must be made for Android 16 (API 36) since August 31, 2026; apps with native code need 64-bit and
16 KB pages; the bundle's main part may be 500 MB, and players are warned above 200 MB on mobile data. From February 15, 2027 Google also sets limits for memory
and for unused Android code (R8 is on in store builds for that).
