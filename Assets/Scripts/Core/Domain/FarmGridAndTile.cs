using System;

namespace StardewMini.Core.Domain
{
    public sealed class FarmTile
    {
        public GridCoord Coord { get; }
        public SoilState SoilState { get; set; }
        public CropBase Crop { get; set; }

        public bool HasCrop => Crop != null;

        public FarmTile(GridCoord coord, SoilState soilState = SoilState.Grass)
        {
            Coord = coord;
            SoilState = soilState;
        }

        public void Till()
        {
            if (SoilState == SoilState.Grass)
            {
                SoilState = SoilState.Tilled;
            }
        }

        public void Water()
        {
            if (SoilState != SoilState.Grass)
            {
                SoilState = SoilState.Watered;
                if (Crop != null)
                {
                    Crop.IsWateredToday = true;
                }
            }
        }

        public void Plant(CropBase crop)
        {
            if (crop == null) throw new ArgumentNullException(nameof(crop));
            if (SoilState == SoilState.Grass)
                throw new StardewDomainException($"Cannot plant on untilled grass tile {Coord}.");
            if (Crop != null)
                throw new StardewDomainException($"Tile {Coord} already has a crop.");

            Crop = crop;
            if (SoilState == SoilState.Watered)
            {
                Crop.IsWateredToday = true;
            }
        }

        public int Harvest()
        {
            if (Crop == null) return 0;
            if (!Crop.OnHarvest(out int gold)) return 0;

            if (Crop is SingleHarvestCrop)
            {
                Crop = null;
                SoilState = SoilState.Tilled;
            }
            else if (SoilState == SoilState.Watered)
            {
                SoilState = SoilState.Tilled;
            }

            return gold;
        }

        public void AdvanceDay(bool isRainy)
        {
            if (Crop != null)
            {
                Crop.AdvanceDay(isRainy);
            }

            if (isRainy && SoilState != SoilState.Grass)
            {
                SoilState = SoilState.Watered;
            }
            else if (SoilState == SoilState.Watered)
            {
                SoilState = SoilState.Tilled;
            }
        }
    }

    public sealed class FarmGrid
    {
        private readonly FarmTile[,] _tiles;

        public int Width { get; }
        public int Height { get; }

        public FarmGrid(int width, int height)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));

            Width = width;
            Height = height;
            _tiles = new FarmTile[width, height];
            Reset();
        }

        public bool InBounds(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;

        public FarmTile GetTile(int x, int y)
        {
            if (!InBounds(x, y))
                throw new ArgumentOutOfRangeException($"Coordinate ({x}, {y}) is outside grid [{Width}x{Height}].");

            return _tiles[x, y];
        }

        public void Reset()
        {
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    _tiles[x, y] = new FarmTile(new GridCoord(x, y), SoilState.Grass);
                }
            }
        }
    }
}