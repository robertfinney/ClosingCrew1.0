using System;
using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Every map prop as a voxel model (Map Generator Pipeline). Each model's front faces -z and its pivot is the centre
    /// of its footprint on the floor. The map builder bakes these to mesh assets; <see cref="RuntimeMapAssets"/> builds
    /// them on demand.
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
            { "BoxTruck", () => new VoxelModel(0.25f, 2.5f, 3.5f, 9f)
                .Box(0, 0.5f, 0, 2.5f, 3, 6.5f, VoxelTile.PlasticWhite).Box(0, 0.5f, 6.5f, 2.5f, 2.25f, 2.5f, VoxelTile.SignRed)
                .Box(0.25f, 1.75f, 8.75f, 2, 0.75f, 0.25f, VoxelTile.Glass).Box(0, 0, 1, 2.5f, 0.75f, 1, VoxelTile.PlasticBlack)
                .Box(0, 0, 7, 2.5f, 0.75f, 1, VoxelTile.PlasticBlack) },
            // ---------------------------------------------------------------- outdoors
            { "Car", () => new VoxelModel(0.2f, 1.8f, 1.6f, 4.4f)
                .Box(0, 0.2f, 0, 1.8f, 0.8f, 4.4f, VoxelTile.Metal).Box(0.2f, 1.0f, 1.2f, 1.4f, 0.6f, 2.0f, VoxelTile.Glass)
                .Box(0, 0, 0.6f, 1.8f, 0.4f, 0.8f, VoxelTile.PlasticBlack).Box(0, 0, 3.0f, 1.8f, 0.4f, 0.8f, VoxelTile.PlasticBlack) },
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
