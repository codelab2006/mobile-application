namespace GameApplication;

public interface IConsumable
{
    ItemPose ConsumePose { get; }
    void Consume();
}
