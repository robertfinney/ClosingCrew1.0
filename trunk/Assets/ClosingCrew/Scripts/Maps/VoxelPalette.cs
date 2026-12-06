using UnityEngine;

namespace ClosingCrew
{
    /// <summary>The 72 tiles of Art/Maps/Textures/voxel_atlas.png, in atlas order (Tools/MapArt/generate_textures.py).
    /// Tiles are only ever appended, so a value keeps its meaning; rows 6-7 (CarBody...TreadPlate) came with the Style
    /// Guide car models, boxes and carts, row 8 (AsphaltClean...TruckBox) with Juice2 T2: per-cell floor variants (A8),
    /// lighter car roofs (A10) and the freight truck's cargo box (A21). ConcreteWorn (Juice2 round 2, R3: the back-room
    /// floor variant, A8) fills row 8's last cell, so the atlas stays 8 x 9.</summary>
    public enum VoxelTile
    {
        Asphalt, AsphaltStripeZ, AsphaltStripeX, RoadDashX, RoadDashZ, Concrete, Curb, Grass,
        Dirt, Brick, Checker, Drywall, BathTile, Carpet, WoodFloor, SidingBlue,
        SidingTan, SidingGray, RoofDark, RoofRed, CorpPanel, Glass, Metal, Frost,
        GarageDoor, Door, Wood, PlasticWhite, PlasticBlack, Cubicle, Locker, Counter,
        Caution, ProductsA, ProductsB, Bottles, SignRed, Lamp, PalletWood, Cardboard,
        Crosswalk, Driveway, Hedge, Leaves, Bark, Bedding, FreezerGlass, Elevator,
        CarBody, VanFlames, VanStripes, SedanRed, SuvStripe, Chrome, Tire, Headlight,
        Taillight, Grille, CarWindow, CardboardTape, CardboardPrint, CartWire, CartPlastic, TreadPlate,
        AsphaltClean, AsphaltPatch, CheckerWorn, CarRoof, CarRoofRed, CarRoofDark, TruckBox, ConcreteWorn,
    }

    /// <summary>
    /// Voxel materials (byte values stored in a <see cref="VoxelVolume"/>; 0 = empty). Material m draws tile m-1 on every
    /// face unless <see cref="Faces"/> gives it different top / side / bottom tiles (e.g. grass on top, dirt on the sides).
    /// UVs come from the atlas layout: 8 x 9 cells of 288 px, each holding a 256 px tile with a 16 px gutter (2304 x
    /// 2592 px). UVs are fractions of the atlas, so they depend on Columns / Rows but not on the pixel size; growing the
    /// atlas (6 -> 8 rows, then 9 in Juice2 T2) moves every tile's v, so meshes baked before it must be rebuilt (the map
    /// builder does).
    /// </summary>
    public static class VoxelPalette
    {
        public const byte Empty = 0;
        public const int Columns = 8, Rows = 9, CellPx = 288, TilePx = 256, PadPx = 16;
        public const int TileCount = 72;

        public static byte M(VoxelTile t) { return (byte)((int)t + 1); }

        public static VoxelTile TileOf(byte material) { return (VoxelTile)Mathf.Clamp(material - 1, 0, TileCount - 1); }

        /// <summary>Tiles drawn on the top, the sides and the bottom of a voxel of this material.</summary>
        public static void Faces(byte material, out VoxelTile top, out VoxelTile side, out VoxelTile bottom)
        {
            VoxelTile t = TileOf(material);
            top = side = bottom = t;
            switch (t)
            {
                case VoxelTile.Grass: side = bottom = VoxelTile.Dirt; break;
                case VoxelTile.Asphalt: case VoxelTile.AsphaltStripeX: case VoxelTile.AsphaltStripeZ:
                case VoxelTile.RoadDashX: case VoxelTile.RoadDashZ: case VoxelTile.Crosswalk:
                case VoxelTile.AsphaltClean: case VoxelTile.AsphaltPatch:
                    side = bottom = VoxelTile.Asphalt; break;
                case VoxelTile.Concrete: case VoxelTile.ConcreteWorn: side = VoxelTile.Curb; break;
                case VoxelTile.Checker: case VoxelTile.CheckerWorn: case VoxelTile.BathTile: case VoxelTile.Carpet: case VoxelTile.WoodFloor: side = bottom = VoxelTile.Concrete; break;
                case VoxelTile.Hedge: case VoxelTile.Leaves: bottom = VoxelTile.Dirt; break;
                case VoxelTile.ProductsA: case VoxelTile.ProductsB: case VoxelTile.Bottles: top = bottom = VoxelTile.Metal; break;
                case VoxelTile.FreezerGlass: top = bottom = VoxelTile.Metal; break;
                case VoxelTile.Locker: top = bottom = VoxelTile.Metal; break;
                case VoxelTile.Counter: side = VoxelTile.Wood; break;
                case VoxelTile.Bedding: side = VoxelTile.Bedding; bottom = VoxelTile.Wood; break;
                case VoxelTile.GarageDoor: case VoxelTile.Door: case VoxelTile.Elevator: top = bottom = VoxelTile.Metal; break;
                case VoxelTile.Glass: top = bottom = VoxelTile.Metal; break;
                case VoxelTile.SignRed: top = bottom = VoxelTile.Metal; break;
                case VoxelTile.Cardboard: top = VoxelTile.Cardboard; break;
                case VoxelTile.CardboardPrint: top = bottom = VoxelTile.CardboardTape; break;
                // Car tops (Juice2 A10): a flat roof 15 % lighter than the flank instead of the side picture repeated
                // per 10 cm voxel, so every car shows roof / flank / rocker-shadow steps. The dark baked jobs (warm
                // near-black since A10) get the dark roof, underneath stays black.
                case VoxelTile.CarBody: top = VoxelTile.CarRoof; break;
                case VoxelTile.SedanRed: top = VoxelTile.CarRoofRed; break;
                case VoxelTile.VanFlames: case VoxelTile.VanStripes: case VoxelTile.SuvStripe: top = VoxelTile.CarRoofDark; bottom = VoxelTile.PlasticBlack; break;
                case VoxelTile.TruckBox: top = VoxelTile.Metal; bottom = VoxelTile.PlasticBlack; break;
                case VoxelTile.Tire: top = bottom = VoxelTile.PlasticBlack; break;
            }
        }

        /// <summary>Metres one copy of a tile covers on a side face (width, height). Zero = one tile per voxel face
        /// (bricks, siding, glass panes: every block keeps its own inked outline). Pictures that must read as one image
        /// - stocked shelves, bottle racks, doors, lockers - stretch across the face instead of repeating per voxel
        /// (eval D5).</summary>
        public static Vector2 SideTileMetres(VoxelTile t)
        {
            switch (t)
            {
                case VoxelTile.ProductsA: case VoxelTile.ProductsB: return new Vector2(1f, 1.5f);
                case VoxelTile.Bottles: return new Vector2(1f, 1.5f);
                case VoxelTile.FreezerGlass: return new Vector2(1f, 1.75f);
                case VoxelTile.Locker: return new Vector2(0.6f, 1.9f);
                case VoxelTile.Door: return new Vector2(1f, 2.2f);
                case VoxelTile.GarageDoor: return new Vector2(5f, 2.5f);
                case VoxelTile.Elevator: return new Vector2(2f, 2.4f);
                case VoxelTile.Cubicle: return new Vector2(1.2f, 1.5f);
                case VoxelTile.Bedding: return new Vector2(1.5f, 0.3f);
                case VoxelTile.SignRed: return new Vector2(4f, 1.5f);
                // Car sides (MapProps car models, 0.1 m voxels): one paint picture per span, its bottom at the rocker; the
                // heights match the bodies (CarBody / SedanRed / SuvStripe 0.6 m, van 1.7 m).
                case VoxelTile.CarBody: case VoxelTile.SedanRed: return new Vector2(2f, 0.6f);
                case VoxelTile.VanFlames: case VoxelTile.VanStripes: return new Vector2(2.4f, 1.7f);
                case VoxelTile.SuvStripe: return new Vector2(1f, 0.6f);
                case VoxelTile.CarWindow: return new Vector2(1.2f, 0.5f);
                case VoxelTile.Tire: return new Vector2(0.7f, 0.7f);       // one whole wheel on a 0.7 m wheel
                case VoxelTile.TruckBox: return new Vector2(6.4f, 2.7f);   // the freight truck's whole cargo-box side (MapProps "BoxTruck")
                default: return Vector2.zero;
            }
        }

        /// <summary>Lot and road asphalt in any of its per-cell variants (Juice2 A8), plain or painted with lines.</summary>
        public static bool IsAsphalt(VoxelTile t)
        {
            switch (t)
            {
                case VoxelTile.Asphalt: case VoxelTile.AsphaltClean: case VoxelTile.AsphaltPatch:
                case VoxelTile.AsphaltStripeX: case VoxelTile.AsphaltStripeZ: return true;
                default: return false;
            }
        }

        /// <summary>UV rectangle (min, max) of a tile's inner 256 px, origin bottom-left.</summary>
        public static Rect TileUV(VoxelTile t)
        {
            int i = (int)t;
            int col = i % Columns, row = i / Columns;
            float w = Columns * CellPx, h = Rows * CellPx;
            float u0 = (col * CellPx + PadPx) / w, u1 = (col * CellPx + PadPx + TilePx) / w;
            float v1 = 1f - (row * CellPx + PadPx) / h, v0 = 1f - (row * CellPx + PadPx + TilePx) / h;
            return Rect.MinMaxRect(u0, v0, u1, v1);
        }
    }
}
