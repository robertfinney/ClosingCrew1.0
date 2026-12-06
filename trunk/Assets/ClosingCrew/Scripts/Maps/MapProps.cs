using System;
using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Every map prop as a voxel model (Map Generator Pipeline). Each model's front faces -z and its pivot is the centre
    /// of its footprint on the floor. The map builder bakes these to mesh assets; <see cref="RuntimeMapAssets"/> builds
    /// them on demand.
    /// Cars (Style Guide item o): "Car", "Sedan", "ClassicSUV" and "CustomVan" are built at 0.1 m voxels from the car
    /// tiles (tyres, chrome, lamps, grille, glass, paint) and come in paint jobs - one model per job, since a job is a
    /// different tile. Jobs baked into tiles (Sedan red, ClassicSUV black with the tan stripe, CustomVan flames or
    /// stripes) are placed untinted; the CarBody jobs ("Car", "SedanPaint", "ClassicSUVPaint") are meant to be tinted
    /// with a paint colour. Bodies are 0.6 m tall (the van's 1.7 m) to match the paint tiles' side spans. Every car is at
    /// most 1.9 m wide, 4.8 m long and 2 m tall: it fits the 2 m clear width between the stripes of a 3 m x 5.5 m
    /// parking stall and a home garage (5 m door, 5.5 m x 6.5 m, 2.5 m high).
    /// Juice2 A10: car tops wear a flat roof tile 15 % lighter than the flank (VoxelPalette.Faces), the hatchback, sedan
    /// and SUV get a chrome trim line under the glass, and <see cref="LampSpots"/> gives the map each car's lamp glows.
    /// </summary>
    public static class MapProps
    {
        static readonly Dictionary<string, Func<VoxelModel>> Builders = new Dictionary<string, Func<VoxelModel>>
        {
            // ---------------------------------------------------------------- grocery store
            { "ShelfRun", () => new VoxelModel(0.25f, 1f, 1.75f, 2f)
                .Box(0, 0, 0, 1, 1.5f, 1, VoxelTile.ProductsA).Box(0, 0, 1, 1, 1.5f, 1, VoxelTile.ProductsB)
                .Box(0, 1.5f, 0, 1, 0.25f, 2, VoxelTile.Metal) },
            { "Checkout", () => new VoxelModel(0.1f, 0.9f, 2.6f, 2.6f)
                .Box(0, 0, 0, 0.9f, 0.9f, 2.4f, VoxelTile.Counter).Box(0.1f, 0.9f, 0.6f, 0.7f, 0.1f, 1.7f, VoxelTile.PlasticBlack)
                .Box(0.2f, 0.9f, 0.1f, 0.5f, 0.4f, 0.4f, VoxelTile.PlasticBlack).Box(0.3f, 1.3f, 0.2f, 0.3f, 0.2f, 0.1f, VoxelTile.Glass)
                .Box(0.4f, 0.9f, 2.4f, 0.1f, 1.5f, 0.1f, VoxelTile.Metal).Box(0.3f, 2.3f, 2.3f, 0.3f, 0.3f, 0.3f, VoxelTile.Lamp) },
            { "Toilet", () => new VoxelModel(0.1f, 0.5f, 0.8f, 0.7f)
                .Box(0.1f, 0, 0, 0.3f, 0.4f, 0.5f, VoxelTile.PlasticWhite).Box(0, 0.4f, 0, 0.5f, 0.1f, 0.5f, VoxelTile.PlasticWhite)
                .Box(0, 0.4f, 0.5f, 0.5f, 0.4f, 0.2f, VoxelTile.PlasticWhite) },
            { "Sink", () => new VoxelModel(0.1f, 0.7f, 1.0f, 0.5f)
                .Box(0, 0, 0, 0.7f, 0.8f, 0.5f, VoxelTile.Counter).Clear(0.1f, 0.7f, 0.1f, 0.5f, 0.1f, 0.3f)
                .Box(0.1f, 0.6f, 0.1f, 0.5f, 0.1f, 0.3f, VoxelTile.PlasticWhite).Box(0.3f, 0.8f, 0.4f, 0.1f, 0.2f, 0.1f, VoxelTile.Metal) },
            { "Mirror", () => new VoxelModel(0.1f, 0.6f, 0.8f, 0.1f).Box(0, 0, 0, 0.6f, 0.8f, 0.1f, VoxelTile.Glass) },
            { "Lockers", () => new VoxelModel(0.1f, 2.4f, 1.9f, 0.5f)
                .Box(0, 0, 0, 0.6f, 1.9f, 0.5f, VoxelTile.Locker).Box(0.6f, 0, 0, 0.6f, 1.9f, 0.5f, VoxelTile.Locker)
                .Box(1.2f, 0, 0, 0.6f, 1.9f, 0.5f, VoxelTile.Locker).Box(1.8f, 0, 0, 0.6f, 1.9f, 0.5f, VoxelTile.Locker) },
            { "Table", () => new VoxelModel(0.1f, 1.6f, 0.8f, 0.9f)
                .Box(0, 0.7f, 0, 1.6f, 0.1f, 0.9f, VoxelTile.Wood).Box(0.1f, 0, 0.1f, 0.1f, 0.7f, 0.1f, VoxelTile.Metal)
                .Box(1.4f, 0, 0.1f, 0.1f, 0.7f, 0.1f, VoxelTile.Metal).Box(0.1f, 0, 0.7f, 0.1f, 0.7f, 0.1f, VoxelTile.Metal)
                .Box(1.4f, 0, 0.7f, 0.1f, 0.7f, 0.1f, VoxelTile.Metal) },
            { "Chair", () => new VoxelModel(0.1f, 0.5f, 1.0f, 0.5f)
                .Box(0, 0.4f, 0, 0.5f, 0.1f, 0.5f, VoxelTile.Wood).Box(0, 0.5f, 0.4f, 0.5f, 0.5f, 0.1f, VoxelTile.Wood)
                .Box(0, 0, 0, 0.1f, 0.4f, 0.1f, VoxelTile.Metal).Box(0.4f, 0, 0, 0.1f, 0.4f, 0.1f, VoxelTile.Metal)
                .Box(0, 0, 0.4f, 0.1f, 0.4f, 0.1f, VoxelTile.Metal).Box(0.4f, 0, 0.4f, 0.1f, 0.4f, 0.1f, VoxelTile.Metal) },
            { "KitchenCounter", () => new VoxelModel(0.1f, 2.4f, 1.1f, 0.6f)
                .Box(0, 0, 0, 2.4f, 0.9f, 0.6f, VoxelTile.Counter).Clear(0.3f, 0.8f, 0.1f, 0.6f, 0.1f, 0.4f)
                .Box(0.3f, 0.7f, 0.1f, 0.6f, 0.1f, 0.4f, VoxelTile.Metal).Box(0.5f, 0.9f, 0.5f, 0.1f, 0.2f, 0.1f, VoxelTile.Metal) },
            { "Microwave", () => new VoxelModel(0.05f, 0.5f, 0.3f, 0.35f)
                .Box(0, 0, 0, 0.5f, 0.3f, 0.35f, VoxelTile.Metal).Box(0.05f, 0.05f, 0, 0.3f, 0.2f, 0.05f, VoxelTile.Glass)
                .Box(0.4f, 0.05f, 0, 0.05f, 0.2f, 0.05f, VoxelTile.PlasticBlack) },
            { "BottleShelf", () => new VoxelModel(0.25f, 2f, 1.75f, 0.5f)
                .Box(0, 0, 0, 2, 1.5f, 0.5f, VoxelTile.Bottles).Box(0, 1.5f, 0, 2, 0.25f, 0.5f, VoxelTile.Wood) },
            { "WineRack", () => new VoxelModel(0.25f, 1f, 1.75f, 2f)
                .Box(0, 0, 0, 1, 1.5f, 2, VoxelTile.Bottles).Box(0, 1.5f, 0, 1, 0.25f, 2, VoxelTile.Wood) },
            { "LiquorCounter", () => new VoxelModel(0.1f, 3f, 1.4f, 0.8f)
                .Box(0, 0, 0, 3, 1, 0.8f, VoxelTile.Counter).Box(2.2f, 1, 0.2f, 0.5f, 0.4f, 0.4f, VoxelTile.PlasticBlack) },
            { "FreezerRack", () => new VoxelModel(0.25f, 2f, 2f, 0.75f)
                .Box(0, 0, 0, 2, 2, 0.75f, VoxelTile.FreezerGlass).Box(0, 1.75f, 0, 2, 0.25f, 0.75f, VoxelTile.Frost) },
            { "PalletBoxes", () => new VoxelModel(0.1f, 1.2f, 1.6f, 1.2f)
                .Box(0, 0, 0, 1.2f, 0.2f, 1.2f, VoxelTile.PalletWood).Box(0.1f, 0.2f, 0.1f, 1.0f, 0.5f, 1.0f, VoxelTile.Cardboard)
                .Box(0.1f, 0.7f, 0.1f, 0.5f, 0.5f, 1.0f, VoxelTile.Cardboard).Box(0.6f, 0.7f, 0.1f, 0.5f, 0.4f, 0.5f, VoxelTile.Cardboard) },
            { "Generator", () => new VoxelModel(0.1f, 3.2f, 2.4f, 1.6f)
                .Box(0, 0, 0, 3.2f, 0.2f, 1.6f, VoxelTile.Caution).Box(0.1f, 0.2f, 0.1f, 3.0f, 1.6f, 1.4f, VoxelTile.Metal)
                .Box(0.1f, 0.6f, 0, 1.0f, 0.6f, 0.1f, VoxelTile.Caution).Box(2.6f, 1.8f, 0.6f, 0.3f, 0.6f, 0.3f, VoxelTile.PlasticBlack)
                .Box(1.4f, 0.4f, 0, 1.0f, 0.8f, 0.1f, VoxelTile.PlasticBlack) },
            { "CartCorral", () => new VoxelModel(0.1f, 1.6f, 1.1f, 4f)
                .Box(0, 0, 0, 0.1f, 1.1f, 4, VoxelTile.Metal).Box(1.5f, 0, 0, 0.1f, 1.1f, 4, VoxelTile.Metal)
                .Box(0, 1.0f, 0, 1.6f, 0.1f, 0.1f, VoxelTile.Caution).Box(0.3f, 0.2f, 0.4f, 1.0f, 0.7f, 3.0f, VoxelTile.Metal).Clear(0.4f, 0.3f, 0.4f, 0.8f, 0.6f, 3.0f) },
            { "ServiceDesk", () => new VoxelModel(0.1f, 3f, 1.4f, 1f)
                .Box(0, 0, 0, 3, 1.1f, 1, VoxelTile.Counter).Box(0, 1.1f, 0.6f, 3, 0.1f, 0.4f, VoxelTile.Wood)
                .Box(2.1f, 1.1f, 0.2f, 0.5f, 0.3f, 0.3f, VoxelTile.PlasticBlack).Box(0.2f, 0.2f, 0, 1.2f, 0.6f, 0.1f, VoxelTile.SignRed) },
            { "Baler", () => new VoxelModel(0.1f, 1.6f, 2.4f, 2.2f)
                .Box(0, 0, 0, 1.6f, 2.2f, 2.2f, VoxelTile.Metal).Box(0, 0.8f, 0, 1.6f, 0.2f, 2.2f, VoxelTile.Caution)
                .Box(0.3f, 1.2f, 0, 1.0f, 0.6f, 0.1f, VoxelTile.PlasticBlack).Box(0.6f, 2.2f, 0.8f, 0.4f, 0.2f, 0.6f, VoxelTile.Metal) },
            { "BoxTruck", () => BoxTruck() },
            // ---------------------------------------------------------------- outdoors
            { "Car", () => Car() },
            { "Sedan", () => Sedan(VoxelTile.SedanRed) },
            { "SedanPaint", () => Sedan(VoxelTile.CarBody) },
            { "ClassicSUV", () => ClassicSuv(VoxelTile.SuvStripe) },
            { "ClassicSUVPaint", () => ClassicSuv(VoxelTile.CarBody) },
            { "CustomVan", () => CustomVan(VoxelTile.VanFlames) },
            { "CustomVanStripes", () => CustomVan(VoxelTile.VanStripes) },
            { "StreetLightPole", () => new VoxelModel(0.1f, 0.4f, 7f, 2f)
                .Box(0.1f, 0, 0.9f, 0.2f, 6.8f, 0.2f, VoxelTile.Metal).Box(0, 0, 0.8f, 0.4f, 0.4f, 0.4f, VoxelTile.Metal)
                .Box(0.15f, 6.6f, 0.1f, 0.1f, 0.1f, 0.9f, VoxelTile.Metal) },
            { "StreetLightHead", () => new VoxelModel(0.05f, 0.5f, 0.2f, 0.8f)
                .Box(0, 0, 0, 0.5f, 0.15f, 0.8f, VoxelTile.Lamp).Box(0.05f, 0.15f, 0.05f, 0.4f, 0.05f, 0.7f, VoxelTile.Metal) },
            { "SignPylon", () => new VoxelModel(0.25f, 6f, 5.5f, 0.75f)
                .Box(0.5f, 0, 0.25f, 0.5f, 3.5f, 0.25f, VoxelTile.Metal).Box(5f, 0, 0.25f, 0.5f, 3.5f, 0.25f, VoxelTile.Metal)
                .Box(0, 3.5f, 0, 6f, 1.5f, 0.75f, VoxelTile.SignRed).Box(0, 5f, 0, 6f, 0.25f, 0.75f, VoxelTile.Metal) },
            { "MonumentSign", () => new VoxelModel(0.25f, 5f, 1.5f, 0.75f)
                .Box(0, 0, 0, 5f, 0.25f, 0.75f, VoxelTile.Concrete).Box(0.25f, 0.25f, 0.125f, 4.5f, 1.25f, 0.5f, VoxelTile.CorpPanel) },
            { "Mailbox", () => new VoxelModel(0.05f, 0.3f, 1.3f, 0.5f)
                .Box(0.1f, 0, 0.2f, 0.1f, 1.0f, 0.1f, VoxelTile.Wood).Box(0, 1.0f, 0, 0.3f, 0.3f, 0.5f, VoxelTile.Metal)
                .Box(0.3f, 1.15f, 0.3f, 0.05f, 0.2f, 0.05f, VoxelTile.SignRed) },
            { "Tree", () => new VoxelModel(0.5f, 3.5f, 6f, 3.5f)
                .Box(1.5f, 0, 1.5f, 0.5f, 3, 0.5f, VoxelTile.Bark).Box(0.5f, 2.5f, 0.5f, 2.5f, 2, 2.5f, VoxelTile.Leaves)
                .Box(0, 3, 1, 3.5f, 1, 1.5f, VoxelTile.Leaves).Box(1, 3, 0, 1.5f, 1, 3.5f, VoxelTile.Leaves).Box(1, 4.5f, 1, 1.5f, 1, 1.5f, VoxelTile.Leaves) },
            { "Bush", () => new VoxelModel(0.25f, 1.5f, 1f, 1.5f).Box(0, 0, 0, 1.5f, 0.75f, 1.5f, VoxelTile.Hedge).Box(0.25f, 0.75f, 0.25f, 1, 0.25f, 1, VoxelTile.Hedge) },
            { "Bollard", () => new VoxelModel(0.1f, 0.3f, 1f, 0.3f).Box(0, 0, 0, 0.3f, 1, 0.3f, VoxelTile.Caution) },
            // ---------------------------------------------------------------- homes
            { "Bed", () => new VoxelModel(0.1f, 1.6f, 1.0f, 2.1f)
                .Box(0, 0, 0, 1.6f, 0.3f, 2.1f, VoxelTile.Wood).Box(0.05f, 0.3f, 0, 1.5f, 0.3f, 2.0f, VoxelTile.Bedding)
                .Box(0, 0.3f, 2.0f, 1.6f, 0.7f, 0.1f, VoxelTile.Wood).Box(0.2f, 0.6f, 1.6f, 1.2f, 0.1f, 0.35f, VoxelTile.PlasticWhite) },
            { "Nightstand", () => new VoxelModel(0.1f, 0.5f, 0.6f, 0.4f).Box(0, 0, 0, 0.5f, 0.5f, 0.4f, VoxelTile.Wood).Box(0.2f, 0.5f, 0.15f, 0.1f, 0.1f, 0.1f, VoxelTile.Lamp) },
            { "Sofa", () => new VoxelModel(0.1f, 2.2f, 0.9f, 0.9f)
                .Box(0, 0, 0, 2.2f, 0.45f, 0.9f, VoxelTile.Carpet).Box(0, 0.45f, 0.6f, 2.2f, 0.45f, 0.3f, VoxelTile.Carpet)
                .Box(0, 0.45f, 0, 0.2f, 0.25f, 0.9f, VoxelTile.Carpet).Box(2.0f, 0.45f, 0, 0.2f, 0.25f, 0.9f, VoxelTile.Carpet) },
            { "Fridge", () => new VoxelModel(0.1f, 0.8f, 1.8f, 0.7f).Box(0, 0, 0, 0.8f, 1.8f, 0.7f, VoxelTile.PlasticWhite).Box(0.6f, 0.9f, 0, 0.1f, 0.6f, 0.1f, VoxelTile.Metal) },
            // ---------------------------------------------------------------- corporate
            { "ReceptionDesk", () => new VoxelModel(0.1f, 3.2f, 1.2f, 1.0f)
                .Box(0, 0, 0, 3.2f, 1.1f, 1.0f, VoxelTile.Counter).Box(0, 1.1f, 0, 3.2f, 0.1f, 0.3f, VoxelTile.Wood)
                .Box(1.3f, 1.1f, 0.5f, 0.6f, 0.1f, 0.3f, VoxelTile.PlasticBlack) },
            { "ElevatorDoors", () => new VoxelModel(0.1f, 2.4f, 2.8f, 0.3f)
                .Box(0, 0, 0, 2.4f, 2.8f, 0.3f, VoxelTile.Metal).Box(0.2f, 0, 0, 2.0f, 2.4f, 0.1f, VoxelTile.Elevator) },
            { "CautionTape", () => new VoxelModel(0.05f, 2.4f, 2.0f, 0.05f)
                .Box(0, 0.6f, 0, 2.4f, 0.15f, 0.05f, VoxelTile.Caution).Box(0, 1.5f, 0, 2.4f, 0.15f, 0.05f, VoxelTile.Caution) },
            { "OutOfOrderSign", () => new VoxelModel(0.05f, 0.7f, 0.5f, 0.05f).Box(0, 0, 0, 0.7f, 0.5f, 0.05f, VoxelTile.PlasticWhite).Box(0, 0, 0, 0.7f, 0.1f, 0.05f, VoxelTile.Caution) },
            { "CubiclePanels", () => new VoxelModel(0.1f, 2.4f, 1.5f, 2.4f)
                .Box(0, 0, 2.3f, 2.4f, 1.5f, 0.1f, VoxelTile.Cubicle).Box(0, 0, 0.6f, 0.1f, 1.5f, 1.8f, VoxelTile.Cubicle).Box(2.3f, 0, 0.6f, 0.1f, 1.5f, 1.8f, VoxelTile.Cubicle) },
            { "Desk", () => new VoxelModel(0.1f, 1.8f, 0.75f, 0.8f)
                .Box(0, 0.7f, 0, 1.8f, 0.05f, 0.8f, VoxelTile.Wood).Box(0, 0, 0, 0.1f, 0.7f, 0.8f, VoxelTile.Wood)
                .Box(1.3f, 0, 0, 0.5f, 0.7f, 0.8f, VoxelTile.Wood) },
            { "DeskShelf", () => new VoxelModel(0.05f, 1.6f, 0.4f, 0.35f)
                .Box(0, 0, 0, 1.6f, 0.05f, 0.35f, VoxelTile.Wood).Box(0, 0.05f, 0.3f, 1.6f, 0.35f, 0.05f, VoxelTile.Wood)
                .Box(0.1f, 0.05f, 0.05f, 0.3f, 0.25f, 0.2f, VoxelTile.Cardboard).Box(1.1f, 0.05f, 0.05f, 0.4f, 0.2f, 0.25f, VoxelTile.ProductsA) },
            { "Computer", () => new VoxelModel(0.05f, 0.2f, 0.45f, 0.45f).Box(0, 0, 0, 0.2f, 0.45f, 0.45f, VoxelTile.PlasticBlack).Box(0.05f, 0.35f, 0, 0.1f, 0.05f, 0.05f, VoxelTile.Lamp) },
            { "Monitor", () => new VoxelModel(0.05f, 0.6f, 0.5f, 0.2f)
                .Box(0.2f, 0, 0.05f, 0.2f, 0.05f, 0.15f, VoxelTile.PlasticBlack).Box(0.25f, 0.05f, 0.1f, 0.1f, 0.1f, 0.05f, VoxelTile.PlasticBlack)
                .Box(0, 0.15f, 0.05f, 0.6f, 0.35f, 0.05f, VoxelTile.PlasticBlack).Box(0.05f, 0.2f, 0, 0.5f, 0.25f, 0.05f, VoxelTile.Glass) },
            { "Keyboard", () => new VoxelModel(0.025f, 0.45f, 0.025f, 0.15f).Box(0, 0, 0, 0.45f, 0.025f, 0.15f, VoxelTile.PlasticBlack) },
            { "Mouse", () => new VoxelModel(0.025f, 0.075f, 0.05f, 0.1f).Box(0, 0, 0, 0.075f, 0.025f, 0.1f, VoxelTile.PlasticWhite).Box(0, 0.025f, 0.025f, 0.075f, 0.025f, 0.05f, VoxelTile.PlasticWhite) },
            { "Speaker", () => new VoxelModel(0.025f, 0.1f, 0.2f, 0.1f).Box(0, 0, 0, 0.1f, 0.2f, 0.1f, VoxelTile.PlasticBlack).Box(0.025f, 0.05f, 0, 0.05f, 0.05f, 0.025f, VoxelTile.Metal) },
            { "OfficeChair", () => new VoxelModel(0.1f, 0.6f, 1.1f, 0.6f)
                .Box(0.25f, 0, 0.25f, 0.1f, 0.45f, 0.1f, VoxelTile.Metal).Box(0, 0, 0, 0.6f, 0.1f, 0.6f, VoxelTile.PlasticBlack)
                .Box(0, 0.45f, 0, 0.6f, 0.1f, 0.6f, VoxelTile.PlasticBlack).Box(0, 0.55f, 0.5f, 0.6f, 0.55f, 0.1f, VoxelTile.PlasticBlack) },
            { "Planter", () => new VoxelModel(0.25f, 1f, 1.5f, 1f).Box(0, 0, 0, 1, 0.5f, 1, VoxelTile.Concrete).Box(0.25f, 0.5f, 0.25f, 0.5f, 1, 0.5f, VoxelTile.Leaves) },
        };

        // ---------------------------------------------------------------- cars (0.1 m voxels, front at z = 0)
        // Wheels are 0.7 m tyre boxes on the outer 0.3 m of each side, so the Tire tile shows one whole wheel on each
        // side face (VoxelPalette.SideTileMetres); the body sits 0.1 m inside them so the wheels read from above.

        static VoxelModel Wheels(VoxelModel m, float width, float frontZ, float rearZ)
        {
            foreach (float z in new[] { frontZ, rearZ })
                m.Box(0, 0, z, 0.3f, 0.7f, 0.7f, VoxelTile.Tire).Box(width - 0.3f, 0, z, 0.3f, 0.7f, 0.7f, VoxelTile.Tire);
            return m;
        }

        /// <summary>The everyday hatchback, CarBody paint (tinted by the map): chrome bumpers, grille, lamps, tyres.</summary>
        static VoxelModel Car()
        {
            VoxelModel m = new VoxelModel(0.1f, 1.8f, 1.5f, 4.4f)
                .Box(0.1f, 0.3f, 0.1f, 1.6f, 0.6f, 4.2f, VoxelTile.CarBody)
                .Box(0.2f, 0.9f, 1.3f, 1.4f, 0.5f, 2.2f, VoxelTile.CarWindow).Box(0.2f, 1.4f, 1.4f, 1.4f, 0.1f, 2.0f, VoxelTile.CarBody)
                .Box(0.1f, 0.8f, 1.3f, 0.1f, 0.1f, 2.2f, VoxelTile.Chrome).Box(1.7f, 0.8f, 1.3f, 0.1f, 0.1f, 2.2f, VoxelTile.Chrome) // window sills (A10)
                .Box(0.1f, 0.2f, 0, 1.6f, 0.2f, 0.1f, VoxelTile.Chrome).Box(0.5f, 0.4f, 0, 0.8f, 0.3f, 0.1f, VoxelTile.Grille)
                .Box(0.2f, 0.5f, 0, 0.3f, 0.2f, 0.1f, VoxelTile.Headlight).Box(1.3f, 0.5f, 0, 0.3f, 0.2f, 0.1f, VoxelTile.Headlight)
                .Box(0.1f, 0.2f, 4.3f, 1.6f, 0.2f, 0.1f, VoxelTile.Chrome)
                .Box(0.2f, 0.5f, 4.3f, 0.3f, 0.2f, 0.1f, VoxelTile.Taillight).Box(1.3f, 0.5f, 4.3f, 0.3f, 0.2f, 0.1f, VoxelTile.Taillight);
            return Wheels(m, 1.8f, 0.6f, 3.1f);
        }

        /// <summary>Modern sedan (Reference/Car_ModernSedan.png, eval D9): long low body with a nose that drops to 0.8 m,
        /// a raked windscreen climbing 0.1 m every 0.2 m, a short low roof at 1.3 m and a long fastback falling to the
        /// trunk lid; a black B-pillar between the side windows. Face: a full-width honeycomb grille under a body-colour
        /// band, slim headlight slits joined by a black light bar, a black chin lip. The wheelbase leaves exactly one
        /// 2 m paint span (VoxelPalette.SideTileMetres) of exposed body between the wheels.
        /// Paint: SedanRed (baked sunset red) or CarBody (tinted).</summary>
        static VoxelModel Sedan(VoxelTile paint)
        {
            VoxelModel m = new VoxelModel(0.1f, 1.8f, 1.3f, 4.7f)
                .Box(0.1f, 0.3f, 0.1f, 1.6f, 0.6f, 4.5f, paint)
                .Clear(0.1f, 0.8f, 0.1f, 1.6f, 0.1f, 0.3f)                                                            // hood drops to the nose
                // glasshouse: each row steps in at the front (windscreen) and further at the back (fastback)
                .Box(0.2f, 0.9f, 1.4f, 1.4f, 0.1f, 2.8f, VoxelTile.CarWindow).Box(0.2f, 1.0f, 1.6f, 1.4f, 0.1f, 2.3f, VoxelTile.CarWindow)
                .Box(0.2f, 1.1f, 1.8f, 1.4f, 0.1f, 1.7f, VoxelTile.CarWindow)
                .Box(0.2f, 1.2f, 2.0f, 1.4f, 0.1f, 1.2f, paint)                                                       // roof
                .Box(0.2f, 0.9f, 2.6f, 1.4f, 0.3f, 0.1f, VoxelTile.PlasticBlack)                                     // B-pillar
                .Box(0, 0.9f, 1.5f, 0.1f, 0.1f, 0.1f, paint).Box(1.7f, 0.9f, 1.5f, 0.1f, 0.1f, 0.1f, paint)          // mirrors
                .Box(0.1f, 0.8f, 1.6f, 0.1f, 0.1f, 2.6f, VoxelTile.Chrome).Box(1.7f, 0.8f, 1.6f, 0.1f, 0.1f, 2.6f, VoxelTile.Chrome) // window sills (A10)
                // face (z = 0): body-colour fascia, honeycomb grille, slim lamps on a black light bar, chin lip
                .Box(0.1f, 0.3f, 0, 1.6f, 0.5f, 0.1f, paint)
                .Box(0.2f, 0.3f, 0, 1.4f, 0.3f, 0.1f, VoxelTile.Grille)
                .Box(0.5f, 0.7f, 0, 0.8f, 0.1f, 0.1f, VoxelTile.PlasticBlack)
                .Box(0.1f, 0.7f, 0, 0.4f, 0.1f, 0.1f, VoxelTile.Headlight).Box(1.3f, 0.7f, 0, 0.4f, 0.1f, 0.1f, VoxelTile.Headlight)
                .Box(0.1f, 0.2f, 0, 1.6f, 0.1f, 0.1f, VoxelTile.PlasticBlack)
                // tail (z = 4.6): black bumper, slim lamps
                .Box(0.1f, 0.2f, 4.6f, 1.6f, 0.1f, 0.1f, VoxelTile.PlasticBlack)
                .Box(0.1f, 0.7f, 4.6f, 0.5f, 0.1f, 0.1f, VoxelTile.Taillight).Box(1.2f, 0.7f, 4.6f, 0.5f, 0.1f, 0.1f, VoxelTile.Taillight);
            return Wheels(m, 1.8f, 0.7f, 3.4f);
        }

        /// <summary>70s two-door SUV: tall boxy body, light hardtop cap with big side glass, wide chrome bumpers and
        /// grille, round lamps, tread-plate running boards. Paint: SuvStripe (black, tan pinstripe band) or CarBody (tinted).</summary>
        static VoxelModel ClassicSuv(VoxelTile paint)
        {
            VoxelModel m = new VoxelModel(0.1f, 1.9f, 1.8f, 4.4f)
                .Box(0.1f, 0.4f, 0.1f, 1.7f, 0.6f, 4.2f, paint)
                .Box(0.1f, 1.0f, 1.5f, 1.7f, 0.8f, 2.8f, VoxelTile.PlasticWhite)                                     // cap
                .Box(0.1f, 0.9f, 1.5f, 0.1f, 0.1f, 2.8f, VoxelTile.Chrome).Box(1.7f, 0.9f, 1.5f, 0.1f, 0.1f, 2.8f, VoxelTile.Chrome) // belt trim (A10)
                .Box(0.1f, 1.1f, 1.7f, 1.7f, 0.4f, 2.4f, VoxelTile.CarWindow)
                .Box(0.2f, 1.1f, 1.5f, 1.5f, 0.4f, 0.1f, VoxelTile.CarWindow).Box(0.2f, 1.1f, 4.2f, 1.5f, 0.4f, 0.1f, VoxelTile.CarWindow)
                .Box(0, 0.3f, 0, 1.9f, 0.2f, 0.1f, VoxelTile.Chrome).Box(0.4f, 0.5f, 0, 1.1f, 0.4f, 0.1f, VoxelTile.Grille)
                .Box(0.1f, 0.6f, 0, 0.2f, 0.2f, 0.1f, VoxelTile.Headlight).Box(1.6f, 0.6f, 0, 0.2f, 0.2f, 0.1f, VoxelTile.Headlight)
                .Box(0, 0.3f, 4.3f, 1.9f, 0.2f, 0.1f, VoxelTile.Chrome)
                .Box(0.1f, 0.6f, 4.3f, 0.2f, 0.3f, 0.1f, VoxelTile.Taillight).Box(1.6f, 0.6f, 4.3f, 0.2f, 0.3f, 0.1f, VoxelTile.Taillight)
                .Box(0, 0.3f, 1.4f, 0.1f, 0.1f, 1.6f, VoxelTile.TreadPlate).Box(1.8f, 0.3f, 1.4f, 0.1f, 0.1f, 1.6f, VoxelTile.TreadPlate);
            return Wheels(m, 1.9f, 0.6f, 3.1f);
        }

        /// <summary>70s custom van: short nose, tall slab-sided box, cab glass, a porthole window behind it, chrome
        /// bumpers, grille, rims and side pipes, tall tail lamps. Paint: VanFlames or VanStripes (both baked).</summary>
        static VoxelModel CustomVan(VoxelTile paint)
        {
            VoxelModel m = new VoxelModel(0.1f, 1.9f, 2f, 4.8f)
                .Box(0.1f, 0.3f, 0.1f, 1.7f, 0.7f, 0.6f, paint).Box(0.1f, 0.3f, 0.7f, 1.7f, 1.7f, 4.0f, paint)
                .Box(0.2f, 1.1f, 0.7f, 1.5f, 0.6f, 0.1f, VoxelTile.CarWindow).Box(0.1f, 1.1f, 0.8f, 1.7f, 0.6f, 0.8f, VoxelTile.CarWindow)
                .Box(0.1f, 1.3f, 3.3f, 1.7f, 0.4f, 0.5f, VoxelTile.CarWindow).Box(0.3f, 1.2f, 4.6f, 1.3f, 0.5f, 0.1f, VoxelTile.CarWindow)
                .Box(0, 0.2f, 0, 1.9f, 0.2f, 0.1f, VoxelTile.Chrome).Box(0.4f, 0.5f, 0, 1.1f, 0.3f, 0.1f, VoxelTile.Grille)
                .Box(0.1f, 0.5f, 0, 0.3f, 0.2f, 0.1f, VoxelTile.Headlight).Box(1.5f, 0.5f, 0, 0.3f, 0.2f, 0.1f, VoxelTile.Headlight)
                .Box(0, 0.2f, 4.7f, 1.9f, 0.2f, 0.1f, VoxelTile.Chrome)
                .Box(0.1f, 0.8f, 4.7f, 0.2f, 0.4f, 0.1f, VoxelTile.Taillight).Box(1.6f, 0.8f, 4.7f, 0.2f, 0.4f, 0.1f, VoxelTile.Taillight)
                .Box(0, 0.2f, 1.4f, 0.1f, 0.1f, 2.1f, VoxelTile.Chrome).Box(1.8f, 0.2f, 1.4f, 0.1f, 0.1f, 2.1f, VoxelTile.Chrome);   // side pipes
            return Wheels(m, 1.9f, 0.6f, 3.6f);
        }

        /// <summary>The Shop N Drop freight truck (Juice2 A21), parked at the dock and driven by <see cref="Truck"/>: built
        /// at the cars' 0.1 m voxels from the same tiles. A SignRed cab with a wrap-round windscreen, grille, lamps and a
        /// chrome bumper, mirrors and an exhaust stack; a cargo box wearing one TruckBox picture per side (ribs, crew-red
        /// band, the store's name); a roll-up rear door with tall tail lamps; a chrome fuel tank; black frame rails; two
        /// rear axles. Front at z = 0 like every prop; 2.5 m wide, 3.5 m tall, 9 m long.</summary>
        static VoxelModel BoxTruck()
        {
            VoxelModel m = new VoxelModel(0.1f, 2.5f, 3.5f, 9f)
                .Box(0.3f, 0.5f, 0.2f, 1.9f, 0.3f, 8.6f, VoxelTile.PlasticBlack)                                     // frame rails
                // cab
                .Box(0.1f, 0.6f, 0.1f, 2.3f, 1.9f, 2.3f, VoxelTile.SignRed)
                .Box(0.2f, 1.6f, 0.1f, 2.1f, 0.7f, 0.1f, VoxelTile.CarWindow)                                       // windscreen
                .Box(0.1f, 1.6f, 0.4f, 2.3f, 0.7f, 0.9f, VoxelTile.CarWindow)                                       // door glass
                .Box(0.6f, 0.7f, 0, 1.3f, 0.7f, 0.1f, VoxelTile.Grille)
                .Box(0.15f, 0.8f, 0, 0.35f, 0.3f, 0.1f, VoxelTile.Headlight).Box(2.0f, 0.8f, 0, 0.35f, 0.3f, 0.1f, VoxelTile.Headlight)
                .Box(0, 0.4f, 0, 2.5f, 0.3f, 0.1f, VoxelTile.Chrome)                                               // bumper
                .Box(0, 1.6f, 0.5f, 0.1f, 0.5f, 0.1f, VoxelTile.PlasticBlack).Box(2.4f, 1.6f, 0.5f, 0.1f, 0.5f, 0.1f, VoxelTile.PlasticBlack) // mirrors
                .Box(2.3f, 1.0f, 2.4f, 0.1f, 2.1f, 0.1f, VoxelTile.Chrome)                                         // exhaust stack
                // cargo box: 6.4 m x 2.7 m sides = one TruckBox picture each (VoxelPalette.SideTileMetres)
                .Box(0, 0.8f, 2.5f, 2.5f, 2.7f, 6.4f, VoxelTile.TruckBox)
                .Box(0.2f, 0.9f, 8.9f, 2.1f, 2.4f, 0.1f, VoxelTile.GarageDoor)                                      // roll-up door
                .Box(0, 0.9f, 8.9f, 0.2f, 0.5f, 0.1f, VoxelTile.Taillight).Box(2.3f, 0.9f, 8.9f, 0.2f, 0.5f, 0.1f, VoxelTile.Taillight)
                .Box(0.2f, 0.5f, 8.9f, 2.1f, 0.2f, 0.1f, VoxelTile.Chrome)                                         // rear bumper
                .Box(0, 0.4f, 3.0f, 0.3f, 0.4f, 1.2f, VoxelTile.Chrome);                                            // fuel tank
            Wheels(m, 2.5f, 0.8f, 6.2f);
            return Wheels(m, 2.5f, 7.0f, 7.0f);
        }

        /// <summary>
        /// Glow spots for a vehicle model's lamps (Juice2 A10, A21): every cluster of Headlight voxels with an open face
        /// toward -z (the front) and of Taillight voxels open toward +z, one spot per side, centred on the lamp's face
        /// in mesh space (the MapProps pivot). Headlights (2.5, 2.2, 1.6), tail lights (2.6, 0.35, 0.2) (round 2, D6: the
        /// red was too dim to read on a dark flank).
        /// </summary>
        public static List<NightGlow.Spot> LampSpots(VoxelModel m)
        {
            List<NightGlow.Spot> spots = new List<NightGlow.Spot>();
            LampSide(m, VoxelTile.Headlight, -1, HeadlightGlow, spots);
            LampSide(m, VoxelTile.Taillight, 1, TaillightGlow, spots);
            return spots;
        }

        public static readonly Color HeadlightGlow = new Color(2.5f, 2.2f, 1.6f), TaillightGlow = new Color(2.6f, 0.35f, 0.2f);

        static void LampSide(VoxelModel m, VoxelTile tile, int dz, Color color, List<NightGlow.Spot> spots)
        {
            byte mat = VoxelPalette.M(tile);
            Vector3 e = m.Extent;
            for (int half = 0; half < 2; half++)
            {
                Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
                bool any = false;
                for (int z = 0; z < m.size.z; z++)
                    for (int y = 0; y < m.size.y; y++)
                        for (int x = half == 0 ? 0 : m.size.x / 2; x < (half == 0 ? m.size.x / 2 : m.size.x); x++)
                        {
                            if (m.Get(x, y, z) != mat || m.Get(x, y, z + dz) != VoxelPalette.Empty) continue;
                            Vector3 lo = Vector3.Scale(new Vector3(x, y, dz < 0 ? z : z + 1), m.voxel);
                            min = Vector3.Min(min, lo);
                            max = Vector3.Max(max, lo + new Vector3(m.voxel.x, m.voxel.y, 0f));
                            any = true;
                        }
                if (!any) continue;
                Vector3 c = (min + max) * 0.5f - new Vector3(e.x * 0.5f, 0f, e.z * 0.5f);
                // Round 2 (D6): the halo reaches further past the lamp (x 1, 0.18-0.4 m; was x 0.75, 0.12-0.3 m) and the
                // core is the lamp's own size, so a lamp at night reads at play zoom.
                float size = Mathf.Max(max.x - min.x, max.y - min.y);
                float r = Mathf.Clamp(size, 0.18f, 0.4f);
                float core = Mathf.Clamp(size * 0.5f, 0.08f, r * 0.6f);
                spots.Add(new NightGlow.Spot { position = c, normal = new Vector3(0f, 0f, dz), radius = r, core = core, color = color });
            }
        }

        public static IEnumerable<string> Names { get { return Builders.Keys; } }

        public static bool Has(string name) { return Builders.ContainsKey(name); }

        public static VoxelModel Model(string name)
        {
            Func<VoxelModel> f;
            if (!Builders.TryGetValue(name, out f)) throw new ArgumentException("Unknown map prop " + name);
            return f();
        }

        /// <summary>Props that are tiny or decorative get no collider.</summary>
        public static bool HasCollider(string name)
        {
            switch (name)
            {
                case "Keyboard": case "Mouse": case "Speaker": case "Monitor": case "Computer": case "Microwave": case "DeskShelf":
                case "Mirror": case "CautionTape": case "OutOfOrderSign": case "StreetLightHead": return false;
                default: return true;
            }
        }
    }
}
