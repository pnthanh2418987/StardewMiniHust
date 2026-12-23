using StardewMini.Core.Domain;

namespace StardewMini.UnityApp
{
    public static class FarmGridViewExtensions
    {
        public static void Refresh(this FarmGridView gridView, FarmGrid grid)
        {
            if (gridView == null || grid == null) return;

            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    var coord = new GridCoord(x, y);
                    gridView.RefreshTile(grid.GetTile(x, y), coord);
                }
            }
        }
    }
}