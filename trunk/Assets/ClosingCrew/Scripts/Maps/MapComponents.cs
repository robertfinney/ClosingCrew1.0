using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>What a marked area of a generated map is (rooms, fixtures, biomes). Used by review, tests and gameplay.</summary>
    public enum MapRoomKind
    {
        GroceryStore, Checkout, Bathroom, BreakRoom, LiquorShop, Freezer, BackRoom, LoadingDock, BackupGenerator, SalesFloor,
        ParkingLot, Road, Neighborhood, House, Bedroom, Garage, Driveway, Mailbox,
        CorporateCampus, CorporateBuilding, Lobby, Elevator, CubicleRow, Cubicle,
        ServiceDesk, Baler,
    }

    /// <summary>Meshes and materials a map is built from: baked assets in the editor, generated on demand at runtime.</summary>
    public interface IMapAssets
    {
        Material Atlas { get; }
        Material LampOff { get; }
        Material LampOn { get; }
        Font Font { get; }
        Mesh Prop(string name);
        /// <summary>The atlas material multiplied by a colour (car paint, mailboxes).</summary>
        Material Tinted(Color c);
    }

    /// <summary>Builds prop meshes from <see cref="MapProps"/> on first use (runtime generation, tests).</summary>
    public class RuntimeMapAssets : IMapAssets
    {
        readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        public RuntimeMapAssets(Material atlas, Material lampOff, Material lampOn, Font font)
        {
            Atlas = atlas; LampOff = lampOff; LampOn = lampOn; Font = font;
        }

        public Material Atlas { get; private set; }
        public Material LampOff { get; private set; }
        public Material LampOn { get; private set; }
        public Font Font { get; private set; }

        public Mesh Prop(string name)
        {
            Mesh m;
            if (!meshes.TryGetValue(name, out m) || m == null) meshes[name] = m = MapProps.Model(name).ToMesh("Prop_" + name);
            return m;
        }

        readonly Dictionary<Color, Material> tints = new Dictionary<Color, Material>();

        public Material Tinted(Color c)
        {
            Material m;
            if (!tints.TryGetValue(c, out m) || m == null)
            {
                m = new Material(Atlas) { name = "Atlas Tint " + ColorUtility.ToHtmlStringRGB(c) };
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Color")) m.SetColor("_Color", c);
                tints[c] = m;
            }
            return m;
        }
    }
}
