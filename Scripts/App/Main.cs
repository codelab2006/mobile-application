using Godot;

namespace GameApplication;

public partial class Main : Node2D
{
    public override void _Ready()
    {
        var logo = GetNode<TextureRect>("Splash/Logo");
        logo.Modulate = new Color(1, 1, 1, 0);

        var animation = CreateTween().SetTrans(Tween.TransitionType.Sine);
        animation.TweenProperty(logo, "modulate:a", 1f, 0.5);
        animation.TweenInterval(0.8);
        animation.TweenProperty(logo, "modulate:a", 0f, 0.3);
        animation.TweenCallback(Callable.From(OpenMenu));
    }

    private void OpenMenu()
    {
        var error = GetTree().ChangeSceneToFile("res://Scenes/Menu.tscn");
        if (error != Error.Ok)
            GD.PushError($"Failed to open the main menu ({error})");
    }
}
