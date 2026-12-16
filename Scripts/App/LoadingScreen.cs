using System;
using Godot;

namespace GameApplication;

public partial class LoadingScreen : CanvasLayer
{
    private Label? _status;
    private ColorRect? _background;

    public override void _Ready()
    {
        _status = GetNodeOrNull<Label>("Status");
        _background = GetNodeOrNull<ColorRect>("Background");
    }

    public void Validate()
    {
        if (_status == null || _background == null)
            throw new InvalidOperationException("Missing Loading/Status or Loading/Background");
    }

    public void ShowWorldCreation() => _status!.Text = "GAME_CREATING_WORLD";

    public void ShowFailure()
    {
        // 加载界面自身缺失时也要遮住未初始化的世界，并保留可见错误提示。
        if (_background == null)
        {
            _background = new ColorRect { Name = "Background", Color = Colors.Black };
            AddChild(_background);
            MoveChild(_background, 0);
            _background.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        }
        if (_status == null)
        {
            _status = new Label
            {
                Name = "Status",
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            AddChild(_status);
            _status.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            _status.AddThemeFontSizeOverride("font_size", 56);
        }
        _status.Text = "GAME_LOAD_FAILED";
        Show();
    }
}
