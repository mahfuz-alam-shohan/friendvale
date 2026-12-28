# Friendvale

A friends' village game for Android, made in Unity 6.7 LTS with the light mobile renderer (URP), built for 2 GB phones.

- Package name: `cc.softora.friendvale`
- Speed budget: [docs/speed-budget.md](docs/speed-budget.md)
- Test scene: `Assets/Scenes/TestPlot.unity`

## Building

Everything runs on GitHub; no PC needed.

- **Unity check** (`.github/workflows/unity-check.yml`) installs Unity, signs in with the repository secrets `UNITY_EMAIL` and `UNITY_PASSWORD`, sets up the project, and draws a picture of the test plot. Its results can be downloaded from the run page.
- It runs only when started by hand (Actions, Unity check, Run workflow), or by a push to `main` whose commit message contains `[unity-check]`. Tick "Also build a test APK" to get an APK to install on a phone.
