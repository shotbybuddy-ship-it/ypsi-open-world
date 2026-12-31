using UnityEngine;

namespace LilYpsi.MapData
{
    /// <summary>
    /// Where things are in BuildingFronts.png: 8 columns of wall pieces, 12 rows. Each row is one wall
    /// colour or material. The bottom rows are counted first.
    /// </summary>
    public static class FrontTiles
    {
        public const int Columns = 8, Rows = 12, Size = 2048, Width = Size / Columns, Height = Size / Rows;
        public const int ShopRows = 4, HomeRows = 6, RoofRow = 10, CapRow = 11;

        // Columns in the shop rows.
        public const int Wall = 0, Window = 1, ArchedWindow = 2, ShopWindow = 3, ShopDoor = 4, SmallWindow = 5, SteelDoor = 6, WideWindow = 7;
        // Columns in the home rows. Wall is the same.
        public const int HomeWindow = 1, HomePair = 2, HomeSmall = 3, HomeDoor = 4, HomeShutters = 5, HomeBackDoor = 6;
        // Columns in the roof row.
        public const int Shingles = 0, FlatRoof = 3, Trim = 6, Foundation = 7;
        // Columns in the cap row.
        public const int Cap = 0;

        /// <summary>The shop row that is poured concrete instead of brick.</summary>
        public const int ConcreteRow = 3;

        public static int ShopRow(int colour) => colour % ShopRows;
        public static int HomeRow(int colour) => ShopRows + colour % HomeRows;

        /// <summary>The part of the picture for one piece, a little inside its edges.</summary>
        public static Rect Uv(int column, int row)
        {
            const float inset = 1.5f;
            return new Rect((column * Width + inset) / Size, (row * Height + inset) / Size, (Width - inset * 2f) / Size, (Height - inset * 2f) / Size);
        }
    }
}
