namespace ConsoleOS.Core.Services;

public static class GridNavigationHelper
{
    public enum MoveDirection
    {
        Up,
        Down,
        Left,
        Right
    }

    public static int MoveIndexInGrid(int currentIndex, int totalCount, int columns, MoveDirection direction)
    {
        if (totalCount <= 0) return -1;
        if (currentIndex < 0 || currentIndex >= totalCount) return 0;
        if (columns <= 0) columns = 1;

        return direction switch
        {
            MoveDirection.Left => currentIndex > 0 ? currentIndex - 1 : 0,
            MoveDirection.Right => currentIndex + 1 < totalCount ? currentIndex + 1 : totalCount - 1,
            MoveDirection.Up => currentIndex - columns >= 0 ? currentIndex - columns : currentIndex,
            MoveDirection.Down => currentIndex + columns < totalCount ? currentIndex + columns : currentIndex,
            _ => currentIndex
        };
    }
}
