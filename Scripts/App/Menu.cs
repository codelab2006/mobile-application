using Godot;

namespace GameApplication;

public partial class Menu : Control
{
    private Label _failure = null!;

    public override void _Ready()
    {
        _failure = GetNode<Label>("Actions/Failure");
        GetNode<Button>("Actions/Start").Pressed += StartGame;
        GetNode<Button>("Actions/Exit").Pressed += ExitGame;
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not (InputEventKey or InputEventMouse))
            GetViewport().SetInputAsHandled();
    }

    private void StartGame()
    {
        var error = GetTree().ChangeSceneToFile("res://Scenes/Game.tscn");
        if (error != Error.Ok)
        {
            _failure.Show();
            GD.PushError($"Failed to start the game ({error})");
        }
    }

    private void ExitGame()
    {
        GetTree().Quit();
    }
}
