using Godot;

namespace GameApplication;

public partial class WorldMap : Control
{
    private readonly float _margin = 64f;
    private readonly float _maximumZoom = 12f;
    private readonly Color _background = Color.FromHtml("11161d");
    private World? _world;
    private Player _player = null!;
    private MapTerrain _terrain = null!;
    private Vector2 _mapSize;
    private Vector2 _center;
    private float _minimumZoom;
    private float _zoom;
    private Vector2? _dragPosition;
    private Vector2 _dragDelta;
    private bool _zoomed;
    private bool _closing;

    public override void _Ready()
    {
        Resized += ResizeView;
        GetWindow().FocusExited += ResetDrag;
    }

    public void Initialize(World world, Player player)
    {
        _world = world;
        _player = player;
        _mapSize = new Vector2(world.Columns, world.Rows);
        _terrain = new MapTerrain(world);
        world.CellChanged += _terrain.RefreshCell;
        _center = _mapSize / 2;
        ResizeView();
        Reveal(world);
    }

    public override void _ExitTree()
    {
        GetWindow().FocusExited -= ResetDrag;
        if (_world != null)
            _world.CellChanged -= _terrain.RefreshCell;
        if (Visible)
            GetTree().Paused = false;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_world != null && !GetTree().Paused)
            Reveal(_world);
    }

    private void Reveal(World world)
    {
        _terrain.RevealAround((Vector2I)(_player.Position / world.CellSize).Floor());
    }

    public override void _Input(InputEvent @event)
    {
        if (_world == null || (!Visible && GetTree().Paused))
            return;

        if (@event is InputEventKey { Pressed: true, Echo: false } key &&
            (key.Keycode == Key.M || (Visible && key.Keycode == Key.Escape)))
        {
            if (Visible)
                _closing = true;
            else
            {
                GetTree().Paused = true;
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
                float steps = button.Factor > 0 ? button.Factor : 1f;
                ZoomAt(button.Position, button.ButtonIndex == MouseButton.WheelUp ? steps : -steps);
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
            GetTree().Paused = false;
            return;
        }

        // 同一帧滚轮优先，丢弃拖动距离但保留最新鼠标位置。
        if (!_zoomed && _dragDelta != Vector2.Zero)
            LookAtCell(_center - _dragDelta / _zoom);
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

        bool fit = _zoom == _minimumZoom;
        var available = (Size - Vector2.One * (2 * _margin)).Max(Vector2.One);
        _minimumZoom = Mathf.Min(available.X / _mapSize.X, available.Y / _mapSize.Y);
        _zoom = fit ? _minimumZoom : Mathf.Max(_minimumZoom, _zoom);
        LookAtCell(_center);
    }

    private void ZoomAt(Vector2 pointer, float steps)
    {
        float zoom = Mathf.Clamp(_zoom * Mathf.Pow(1.25f, steps), _minimumZoom, _maximumZoom);
        var offset = pointer - Size / 2;
        var anchor = _center + offset / _zoom;
        _zoom = zoom;
        LookAtCell(anchor - offset / _zoom);
    }

    private void LookAtCell(Vector2 target)
    {
        var halfView = Size / (2 * _zoom);
        var limit = halfView.Min(_mapSize / 2);
        _center = target.Clamp(limit, _mapSize - limit);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_world == null)
            return;

        var origin = Size / 2 - _center * _zoom;
        DrawRect(new Rect2(Vector2.Zero, Size), _background);
        DrawSetTransform(origin, 0, Vector2.One * _zoom);
        DrawRect(new Rect2(Vector2.Zero, _mapSize), Colors.Black);
        _terrain.Draw(this, new Rect2(-origin / _zoom, Size / _zoom));

        DrawSetTransform(Vector2.Zero);
        var marker = origin + _player.Position / _world.CellSize * _zoom;
        DrawRect(new Rect2(marker - Vector2.One * 5.5f, Vector2.One * 11), Colors.Black);
        DrawRect(new Rect2(marker - Vector2.One * 3.5f, Vector2.One * 7), Colors.Gold);
    }
}
