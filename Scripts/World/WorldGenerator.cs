namespace GameApplication;

public static class WorldGenerator
{
    public static WorldUnit[,] Generate(WorldSettings settings)
    {
        // 地表以上保留数组默认值，初始地形不产生编辑通知。
        var units = new WorldUnit[settings.Rows, settings.Columns];
        var ground = new WorldUnit(UnitSBG.Black, UnitBG.Dirt, UnitFG.Dirt);
        for (int row = settings.HorizonRow; row < settings.Rows; row++)
        {
            for (int column = 0; column < settings.Columns; column++)
                units[row, column] = ground;
        }
        return units;
    }
}
