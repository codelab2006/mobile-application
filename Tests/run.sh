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
if grep -Eq 'ERROR:|^WARNING:' "$work/test.log"; then exit 1; fi

# Godot 退出后检查整份日志，包括成功标记之后的节点清理。只允许本用例缺失资源产生的诊断。
check_failure_log() {
    local expected=$1 resource=${2:-} imported=${3:-}
    local line found=0
    while IFS= read -r line; do
        case "$line" in
            "ERROR: Failed to initialize the game. System.InvalidOperationException: "*"$expected"*)
                [[ $resource != Scenes/Game.tscn ]] || return 1
                found=$((found + 1)) ;;
            "ERROR: Failed to start the game (CantOpen)")
                [[ $resource == Scenes/Game.tscn ]] || return 1
                found=$((found + 1)) ;;
            "ERROR: Unable to open file: res://$imported."|"ERROR: Failed loading resource: res://$imported.")
                [[ -n $imported ]] || return 1 ;;
            "ERROR: Failed loading resource: res://$resource."|"ERROR: Error loading resource: 'res://$resource'."|\
            "ERROR: Cannot open file 'res://$resource'."|"ERROR: Cannot load shader: res://$resource"|\
            "ERROR: Cannot load shader include: res://$resource")
                [[ -n $resource ]] || return 1 ;;
            "ERROR: res://Scenes/Game.tscn:"*" - Parse Error: [ext_resource] referenced non-existent resource at: res://Scenes/Player.tscn."|\
            "WARNING: Node './Player' was modified from inside an instance, but it has vanished.")
                [[ $resource == Scenes/Player.tscn ]] || return 1 ;;
            *ERROR:*|WARNING:*|*NullReferenceException*) return 1 ;;
        esac
    done <"$work/test.log"
    [[ $found == 1 ]]
}

expect_failure() {
    local mode=--expect-load-failure
    if [[ ${2:-} == Scenes/Game.tscn ]]; then mode=--expect-scene-failure; fi
    run_scene "$project" -- "$mode"
    check_failure_log "$@" || { cat "$work/test.log"; exit 1; }
}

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
    expect_failure "Assets/$texture" "Assets/$texture" "$path"
    mv "$work/missing.ctex" "$project/$path"
    echo "Missing $texture handled"
done

# 使用可正常加载的 32 × 32 纹理，验证图集缺帧时同样保持加载遮挡。
for texture in Items/torches.png Items/health-potions.png Items/torches-placed-horizontal.png Items/torches-placed-vertical.png; do
    path=$(texture_path "$texture")
    cp "$project/$(texture_path Inventory/inventory.png)" "$project/$path"
    expect_failure "Missing item frame"
    grep -Fq "in res://Assets/$texture" "$work/test.log" || { cat "$work/test.log"; exit 1; }
    cp "$path" "$project/$path"
    echo "Incomplete $texture handled"
done

for dependency in Shaders/TorchMask.gdshaderinc Shaders/Moon.gdshader Shaders/PlacedLight.gdshader Scenes/Player.tscn Scenes/PlacedTorch.tscn; do
    mv "$project/$dependency" "$work/missing-dependency"
    expect_failure "$dependency" "$dependency"
    mv "$work/missing-dependency" "$project/$dependency"
    echo "Missing $dependency handled"
done

check_scene_dependency() {
    local scene=$1 pattern=$2 expected=$3
    sed "$pattern" "$scene" >"$project/$scene"
    expect_failure "$expected"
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
check_scene_dependency Scenes/Game.tscn 's/name="DraggedItem"/name="MissingDraggedItem"/' DraggedItem

check_scene_dependency Scenes/Game.tscn 's/name="WorldInput"/name="MissingInput"/' WorldInput
check_scene_dependency Scenes/Game.tscn 's/name="Moon"/name="MissingMoon"/' Moon
check_scene_dependency Scenes/Player.tscn 's/name="Head"/name="MissingHead"/' Composite

mv "$project/Scenes/Game.tscn" "$work/Game.tscn"
expect_failure "Failed to start the game" Scenes/Game.tscn
echo "Missing Game.tscn handled"
