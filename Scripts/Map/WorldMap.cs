using System;
using Godot;

namespace GameApplication;

public partial class WorldMap : Control
{
    private readonly Color _background = Color.FromHtml("11161d");
    private GamePause _pause = null!;
    private IDisposable? _pauseRequest;
    private World? _world;
    private Player _player = null!;
    private MapTerrain _terrain = null!;
    private MapView _view = null!;
    private Vector2? _dragPosition;
    private Vector2 _dragDelta;
    private bool _zoomed;
    private bool _closing;

    public override void _Ready()
    {
        Resized += ResizeView;
        GetWindow().FocusExited += ResetDrag;
    }

    public void Initialize(World world, Player player, GamePause pause)
    {
        _pause = pause;
        _world = world;
        _player = player;
        _view = new MapView(new Vector2(world.Columns, world.Rows), Size);
        _terrain = new MapTerrain(world);
        world.CellChanged += _terrain.RefreshCell;
        Reveal(world);
    }

    public override void _ExitTree()
    {
        GetWindow().FocusExited -= ResetDrag;
        if (_world != null)
            _world.CellChanged -= _terrain.RefreshCell;
        ReleasePause();
    }

    private void ReleasePause()
    {
        _pauseRequest?.Dispose();
        _pauseRequest = null;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_world != null && !_pause.IsPaused)
            Reveal(_world);
    }

    private void Reveal(World world)
    {
        _terrain.RevealAround((Vector2I)(_player.Position / world.CellSize).Floor());
    }

    public override void _Input(InputEvent @event)
    {
        if (_world == null || (!Visible && _pause.IsPaused))
            return;

        if (@event is InputEventKey { Pressed: true, Echo: false } key &&
            (key.Keycode == Key.M || (Visible && key.Keycode == Key.Escape)))
        {
            if (Visible)
                _closing = true;
            else
            {
                _pauseRequest = _pause.Request();
                Show();
                QueueRedraw();
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        if (!Visible)
            return;

        GetViewport().SetInputAsHandled();
        if (_closing)
            return;

        if (@event is InputEventMouseButton button)
        {
            bool inside = new Rect2(Vector2.Zero, Size).HasPoint(button.Position);
            if (button.ButtonIndex == MouseButton.Left)
                _dragPosition = button.Pressed && inside ? button.Position : null;
            else if (inside && button.Pressed && button.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                _view.ZoomAt(button.Position, WheelInput.Steps(button));
                QueueRedraw();
                _zoomed = true;
            }
        }
        else if (@event is InputEventMouseMotion motion && _dragPosition is Vector2 previous)
        {
            _dragDelta += motion.Position - previous;
            _dragPosition = motion.Position;
        }
    }

    public override void _Process(double delta)
    {
        if (_world == null)
            return;
        if (_terrain.UploadChanges() && Visible)
            QueueRedraw();
        if (!Visible)
            return;

        // 关图帧仍由地图接收输入，下一物理帧再恢复世界。
        if (_closing)
        {
            Hide();
            ResetDrag();
            _closing = false;
            ReleasePause();
            return;
        }

        // 同一帧滚轮优先，丢弃拖动距离但保留最新鼠标位置。
        if (!_zoomed && _dragDelta != Vector2.Zero)
        {
            _view.Pan(_dragDelta);
            QueueRedraw();
        }
        _dragDelta = Vector2.Zero;
        _zoomed = false;
    }

    private void ResetDrag()
    {
        _dragPosition = null;
        _dragDelta = Vector2.Zero;
        _zoomed = false;
    }

    private void ResizeView()
    {
        if (_world == null || Size.X <= 0 || Size.Y <= 0)
            return;

        _view.Resize(Size);
        QueueRedraw();
    }

    public Vector2 CellAt(Vector2 pointer) => _view.CellAt(pointer);

    public override void _Draw()
    {
        if (_world == null)
            return;

        var origin = _view.Origin;
        DrawRect(new Rect2(Vector2.Zero, Size), _background);
        DrawSetTransform(origin, 0, Vector2.One * _view.Zoom);
        DrawRect(new Rect2(Vector2.Zero, _view.MapSize), Colors.Black);
        _terrain.Draw(this, _view.VisibleCells);

        DrawSetTransform(Vector2.Zero);
        var marker = origin + _player.Position / _world.CellSize * _view.Zoom;
        DrawRect(new Rect2(marker - Vector2.One * 5.5f, Vector2.One * 11), Colors.Black);
        DrawRect(new Rect2(marker - Vector2.One * 3.5f, Vector2.One * 7), Colors.Gold);
    }
}
