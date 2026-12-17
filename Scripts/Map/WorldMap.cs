using System;
using Godot;

namespace GameApplication;

public partial class WorldMap : Control
{
    private readonly Color _background = Color.FromHtml("11161d");
    private Func<GamePause> _getPause = null!;
    private InputScope _scope;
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
    private bool _syncingVisibility;
    private bool _visibilityPending;

    public override void _EnterTree()
    {
        Resized += ResizeView;
        GetWindow().FocusExited += ResetDrag;
        if (_world != null)
            Attach(_world);
    }

    public void Initialize(World world, Player player, GamePause pause)
    {
        Initialize(world, player, () => pause);
    }

    public void Initialize(World world, Player player, Func<GamePause> getPause, InputScope scope = default)
    {
        _scope = scope;
        _getPause = getPause;
        _world = world;
        _player = player;
        _player.TreeExited += QueueRedraw;
        _player.TreeEntered += QueueRedraw;
        _view = new MapView(new Vector2(world.Columns, world.Rows), Size);
        _terrain = new MapTerrain(world);
        if (IsInsideTree())
            Attach(world);
    }

    private void Attach(World world)
    {
        _pause = _getPause();
        world.CellChanged += _terrain.RefreshCell;
        _terrain.RefreshChanges();
        ResizeView();
        VisibilityChanged += SyncVisibility;
        SyncVisibility();
        Reveal(world);
    }

    private void SyncVisibility()
    {
        if (_syncingVisibility)
        {
            _visibilityPending = true;
            return;
        }

        _syncingVisibility = true;
        try
        {
            ApplyVisibility();
            // 暂停通知可能同步改变显隐。请求完成后复查一次，反复切换留到下一帧。
            if (_visibilityPending)
                ApplyVisibility();
        }
        finally
        {
            _syncingVisibility = false;
        }
    }

    private void ApplyVisibility()
    {
        _visibilityPending = false;
        if (IsVisibleInTree())
        {
            _pauseRequest ??= _pause.Request();
            if (!IsInsideTree())
            {
                ReleasePause();
                return;
            }
            QueueRedraw();
            return;
        }

        // 父层临时隐藏时保留地图开关状态，已请求关闭的地图则立即完成关闭。
        FinishClose();
        ResetDrag();
        ReleasePause();
    }

    public override void _ExitTree()
    {
        Resized -= ResizeView;
        GetWindow().FocusExited -= ResetDrag;
        ResetDrag();
        FinishClose();
        if (_world != null)
        {
            VisibilityChanged -= SyncVisibility;
            _world.CellChanged -= _terrain.RefreshCell;
            _terrain.MarkDetached();
        }
        ReleasePause();
    }

    private void FinishClose()
    {
        if (!_closing)
            return;

        _closing = false;
        Hide();
    }

    private void ReleasePause()
    {
        var request = _pauseRequest;
        _pauseRequest = null;
        request?.Dispose();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_world != null && !_pause.IsPaused)
            Reveal(_world);
    }

    private bool HasPlayer => IsInstanceValid(_player) && _player.IsInsideTree() && !_player.IsQueuedForDeletion();

    private void Reveal(World world)
    {
        if (HasPlayer)
            _terrain.RevealAround(world.PositionToCell(_player.Position));
    }

    public bool CanReceiveInput()
    {
        if (_world == null || !GameInput.IsActive(this) || GetCanvasLayerNode()?.Visible == false)
            return false;

        return Visible ? IsVisibleInTree() : !_pause.IsPaused;
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not (InputEventKey or InputEventMouse) || !CanReceiveInput())
            return;

        if (GameInput.IsPressed(@event, GameInput.ToggleMap, Visible, _scope) ||
            (Visible && GameInput.IsPressed(@event, GameInput.CloseMap, mapOpen: true)))
        {
            if (Visible)
                _closing = true;
            else
                Show();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (!Visible)
            return;

        GetViewport().SetInputAsHandled();
        if (_closing)
            return;

        float steps = WheelInput.Steps(@event, GameInput.MapZoomIn, GameInput.MapZoomOut, mapOpen: true);
        if (steps != 0)
        {
            var pointer = @event is InputEventMouse mouse ? mouse.Position : GetViewport().GetMousePosition();
            if (new Rect2(Vector2.Zero, Size).HasPoint(pointer))
            {
                _view.ZoomAt(pointer, steps);
                QueueRedraw();
                _zoomed = true;
            }
        }
        else if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
        {
            bool inside = new Rect2(Vector2.Zero, Size).HasPoint(button.Position);
            _dragPosition = button.Pressed && inside ? button.Position : null;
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
        if (_visibilityPending)
            SyncVisibility();
        if (_terrain.UploadChanges() && Visible)
            QueueRedraw();
        if (!Visible)
            return;

        // 关图帧仍由地图接收输入，下一物理帧再恢复世界。
        if (_closing)
        {
            FinishClose();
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

        if (!HasPlayer)
            return;

        DrawSetTransform(Vector2.Zero);
        var marker = origin + _player.Position / _world.CellSize * _view.Zoom;
        DrawRect(new Rect2(marker - Vector2.One * 5.5f, Vector2.One * 11), Colors.Black);
        DrawRect(new Rect2(marker - Vector2.One * 3.5f, Vector2.One * 7), Colors.Gold);
    }
}
