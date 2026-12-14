# GameApplication

GameApplication 是一款面向手机的 2D 沙盒游戏，使用 Godot 和 C# 开发。游戏的设计目标是让玩家探索地形、挖掘资源，并用收集到的材料建造自己的世界。

**当前进度**　已完成启动动画、主菜单和游戏场景的初始化流程。地图生成、地形探索、挖掘和建造尚未实现。仓库暂未配置手机端导出预设。

## Features

### v0.0.4

- 主菜单和游戏加载提示跟随系统语言，支持英文和简体中文，未匹配时回退到英文。开发日志使用英文。

### v0.0.3

- [Game](Game.cs) 在后台创建 `World` 实例，期间显示「Creating world...」。创建成功后在主线程隐藏提示，失败时显示「Failed to load the game.」。
- [World](World.cs) 目前是空的 C# 类，尚未生成地图数据或绘制地形。

### v0.0.2

- [Main](Main.tscn) 使用 [Godot 图标](icon.svg) 作为临时 Logo，淡入 0.5 秒、停留 0.8 秒、淡出 0.3 秒，约 1.6 秒后自动进入 [Menu](Menu.tscn)。
- 在横屏主菜单点击「Start Game」进入 [Game](Game.tscn)，点击「Exit」关闭游戏。

### v0.0.1

- 新增 [Main.tscn](Main.tscn) 主场景，使用 `Node2D` 作为根节点，命名为 `Main`。
- 在 [project.godot](project.godot) 中将 `Main` 设为默认启动场景，按 `F5` 即可从该场景启动游戏。

## 显示配置

- **横屏玩法**　手机端固定为横屏（Landscape），设计分辨率为 2400 × 1080（20:9）。桌面独立窗口默认以 1200 × 540 启动，宽高均为设计尺寸的 50%。
- **屏幕适配**　采用 `canvas_items` 缩放模式和 `expand` 宽高比策略。屏幕比例与设计比例不同时，保持画面比例，在较宽或较高的方向扩展可视区域。
- **渲染**　桌面端和移动端均使用 GL Compatibility 渲染器。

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

- **单个场景**　创建并保存场景后，按 `F6` 运行当前场景。
- **运行项目**　按 `F5` 从 `Main` 场景启动。启动动画结束后显示主菜单。点击「Start Game」进入游戏，初始化提示消失后画面为纯黑色，按 `F8` 停止调试。
- **C# 构建**　首次运行前，在项目根目录运行 `dotnet build`（默认使用 `Debug`）。导出用的程序集可通过 `dotnet build -c ExportDebug` 或 `dotnet build -c ExportRelease` 构建。解决方案中的 `Release` 映射到 `ExportRelease`。
- **手机端测试**　真机运行前，还需安装与编辑器版本匹配的导出模板，配置目标平台的开发环境，并在「项目 → 导出」中添加对应预设。

## 界面翻译

Godot 自动翻译按钮和标签的文本。新增界面文字时，在 [英文](i18n/en.po) 和 [简体中文](i18n/zh_Hans.po) 翻译文件中添加相同的 `msgid`，分别填写 `msgstr`。在场景或 C# 中将控件的 `Text` 设为该键，例如 `MENU_START_GAME`。新增语言时，在项目设置的本地化翻译列表中注册对应的 `.po` 文件。

可用 `./godot --language en` 或 `./godot --language zh_CN` 预览两种语言。

## 开发与维护

代码、场景资源和验证要求见 [开发规范](AGENTS.md)。

### README 维护

- 用户提示以“新功能”开头时，在 README 的 `Features` 追加功能记录。
- 给已有功能增加细节时，更新对应的功能描述，使其与实际行为一致。
