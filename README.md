# Friendvale

A friends' village game for Android, made in Unity 6.7 LTS with the light mobile renderer (URP), built for 2 GB phones.
The rule every choice serves: the best graphics the weakest target phone (NIC-LX2, Mali-G52, 2 GB) can show, at a steady frame rate.

- Package name: `cc.softora.friendvale`
- Speed budget: [docs/speed-budget.md](docs/speed-budget.md)
- Test scene: `Assets/_Friendvale/Scenes/TestPlot.unity`

## Layout

```
Assets/_Friendvale/
  Code/Runtime/   game code          (Friendvale.Runtime assembly)
  Code/Editor/    editor-only tools  (Friendvale.Editor assembly)
  Tests/          EditMode and PlayMode tests
  Scenes/         scenes
  Settings/       render pipeline and quality settings
  Art/            materials, meshes, textures, sound
  Shaders/        Friendvale shaders
docs/             speed budget, plans, test pictures
```

Everything of ours lives under `Assets/_Friendvale`, so store packages and Unity's own folders never mix with it.

## Git

- Big binary files under `Assets/` (textures, models, sound, video, fonts) are stored with **Git LFS** (see `.gitattributes`). GitHub's LFS allowance is limited, so keep raw source files (huge PSDs, unexported Blender scenes) out of the repo and commit only game-ready files.
- Scenes, prefabs and assets are text. To merge them, Unity's merge tool can be set up once per computer:
  `git config merge.unityyamlmerge.driver '"<Unity>/Editor/Data/Tools/UnityYAMLMerge" merge -p %O %B %A %A'`
- Code style: `.editorconfig` (4 spaces, braces on new lines, PascalCase for public members, camelCase for private fields, one class per file, namespace `Friendvale`).

## Building

Everything runs on GitHub; no PC needed.

- **Unity check** (`.github/workflows/unity-check.yml`) installs Unity, signs in with the repository secrets `UNITY_EMAIL` and `UNITY_PASSWORD`, adds any missing packages, sets up the project, and draws pictures of the test plot.
- It runs only when started by hand (Actions, Unity check, Run workflow), or by a push to `main` whose commit message contains `[unity-check]`. Tick "Also build a test APK" to get an APK to install on a phone. Tick "Rebuild" (or put `[rebuild]` in the commit message) to remake the generated project files from scratch.
- After a passing run on `main`, GitHub saves Unity's generated files and the test pictures (`docs/pictures/`) back to `main` by itself.
- Unity's install, its import cache (Library) and the LFS files are kept in GitHub's cache, so later runs skip the long downloads.
