#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
godot_bin=${GODOT_BIN:-./godot}
dotnet build
work=$(mktemp -d)
export XDG_DATA_HOME="$work/data"
trap 'rm -rf "$work"' EXIT

run_scene() {
    local project=$1
    shift
    timeout 30s "$godot_bin" --headless --fixed-fps 60 --path "$project" res://Tests/CoreRules.tscn "$@" >"$work/test.log" 2>&1 || {
        cat "$work/test.log"
        return 1
    }
    grep -q 'Core rules passed' "$work/test.log" || { cat "$work/test.log"; return 1; }
}

run_scene .
cat "$work/test.log"
if grep -q 'ERROR:' "$work/test.log"; then exit 1; fi

# 在临时副本中分别移走导入后的纹理，保留原工程及其缓存。
project="$work/project"
mkdir -p "$project/.godot/mono/temp/bin"
cp -R project.godot *.cs *.tscn *.gdshader *.csproj Assets Items Tests i18n icon.svg* "$project/"
cp -R .godot/imported "$project/.godot/"
cp -R .godot/mono/temp/bin/Debug "$project/.godot/mono/temp/bin/"
for texture in slot inventory; do
    path=$(sed -n 's/^path="res:\/\/\(.*\)"$/\1/p' "Assets/Inventory/$texture.png.import")
    mv "$project/$path" "$work/missing.ctex"
    run_scene "$project" -- --expect-load-failure
    if ! grep -q "Failed to initialize the game.*Assets/Inventory/$texture.png" "$work/test.log" ||
        grep -q 'NullReferenceException' "$work/test.log"; then
        cat "$work/test.log"
        exit 1
    fi
    mv "$work/missing.ctex" "$project/$path"
    echo "Missing $texture.png handled"
done
