using Godot;

namespace GameApplication;

public partial class Menu : Control
{
    public override void _Ready()
    {
        GetNode<Button>("Actions/Start").Pressed += StartGame;
        GetNode<Button>("Actions/Exit").Pressed += ExitGame;
    }

    private void StartGame()
    {
        var error = GetTree().ChangeSceneToFile("res://Game.tscn");
        if (error != Error.Ok)
            GD.PushError($"Failed to start the game ({error})");
    }

    private void ExitGame()
    {
        GetTree().Quit();
    }
}
