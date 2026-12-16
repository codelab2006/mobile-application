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
cp -R project.godot *.csproj Assets Scripts Scenes Shaders Tests i18n icon.svg* "$project/"
cp -R .godot/imported "$project/.godot/"
cp -R .godot/mono/temp/bin/Debug "$project/.godot/mono/temp/bin/"
texture_path() {
    sed -n 's/^path="res:\/\/\(.*\)"$/\1/p' "Assets/$1.import"
}

for texture in Inventory/slot.png Inventory/inventory.png Terrain/world-fg-units.png Items/torches.png Items/torches-placed-horizontal.png Items/torches-placed-vertical.png; do
    path=$(texture_path "$texture")
    mv "$project/$path" "$work/missing.ctex"
    run_scene "$project" -- --expect-load-failure
    if ! grep -q "Failed to initialize the game.*Assets/$texture" "$work/test.log" ||
        grep -q 'NullReferenceException' "$work/test.log"; then
        cat "$work/test.log"
        exit 1
    fi
    mv "$work/missing.ctex" "$project/$path"
    echo "Missing $texture handled"
done

# 使用可正常加载的 32 × 32 纹理，验证图集缺帧时同样保持加载遮挡。
for texture in Items/torches.png Items/health-potions.png Items/torches-placed-horizontal.png Items/torches-placed-vertical.png; do
    path=$(texture_path "$texture")
    cp "$project/$(texture_path Inventory/inventory.png)" "$project/$path"
    run_scene "$project" -- --expect-load-failure
    if ! grep -q "Failed to initialize the game.*Missing item frame.*Assets/$texture" "$work/test.log" ||
        grep -q 'NullReferenceException' "$work/test.log"; then
        cat "$work/test.log"
        exit 1
    fi
    cp "$path" "$project/$path"
    echo "Incomplete $texture handled"
done

for dependency in Shaders/TorchMask.gdshaderinc Shaders/Moon.gdshader Shaders/PlacedLight.gdshader Scenes/Player.tscn Scenes/PlacedTorch.tscn; do
    mv "$project/$dependency" "$work/missing-dependency"
    run_scene "$project" -- --expect-load-failure
    if ! grep -q "Failed to initialize the game.*$dependency" "$work/test.log" ||
        grep -q 'NullReferenceException' "$work/test.log"; then
        cat "$work/test.log"
        exit 1
    fi
    mv "$work/missing-dependency" "$project/$dependency"
    echo "Missing $dependency handled"
done

check_scene_dependency() {
    local scene=$1 pattern=$2 expected=$3
    sed "$pattern" "$scene" >"$project/$scene"
    run_scene "$project" -- --expect-load-failure
    if ! grep -q "Failed to initialize the game.*$expected" "$work/test.log" ||
        grep -q 'NullReferenceException' "$work/test.log"; then
        cat "$work/test.log"
        exit 1
    fi
    cp "$scene" "$project/$scene"
    echo "Invalid $expected handled"
}

check_scene_dependency Scenes/Player.tscn 's/name="Collider"/name="MissingCollider"/' Collider
check_scene_dependency Scenes/PlacedTorch.tscn 's/name="Flame"/name="MissingFlame"/' 'PlacedTorch/Flame'
check_scene_dependency Scenes/TorchLight.tscn '/^texture = SubResource("TorchGlow")/d' TorchLight
check_scene_dependency Scenes/Player.tscn '/^shape = /d' Collider
check_scene_dependency Scenes/Player.tscn 's/RectangleShape2D/CircleShape2D/; /^size = Vector2(23, 53)/d' Collider
check_scene_dependency Scenes/Player.tscn 's/name="Hand"/name="MissingHand"/' Hand
check_scene_dependency Scenes/Game.tscn '/^\[node name="Loading"/,$d' 'Missing Loading'
check_scene_dependency Scenes/Game.tscn '/^\[node name="Status"/,$d' 'Loading/Status'
check_scene_dependency Scenes/Game.tscn '/^\[node name="Background".*parent="Loading"/,/^$/d' 'Loading/Background'
check_scene_dependency Scenes/Game.tscn 's/name="Toggle"/name="MissingToggle"/' Toggle

check_scene_dependency Scenes/Game.tscn 's/name="WorldInput"/name="MissingInput"/' WorldInput
check_scene_dependency Scenes/Game.tscn 's/name="Moon"/name="MissingMoon"/' Moon
check_scene_dependency Scenes/Player.tscn 's/name="Head"/name="MissingHead"/' Composite

mv "$project/Scenes/Game.tscn" "$work/Game.tscn"
run_scene "$project" -- --expect-scene-failure
grep -q 'Failed to start the game' "$work/test.log" || { cat "$work/test.log"; exit 1; }
echo "Missing Game.tscn handled"
