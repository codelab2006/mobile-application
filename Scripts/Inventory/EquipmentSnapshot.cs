namespace GameApplication;

public readonly struct EquipmentSnapshot(Item? item, long revision)
{
    public Item? Item { get; } = item;
    public long Revision { get; } = revision;
}
