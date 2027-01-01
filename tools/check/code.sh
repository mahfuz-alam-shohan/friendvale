#!/bin/bash
# Compiles the game's code, the town's builder and the play tests without Unity, in half a minute: against Unity's own reference assemblies from
# nuget (2021.3) and a few stubs for what is newer. It finds typing mistakes before a 25 minute run does. Expected: 0 errors.
# bash tools/check/code.sh <empty work folder>
command -v dotnet >/dev/null || { echo "No dotnet here: nothing was checked"; exit 1; }
here="$(cd "$(dirname "$0")" && pwd)"; C="$here/../../Assets/_Friendvale"; mkdir -p "$1" && cd "$1" || exit 1
cp "$here/check.csproj.txt" check.csproj; for f in "$here"/stubs/*.txt; do b="$(basename "$f" .txt)"; cp "$f" "$b"; done
mkdir -p src/T; cp -r "$C"/Code/{World,Online,Runtime} src/; E="$C/Code/Editor"
cp "$E"/Cars/{CarPictures,PlacePictures}.cs "$E"/Town/*.cs "$E"/Land/*.cs "$E"/Pictures/*.cs "$E"/People/StreetFilm.cs "$E"/Screens/{PretendGame,MapPainter}.cs "$C"/Tests/EditMode/{CarTests,TreeShadowTests,TownsfolkTests}.cs src/T/
mkdir -p play; cp "$C"/Tests/PlayMode/*.cs "$C"/Tests/Online/PlayMode/*.cs "$C"/Tests/Online/UnityCarStateTests.cs play/       # an assembly of its own: it doesn't see what is internal
sed 's#src/\*\*/\*.cs;stub\*.cs#play/*.cs#;s#<PackageReference Include="UnityEngine#<ProjectReference Include="../check.csproj"/>&#' check.csproj > play/play.csproj; sed -i 's#play/\*.cs#*.cs#' play/play.csproj
find src play -name '*.cs' -print0 | xargs -0 sed -i 's/linearVelocity/velocity/g;s/linearDamping/drag/g;s/angularDamping/angularDrag/g;s/PhysicsMaterialCombine/PhysicMaterialCombine/g;s/PhysicsMaterial\b/PhysicMaterial/g;s/FindFirstObjectByType/FindObjectOfType/g;s/FindAnyObjectByType/FindObjectOfType/g;s/FindObjectsByType<\([A-Za-z.]*\)>([^)]*)/FindObjectsOfType<\1>()/g;s/cpuMainThreadFrameTime/cpuFrameTime/g;s/GraphicsFormatUsage/FormatUsage/g;s/canvas.vertexColorAlwaysGammaSpace = true;//'
(dotnet build check.csproj -v q; dotnet build play/play.csproj -v q) 2>&1 | grep error | sed 's/ \[.*//' | sort -u
