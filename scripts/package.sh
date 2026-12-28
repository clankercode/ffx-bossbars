#!/usr/bin/env bash
# Zips the Release publish folder as a player installs it: one folder to drop into Fahrenheit's mods/ (then add its id
# to mods/loadorder).
#   scripts/package.sh <version>    (run after `dotnet build Xertrov.BossBars.slnx -c Release`)
# Output: artifacts/package/xertrov.bossbars.zip. Refuses a publish folder without its dll, manifest, lang
# file or fonts, or with a manifest of the wrong id.
# The zip name and layout follow Fahrenheit's distribution guide ({MOD_ID}.zip holding {MOD_ID}/).
set -euo pipefail
version=${1:?usage: scripts/package.sh <version>}
root=$(cd "$(dirname "$0")/.." && pwd)
mod=xertrov.bossbars
src="$root/artifacts/deploy/rel/mods/$mod"
out="$root/artifacts/package"
mkdir -p "$out"
stage=$(mktemp -d)
trap 'rm -rf "$stage"' EXIT

for f in "$mod.dll" "$mod.manifest.json" "$mod.deps.json" "$mod.runtimeconfig.json" "$mod.pdb" "lang/Xertrov.BossBars.BossBarsModule/en-US.json" \
         "resources/fonts/Cinzel-Bold.ttf" "resources/fonts/Cinzel-OFL.txt"; do
    [ -f "$src/$f" ] || { echo "package: $src/$f is missing (build -c Release first)" >&2; exit 1; }
done
# the SDK writes the manifest with WriteLinesToFile, which splits on ';': a semicolon in a csproj property breaks it
python3 -I -c 'import json, sys; m = json.load(open(sys.argv[1])); assert m["Id"] == sys.argv[2], m["Id"]' \
    "$src/$mod.manifest.json" "$mod" || { echo "package: $mod.manifest.json is not valid JSON or has the wrong Id" >&2; exit 1; }
zip="$out/$mod.zip"
rm -f "$zip"
cp -a "$src" "$stage/$mod"
find "$stage/$mod" -name '*.nupkg' -delete   # a player needs no NuGet package; the pdb stays for readable crash logs
cp "$root/LICENSE" "$stage/$mod/LICENSE.txt"
cp "$root/THIRD-PARTY-NOTICES.md" "$stage/$mod/THIRD-PARTY-NOTICES.md"
(cd "$stage" && zip -qr "$zip" "$mod")
echo "package: $zip"
unzip -l "$zip"
