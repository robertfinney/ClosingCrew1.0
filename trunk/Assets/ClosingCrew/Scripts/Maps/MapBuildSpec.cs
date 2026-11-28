namespace ClosingCrew
{
    /// <summary>
    /// The seed and layout of each generated map (Map1, Map2, ...), shared by the Map Pipeline's Build All and the tests
    /// that regenerate a map to compare it with its prefab (LEV-46).
    /// </summary>
    public static class MapBuildSpec
    {
        /// <summary>One seed per generated map (Map1, Map2, ...). Chosen so the maps differ: neighbourhood on either side,
        /// one or two office buildings, 8-9 checkout lanes, different homes and lots.</summary>
        public static readonly int[] Seeds = { 1101, 2207, 3313 };

        /// <summary>The layout of each map (the seed then varies homes, bedrooms, sidings, roofs, cars and trees).</summary>
        public static readonly MapOptions[] Options =
        {
            new MapOptions { neighborhoodSide = 1, officeBuildings = 2, checkoutLanes = 9, streets = 2, aisles = 1 },
            new MapOptions { neighborhoodSide = -1, officeBuildings = 1, checkoutLanes = 8, streets = 3, aisles = 2 },
            new MapOptions { neighborhoodSide = 1, officeBuildings = 1, checkoutLanes = 9, streets = 3, aisles = 2 },
        };
    }
}
