public static class LevelGridCellRules
{
    public static bool IsTrack(char cell)
    {
        return cell == '0' ||
               cell == '3' ||
               cell == '4' ||
               cell == '5' ||
               cell == '8';
    }
}
