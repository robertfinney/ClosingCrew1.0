using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>What was generated: seed, layout choices and counts (shown in review, checked by tests).</summary>
    public class MapInfo : MonoBehaviour
    {
        public int mapIndex;
        public int seed;
        [Tooltip("+1: neighborhood east of the store, corporate campus west; -1: mirrored.")]
        public int neighborhoodSide = 1;
        public int checkoutLanes;
        public int houses;
        public int corporateBuildings;
        public int cubicles;
        public int streetLights;
        public int parkedCars;
        public bool aislesEastWest;
        public Bounds bounds;

        public List<MapRoom> Rooms(MapRoomKind kind)
        {
            List<MapRoom> r = new List<MapRoom>();
            foreach (MapRoom m in GetComponentsInChildren<MapRoom>(true)) if (m.kind == kind) r.Add(m);
            return r;
        }

        public string Summary
        {
            get
            {
                return "Map" + mapIndex + " (seed " + seed + "): store with " + checkoutLanes + " checkouts, " + houses + " homes, " + corporateBuildings +
                       " corporate building" + (corporateBuildings == 1 ? "" : "s") + " (" + cubicles + " cubicles), " + streetLights + " street lights, " + parkedCars + " parked cars";
            }
        }
    }
}
