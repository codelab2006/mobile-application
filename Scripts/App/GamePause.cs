using System;
using Godot;

namespace GameApplication;

public sealed class GamePause(SceneTree tree) : IDisposable
{
    private int _requests;
    private bool _wasPaused;
    private bool _disposed;

    public bool IsPaused => tree.Paused;

    // 每个界面只释放自己的请求，最后一个请求结束时恢复原状态。
    public IDisposable Request()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_requests++ == 0)
        {
            _wasPaused = tree.Paused;
            tree.Paused = true;
        }
        return new PauseRequest(this);
    }

    private void Release()
    {
        if (!_disposed && --_requests == 0)
            tree.Paused = _wasPaused;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (_requests > 0)
            tree.Paused = _wasPaused;
    }

    private sealed class PauseRequest(GamePause owner) : IDisposable
    {
        private GamePause? _owner = owner;

        public void Dispose()
        {
            var current = _owner;
            _owner = null;
            current?.Release();
        }
    }
}
