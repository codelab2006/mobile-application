# GameApplication

GameApplication 是一款面向手机的 2D 沙盒游戏，使用 Godot 和 C# 开发。游戏的设计目标是让玩家探索地形、挖掘资源，并用收集到的材料建造自己的世界。

**当前进度**　已完成启动动画、主菜单、三层地形、昼夜环境光、世界地图和道具栏。铁剑、铁镐、铁斧、铁锤和火把均可手持和挥动，黄、蓝、红三色火把可右键放置并独立照明。支持手持和饮用生命药瓶。按 `F7` 可切换地形编辑。仓库暂未配置手机端导出预设。

## Features

### v0.0.21

- 手持黄、蓝、红任一火把时，右键点击世界放置一次，按住不会连放，暂不扣除道具。放置成功时立即生效并播放 3 帧动作，每秒 18 帧。放置失败不播放动作，挥动与放置互不打断。连续挥动结束帧的右键点击不会中断左键连用。同一物理帧内放置失败后，仍会尝试后续点击。拖拽道具、打开地图或开启 F7 编辑时不能放置。
- 火把占用竖直两格。点击空位时以该格为下部，先尝试站在下方实体 FG 上，再尝试斜插在左右墙上，最后尝试挂在背景墙上。侧挂只需下部旁有实体 FG，背景墙只需下部有 BG，只有 SBG 时不能挂。直接点击实体 FG 时先试其上方两格，再试两侧。两侧均可用时优先挂在角色面对的墙面，另一侧作为备选。有水平速度时，以点击瞬间角色的实际朝向选面，点击不会让角色回头。同一物理帧内随后发生的转向不影响这次放置。例如，角色朝右移动时按下向左键并同时右键点击实体 FG，若点击时角色仍朝右、顶部无法放置且两侧均可用，火把就挂在该 FG 的左侧。
- 点击格和所有占用格与角色所在格的横纵距离都不能超过 5 格。占用格不能越界、有实体 FG 或与任何放置物重叠。玩家可以穿过火把。按 F7 开启地形编辑，右键点击任一占用格优先拆除整个物体，保留下方的地形层。占用期间不能填入 FG，移除所依附的支撑会自动拆除火把，暂不掉落物品。
- [WorldPlacement](Scripts/Placement/WorldPlacement.cs) 按 [IPlaceable 和 PlacementDefinition](Scripts/Placement/PlacementDefinition.cs) 检查尺寸、附着面和占用。每个占用格指向同一个放置物。[PlacementLayer](Scripts/Placement/PlacementLayer.cs) 管理节点生命周期和可见性。首次绑定后，显示层离树或释放期间禁止新放置，已有占用仍会随支撑移除。重新绑定时按剩余占用重建节点和光源，不重复触发放置事件。未绑定过显示层的纯规则世界可独立运行。游戏场景先创建显示节点，初始化期间拒绝嵌套放置，随后复查原位置的支撑和占用。只有复查通过才提交占用并通知订阅方。未注册的物品不能放置。初始化异常或复查失败时清理节点和光源，不留下占用，也不撤销回调已完成的地形编辑。新增放置物时通过 [PlacedObjectFactory](Scripts/Placement/PlacedObjectFactory.cs) 的 `Register<TItem, TNode>` 注册具体道具类型、场景和初始化逻辑。[PlacedTorch](Scripts/Placement/PlacedTorch.cs) 负责注册火把场景、缓存动画帧、播放火焰和管理光源。[ItemUseAction.Place](Scripts/Items/ItemUseAction.cs) 可用于主操作或次操作，复用已有的动作播放和取消规则。
- [放置火把](Scenes/PlacedTorch.tscn) 使用直立与侧挂图集，火焰每 0.18 秒一帧，打开地图时暂停。与手持火把共用 [光源场景](Scenes/TorchLight.tscn) 和遮挡规则。侧挂时光心随火焰镜像。[PlacedLightMap](Scripts/Lighting/PlacedLightMap.cs) 在独立视口中叠加每盏放置火把的光，避免同一地形节点可接收的点光源数量限制。
- 黄、蓝、红光分别计算强度。同色火把重叠时，距离和遮挡相同的每一把新火把带来的增亮逐渐减小，密集放置时仍保留原有光色。手持光与放置光共用这套规则，三种光色按各自的强度混合。单把火把沿用原来的距离衰减、160 单位照明半径和穿墙规则。

### v0.0.20

- 按 `8` 装备[大生命药瓶](Scripts/Items/HealthPotion.cs)，左键点击世界饮用一次，按住不会连续饮用。饮用动作共 3 帧，每秒 18 帧。切换装备会中断动作，打开地图会暂停。与原项目一致，动作完成后仅输出日志，不恢复生命值或扣除药瓶。
- [药瓶图集](Assets/Items/health-potions.png) 包含小、中、大三种规格。背包图标按规格显示，手持和饮用统一使用小瓶贴图。
- 按 `2` 装备[铁镐](Scripts/Items/Pickaxe.cs)，按 `4` 装备[铁锤](Scripts/Items/Hammer.cs)。左键挥动，按住可连续挥动。两种工具只播放动画，不判定命中，也不改变地形。
- 按 `5`、`6`、`7` 分别手持黄色、蓝色、红色[火把](Scripts/Items/Torch.cs)。[手持](Assets/Items/torches.png)、[直立](Assets/Items/torches-placed-vertical.png)和[侧挂](Assets/Items/torches-placed-horizontal.png)图集按黄、蓝、红分三行。三种火把均可左键挥动，按住可连续挥动。站立、跑动、腾空和挥动时火焰持续播放 4 帧动画，每帧 0.18 秒。打开地图时暂停，拿起或换下当前火把时熄灯。换装不影响已放置的火把。
- [手持光源](Scripts/Lighting/ItemLight.cs) 使用 Godot 的 `PointLight2D`，照明半径为 160 个世界单位。光心相对角色的偏移固定，随朝向左右翻转。距离衰减由点光源控制，[TerrainLightMask](Scripts/Lighting/TerrainLightMask.cs) 单独计算地形遮挡。背景墙透光，火光绕过墙角时不额外降低亮度。火光沿八个方向传播，每条路径累计最多穿过 5 格实心墙。光心所在格即使是实体也不衰减，从进入下一格开始计数。封闭墙体同样逐格减弱火光，穿墙后仍能照亮半径内的空间，进入第 6 格实体时火光归零。

### v0.0.19

- 地面跑动速度达到每秒 240 个世界单位后，每跑 10 个单位，脚后扬起两团[灰尘](Scripts/Player/PlayerDust.cs)。灰尘向后上方飘散，随环境光变暗。停下或腾空后不再扬尘，已有灰尘逐渐消散。灰尘池最多保留 64 团，高速跑动时会提前回收最老的灰尘。打开地图时灰尘暂停。

### v0.0.18

- 快捷栏第 3 格新增铁斧。按 `3` 装备，左键挥动，按住可连续播放。铁斧的握姿和尺寸可单独配置，当前与铁镐、铁锤共用默认值，目前不判定命中，也不改变地形。

### v0.0.17

- 第一格默认放置一把铁剑。收起时点击未选中的快捷格可切换装备，点击已选中的格子可拿起或放回道具。展开后可直接操作任意格子。拿起后图标跟随鼠标，再点击目标格可放下或交换道具。
- [装备动画](Scripts/Player/PlayerEquipment.cs) 随待机和跑动切换握姿，普通跳跃时收起。左键点击世界播放 6 帧挥动动画，按住时每次挥动结束后直接进入下一次挥动的首帧，中间不切回待机姿势。鼠标移入背包时，当前挥动会播完，保持按住并移回世界后可继续连用。当前道具在动作期间重复点击不会重新开始或改变本次目标。同一物理帧内多次点击时，取与最终装备匹配的首次成功启动动作的点击作为目标。当前只播放动画，不造成伤害或改变地形。
- 角色朝向由 `Player.FacingLeft` 保存，角色贴图、手持光心和放置选面共用该状态。角色水平速度为零时，左键或右键点击世界可朝点击方向转身，按住任一键将鼠标移到角色左侧或右侧时也会跟随转向，包括原地起跳、垂直飞行和下落时。空手、动作播放中、放置失败或 F7 编辑时也能转向。同帧按点击顺序处理，最后一次有左右方向的点击决定朝向。鼠标在角色正上方或正下方时保持原朝向。松开按键后移动鼠标不会转向。长按转向不会额外触发道具使用或地形编辑。有水平速度时，角色按水平输入方向转身，滑行时保留朝向。此时点击或长按都不会改变朝向，道具使用与地形编辑仍按点击目标执行。点击界面、拖拽道具或打开地图时不会通过世界点击转向。
- 切换装备会中断当前动作。打开地图会暂停动作，关图后继续播放剩余部分，需再次按下左键才能开始下一次动作。拿起道具时不能操作世界。
- `F7` 切换地形编辑模式，默认关闭。开启后，鼠标左键逐层添加地块，右键优先拆除放置物，否则逐层移除地块。

### v0.0.16

- [道具栏](Scripts/Inventory/Inventory.cs) 默认显示第一排 10 格快捷栏，选中第一格。按 `~` 所在键或点击右侧背包图标，展开或收起全部 60 格。
- 按 `1`～`9`、`0` 或滚动鼠标滚轮切换快捷格，`0` 对应第十格。按滚轮实际幅度切换，向上选前一格，向下选后一格，首尾循环。小数位移可跨物理帧累计，暂停或应用失焦时清空。[InventoryInput](Scripts/Inventory/InventoryInput.cs) 负责预览和结算输入，每个物理帧先取数字键对应的最右格，再累计滚轮位移，最后依次处理槽位点击。只有点击世界时的道具与最终装备一致，才会触发道具动作。
- 点击道具栏不会编辑地形。`Ctrl` + 滚轮仍用于相机缩放。世界地图打开时道具栏不接收输入。

### v0.0.15

- 按 `F10` 将[主相机](Scripts/World/WorldCamera.cs)固定在世界中心，再按一次恢复跟随玩家。固定期间角色仍可移动，`Ctrl` + 滚轮仍可缩放，切换时保留倍率。打开地图时不响应 `F10`。

### v0.0.14

- [五层云](Scripts/Sky/CloudLayer.cs) 从远到近绘制在日月前方、地形后方。每层独立计算尺寸和双轴视差，共用世界相机滚动进度，云朵大小不随世界相机缩放变化。下表以 1600 × 960 的逻辑视口为例。

| 云层 | 视口倍率 | 层尺寸 | 初始数量 | 向右漂移速度（像素/秒） |
| --- | --- | --- | --- | --- |
| 最远 | 1.5 | 2400 × 1440 | 8 | 3～9 |
| 远 | 2 | 3200 × 1920 | 7 | 3～9 |
| 中 | 2.5 | 4000 × 2400 | 7 | 3～9 |
| 近 | 3 | 4800 × 2880 | 6 | 4～10 |
| 最近 | 3.5 | 5600 × 3360 | 6 | 5～12 |

- 每朵云从对应[图集](Assets/Background/Clouds)的五种云形中随机选取一种，云心位于本层地平线上方 216～648 像素，每层至少一朵位于 216～259.2 像素的低空区间。云朵完全移出右边界后从左侧循环进入，保留云形、高度和速度。亮度随昼夜在 2%～95% 之间变化。打开世界地图时云层暂停。

### v0.0.13

- 按 `M` 开关[世界地图](Scripts/Map/WorldMap.cs)，也可按 `Esc` 关闭。打开时暂停角色、昼夜和地形编辑。地图通过 [GamePause](Scripts/App/GamePause.cs) 请求暂停，关图或移除地图时释放自己的请求。其他界面可通过同一个 `game.Pause.Request()` 获取暂停请求，关闭时调用 `Dispose()`。最后一个请求释放后恢复原有暂停状态。地图会保留上次的缩放和查看位置。
- 滚轮以鼠标位置为中心缩放，每格调整为原来的 1.25 倍或其倒数，从全图概览到每格 12 像素。按住左键拖动平移，同帧滚轮优先。地图能完整显示的方向自动居中。[MapView](Scripts/Map/MapView.cs) 负责缩放、平移、边界和坐标转换。
- 金色方块标记玩家，黑色表示未探索。玩家移动时以所在格为中心，向上下左右各揭开 7 格，覆盖 15 × 15 格区域，探索记录保留至本次游戏结束。[地图区块](Scripts/Map/MapTerrain.cs) 按需创建，每格对应一个纹理像素，已探索区域会同步地形编辑。

### v0.0.12

- 按住 `Ctrl` 向上滚动鼠标滚轮放大世界，向下滚动缩小，每格调整 0.25 倍，范围为 1～4 倍。相机继续跟随玩家并遵守地图边界，天空和日月保持原有大小。

### v0.0.11

- [天空层](Scripts/Sky/SkyBackground.cs) 保持世界宽高比，宽高均至少为逻辑视口的两倍。默认视口为 1600 × 960，天空为 6720 × 1920，地平线位于 Y = 960。天空按世界相机在两轴上的滚动进度产生视差，日月大小不随世界相机缩放变化。
- [太阳](Shaders/Sun.gdshader) 在 04:30 升起、19:30 落下，[月亮](Shaders/Moon.gdshader) 从 19:30 运行到次日 04:30。两者沿横跨整个天空的半椭圆升落，最高点距地平线的高度为地平线 Y 坐标的 70%。日月随高度变色，升落时淡入淡出，受地形遮挡。站在出生点时，正午的太阳和午夜的月亮位于屏幕上方，向上飞行可看到它们。

### v0.0.10

- [昼夜循环](Scripts/Sky/DayNightCycle.cs) 从早上 6 点开始，每 24 秒未暂停的游戏时间完成一轮。天空与地平线平滑变色。环境光从凌晨 3 点开始增强，9 点至 15 点最亮，21 点至次日凌晨 3 点降至零。夜间保留深蓝色天空，未受火光照亮的角色和地形呈黑色剪影。
- [环境光](Scripts/Lighting/WorldLighting.cs) 同时影响角色和地形，调试网格与界面保持原亮度。[地形光照](Scripts/Lighting/AmbientLightMap.cs) 从接触空气的地块向周围八个方向传播，FG 比背景墙衰减更快。挖掘和建造会更新光照。

### v0.0.9

- [Player](Scenes/Player.tscn) 使用 `CharacterBody2D` 和 23 × 53 的矩形碰撞体。[PlayerVisual](Scripts/Player/PlayerVisual.cs) 以各部件的整数像素中心为基准，将头、躯干、双手和双腿绘制到单层 140 × 140 的透明 `SubViewport`，再显示合成纹理。待机和腾空使用固定姿势，跑动使用 8 帧循环，随速度从每秒 16 帧加快至 24 帧。
- [PlayerAppearance](Scripts/Player/PlayerAppearance.cs) 组合头、躯干、普通手臂、跑动手臂和腿部贴图。调用 `Player.ApplyAppearance()` 可在运行时切换整套外观，保留当前动作和朝向。
- [Player](Scripts/Player/Player.cs) 使用固定物理帧处理碰撞，由 [PlayerMovement](Scripts/Player/PlayerMovement.cs) 计算速度。起步速度为 50，水平加速度为 100，重力加速度为 600，起跳时向上增加 360 的速度，同一物理帧仍叠加重力和按住 W 时的向上加速度。水平和竖直速度分别限制在每秒 800 个世界单位以内。
- [PlayerCollision](Scripts/Player/PlayerCollision.cs) 负责支撑复查、台阶和移动碰撞。[TerrainCollision](Scripts/Terrain/TerrainCollision.cs) 只为玩家附近的 FG 实体和世界边界启用碰撞体。初始化时根据角色尺寸、速度上限、物理帧率、台阶高度和碰撞边距计算覆盖范围。头顶有足够空间时可以自动迈上一格高的台阶。无法在玩家体内放置 FG，移除脚下的全部支撑后会下落，同一物理帧也无法从已移除的地块起跳。下落时编辑远处地形不会让角色提前起跳。

| 按键 | 操作 |
| --- | --- |
| `A` / `D` | 向左 / 向右移动。地面松键减速，空中松键保留水平速度，反向输入先减速。 |
| `Space` | 在地面起跳，持续按住会在落地后再次跳跃。 |
| `W` | 地面起跳，按住时持续施加向上加速度 900，空中也有效。松开后受重力影响。 |
| `↑` / `↓` / `←` / `→` | 调试微调，每次沿对应轴移动 1 像素，同时按下横向和纵向方向键可斜移。按住时暂停常规运动，全部松开后恢复。微调可进入实体地块，不能越出世界边界。微调离开平台后会重新检查支撑，不能在空中起跳。 |

### v0.0.8

- 按 `F7` 开启地形编辑后，左键点击同一空格依次添加 SBG（深灰褐色）、BG（泥土）、FG（泥土）。再点一次，前景泥土替换为石块。已有的前景泥土也可直接点成石块。前景图集的下一格没有已定义材料时，点击无效。
- 每次点击只改变一层，按住鼠标不会连续编辑。右键按 FG、BG、SBG 的顺序移除，右键点击石块直接移除前景。清除 SBG 后显示天空，地下同样适用。
- [World](Scripts/World/World.cs) 的 `TryAddLayer` 和 `TryRemoveLayer` 通过 [TerrainLayer](Scripts/Terrain/TerrainLayer.cs) 传入或取回单层材料，只有操作成功才通知订阅方。[WorldUnit](Scripts/World/WorldUnit.cs) 仍保存完整的三层数据。BG 和 FG 均可指定泥土或石块。例如，已有 SBG 和 BG 时可调用 `world.TryAddLayer(row, column, TerrainLayer.Foreground(UnitFG.Stone))`。

### v0.0.7

- [Game](Scenes/Game.tscn) 中的 `Player` 出生在世界水平中心、地表上方 5 格。子节点 `Camera2D` 跟随玩家，地形按相机视野绘制。
- 相机根据世界宽高限制视野。视野抵达地图边缘时，相机停止向外移动，玩家可以偏离画面中心。

### v0.0.6

- [WorldRenderer](Scripts/World/WorldRenderer.cs) 使用 [地形图集](Assets/Terrain) 按 SBG、BG、FG 顺序绘制可见地块。每格占 16 × 16 个世界单位，两个背景层向四周各延伸 4 个单位。
- [TerrainMaterials](Scripts/Terrain/TerrainMaterials.cs) 定义材料的图集位置、地图颜色、实体属性和环境光衰减。[前景图集](Assets/Terrain/world-fg-units.png) 每格 48 × 48 像素，索引 0 为空，1 为泥土，2 为石块。[TerrainAtlases](Scripts/Terrain/TerrainAtlases.cs) 加载时检查所有材料的图块范围和有效像素。
- 世界初始化完成后，每帧根据相机视野计算绘制范围并重绘可见地块，相机静止时也会刷新。

### v0.0.5

- [World](Scripts/World/World.cs) 默认创建 1200 行、4200 列的地图，按 `world[行, 列]` 读取 [WorldUnit](Scripts/World/WorldUnit.cs)，行列均从 0 开始。

- [WorldSettings](Scripts/World/WorldSettings.cs) 指定行数、列数、每格尺寸和地平线行号。[WorldGenerator](Scripts/World/WorldGenerator.cs) 生成初始地块，初始版本为 0。可通过 `new World(new WorldSettings(100, 200, 16, horizonRow: 40))` 创建自定义世界。默认地形如下表所示。

| 行号 | SBG | BG | FG |
| --- | --- | --- | --- |
| 0–599 | 空 | 空 | 空 |
| 600–1199 | 深灰褐色 | 泥土 | 泥土 |

### v0.0.4

- 主菜单和游戏加载提示跟随系统语言，支持英文和简体中文，未匹配时回退到英文。开发日志使用英文。

### v0.0.3

- [Game](Scripts/App/Game.cs) 通过 [GameResources](Scripts/App/GameResources.cs) 并行加载 SBG、BG、FG 三张地形图集、五张默认角色贴图、灰尘贴图、五张云图集、背包格子与开关图标和[道具资源](Scripts/Items/ItemResources.cs)，显示「Loading resources...」。全部加载成功后才在后台创建 `World`，提示切换为「Creating world...」。加载期间使用全屏黑色背景，所有模块初始化且世界首帧绘制完成后，统一启用物理处理、输入和背包显示，再隐藏加载层。启动前检查角色碰撞体、外观部件、装备、火把光源纹理、背包和天空节点。初始化失败时保持游戏禁用，保留遮挡并显示「Failed to load the game.」。[LoadingScreen](Scripts/App/LoadingScreen.cs) 管理加载提示，加载层、背景或提示节点缺失时会补建错误界面。游戏场景无法打开时，主菜单显示相同提示。
- [ItemResources](Scripts/Items/ItemResources.cs) 按 `ItemAtlas` 对应的路径并行加载道具图集和共用手部贴图，[ItemFactory](Scripts/Items/ItemFactory.cs) 创建道具实例，[DefaultInventory](Scripts/Inventory/DefaultInventory.cs) 配置初始槽位。道具图集默认每帧 32 × 32，也可以指定帧尺寸。创建道具时统一检查图标和动画所需的行列是否在图集范围内。
- [SwingToolDefinition](Scripts/Items/SwingToolDefinition.cs) 配置铁剑、铁镐、铁斧和铁锤的图集、行号、帧尺寸、缩放、待机握姿、跑动握姿和挥动姿势。复用已有图集时，可以直接调用 `factory.CreateSwingTool(new SwingToolDefinition(ItemAtlas.Axes, row: 1, scale: 1.2f))` 创建第二行的变体，无需新增子类。
- [Item](Scripts/Items/Item.cs) 保存显示配置，具体道具通过 `UseAction` 和 `SecondaryAction` 提供主、次动作，通过 `GetAction(ItemActionSlot)` 统一查询，默认无动作。[火把](Scripts/Items/Torch.cs) 还通过 [ILightSource](Scripts/Items/ILightSource.cs) 提供光色。[TorchDefinition](Scripts/Items/TorchDefinition.cs) 集中定义图集行和光色，`ItemFactory.CreateTorch` 按定义创建火把。[Game](Scripts/App/Game.cs) 创建 [LightPalette](Scripts/Lighting/LightPalette.cs)，手持光、放置光和初始装备校验共用这份调色板。默认调色板按 `TorchDefinition.All` 的顺序合并重复光色，每三种独立光色共用一个 RGB 分区。新增火把时在 `TorchDefinition` 中定义并加入 `All`，可复用现有图集行。第四种独立光色会自动增加分区，无需修改 Shader。分区纵向排列，纹理高度随分区数量增加，受设备纹理尺寸上限约束。
- [ItemLight](Scripts/Lighting/ItemLight.cs) 通过 `ILightSource` 读取光色和 `LightSettings`。默认半径为 160 个世界单位，强度为 0.95，最多穿过 5 格实体。其他发光道具可以覆写 `Settings`，复用已有光色或在游戏初始化时注册新光色。放置光在注册时记录位置、光色、尺寸和强度，移动或调整配置前先注销，调整后重新注册。
- 初始背包在填充前检查所有发光道具。未注册光色会在修改光源前被拒绝。[InventorySlots](Scripts/Inventory/InventorySlots.cs) 管理选中格和物品。绑定背包后，`Player.Equip(item)` 会替换当前快捷格的道具。玩家接受装备后才提交槽位变更，拒绝时保留原选中格、物品和拖拽状态。`EquipmentChanged` 只通知已经提交的结果，订阅方的异常会向调用方传播，已提交的装备和槽位保持一致。
- [ItemUseAction](Scripts/Items/ItemUseAction.cs) 定义动作旋转中心、手部位置、道具姿势、逐帧角度、帧率、长按规则和完成回调。`RestartOnClick` 默认关闭。开启后再次点击同一动作会重新验证开始条件，成功时从首帧使用新目标，失败则继续原动作。长按连用由 `RepeatWhileHeld` 独立控制。[PlayerItemUse](Scripts/Player/PlayerItemUse.cs) 管理装备切换、使用请求和 [ItemUsePlayback](Scripts/Items/ItemUsePlayback.cs) 的播放进度，自然结束时将 [ItemUseContext](Scripts/Items/ItemUseContext.cs) 中的使用者、起始目标坐标和目标格传给回调。换装取消时不触发完成回调。开始回调中换装或取消也会阻止旧动作继续播放。连用请求只在当前物理帧有效，松键、移入背包或应用失焦后，当前动作播完即停止。角色外观与装备节点只读取动作进度。
- [Game](Scripts/App/Game.cs) 在每个物理帧先结算道具栏，再由 [WorldInput](Scripts/Input/WorldInput.cs) 按顺序处理世界点击，使用点击时记录的道具、目标、主次操作和编辑模式。每次使用和长按连用前都核对当前装备。动作回调换装后，旧道具的剩余点击和长按不会触发新道具。切换 F7 只停止长按，保留同一物理帧中已记录的点击。[WorldCamera](Scripts/World/WorldCamera.cs) 管理相机边界、固定和缩放。

### v0.0.2

- [Main](Scenes/Main.tscn) 使用 [Godot 图标](icon.svg) 作为临时 Logo，淡入 0.5 秒、停留 0.8 秒、淡出 0.3 秒，约 1.6 秒后自动进入 [Menu](Scenes/Menu.tscn)。
- 在横屏主菜单点击「Start Game」进入 [Game](Scenes/Game.tscn)，点击「Exit」关闭游戏。

### v0.0.1

- 新增 [Main.tscn](Scenes/Main.tscn) 主场景，使用 `Node2D` 作为根节点，命名为 `Main`。
- 在 [project.godot](project.godot) 中将 `Main` 设为默认启动场景，按 `F5` 即可从该场景启动游戏。

## 显示配置

- **横屏玩法**　手机端固定为横屏（Landscape），设计分辨率为 1600 × 960（5:3）。桌面独立窗口默认以 1600 × 960 启动。
- **屏幕适配**　采用 `canvas_items` 缩放模式和 `expand` 宽高比策略。屏幕比例与设计比例不同时，保持画面比例，在较宽或较高的方向扩展可视区域。
- **渲染**　桌面端和移动端均使用 GL Compatibility 渲染器。

## 项目目录

- [Scripts](Scripts/) 按功能组织 C# 代码。[App](Scripts/App/) 包含启动、菜单、游戏初始化和资源加载。
- [World](Scripts/World/)、[Terrain](Scripts/Terrain/)、[Sky](Scripts/Sky/) 和 [Lighting](Scripts/Lighting/) 负责世界、地形、天空和光照。
- [Placement](Scripts/Placement/) 负责放置规则、占用记录和放置物显示。
- [Player](Scripts/Player/)、[Items](Scripts/Items/)、[Inventory](Scripts/Inventory/)、[Input](Scripts/Input/) 和 [Map](Scripts/Map/) 分别负责角色、道具、背包、输入和地图。
- [Scenes](Scenes/) 存放游戏场景，入口为 [Main.tscn](Scenes/Main.tscn)。[Shaders](Shaders/) 存放着色器。
- [Assets](Assets/) 存放美术资源，[i18n](i18n/) 存放翻译，[Tests](Tests/) 存放测试场景、脚本和运行工具。

## 快速开始

### 准备环境

- 使用 Godot 4.8 .NET 版，以支持 C# 脚本。
- 安装 .NET 10 SDK。运行 `dotnet --list-sdks`，确认输出中包含 `10.0.x`。

仓库不包含 Godot 编辑器。若在 Linux 下将编辑器放在项目根目录，请将可执行文件命名为 `godot`，并将配套的 `GodotSharp/` 目录放在同级。两者均已在 [.gitignore](.gitignore) 中忽略。

### 打开工程

在 Godot 项目管理器中选择「导入」，选中仓库根目录的 `project.godot`，打开工程并等待资源导入完成。编辑器中显示的项目名为 `mobile-application`。

若已按上述方式在 Linux 下放置编辑器，也可以在仓库根目录运行以下命令。

```bash
# 仅导入资源，完成后自动退出
./godot --headless --path . --import

# 打开编辑器
./godot --editor --path .
```

### 运行与调试

- **火把光心**　调试构建按 `P` 开关光心标记，默认关闭。黑边红点标出手持和放置火把的实际光源中心。
- **天空调试**　调试构建按 `F4` 切换天空和五层云的边框、地平线及云朵调试色，默认关闭，独立于 `F3`。天空用白色，云层从远到近依次用红、黄、蓝、橙、青。地表附近多条地平线会重叠，按住 `W` 升空可观察它们分离。
- **碰撞调试**　调试构建进入游戏后默认隐藏碰撞网格，按 `F3` 切换。细线标出最近一次物理更新检查的区域（默认 5 列 × 7 行），青色填充表示已启用碰撞体的 FG 地块和世界边界。
- **单个场景**　创建并保存场景后，按 `F6` 运行当前场景。
- **运行项目**　按 `F5` 从 `Main` 场景启动。启动动画结束后显示主菜单。点击「Start Game」进入游戏，初始化完成后可看到角色落在泥土地形上，按 `F8` 停止调试。
- **C# 构建**　首次运行前，在项目根目录运行 `dotnet build`（默认使用 `Debug`）。导出用的程序集可通过 `dotnet build -c ExportDebug` 或 `dotnet build -c ExportRelease` 构建。解决方案中的 `Release` 映射到 `ExportRelease`。
- **手机端测试**　真机运行前，还需安装与编辑器版本匹配的导出模板，配置目标平台的开发环境，并在「项目 → 导出」中添加对应预设。

## 界面翻译

Godot 自动翻译按钮和标签的文本。新增界面文字时，在 [英文](i18n/en.po) 和 [简体中文](i18n/zh_Hans.po) 翻译文件中添加相同的 `msgid`，分别填写 `msgstr`。在场景或 C# 中将控件的 `Text` 设为该键，例如 `MENU_START_GAME`。新增语言时，在项目设置的本地化翻译列表中注册对应的 `.po` 文件。

可用 `./godot --language en` 或 `./godot --language zh_CN` 预览两种语言。

## 开发与维护

代码、场景资源和验证要求见 [开发规范](AGENTS.md)。

### 自动化测试

Linux 下完成资源导入后，在项目根目录运行 `bash Tests/run.sh`。默认使用 `./godot`，也可通过 `GODOT_BIN` 指定 Godot 4.8 .NET 可执行文件。

脚本构建 Debug 工程，在无头模式下以 1600 × 960、固定 60 帧运行 [核心规则测试场景](Tests/CoreRules.tscn)。游戏输入由独立的 `SubViewport` 接收。无头模式隔离桌面焦点变化，测试主动发送失焦通知检查长按清理。测试失败时返回非零退出码。

- [基础规则](Tests/CoreRules.cs) 覆盖默认与自定义世界、工具默认配置和变体、道具图集越界、昼夜、地块通知、背包交换、动作目标、重复点击重启与失败保护、开始回调中换装、回调换装后的同帧点击和长按、无效光色导致的背包交换回滚、提交后通知异常、地图暂停、连续挥动衔接、长按时进出背包和手持照明。
- [输入](Tests/CoreRules.Input.cs) 覆盖多格和小数滚轮、同帧按键与槽位点击、连续点击的目标和朝向、静止和垂直运动时点击及长按转向、水平运动时点击保持朝向、同帧反向移动时按点击朝向选面、同帧切换 F7、放置失败或动作互斥时转身、相机和地图缩放锚点、多个暂停请求的释放顺序和地图移除。
- [物理与灰尘](Tests/CoreRules.Physics.cs) 覆盖起跳速度增量、不同角色宽度的碰撞范围、落地前编辑地形、支撑变化、微调离开平台、台阶、头顶空间、高速碰撞、世界四边和灰尘池复用。
- [地形与光照](Tests/CoreRules.Terrain.cs) 覆盖材料放置与回收、透明图块校验、地图缩放边界、探索和编辑同步、火光穿墙与绕墙、光心所在实体格免衰减。
- [放置](Tests/CoreRules.Placement.cs) 覆盖 FG 和 BG 附着、朝向优先、异种物品跨格占用、未注册、初始化失败或支撑改变后的原地重试、嵌套放置保护、放置层退出和重挂、光源半径与强度切换、无效光色的状态保护、距离、支撑移除、黄、蓝、红三色火把、动作互斥和暂停。
- 在临时副本中分别模拟两张背包贴图、前景地形图集、手持和放置火把图集、月亮与放置光照 Shader、共用的 `TorchMask.gdshaderinc`、放置火把场景、玩家场景、游戏场景、加载界面及必要子节点缺失，以及火把光源纹理缺失、火把和药瓶图集尺寸不足、碰撞形状为空或类型错误，检查失败提示与输入禁用状态。

有桌面图形环境时，运行 `./godot --fixed-fps 60 res://Tests/CoreRules.tscn` 运行桌面渲染测试，读取实际像素验证石块覆盖泥土、单灯径向衰减、同色叠加、三色混光、第四种测试光色与分区边界、40 盏灯同时照明、独立遮挡和最后一盏放置灯的移除。完整规则和输入回归通过 `bash Tests/run.sh` 运行。

### README 维护

- 用户提示以“新功能”开头时，在 README 的 `Features` 追加功能记录。
- 给已有功能增加细节时，更新对应的功能描述，使其与实际行为一致。
