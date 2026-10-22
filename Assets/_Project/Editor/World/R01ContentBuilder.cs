using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CyberShooter.World.EditorTools
{
    /// <summary>
    /// Construye el contenido de R01 sobre el terreno: los cinco POIs, las
    /// carreteras secundarias, la vegetacion y los props de ambientacion.
    /// La geometria es blockout jugable con materiales finales, no arte cerrado.
    /// </summary>
    public static class R01ContentBuilder
    {
        private const float Size = R01TerrainGenerator.WorldSize;

        private class Ctx
        {
            public Terrain terrain;
            public Transform content;
            public RoadNetworkDefinition roads;
            public List<R01TerrainGenerator.RoadSamples> samples;
            public System.Random random;
        }

        public static void Build(Terrain terrain, RoadNetworkDefinition roads, List<R01TerrainGenerator.RoadSamples> samples, Scene scene)
        {
            Ctx ctx = new Ctx();
            ctx.terrain = terrain;
            ctx.roads = roads;
            ctx.samples = samples;
            ctx.random = new System.Random(20261022);

            GameObject content = new GameObject("R01_Content");
            SceneManager.MoveGameObjectToScene(content, scene);
            ctx.content = content.transform;

            BuildGateway(ctx, scene);
            BuildIndustrial(ctx, scene);
            BuildSettlement(ctx, scene);
            BuildLandmark(ctx, scene);
            BuildCanyon(ctx, scene);
            BuildRoadFurniture(ctx, scene);
            BuildNature(ctx, scene);

            Debug.Log("[R01ContentBuilder] Contenido generado bajo R01_Content.");
        }

        // ------------------------------------------------------------- P01 Gateway

        private static void BuildGateway(Ctx ctx, Scene scene)
        {
            Vector2 p = R01TerrainGenerator.P01;
            float y = GroundY(ctx, p.x, p.y);
            GameObject root = Root(ctx, "R01_POI_P01_Gateway", scene);

            Slab(ctx, root.transform, p + new Vector2(0f, 0f), new Vector2(52f, 42f), y + 0.03f, "GatewayPad");

            // Torres de vigilancia flanqueando la carretera.
            for (int side = -1; side <= 1; side += 2)
            {
                float z = p.y + side * 13f;
                Box(ctx, root.transform, "GateTower", new Vector3(p.x - 8f, y + 4f, z), new Vector3(5f, 8f, 5f), R01AssetFactory.ConcreteDark);
                Box(ctx, root.transform, "GateCabin", new Vector3(p.x - 8f, y + 6.2f, z), new Vector3(4.1f, 2.2f, 4.1f), R01AssetFactory.MetalDark);
                Box(ctx, root.transform, "GateWindow", new Vector3(p.x - 5.9f, y + 6.4f, z), new Vector3(0.12f, 0.9f, 2.7f), R01AssetFactory.EmissiveCyan);
                Box(ctx, root.transform, "GateRoof", new Vector3(p.x - 8f, y + 8.4f, z), new Vector3(6f, 0.35f, 6f), R01AssetFactory.Metal);
                Box(ctx, root.transform, "GateLadder", new Vector3(p.x - 5.4f, y + 4f, z), new Vector3(0.25f, 7.5f, 0.25f), R01AssetFactory.Yellow);
            }

            // Arco sobre la carretera.
            Box(ctx, root.transform, "GatePostA", new Vector3(p.x, y + 3.5f, p.y - 10.5f), new Vector3(1.3f, 7f, 1.3f), R01AssetFactory.Concrete);
            Box(ctx, root.transform, "GatePostB", new Vector3(p.x, y + 3.5f, p.y + 10.5f), new Vector3(1.3f, 7f, 1.3f), R01AssetFactory.Concrete);
            Box(ctx, root.transform, "GateBeam", new Vector3(p.x, y + 7.2f, p.y), new Vector3(1.1f, 1.0f, 22.5f), R01AssetFactory.MetalDark);
            Box(ctx, root.transform, "GateLamp", new Vector3(p.x, y + 6.6f, p.y), new Vector3(1.3f, 0.18f, 8f), R01AssetFactory.EmissiveWarm);

            // Caseta de control y barrera.
            Box(ctx, root.transform, "CheckpointBase", new Vector3(p.x + 15f, y + 1.5f, p.y - 12f), new Vector3(6f, 3f, 4f), R01AssetFactory.Concrete);
            Box(ctx, root.transform, "CheckpointGlass", new Vector3(p.x + 15f, y + 2.2f, p.y - 10.2f), new Vector3(4.6f, 1.2f, 0.12f), R01AssetFactory.EmissiveCyan);
            Box(ctx, root.transform, "CheckpointRoof", new Vector3(p.x + 15f, y + 3.2f, p.y - 12f), new Vector3(7f, 0.3f, 5f), R01AssetFactory.Metal);
            Box(ctx, root.transform, "BarrierBase", new Vector3(p.x + 4f, y + 0.9f, p.y - 6f), new Vector3(0.8f, 1.8f, 0.8f), R01AssetFactory.Yellow);
            Box(ctx, root.transform, "BarrierArm", new Vector3(p.x + 4f, y + 1.2f, p.y - 1f), new Vector3(0.22f, 0.22f, 9f), R01AssetFactory.Yellow);

            // Valla perimetral.
            FenceLine(ctx, root.transform, new Vector3(p.x - 20f, 0f, p.y - 18f), new Vector3(p.x + 18f, 0f, p.y - 18f), 1.8f);
            FenceLine(ctx, root.transform, new Vector3(p.x - 20f, 0f, p.y + 18f), new Vector3(p.x + 18f, 0f, p.y + 18f), 1.8f);

            AddLampPost(ctx, root.transform, new Vector3(p.x - 2f, 0f, p.y - 17f), 6f);
            AddLampPost(ctx, root.transform, new Vector3(p.x - 2f, 0f, p.y + 17f), 6f);
            AddSignBoard(ctx, root.transform, new Vector3(p.x + 28f, 0f, p.y + 16f), 5f, 2.2f, R01AssetFactory.Yellow);

            // Cajas y bidones del control.
            CrateCluster(ctx, root.transform, new Vector3(p.x + 12f, 0f, p.y + 12f), 6);
            BarrelCluster(ctx, root.transform, new Vector3(p.x + 18f, 0f, p.y + 8f), 5);
        }

        // -------------------------------------------------------- P02 Industrial

        private static void BuildIndustrial(Ctx ctx, Scene scene)
        {
            Vector2 p = R01TerrainGenerator.P02;
            float y = GroundY(ctx, p.x, p.y);
            GameObject root = Root(ctx, "R01_POI_P02_Industrial", scene);
            Transform t = root.transform;

            Slab(ctx, t, p + new Vector2(-20f, 0f), new Vector2(88f, 100f), y + 0.03f, "IndustrialYardA");
            Slab(ctx, t, p + new Vector2(42f, 0f), new Vector2(44f, 70f), y + 0.03f, "IndustrialYardB");

            // Nave principal de procesado.
            Box(ctx, t, "ProcessHall", new Vector3(p.x - 45f, y + 6.5f, p.y + 5f), new Vector3(46f, 13f, 24f), R01AssetFactory.ConcreteDark);
            Box(ctx, t, "ProcessHallRoofA", new Vector3(p.x - 57f, y + 13.4f, p.y + 5f), new Vector3(22f, 0.4f, 24.5f), R01AssetFactory.Rust);
            Box(ctx, t, "ProcessHallRoofB", new Vector3(p.x - 26.5f, y + 14.6f, p.y + 5f), new Vector3(14f, 0.4f, 24.5f), R01AssetFactory.MetalDark,
                Quaternion.Euler(0f, 0f, 9f));
            Box(ctx, t, "ProcessHallWindowBand", new Vector3(p.x - 45f, y + 9.2f, p.y - 7.2f), new Vector3(30f, 1.6f, 0.14f), R01AssetFactory.EmissiveCyan);
            Box(ctx, t, "ProcessHallDoor", new Vector3(p.x - 24f, y + 3.2f, p.y + 5f), new Vector3(0.2f, 6.4f, 8f), R01AssetFactory.MetalDark);
            Box(ctx, t, "ProcessHallDoorFrame", new Vector3(p.x - 23.9f, y + 3.4f, p.y + 5f), new Vector3(0.3f, 7.4f, 9.2f), R01AssetFactory.Yellow);

            // Silos y chimenea.
            Silo(ctx, t, new Vector3(p.x + 25f, y, p.y + 22f), 5.5f, 24f);
            Silo(ctx, t, new Vector3(p.x + 40f, y, p.y + 22f), 4.6f, 20f);
            Cylinder(ctx, t, "Chimney", new Vector3(p.x - 10f, y + 16f, p.y + 38f), 2.6f, 32f, R01AssetFactory.Rust);
            Cylinder(ctx, t, "ChimneyBandA", new Vector3(p.x - 10f, y + 26f, p.y + 38f), 2.7f, 1.2f, R01AssetFactory.Yellow);
            Cylinder(ctx, t, "ChimneyBandB", new Vector3(p.x - 10f, y + 20f, p.y + 38f), 2.7f, 1.2f, R01AssetFactory.Yellow);

            // Cinta transportadora inclinada y pasarela.
            Box(ctx, t, "Conveyor", new Vector3(p.x + 6f, y + 5f, p.y + 30f), new Vector3(34f, 1.6f, 4f), R01AssetFactory.MetalDark,
                Quaternion.Euler(0f, -18f, 15f));
            for (int i = 0; i < 5; i++)
            {
                Box(ctx, t, "ConveyorLeg", new Vector3(p.x - 9f + i * 7f, y + 2f, p.y + 32f), new Vector3(0.4f, 4f, 0.4f), R01AssetFactory.MetalDark);
            }
            Box(ctx, t, "Catwalk", new Vector3(p.x + 2f, y + 8.2f, p.y + 5f), new Vector3(18f, 0.3f, 3f), R01AssetFactory.Metal);
            for (int i = 0; i < 9; i++)
                Box(ctx, t, "CatwalkPost", new Vector3(p.x - 7f + i * 2.25f, y + 9.1f, p.y + 6.3f), new Vector3(0.08f, 1.8f, 0.08f), R01AssetFactory.Metal);

            // Depositos y tuberias.
            for (int i = 0; i < 3; i++)
            {
                Cylinder(ctx, t, "Tank", new Vector3(p.x + 63f, y + 4.5f, p.y - 20f + i * 13f), 4.5f, 9f, R01AssetFactory.Rust);
                Cylinder(ctx, t, "TankCap", new Vector3(p.x + 63f, y + 9.2f, p.y - 20f + i * 13f), 4.6f, 0.6f, R01AssetFactory.MetalDark);
            }
            Beam(ctx, t, new Vector3(p.x + 44f, y + 7f, p.y - 20f), new Vector3(p.x + 63f, y + 7f, p.y - 20f), 0.45f, R01AssetFactory.Rust);

            // Muros ruinosos: piezas independientes con huecos.
            Box(ctx, t, "RuinWallA", new Vector3(p.x - 32f, y + 2.2f, p.y + 34f), new Vector3(18f, 4.4f, 1.2f), R01AssetFactory.ConcreteDark);
            Box(ctx, t, "RuinWallB", new Vector3(p.x - 17f, y + 1.4f, p.y + 34f), new Vector3(8f, 2.8f, 1.2f), R01AssetFactory.ConcreteDark);
            Box(ctx, t, "RuinWallC", new Vector3(p.x - 26f, y + 1.8f, p.y + 46f), new Vector3(1.2f, 3.6f, 10f), R01AssetFactory.ConcreteDark);
            Box(ctx, t, "RuinSlabTilted", new Vector3(p.x - 23f, y + 2.5f, p.y + 40f), new Vector3(7f, 0.5f, 5f), R01AssetFactory.Rust, Quaternion.Euler(14f, 22f, 7f));

            // Contenedores apilados.
            PlaceContainer(ctx, t, new Vector3(p.x + 5f, 0f, p.y - 34f), 8f, R01AssetFactory.MetalDark);
            PlaceContainer(ctx, t, new Vector3(p.x + 8.5f, 2.5f, p.y - 34f), 8f, R01AssetFactory.Rust);
            PlaceContainer(ctx, t, new Vector3(p.x + 18f, 0f, p.y - 34f), -14f, R01AssetFactory.MetalDark);
            PlaceContainer(ctx, t, new Vector3(p.x + 30f, 0f, p.y - 26f), 74f, R01AssetFactory.Rust);

            // Cajas, bidones y escombros.
            CrateCluster(ctx, t, new Vector3(p.x + 22f, 0f, p.y - 4f), 10);
            BarrelCluster(ctx, t, new Vector3(p.x + 34f, 0f, p.y + 3f), 8);
            CrateCluster(ctx, t, new Vector3(p.x - 2f, 0f, p.y + 22f), 7);
            for (int i = 0; i < 9; i++)
            {
                Vector2 d = new Vector2(Range(ctx, -70f, 40f), Range(ctx, -52f, 52f));
                PlaceRock(ctx, t, new Vector3(p.x + d.x, 0f, p.y + d.y), Range(ctx, 0.8f, 2.4f), Range(ctx, 0f, 360f));
            }

            // Defensa estatica reutilizando el prefab del proyecto.
            PlacePrefab(ctx, t, "Assets/TD_Sci-Fi_Turret1_Example/Prefabs/Turret1/turret_1_1.prefab", new Vector3(p.x + 48f, 0f, p.y + 44f), 205f, 1f);

            // Grua portico sobre el patio: lectura industrial a distancia.
            Vector3 gantryA = new Vector3(p.x + 30f, y, p.y - 30f);
            Vector3 gantryB = new Vector3(p.x + 30f, y, p.y + 30f);
            Cylinder(ctx, t, "GantryLegA", gantryA + Vector3.up * 7f, 0.55f, 14f, R01AssetFactory.Yellow);
            Cylinder(ctx, t, "GantryLegB", gantryB + Vector3.up * 7f, 0.55f, 14f, R01AssetFactory.Yellow);
            Beam(ctx, t, gantryA + Vector3.up * 14f, gantryB + Vector3.up * 14f, 0.7f, R01AssetFactory.MetalDark);
            Box(ctx, t, "GantryTrolley", new Vector3(p.x + 30f, y + 13.2f, p.y + 4f), new Vector3(2.4f, 1.4f, 2.4f), R01AssetFactory.Yellow);
            Beam(ctx, t, new Vector3(p.x + 30f, y + 12.6f, p.y + 4f), new Vector3(p.x + 30f, y + 6f, p.y + 4f), 0.09f, R01AssetFactory.MetalDark);
            Box(ctx, t, "GantryHook", new Vector3(p.x + 30f, y + 5.7f, p.y + 4f), new Vector3(0.7f, 0.8f, 0.7f), R01AssetFactory.Rust);

            AddLampPost(ctx, t, new Vector3(p.x - 20f, 0f, p.y - 10f), 8f);
            AddLampPost(ctx, t, new Vector3(p.x + 30f, 0f, p.y + 25f), 8f);
        }

        // -------------------------------------------------------- P03 Settlement

        private static void BuildSettlement(Ctx ctx, Scene scene)
        {
            Vector2 p = R01TerrainGenerator.P03;
            float y = GroundY(ctx, p.x, p.y);
            GameObject root = Root(ctx, "R01_POI_P03_Settlement", scene);
            Transform t = root.transform;

            Slab(ctx, t, p, new Vector2(112f, 92f), y + 0.03f, "SettlementPlaza");
            Slab(ctx, t, p + new Vector2(0f, -42f), new Vector2(86f, 16f), y + 0.03f, "SettlementStreet");

            // Habitat modulares alrededor de la plaza.
            Vector2[] homes =
            {
                new Vector2(-38f, 24f), new Vector2(-38f, 6f), new Vector2(-38f, -12f),
                new Vector2(32f, 26f), new Vector2(32f, 8f),
                new Vector2(-10f, 38f), new Vector2(14f, 38f), new Vector2(38f, -18f)
            };
            for (int i = 0; i < homes.Length; i++)
            {
                Vector2 hp = p + homes[i];
                float yaw = i < 3 ? 90f : (i < 5 ? -90f : 180f);
                Habitat(ctx, t, hp, yaw, i % 3 == 0 ? R01AssetFactory.Metal : R01AssetFactory.Concrete);
            }

            // Edificio comunal con toldo.
            Box(ctx, t, "Commons", new Vector3(p.x + 6f, y + 3f, p.y - 20f), new Vector3(26f, 6f, 12f), R01AssetFactory.Concrete);
            Box(ctx, t, "CommonsWindow", new Vector3(p.x + 6f, y + 3.8f, p.y - 26.1f), new Vector3(18f, 1.4f, 0.14f), R01AssetFactory.EmissiveWarm);
            Box(ctx, t, "CommonsAwning", new Vector3(p.x + 6f, y + 6.4f, p.y - 27f), new Vector3(27f, 0.25f, 5f), R01AssetFactory.MetalDark,
                Quaternion.Euler(8f, 0f, 0f));

            // Torre de agua.
            Vector3 wt = new Vector3(p.x - 52f, y, p.y + 34f);
            for (int i = 0; i < 4; i++)
            {
                float ox = (i % 2 == 0 ? -1f : 1f) * 3.2f;
                float oz = (i < 2 ? -1f : 1f) * 3.2f;
                Cylinder(ctx, t, "WaterTowerLeg", wt + new Vector3(ox, 6f, oz), 0.22f, 12f, R01AssetFactory.MetalDark);
            }
            Cylinder(ctx, t, "WaterTank", wt + new Vector3(0f, 14f, 0f), 4.2f, 5.5f, R01AssetFactory.Metal);
            Cylinder(ctx, t, "WaterTankTop", wt + new Vector3(0f, 17.2f, 0f), 4.3f, 0.5f, R01AssetFactory.MetalDark);
            Box(ctx, t, "WaterTowerSign", wt + new Vector3(0f, 10f, -3.6f), new Vector3(5f, 1.4f, 0.15f), R01AssetFactory.Yellow);

            // Plataforma de aterrizaje con luces.
            Cylinder(ctx, t, "LandingPad", new Vector3(p.x + 52f, y + 0.15f, p.y + 28f), 13f, 0.3f, R01AssetFactory.ConcreteDark);
            Cylinder(ctx, t, "LandingRing", new Vector3(p.x + 52f, y + 0.34f, p.y + 28f), 9f, 0.05f, R01AssetFactory.Yellow);
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                Cylinder(ctx, t, "PadLight", new Vector3(p.x + 52f + Mathf.Cos(a) * 12f, y + 0.45f, p.y + 28f + Mathf.Sin(a) * 12f),
                    0.35f, 0.3f, R01AssetFactory.EmissiveCyan);
            }

            // Torre de vigilancia.
            Box(ctx, t, "WatchBase", new Vector3(p.x + 44f, y + 1.2f, p.y - 34f), new Vector3(7f, 2.4f, 7f), R01AssetFactory.Concrete);
            for (int i = 0; i < 4; i++)
                Cylinder(ctx, t, "WatchLeg", new Vector3(p.x + 41.5f + (i % 2) * 5f, y + 4f, p.y - 36.5f + (i / 2) * 5f), 0.18f, 8f, R01AssetFactory.MetalDark);
            Box(ctx, t, "WatchCabin", new Vector3(p.x + 44f, y + 9f, p.y - 34f), new Vector3(6f, 3f, 6f), R01AssetFactory.MetalDark);
            Box(ctx, t, "WatchGlass", new Vector3(p.x + 44f, y + 9.2f, p.y - 31.1f), new Vector3(4.4f, 1.2f, 0.12f), R01AssetFactory.EmissiveCyan);
            Box(ctx, t, "WatchRoof", new Vector3(p.x + 44f, y + 10.9f, p.y - 34f), new Vector3(7f, 0.3f, 7f), R01AssetFactory.Metal);

            // Paneles solares y antena de comunicaciones.
            for (int i = 0; i < 3; i++)
                Box(ctx, t, "SolarPanel", new Vector3(p.x - 40f + i * 6f, y + 1.2f, p.y - 34f), new Vector3(5f, 0.15f, 3.2f), R01AssetFactory.MetalDark,
                    Quaternion.Euler(-28f, 0f, 0f));
            Cylinder(ctx, t, "CommsMast", new Vector3(p.x + 20f, y + 6f, p.y + 44f), 0.22f, 12f, R01AssetFactory.Metal);
            Beam(ctx, t, new Vector3(p.x + 20f, y + 9f, p.y + 44f), new Vector3(p.x + 26f, y + 9f, p.y + 44f), 0.10f, R01AssetFactory.Metal);
            Beam(ctx, t, new Vector3(p.x + 20f, y + 10.5f, p.y + 44f), new Vector3(p.x + 25f, y + 10.5f, p.y + 44f), 0.10f, R01AssetFactory.Metal);

            // Vallas, luces y mobiliario.
            FenceLine(ctx, t, new Vector3(p.x - 58f, 0f, p.y - 48f), new Vector3(p.x + 58f, 0f, p.y - 48f), 1.7f);
            FenceLine(ctx, t, new Vector3(p.x + 58f, 0f, p.y - 48f), new Vector3(p.x + 58f, 0f, p.y + 46f), 1.7f);
            FenceLine(ctx, t, new Vector3(p.x - 58f, 0f, p.y - 48f), new Vector3(p.x - 58f, 0f, p.y + 46f), 1.7f);

            for (int i = 0; i < 6; i++)
                AddLampPost(ctx, t, new Vector3(p.x - 50f + i * 20f, 0f, p.y - 44f), 6.5f);

            CrateCluster(ctx, t, new Vector3(p.x - 20f, 0f, p.y - 6f), 8);
            BarrelCluster(ctx, t, new Vector3(p.x + 22f, 0f, p.y - 2f), 7);
            CrateCluster(ctx, t, new Vector3(p.x + 52f, 0f, p.y - 20f), 6);

            PlacePrefab(ctx, t, "Assets/RTS_Scifi_game_assets/Models/Vehicle/Vehicle_v1/Vehicle_v1.prefab", new Vector3(p.x + 56f, 0f, p.y - 2f), 240f, 1f);
            PlaceContainer(ctx, t, new Vector3(p.x + 48f, 0f, p.y + 8f), 12f, R01AssetFactory.MetalDark);
            PlaceContainer(ctx, t, new Vector3(p.x - 54f, 0f, p.y + 8f), 82f, R01AssetFactory.Rust);

            // Cartel de bienvenida (sin texto: panel de color).
            AddSignBoard(ctx, t, new Vector3(p.x + 8f, 0f, p.y - 49f), 6f, 2f, R01AssetFactory.Yellow);
        }

        // --------------------------------------------------------- P04 Landmark

        private static void BuildLandmark(Ctx ctx, Scene scene)
        {
            Vector2 p = R01TerrainGenerator.P04;
            float y = GroundY(ctx, p.x, p.y);
            GameObject root = Root(ctx, "R01_POI_P04_Landmark", scene);
            Transform t = root.transform;

            Slab(ctx, t, p, new Vector2(58f, 46f), y + 0.03f, "LandmarkPad");

            // Bunker de comunicaciones.
            Box(ctx, t, "Bunker", new Vector3(p.x - 12f, y + 2.3f, p.y + 2f), new Vector3(14f, 4.6f, 9f), R01AssetFactory.ConcreteDark);
            Box(ctx, t, "BunkerDoor", new Vector3(p.x - 4.9f, y + 1.6f, p.y + 2f), new Vector3(0.2f, 3.2f, 3f), R01AssetFactory.MetalDark);
            Box(ctx, t, "BunkerRoof", new Vector3(p.x - 12f, y + 4.8f, p.y + 2f), new Vector3(15f, 0.3f, 10f), R01AssetFactory.Metal);
            Box(ctx, t, "BunkerLight", new Vector3(p.x - 4.8f, y + 3.4f, p.y + 2f), new Vector3(0.15f, 0.25f, 1.4f), R01AssetFactory.EmissiveWarm);

            // Maste de antena.
            Vector3 mast = new Vector3(p.x + 12f, y, p.y + 2f);
            Cylinder(ctx, t, "MastBase", mast + new Vector3(0f, 0.8f, 0f), 2.2f, 1.6f, R01AssetFactory.ConcreteDark);
            Cylinder(ctx, t, "MastA", mast + new Vector3(0f, 6f, 0f), 0.34f, 10f, R01AssetFactory.Metal);
            Cylinder(ctx, t, "MastB", mast + new Vector3(0f, 15f, 0f), 0.24f, 9f, R01AssetFactory.Metal);
            Cylinder(ctx, t, "MastC", mast + new Vector3(0f, 23f, 0f), 0.16f, 7f, R01AssetFactory.Metal);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f;
                Beam(ctx, t, mast + new Vector3(0f, 20f, 0f),
                    mast + Quaternion.Euler(0f, a, 0f) * new Vector3(2.2f, 20f, 0f), 0.08f, R01AssetFactory.Metal);
            }
            Box(ctx, t, "MastLight", mast + new Vector3(0f, 26.7f, 0f), new Vector3(0.4f, 0.4f, 0.4f), R01AssetFactory.EmissiveCyan);

            // Plataforma mirador con barandilla.
            Box(ctx, t, "ViewPlatform", new Vector3(p.x - 4f, y + 0.35f, p.y - 18f), new Vector3(20f, 0.5f, 12f), R01AssetFactory.Concrete);
            for (int i = 0; i < 9; i++)
                Cylinder(ctx, t, "RailPost", new Vector3(p.x - 13f + i * 2.4f, y + 1.2f, p.y - 23.6f), 0.06f, 1.6f, R01AssetFactory.Metal);
            Beam(ctx, t, new Vector3(p.x - 13f, y + 2f, p.y - 23.6f), new Vector3(p.x + 6f, y + 2f, p.y - 23.6f), 0.07f, R01AssetFactory.Metal);

            // Equipos auxiliares.
            Box(ctx, t, "CabinetA", new Vector3(p.x + 21f, y + 1.1f, p.y - 8f), new Vector3(1.4f, 2.2f, 1f), R01AssetFactory.MetalDark);
            Box(ctx, t, "CabinetB", new Vector3(p.x + 23f, y + 1.1f, p.y - 8f), new Vector3(1.4f, 2.2f, 1f), R01AssetFactory.MetalDark);
            for (int i = 0; i < 3; i++)
                Box(ctx, t, "Panel", new Vector3(p.x + 6f + i * 4.5f, y + 1.2f, p.y + 17f), new Vector3(3.8f, 0.15f, 2.5f), R01AssetFactory.MetalDark,
                    Quaternion.Euler(-30f, 0f, 0f));
            AddLampPost(ctx, t, new Vector3(p.x - 2f, 0f, p.y - 10f), 5f);
        }

        // ----------------------------------------------------------- P05 Canyon

        private static void BuildCanyon(Ctx ctx, Scene scene)
        {
            Vector2 p = R01TerrainGenerator.P05;
            float y = GroundY(ctx, p.x, p.y);
            GameObject root = Root(ctx, "R01_POI_P05_Canyon", scene);
            Transform t = root.transform;

            // Campamento de prospeccion.
            Box(ctx, t, "CampTentA", new Vector3(p.x + 12f, y + 1.2f, p.y - 16f), new Vector3(5f, 2.4f, 4f), R01AssetFactory.Wood);
            Box(ctx, t, "CampTentARoof", new Vector3(p.x + 12f, y + 2.5f, p.y - 16f), new Vector3(5.8f, 0.25f, 4.8f), R01AssetFactory.Rust,
                Quaternion.Euler(0f, 0f, 5f));
            Box(ctx, t, "CampTentB", new Vector3(p.x + 3f, y + 1.1f, p.y - 21f), new Vector3(4f, 2.2f, 3.5f), R01AssetFactory.Wood);
            CrateCluster(ctx, t, new Vector3(p.x + 18f, 0f, p.y - 12f), 5);
            BarrelCluster(ctx, t, new Vector3(p.x + 8f, 0f, p.y - 10f), 4);
            Cylinder(ctx, t, "CampFire", new Vector3(p.x + 10f, y + 0.15f, p.y - 18f), 1f, 0.3f, R01AssetFactory.ConcreteDark);
            Cylinder(ctx, t, "CampFireGlow", new Vector3(p.x + 10f, y + 0.35f, p.y - 18f), 0.55f, 0.2f, R01AssetFactory.EmissiveWarm);

            // Vehiculo abandonado.
            PlacePrefab(ctx, t, "Assets/RTS_Scifi_game_assets/Models/Vehicle/Vehicle_v3/Vehicle_v3.prefab", new Vector3(p.x - 4f, 0f, p.y + 6f), 118f, 1f);

            // Agujas de roca y escombros del canon.
            for (int i = 0; i < 12; i++)
            {
                float angle = Range(ctx, 0f, Mathf.PI * 2f);
                float dist = Range(ctx, 12f, 42f);
                float sx = p.x + Mathf.Cos(angle) * dist;
                float sz = p.y + Mathf.Sin(angle) * dist;
                PlaceRock(ctx, t, new Vector3(sx, 0f, sz), Range(ctx, 1.2f, 3.2f), Range(ctx, 0f, 360f), Range(ctx, 1.5f, 4f));
            }

            // Pasarela de madera sobre una grieta lateral.
            Box(ctx, t, "Footbridge", new Vector3(p.x - 16f, y + 2.3f, p.y + 20f), new Vector3(20f, 0.3f, 2.4f), R01AssetFactory.Wood);
            for (int i = 0; i < 5; i++)
            {
                Box(ctx, t, "BridgePlank", new Vector3(p.x - 25f + i * 4.5f, y + 2.45f, p.y + 20f), new Vector3(4f, 0.12f, 2.6f), R01AssetFactory.Wood);
                Beam(ctx, t, new Vector3(p.x - 25f + i * 4.5f, y + 2.4f, p.y + 18.9f), new Vector3(p.x - 25f + i * 4.5f, y + 3.4f, p.y + 18.9f), 0.05f, R01AssetFactory.MetalDark);
                Beam(ctx, t, new Vector3(p.x - 25f + i * 4.5f, y + 2.4f, p.y + 21.1f), new Vector3(p.x - 25f + i * 4.5f, y + 3.4f, p.y + 21.1f), 0.05f, R01AssetFactory.MetalDark);
            }
            Beam(ctx, t, new Vector3(p.x - 26f, y + 3.4f, p.y + 18.9f), new Vector3(p.x - 4f, y + 3.4f, p.y + 18.9f), 0.05f, R01AssetFactory.MetalDark);
            Beam(ctx, t, new Vector3(p.x - 26f, y + 3.4f, p.y + 21.1f), new Vector3(p.x - 4f, y + 3.4f, p.y + 21.1f), 0.05f, R01AssetFactory.MetalDark);

            // Boca de mina en la pared este del canon: marco de hormigon,
            // interior oscuro, via estrecha y vagoneta.
            float mineX = p.x + 36f;
            Box(ctx, t, "MineInterior", new Vector3(mineX, y + 2.8f, p.y), new Vector3(7f, 5.6f, 7f), R01AssetFactory.MetalDark);
            Box(ctx, t, "MinePostA", new Vector3(mineX - 3.1f, y + 3.2f, p.y - 3.4f), new Vector3(1.1f, 6.4f, 1.1f), R01AssetFactory.ConcreteDark);
            Box(ctx, t, "MinePostB", new Vector3(mineX - 3.1f, y + 3.2f, p.y + 3.4f), new Vector3(1.1f, 6.4f, 1.1f), R01AssetFactory.ConcreteDark);
            Box(ctx, t, "MineLintel", new Vector3(mineX - 3.1f, y + 6.5f, p.y), new Vector3(1.2f, 0.9f, 8f), R01AssetFactory.ConcreteDark);
            Box(ctx, t, "MineSign", new Vector3(mineX - 3.75f, y + 6.5f, p.y), new Vector3(0.12f, 0.6f, 3.4f), R01AssetFactory.Yellow);
            for (int i = 0; i < 7; i++)
            {
                float rx = p.x + 16f + i * 2.6f;
                Beam(ctx, t, new Vector3(rx, y + 0.32f, p.y - 1.15f), new Vector3(rx + 2.5f, y + 0.32f, p.y - 1.15f), 0.10f, R01AssetFactory.MetalDark);
                Beam(ctx, t, new Vector3(rx, y + 0.32f, p.y + 1.15f), new Vector3(rx + 2.5f, y + 0.32f, p.y + 1.15f), 0.10f, R01AssetFactory.MetalDark);
                Box(ctx, t, "MineTie", new Vector3(rx, y + 0.22f, p.y), new Vector3(0.35f, 0.12f, 2.9f), R01AssetFactory.Wood);
            }
            Box(ctx, t, "MineCartBody", new Vector3(p.x + 24f, y + 0.95f, p.y), new Vector3(2.6f, 1.2f, 1.8f), R01AssetFactory.Rust);
            Box(ctx, t, "MineCartLoad", new Vector3(p.x + 24f, y + 1.5f, p.y), new Vector3(2.2f, 0.35f, 1.4f), R01AssetFactory.Rock);

            // Grua de servicio y barandilla del borde del canon.
            Vector3 craneBase = new Vector3(p.x - 16f, y, p.y + 24f);
            Cylinder(ctx, t, "MineCraneMast", craneBase + Vector3.up * 6f, 0.45f, 12f, R01AssetFactory.Yellow);
            Beam(ctx, t, craneBase + Vector3.up * 11.6f, craneBase + new Vector3(13f, 11.6f, -7f), 0.35f, R01AssetFactory.Yellow);
            Beam(ctx, t, craneBase + new Vector3(12f, 11.5f, -6.4f), craneBase + new Vector3(12f, 6.5f, -6.4f), 0.06f, R01AssetFactory.MetalDark);
            Box(ctx, t, "MineCraneHook", craneBase + new Vector3(12f, 6.1f, -6.4f), new Vector3(0.6f, 0.7f, 0.6f), R01AssetFactory.MetalDark);
            Cylinder(ctx, t, "MineCraneBase", craneBase + Vector3.up * 0.6f, 2.2f, 1.2f, R01AssetFactory.ConcreteDark);

            for (int i = 0; i < 8; i++)
            {
                float gx = p.x - 24f + i * 7f;
                Cylinder(ctx, t, "CanyonRailPost", new Vector3(gx, y + 0.75f, p.y - 26f), 0.09f, 1.5f, R01AssetFactory.Metal);
            }
            Beam(ctx, t, new Vector3(p.x - 24f, y + 1.4f, p.y - 26f), new Vector3(p.x + 25f, y + 1.4f, p.y - 26f), 0.09f, R01AssetFactory.Metal);
            Beam(ctx, t, new Vector3(p.x - 24f, y + 0.8f, p.y - 26f), new Vector3(p.x + 25f, y + 0.8f, p.y - 26f), 0.07f, R01AssetFactory.Metal);

            AddLampPost(ctx, t, new Vector3(p.x + 20f, 0f, p.y - 6f), 4.5f);
        }

        // -------------------------------------------------------- mobiliario vial

        private static void BuildRoadFurniture(Ctx ctx, Scene scene)
        {
            GameObject root = Root(ctx, "R01_RoadFurniture", scene);

            // Postes de energia a lo largo del eje P01-P03.
            R01TerrainGenerator.RoadSamples main = FindRoad(ctx, "R01_Main");
            if (main != null)
            {
                for (int i = 30; i < main.points.Count - 30; i += 26)
                {
                    Vector3 p = main.points[i];
                    Vector3 side = new Vector3(main.tangents[i].y, 0f, -main.tangents[i].x);
                    if ((i / 26) % 3 == 0)
                    {
                        Vector3 pos = p + side * 11f;
                        pos.y = GroundY(ctx, pos.x, pos.z);
                        Cylinder(ctx, root.transform, "PowerPole", pos + Vector3.up * 4.5f, 0.16f, 9f, R01AssetFactory.Wood);
                        Box(ctx, root.transform, "PowerCrossbar", pos + Vector3.up * 8.8f, new Vector3(2.4f, 0.16f, 0.16f), R01AssetFactory.Wood,
                            Quaternion.Euler(0f, Mathf.Atan2(side.x, side.z) * Mathf.Rad2Deg, 0f));
                    }
                }
            }

            // Barandillas en el descenso de P02 a P04: solo en el lado con caida.
            if (main != null)
            {
                for (int i = 40; i < main.points.Count - 6; i += 6)
                {
                    Vector3 p = main.points[i];
                    if (p.x > 1260f || p.z > 1000f) continue;

                    Vector3 tangent = new Vector3(main.tangents[i].x, 0f, main.tangents[i].y);
                    Vector3 side = new Vector3(tangent.z, 0f, -tangent.x);
                    float left = GroundY(ctx, p.x + side.x * 9f, p.z + side.z * 9f);
                    float right = GroundY(ctx, p.x - side.x * 9f, p.z - side.z * 9f);
                    if (Mathf.Abs(left - right) < 3.5f) continue;

                    float sign = left < right ? 1f : -1f;
                    Vector3 offset = side * (6.4f * sign);
                    Vector3 a = p + offset;
                    a.y = GroundY(ctx, a.x, a.z) + 0.95f;
                    Vector3 p2 = main.points[Mathf.Min(i + 6, main.points.Count - 1)];
                    Vector3 b = p2 + offset;
                    b.y = GroundY(ctx, b.x, b.z) + 0.95f;
                    Beam(ctx, root.transform, a, b, 0.08f, R01AssetFactory.Metal);
                    Cylinder(ctx, root.transform, "GuardrailPost", new Vector3(a.x, a.y - 0.55f, a.z), 0.11f, 1.5f, R01AssetFactory.MetalDark);
                }
            }

            // Senales de aviso en las entradas de los POIs.
            AddSignBoard(ctx, root.transform, new Vector3(1650f, 0f, 1090f), 3.2f, 1.5f, R01AssetFactory.Yellow);
            AddSignBoard(ctx, root.transform, new Vector3(1110f, 0f, 1185f), 3.2f, 1.5f, R01AssetFactory.Yellow);
            AddSignBoard(ctx, root.transform, new Vector3(800f, 0f, 1280f), 3.2f, 1.5f, R01AssetFactory.Red);
        }

        // ------------------------------------------------------------ vegetacion

        private static void BuildNature(Ctx ctx, Scene scene)
        {
            GameObject root = Root(ctx, "R01_Nature", scene);
            Transform t = root.transform;

            // Rocas: desierto, laderas y canon.
            for (int i = 0; i < 620; i++)
            {
                float x = Range(ctx, 25f, Size - 25f);
                float z = Range(ctx, 25f, Size - 25f);
                if (!ValidNaturePoint(ctx, x, z, 36f, 10f)) continue;
                float scale = Range(ctx, 0.7f, 3.8f);
                PlaceRock(ctx, t, new Vector3(x, 0f, z), scale, Range(ctx, 0f, 360f), Range(ctx, 0.7f, 1.5f));
            }

            // Rocas grandes junto al canon (lectura vertical).
            for (int i = 0; i < 90; i++)
            {
                Vector2 c = R01TerrainGenerator.CanyonPath[Random.Range(1, R01TerrainGenerator.CanyonPath.Length)];
                float x = c.x + Range(ctx, -95f, 95f);
                float z = c.y + Range(ctx, -95f, 95f);
                if (!ValidNaturePoint(ctx, x, z, 42f, 8f)) continue;
                PlaceRock(ctx, t, new Vector3(x, 0f, z), Range(ctx, 2f, 5.5f), Range(ctx, 0f, 360f), Range(ctx, 1.6f, 3.4f));
            }

            // Coniferas en el este y en los valles del norte.
            for (int i = 0; i < 260; i++)
            {
                float x = Range(ctx, 750f, 2040f);
                float z = Range(ctx, 300f, 1950f);
                if (!ValidNaturePoint(ctx, x, z, 26f, 11f)) continue;
                if (GroundY(ctx, x, z) > 150f) continue;
                bool east = x > 1180f;
                bool northValley = z > 1350f && z < 1750f;
                if (!east && !northValley) continue;

                float scale = Range(ctx, 0.85f, 1.9f);
                PlaceConifer(ctx, t, x, z, scale);
            }

            // Bosquetes: la vegetacion se agrupa en manchas, no se reparte
            // de forma uniforme por todo el mapa.
            for (int c = 0; c < 18; c++)
            {
                float cx = Range(ctx, 820f, 1980f);
                float cz = Range(ctx, 300f, 1900f);
                bool east = cx > 1180f;
                bool northValley = cz > 1320f && cz < 1800f;
                if (!east && !northValley) continue;

                int count = Mathf.RoundToInt(Range(ctx, 6f, 16f));
                for (int i = 0; i < count; i++)
                {
                    float x = cx + Range(ctx, -46f, 46f);
                    float z = cz + Range(ctx, -46f, 46f);
                    if (!ValidNaturePoint(ctx, x, z, 28f, 12f)) continue;
                    if (GroundY(ctx, x, z) > 150f) continue;
                    PlaceConifer(ctx, t, x, z, Range(ctx, 0.8f, 1.8f));
                }
            }

            // Arboles secos y arbustos.
            for (int i = 0; i < 90; i++)
            {
                float x = Range(ctx, 300f, 1900f);
                float z = Range(ctx, 250f, 1900f);
                if (!ValidNaturePoint(ctx, x, z, 22f, 7f)) continue;
                float scale = Range(ctx, 0.8f, 1.7f);
                GameObject dead = new GameObject("DeadTree");
                dead.transform.SetParent(t, false);
                dead.transform.position = new Vector3(x, GroundY(ctx, x, z), z);
                dead.transform.rotation = Quaternion.Euler(0f, Range(ctx, 0f, 360f), 0f);
                dead.transform.localScale = Vector3.one * scale;
                dead.AddComponent<MeshFilter>().sharedMesh = R01AssetFactory.DeadTree;
                MeshRenderer mr = dead.AddComponent<MeshRenderer>();
                mr.sharedMaterial = R01AssetFactory.Bark;
                MarkStatic(dead);
            }

            for (int i = 0; i < 420; i++)
            {
                float x = Range(ctx, 200f, 2000f);
                float z = Range(ctx, 150f, 2000f);
                if (!ValidNaturePoint(ctx, x, z, 30f, 5f)) continue;
                if (GroundY(ctx, x, z) > 165f) continue;
                PlaceShrub(ctx, t, x, z, Range(ctx, 0.7f, 1.6f));
            }

            // Matorrales en manchas alrededor de rocas y vaguadas.
            for (int c = 0; c < 34; c++)
            {
                float cx = Range(ctx, 150f, 2000f);
                float cz = Range(ctx, 120f, 2000f);
                int count = Mathf.RoundToInt(Range(ctx, 5f, 14f));
                for (int i = 0; i < count; i++)
                {
                    float x = cx + Range(ctx, -34f, 34f);
                    float z = cz + Range(ctx, -34f, 34f);
                    if (!ValidNaturePoint(ctx, x, z, 32f, 6f)) continue;
                    if (GroundY(ctx, x, z) > 165f) continue;
                    PlaceShrub(ctx, t, x, z, Range(ctx, 0.6f, 1.7f));
                }
            }

            Debug.Log("[R01ContentBuilder] Vegetacion y rocas colocadas.");
        }

        private static void PlaceConifer(Ctx ctx, Transform parent, float x, float z, float scale)
        {
            GameObject tree = new GameObject("Conifer");
            tree.transform.SetParent(parent, false);
            tree.transform.position = new Vector3(x, GroundY(ctx, x, z), z);
            tree.transform.rotation = Quaternion.Euler(0f, Range(ctx, 0f, 360f), 0f);
            tree.transform.localScale = Vector3.one * scale;
            MeshFilter mf = tree.AddComponent<MeshFilter>();
            mf.sharedMesh = R01AssetFactory.Conifer;
            MeshRenderer mr = tree.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { R01AssetFactory.Bark, R01AssetFactory.Foliage };
            mr.shadowCastingMode = ShadowCastingMode.On;
            CapsuleCollider cc = tree.AddComponent<CapsuleCollider>();
            cc.center = new Vector3(0f, 2f, 0f);
            cc.height = 4f;
            cc.radius = 0.28f;
            MarkStatic(tree);
        }

        private static void PlaceShrub(Ctx ctx, Transform parent, float x, float z, float scale)
        {
            GameObject shrub = new GameObject("Shrub");
            shrub.transform.SetParent(parent, false);
            shrub.transform.position = new Vector3(x, GroundY(ctx, x, z), z);
            shrub.transform.rotation = Quaternion.Euler(0f, Range(ctx, 0f, 360f), 0f);
            shrub.transform.localScale = Vector3.one * scale;
            shrub.AddComponent<MeshFilter>().sharedMesh = R01AssetFactory.Shrub;
            shrub.AddComponent<MeshRenderer>().sharedMaterial = R01AssetFactory.Foliage;
            MarkStatic(shrub);
        }

        private static bool ValidNaturePoint(Ctx ctx, float x, float z, float slopeLimit, float roadClearance)
        {
            if (x < 18f || z < 18f || x > Size - 18f || z > Size - 18f) return false;
            float nx = x / Size;
            float nz = z / Size;
            if (ctx.terrain.terrainData.GetSteepness(nx, nz) > slopeLimit) return false;
            if (DistanceToRoads(ctx, x, z) < roadClearance) return false;

            Vector2 p = new Vector2(x, z);
            if (Vector2.Distance(p, R01TerrainGenerator.P01) < 34f) return false;
            if (Vector2.Distance(p, R01TerrainGenerator.P02) < 92f) return false;
            if (Vector2.Distance(p, R01TerrainGenerator.P03) < 82f) return false;
            if (Vector2.Distance(p, R01TerrainGenerator.P04) < 48f) return false;
            if (Vector2.Distance(p, R01TerrainGenerator.P05) < 45f) return false;
            return true;
        }

        private static float DistanceToRoads(Ctx ctx, float x, float z)
        {
            if (ctx.samples == null) return 999f;
            float best = 999f;
            Vector2 p = new Vector2(x, z);
            for (int r = 0; r < ctx.samples.Count; r++)
            {
                R01TerrainGenerator.RoadSamples road = ctx.samples[r];
                for (int i = 0; i < road.points.Count; i += 2)
                {
                    float d = Vector2.Distance(p, new Vector2(road.points[i].x, road.points[i].z));
                    if (d < best) best = d;
                }
            }
            return best;
        }

        // -------------------------------------------------------------- helpers

        private static GameObject Root(Ctx ctx, string name, Scene scene)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(ctx.content, false);
            return root;
        }

        private static float GroundY(Ctx ctx, float x, float z)
        {
            return ctx.terrain.SampleHeight(new Vector3(x, 0f, z)) + ctx.terrain.transform.position.y;
        }

        private static void Slab(Ctx ctx, Transform parent, Vector2 center, Vector2 size, float topY, string name)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(center.x, topY - 0.15f, center.y);
            go.transform.localScale = new Vector3(size.x, 0.3f, size.y);
            go.GetComponent<Renderer>().sharedMaterial = R01AssetFactory.Concrete;
            MarkStatic(go);
        }

        private static GameObject Box(Ctx ctx, Transform parent, string name, Vector3 center, Vector3 size, Material mat)
        {
            return Box(ctx, parent, name, center, size, mat, Quaternion.identity);
        }

        private static GameObject Box(Ctx ctx, Transform parent, string name, Vector3 center, Vector3 size, Material mat, Quaternion rotation)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(center.x, center.y, center.z);
            go.transform.rotation = rotation;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            MarkStatic(go);
            return go;
        }

        private static void Cylinder(Ctx ctx, Transform parent, string name, Vector3 center, float diameter, float height, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            MarkStatic(go);
        }

        private static void Beam(Ctx ctx, Transform parent, Vector3 a, Vector3 b, float thickness, Material mat)
        {
            Vector3 dir = b - a;
            float length = dir.magnitude;
            if (length < 0.01f) return;
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Beam";
            go.transform.SetParent(parent, false);
            go.transform.position = (a + b) * 0.5f;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir.normalized);
            go.transform.localScale = new Vector3(thickness, length * 0.5f, thickness);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            MarkStatic(go);
        }

        private static void Silo(Ctx ctx, Transform parent, Vector3 basePos, float radius, float height)
        {
            Cylinder(ctx, parent, "Silo", basePos + Vector3.up * (height * 0.5f), radius * 2f, height, R01AssetFactory.Rust);
            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cap.name = "SiloCap";
            cap.transform.SetParent(parent, false);
            cap.transform.position = basePos + Vector3.up * height;
            cap.transform.localScale = new Vector3(radius * 2f, radius * 0.7f, radius * 2f);
            cap.GetComponent<Renderer>().sharedMaterial = R01AssetFactory.MetalDark;
            MarkStatic(cap);
            Cylinder(ctx, parent, "SiloBand", basePos + Vector3.up * (height * 0.45f), radius * 2.05f, 0.5f, R01AssetFactory.MetalDark);
            Cylinder(ctx, parent, "SiloBand2", basePos + Vector3.up * (height * 0.75f), radius * 2.05f, 0.5f, R01AssetFactory.MetalDark);
        }

        private static void Habitat(Ctx ctx, Transform parent, Vector2 pos, float yaw, Material wall)
        {
            float ground = GroundY(ctx, pos.x, pos.y);
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 fwd = rot * Vector3.forward;

            Box(ctx, parent, "HabitatBase", new Vector3(pos.x, ground + 0.2f, pos.y), new Vector3(13f, 0.4f, 8f), R01AssetFactory.ConcreteDark, rot);
            Box(ctx, parent, "HabitatBody", new Vector3(pos.x, ground + 2f, pos.y), new Vector3(12f, 3.2f, 7f), wall, rot);
            Box(ctx, parent, "HabitatRoof", new Vector3(pos.x, ground + 3.7f, pos.y), new Vector3(13.5f, 0.35f, 8.2f), R01AssetFactory.MetalDark, rot);
            Box(ctx, parent, "HabitatDoor", new Vector3(pos.x + fwd.x * 3.52f, ground + 1.1f, pos.y + fwd.z * 3.52f), new Vector3(1.2f, 2.2f, 0.12f), R01AssetFactory.MetalDark, rot);
            Box(ctx, parent, "HabitatWindow", new Vector3(pos.x - fwd.x * 3.52f, ground + 2.2f, pos.y - fwd.z * 3.52f), new Vector3(2.8f, 1.0f, 0.12f), R01AssetFactory.EmissiveWarm, rot);
            Box(ctx, parent, "HabitatAC", new Vector3(pos.x, ground + 4.2f, pos.y), new Vector3(1.4f, 0.8f, 1.2f), R01AssetFactory.Metal, rot);
        }

        private static void AddLampPost(Ctx ctx, Transform parent, Vector3 pos, float height)
        {
            pos.y = GroundY(ctx, pos.x, pos.z);
            Cylinder(ctx, parent, "LampPole", pos + Vector3.up * (height * 0.5f), 0.14f, height, R01AssetFactory.MetalDark);
            Box(ctx, parent, "LampHead", pos + Vector3.up * (height + 0.12f), new Vector3(1.2f, 0.18f, 0.35f), R01AssetFactory.EmissiveWarm);
        }

        private static void AddSignBoard(Ctx ctx, Transform parent, Vector3 pos, float width, float height, Material accent)
        {
            pos.y = GroundY(ctx, pos.x, pos.z);
            Cylinder(ctx, parent, "SignPost", pos + Vector3.up * (height * 0.5f + 0.4f), 0.10f, height + 0.8f, R01AssetFactory.MetalDark);
            Box(ctx, parent, "SignBoard", pos + Vector3.up * (height + 0.6f), new Vector3(width, height, 0.12f), R01AssetFactory.MetalDark);
            Box(ctx, parent, "SignStripe", pos + Vector3.up * (height + 0.6f) + Vector3.forward * 0.08f, new Vector3(width * 0.75f, height * 0.20f, 0.04f), accent);
        }

        private static void FenceLine(Ctx ctx, Transform parent, Vector3 a, Vector3 b, float height)
        {
            a.y = GroundY(ctx, a.x, a.z);
            b.y = GroundY(ctx, b.x, b.z);
            float length = Vector3.Distance(a, b);
            int posts = Mathf.Max(2, Mathf.CeilToInt(length / 4f));
            for (int i = 0; i <= posts; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, (float)i / posts);
                p.y = GroundY(ctx, p.x, p.z);
                Cylinder(ctx, parent, "FencePost", p + Vector3.up * (height * 0.5f), 0.09f, height, R01AssetFactory.MetalDark);
            }
            Vector3 mid = (a + b) * 0.5f;
            Beam(ctx, parent, a + Vector3.up * height * 0.85f, b + Vector3.up * height * 0.85f, 0.045f, R01AssetFactory.MetalDark);
            Beam(ctx, parent, a + Vector3.up * height * 0.45f, b + Vector3.up * height * 0.45f, 0.035f, R01AssetFactory.MetalDark);
        }

        private static void CrateCluster(Ctx ctx, Transform parent, Vector3 pos, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float x = pos.x + Range(ctx, -2.6f, 2.6f);
                float z = pos.z + Range(ctx, -2.6f, 2.6f);
                float s = Range(ctx, 0.6f, 1.1f);
                float y = GroundY(ctx, x, z) + s * 0.5f;
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Crate";
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(x, y, z);
                go.transform.rotation = Quaternion.Euler(0f, Range(ctx, 0f, 360f), 0f);
                go.transform.localScale = new Vector3(s, s, s * 0.9f);
                go.GetComponent<Renderer>().sharedMaterial = i % 3 == 0 ? R01AssetFactory.Rust : R01AssetFactory.Wood;
                MarkStatic(go);
            }
        }

        private static void BarrelCluster(Ctx ctx, Transform parent, Vector3 pos, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float x = pos.x + Range(ctx, -2.2f, 2.2f);
                float z = pos.z + Range(ctx, -2.2f, 2.2f);
                float y = GroundY(ctx, x, z) + 0.55f;
                Cylinder(ctx, parent, "Barrel", new Vector3(x, y, z), 0.9f, 1.1f, i % 2 == 0 ? R01AssetFactory.Rust : R01AssetFactory.Yellow);
            }
        }

        private static void PlaceRock(Ctx ctx, Transform parent, Vector3 pos, float scale, float yaw, float verticalScale = 1f)
        {
            float ground = GroundY(ctx, pos.x, pos.z);
            int variant = ctx.random.Next(0, R01AssetFactory.Rocks.Length);
            GameObject go = new GameObject("Rock");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, ground - 0.15f * scale, pos.z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = new Vector3(scale, scale * verticalScale, scale);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = R01AssetFactory.Rocks[variant];
            go.AddComponent<MeshRenderer>().sharedMaterial = R01AssetFactory.Rock;
            MeshCollider mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = R01AssetFactory.Rocks[variant];
            mc.convex = false;
            MarkStatic(go);
        }

        private static void PlaceContainer(Ctx ctx, Transform parent, Vector3 pos, float yaw, Material mat)
        {
            float ground = GroundY(ctx, pos.x, pos.z);
            GameObject go = new GameObject("Container");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, ground, pos.z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = new Vector3(1f, 1f, 1f);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "ContainerBody";
            body.transform.SetParent(go.transform, false);
            body.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            body.transform.localScale = new Vector3(2.4f, 2.5f, 9.6f);
            body.GetComponent<Renderer>().sharedMaterial = mat;
            MarkStatic(body);

            for (int i = 0; i < 5; i++)
            {
                GameObject rib = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rib.name = "ContainerRib";
                rib.transform.SetParent(go.transform, false);
                rib.transform.localPosition = new Vector3(0f, 1.25f, -4f + i * 2f);
                rib.transform.localScale = new Vector3(2.55f, 2.55f, 0.12f);
                rib.GetComponent<Renderer>().sharedMaterial = R01AssetFactory.MetalDark;
                MarkStatic(rib);
            }
            MarkStatic(go);
        }

        private static void PlacePrefab(Ctx ctx, Transform parent, string path, Vector3 pos, float yaw, float scale)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning("[R01ContentBuilder] Prefab no encontrado: " + path);
                return;
            }

            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = prefab.name;
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, 0f, pos.z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;

            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                float ground = GroundY(ctx, pos.x, pos.z);
                go.transform.position = new Vector3(pos.x, go.transform.position.y + (ground - bounds.min.y), pos.z);
            }

            EnsureCollider(go);
            MarkStatic(go);
        }

        private static void EnsureCollider(GameObject go)
        {
            if (go.GetComponentsInChildren<Collider>(true).Length > 0) return;

            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

            BoxCollider collider = go.AddComponent<BoxCollider>();
            collider.center = go.transform.InverseTransformPoint(bounds.center);
            Vector3 scale = go.transform.lossyScale;
            collider.size = new Vector3(
                bounds.size.x / Mathf.Max(0.001f, scale.x),
                bounds.size.y / Mathf.Max(0.001f, scale.y),
                bounds.size.z / Mathf.Max(0.001f, scale.z));
        }

        private static void MarkStatic(GameObject go)
        {
            GameObjectUtility.SetStaticEditorFlags(go,
                StaticEditorFlags.BatchingStatic |
                StaticEditorFlags.OccluderStatic |
                StaticEditorFlags.OccludeeStatic |
                StaticEditorFlags.ReflectionProbeStatic);
        }

        private static R01TerrainGenerator.RoadSamples FindRoad(Ctx ctx, string id)
        {
            if (ctx.samples == null) return null;
            for (int i = 0; i < ctx.samples.Count; i++)
                if (ctx.samples[i].definition.roadId == id) return ctx.samples[i];
            return null;
        }

        private static float Range(Ctx ctx, float min, float max)
        {
            return min + (float)ctx.random.NextDouble() * (max - min);
        }
    }
}
