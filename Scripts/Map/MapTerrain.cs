using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using Godot;

namespace GameApplication;

public sealed class MapTerrain
{
    private readonly int _chunkSize = 120;
    private readonly int _radius = 7;
    private readonly int _uploadsPerFrame = 4;
    private readonly World _world;
    private readonly Chunk?[,] _chunks;
    private readonly Queue<Chunk> _pending = new();
    private Vector2I? _lastCell;
    private int _detachedRevision;

    public MapTerrain(World world)
    {
        _world = world;
        _chunks = new Chunk[(world.Rows + _chunkSize - 1) / _chunkSize,
            (world.Columns + _chunkSize - 1) / _chunkSize];
    }

    public void RevealAround(Vector2I center)
    {
        if (_lastCell == center)
            return;

        _lastCell = center;
        int bottom = Math.Min(_world.Rows - 1, center.Y + _radius);
        int right = Math.Min(_world.Columns - 1, center.X + _radius);
        for (int row = Math.Max(0, center.Y - _radius); row <= bottom; row++)
        {
            for (int column = Math.Max(0, center.X - _radius); column <= right; column++)
                UpdateCell(row, column, reveal: true);
        }
    }

    public void MarkDetached() => _detachedRevision = _world.Revision;

    public void RefreshChanges()
    {
        foreach (var chunk in _chunks)
        {
            if (chunk == null || !_world.HasChangesSince(chunk.Bounds, _detachedRevision))
                continue;
            for (int row = chunk.Bounds.Position.Y; row < chunk.Bounds.End.Y; row++)
                for (int column = chunk.Bounds.Position.X; column < chunk.Bounds.End.X; column++)
                    RefreshCell(row, column);
        }
    }

    public void RefreshCell(int row, int column) => UpdateCell(row, column, reveal: false);

    private void UpdateCell(int row, int column, bool reveal)
    {
        int y = row / _chunkSize;
        int x = column / _chunkSize;
        var chunk = _chunks[y, x];
        if (chunk == null)
        {
            if (!reveal)
                return;

            var origin = new Vector2I(x, y) * _chunkSize;
            var size = new Vector2I(Math.Min(_chunkSize, _world.Columns - origin.X),
                Math.Min(_chunkSize, _world.Rows - origin.Y));
            chunk = new Chunk(new Rect2I(origin, size));
            _chunks[y, x] = chunk;
        }

        int offset = ((row - chunk.Bounds.Position.Y) * chunk.Bounds.Size.X + column - chunk.Bounds.Position.X) * 4;
        // 透明像素代表未探索。地形编辑只更新已探索部分，不能借此揭开黑雾。
        bool explored = chunk.Pixels[offset + 3] != 0;
        if (reveal ? explored : !explored)
            return;

        uint rgba = TerrainMaterials.MapColor(_world[row, column]);
        BinaryPrimitives.WriteUInt32BigEndian(chunk.Pixels.AsSpan(offset), rgba);
        if (!chunk.Pending)
        {
            chunk.Pending = true;
            _pending.Enqueue(chunk);
        }
    }

    public bool UploadChanges()
    {
        int count = Math.Min(_uploadsPerFrame, _pending.Count);
        for (int i = 0; i < count; i++)
            _pending.Dequeue().Upload();
        return count > 0;
    }

    public void Draw(CanvasItem canvas, Rect2 view)
    {
        foreach (var chunk in _chunks)
        {
            if (chunk?.Texture != null && view.Intersects(chunk.Bounds))
                canvas.DrawTexture(chunk.Texture, chunk.Bounds.Position);
        }
    }

    private sealed class Chunk(Rect2I bounds)
    {
        public Rect2I Bounds { get; } = bounds;
        public byte[] Pixels { get; } = new byte[bounds.Size.X * bounds.Size.Y * 4];
        public ImageTexture? Texture { get; private set; }
        public bool Pending { get; set; }

        public void Upload()
        {
            using var image = Image.CreateFromData(Bounds.Size.X, Bounds.Size.Y, false, Image.Format.Rgba8, Pixels);
            if (Texture == null)
                Texture = ImageTexture.CreateFromImage(image);
            else
                Texture.Update(image);
            Pending = false;
        }
    }
}
