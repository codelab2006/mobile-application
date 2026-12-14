using System;
using System.Threading.Tasks;
using Godot;

public partial class Game : Node2D
{
    private World? _world;

    public override async void _Ready()
    {
        var status = GetNode<Label>("Loading/Status");
        try
        {
            var world = await Task.Run(() => new World());
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

            _world = world;
            status.Hide();
        }
        catch (Exception exception)
        {
            GD.PushError($"Failed to initialize the world. {exception}");
            if (IsInstanceValid(status))
                status.Text = "GAME_LOAD_FAILED";
        }
    }
}
