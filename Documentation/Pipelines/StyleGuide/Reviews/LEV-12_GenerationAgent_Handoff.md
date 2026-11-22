## LEV-12 ready for the Windows session

**Branch:** `ticket/LEV-12-world-textures-cars` (not pushed)
**Clone:** `/paperclip/work/LEV-12` (based on `6feea97d`, batch 2)

**Commits**
1. `b4ccaa1e` Map atlas: 2x resolution, detailed tiles, 8x8 layout with 16 new tiles
2. `0ec98131` Map props: CustomVan, Sedan, ClassicSUV and an upgraded Car
3. `e745df1e` MapGenerator: pick car model and paint job per car from a separate Random

Only the four files listed in the ticket changed.

### What changed
- **Map textures (item g):** `generate_textures.py` now runs at SCALE 4: 256 px tiles in 288 px cells with a 16 px gutter, giving a 2304 x 2304 atlas. Every tile keeps its colours, ink and hatching and gains detail at the new resolution:
  - Asphalt: aggregate, sealed and hairline cracks, a faint oil stain. These carry into the stripe, dash and crosswalk tiles, and the paint there is chipped.
  - Brick: lit edges, pits, chipped corners, cracked bricks, eroded mortar.
  - Floors: scuffed and flecked checker tile, chipped bath tile, carpet pile and stains, nailed boards with grain on the wood floor.
  - Siding and shingles: warped boards and nail heads on siding; torn tabs, lost granules and moss on shingles.
  - Metal: rivets, rust and scratches. Products get labels, caps and price tags; bottles get foil and labels.
  - Other tiles got similar passes.
- **Atlas 8x8 (64 tiles):** 16 tiles are appended at indices 48-63 in the order you asked for (CarBody … TreadPlate). Indices 0-47 are unchanged.
  - `VoxelPalette`: Rows = 8, TileCount = 64, CellPx/TilePx/PadPx = 288/256/16, plus the new enum entries.
  - Face mappings: CardboardPrint gets a CardboardTape top. The black paint jobs and tyres get a PlasticBlack top so the side picture doesn't repeat on the roof.
  - `SideTileMetres` spans for the car tiles: the Tire tile is one whole wheel stretched over each 0.7 m wheel, and each paint tile is one picture per span of a car's side.
  - `atlas.json` also writes `padPx`.
- **Cars (item o):** all four models use 0.1 m voxels, with tyres, chrome or black bumpers, a grille, headlights and taillights.
  - `Sedan`: SedanRed, untinted. `SedanPaint`: CarBody, tinted.
  - `ClassicSUV`: black with the tan stripe, a light cap and tread-plate running boards, untinted. `ClassicSUVPaint`: CarBody, tinted.
  - `CustomVan`: flames, untinted. `CustomVanStripes`: stripes, untinted. The van has a porthole window and chrome side pipes.
  - `Car`: upgraded, CarBody, tinted.
  - Size: at most 1.9 m wide, 4.8 m long and 2.0 m tall. The free width between a stall's stripe cells is 2 m (cars sit at x+2), and the garage is 5.5 x 6.5 m with a 2.5 m ceiling.
- **`MapGenerator.ParkedCar()`:** used for both stall cars and garage cars. The mix is Sedan 40 %, ClassicSUV 25 %, CustomVan 15 %, Car 20 %. It draws from `new System.Random(info.seed * 7919 + carIndex++)`.

### Decisions I made to keep existing maps valid
- **The shared rng still makes exactly one `CarPaint` draw per car**, as before, and that colour tints the CarBody jobs. Dropping the draw would have shifted every later random number and changed homes, roofs and layout. So layout stays identical, and the old cars keep their colours.
- **The UVs are not identical to the old atlas.** Changing the scale alone leaves normalized UVs unchanged, but going from 6 to 8 rows moves every tile's v. `TileUV` works this out from `Rows`, so meshes built at runtime are fine, but **baked prop meshes and map prefabs must be rebuilt.** You were going to rebuild the maps anyway.
- To get each paint picture to line up, the CarBody, SedanRed and SuvStripe bodies are 0.6 m tall and the van body is 1.7 m, matching the spans.

### Please check or fix on Windows
1. **Required one-line change in a file I don't own:** `Scripts/Editor/MapPipelineBuilder.cs:95` sets `ti.maxTextureSize = 2048`. The atlas is now 2304 px, so Unity would shrink it and lose most of the new detail. Please change it to `4096`.
2. **Text in the box tile:** CardboardPrint uses SVG `<text>` for "THIS SIDE UP", "SND" and the barcode digits, with Georgia / Times New Roman as the fonts. Check how they render in Edge.
3. **Things to look at in the render:**
   - Above the van's cab windows and porthole, the paint picture restarts because of how the mesher anchors it. I kept the bottom of the van tiles plain so that strip only shows black.
   - The van's 1.5 m windshield is wider than the 1.2 m CarWindow span, so a pillar line shows near one edge.
   - The flames point backwards on one side and forwards on the other, depending on which way the mesher runs along each side.
4. Cars in along-X stall rows now stick out up to 0.15 m (the 4.8 m van) past the stall's painted depth. They don't touch the next car, and the existing pole and corral checks use thresholds that still hold.

### Verification
- **Done here:** `python3 -m py_compile` passes. The full atlas SVG (64 tiles) parses as valid XML. The tile names match the enum names in `Map_IsTexturedVoxels_InTheSharedArtStyle`. A script confirmed that every car box sits on the 0.1 m grid inside its model and that the UVs from the Python generator and C# `TileUV` match.
- **Not done:** I didn't render the atlas, compile the C# or run the tests, because Unity, Edge and a C# compiler aren't available here.
- **Not written:** I didn't write `StyleGuideGenerationLog.md`, because the ticket limited me to four files.