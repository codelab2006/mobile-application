using Godot;

namespace GameApplication;

public sealed class MapView
{
    private readonly float _margin = 64f;
    private readonly float _maximumZoom = 12f;
    private Vector2 _size;
    private Vector2 _center;
    private float _minimumZoom;

    public Vector2 MapSize { get; }
    public float Zoom { get; private set; }
    public Vector2 Origin => _size / 2 - _center * Zoom;
    public Rect2 VisibleCells => new(-Origin / Zoom, _size / Zoom);

    public MapView(Vector2 mapSize, Vector2 size)
    {
        MapSize = mapSize;
        _center = mapSize / 2;
        Resize(size.Max(Vector2.One));
    }

    public void Resize(Vector2 size)
    {
        if (size.X <= 0 || size.Y <= 0)
            return;

        bool fit = Zoom == _minimumZoom;
        _size = size;
        var available = (size - Vector2.One * (2 * _margin)).Max(Vector2.One);
        _minimumZoom = Mathf.Min(_maximumZoom, Mathf.Min(available.X / MapSize.X, available.Y / MapSize.Y));
        Zoom = fit ? _minimumZoom : Mathf.Max(_minimumZoom, Zoom);
        LookAtCell(_center);
    }

    public Vector2 CellAt(Vector2 pointer) => _center + (pointer - _size / 2) / Zoom;

    public void ZoomAt(Vector2 pointer, float steps)
    {
        var anchor = CellAt(pointer);
        Zoom = Mathf.Clamp(Zoom * Mathf.Pow(1.25f, steps), _minimumZoom, _maximumZoom);
        LookAtCell(anchor - (pointer - _size / 2) / Zoom);
    }

    public void Pan(Vector2 pixels) => LookAtCell(_center - pixels / Zoom);

    private void LookAtCell(Vector2 target)
    {
        var limit = (_size / (2 * Zoom)).Min(MapSize / 2);
        _center = target.Clamp(limit, MapSize - limit);
    }
}
