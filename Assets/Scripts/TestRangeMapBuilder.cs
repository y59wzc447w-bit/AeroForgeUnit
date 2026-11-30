using UnityEngine;

namespace AeroForge
{
    /// <summary>Procedural flight test maps with collision obstacles and timed checkpoints.</summary>
    public static class TestRangeMapBuilder
    {
        public const int MapCount = 6;

        // Expand every generated test range horizontally while keeping the runway
        // height and the aircraft's origin spawn point unchanged.
        private const float HorizontalMapScale = 3f;
        private static Transform currentMapRoot;

        public static string GetMapName(int map)
        {
            switch (Mathf.Clamp(map, 0, MapCount - 1))
            {
                case 0: return "АЭРОДРОМ";
                case 1: return "ПУСТЫНЯ";
                case 2: return "КАНЬОН";
                case 3: return "ГОРОД";
                case 4: return "ЗАКРЫТАЯ ТРАССА";
                default: return "ЗИМНЯЯ АВИАБАЗА";
            }
        }

        public static string GetMapDescription(int map)
        {
            switch (Mathf.Clamp(map, 0, MapCount - 1))
            {
                case 0: return "Большой аэродром с длинной взлётной полосой, ангарами и учебными воротами";
                case 1: return "Обширный песчаный полигон с трамплинами, башнями и дальними скоростными воротами";
                case 2: return "Протяжённый каньон с высокими каменными стенами и воздушными проходами";
                case 3: return "Большой городской район с протяжёнными улицами, кварталами и препятствиями";
                case 4: return "Длинная загородная трасса: фонари, заборы, дома и большая зона дорожных работ";
                default: return "Заснеженный аэродром, ледяная полоса, ёлки с гирляндами и праздничные контрольные ворота";
            }
        }

        public static int GetCheckpointCount(int map)
        {
            return 5;
        }

        /// <summary>Top of the flat strip where the aircraft is initially parked.</summary>
        public static float GetLandingSurfaceHeight(int map)
        {
            switch (Mathf.Clamp(map, 0, MapCount - 1))
            {
                case 0: return -0.39f; // Airport runway
                case 1: return -0.39f; // Desert test strip
                case 2: return -0.41f; // Canyon floor
                case 3: return -0.43f; // City boulevard
                case 4: return -0.50f; // Closed road
                default: return -0.39f; // Winter runway
            }
        }

        public static void Build(int map)
        {
            int selected = Mathf.Clamp(map, 0, MapCount - 1);

            if (currentMapRoot != null)
                Object.Destroy(currentMapRoot.gameObject);

            GameObject mapRoot = new GameObject("AeroForge Expanded Test Map");
            currentMapRoot = mapRoot.transform;
            currentMapRoot.position = new Vector3(0f, GetLandingSurfaceHeight(selected), 0f);

            switch (selected)
            {
                case 0: BuildAirport(); break;
                case 1: BuildDesert(); break;
                case 2: BuildCanyon(); break;
                case 3: BuildCity(); break;
                case 4: BuildClosedRoad(); break;
                default: BuildWinterAirport(); break;
            }

            // Scale X/Z only: keep gravity, obstacle heights and runway elevation
            // identical, while tripling distances, terrain and obstacle footprints.
            currentMapRoot.localScale = new Vector3(
                HorizontalMapScale, 1f, HorizontalMapScale);
        }

        private static void RegisterMapObject(GameObject mapObject)
        {
            if (mapObject != null && currentMapRoot != null)
                mapObject.transform.SetParent(currentMapRoot, true);
        }

        private static void BuildWinterAirport()
        {
            RenderSettings.ambientLight = new Color(0.58f, 0.66f, 0.78f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.70f, 0.80f, 0.91f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.00022f;

            Material snow = AeroForgeMaterials.Create(new Color(0.86f, 0.92f, 0.98f), 0.03f, 0.82f);
            Material packedSnow = AeroForgeMaterials.Create(new Color(0.63f, 0.73f, 0.84f), 0.08f, 0.62f);
            Material iceRunway = AeroForgeMaterials.Create(new Color(0.24f, 0.34f, 0.45f), 0.28f, 0.78f);
            Material concrete = AeroForgeMaterials.Create(new Color(0.48f, 0.57f, 0.66f), 0.10f, 0.52f);
            Material hangar = AeroForgeMaterials.Create(new Color(0.30f, 0.43f, 0.57f), 0.28f, 0.58f);
            Material roof = AeroForgeMaterials.Create(new Color(0.16f, 0.23f, 0.34f), 0.38f, 0.66f);
            Material pine = AeroForgeMaterials.Create(new Color(0.035f, 0.19f, 0.12f), 0.02f, 0.34f);
            Material bark = AeroForgeMaterials.Create(new Color(0.22f, 0.13f, 0.09f), 0f, 0.22f);
            Material red = AeroForgeMaterials.Create(new Color(0.82f, 0.045f, 0.08f), 0.08f, 0.48f);
            Material gold = AeroForgeMaterials.CreateEmissive(new Color(1f, 0.64f, 0.10f), 2.2f);
            Material green = AeroForgeMaterials.CreateEmissive(new Color(0.12f, 1f, 0.40f), 2.1f);
            Material blue = AeroForgeMaterials.CreateEmissive(new Color(0.12f, 0.60f, 1f), 2.3f);
            Material redLight = AeroForgeMaterials.CreateEmissive(new Color(1f, 0.10f, 0.13f), 2.0f);
            Material whiteLight = AeroForgeMaterials.CreateEmissive(new Color(0.88f, 0.95f, 1f), 2.0f);

            CreateGround(snow, 500f);
            CreateBlock("Frozen Main Runway", new Vector3(0f, -0.43f, 160f),
                new Vector3(14f, 0.08f, 400f), iceRunway);
            CreateBlock("Snow Shoulder West", new Vector3(-9.5f, -0.48f, 160f),
                new Vector3(5f, 0.14f, 400f), packedSnow);
            CreateBlock("Snow Shoulder East", new Vector3(9.5f, -0.48f, 160f),
                new Vector3(5f, 0.14f, 400f), packedSnow);
            CreateBlock("Winter Taxiway", new Vector3(18f, -0.45f, 12f),
                new Vector3(23f, 0.08f, 42f), concrete);

            for (int i = 0; i < 40; i++)
            {
                float z = -32f + i * 10f;
                CreateBlock("Icy Runway Centre Mark", new Vector3(0f, -0.375f, z),
                    new Vector3(0.24f, 0.02f, 4f), snow);
                CreateLight(new Vector3(-7.3f, -0.25f, z), i % 2 == 0 ? blue : whiteLight);
                CreateLight(new Vector3(7.3f, -0.25f, z), i % 2 == 0 ? whiteLight : blue);
                if (i % 4 == 0)
                {
                    CreateLight(new Vector3(-10.8f, -0.25f, z), redLight);
                    CreateLight(new Vector3(10.8f, -0.25f, z), green);
                }
            }

            CreateBlock("Winter Hangar West", new Vector3(-25f, 4f, 15f),
                new Vector3(17f, 8f, 21f), hangar);
            CreateBlock("Winter Hangar West Snow Roof", new Vector3(-25f, 8.18f, 15f),
                new Vector3(18f, 0.35f, 22f), snow);
            CreateBlock("Winter Hangar East", new Vector3(27f, 3.5f, 21f),
                new Vector3(19f, 7f, 18f), roof);
            CreateBlock("Winter Hangar East Snow Roof", new Vector3(27f, 7.18f, 21f),
                new Vector3(20f, 0.32f, 19f), snow);
            CreateBlock("Holiday Apron", new Vector3(0f, -0.50f, 15f),
                new Vector3(58f, 0.08f, 30f), packedSnow);

            for (int i = 0; i < 3; i++)
            {
                float z = -12f + i * 34f;
                CreateWinterTree(new Vector3(-44f - (i % 2) * 9f, -0.58f, z),
                    bark, pine, snow, red, gold, green, blue);
                CreateWinterTree(new Vector3(44f + (i % 3) * 7f, -0.58f, z + 12f),
                    bark, pine, snow, red, gold, green, blue);
            }
            CreateWinterTree(new Vector3(-29f, -0.56f, -8f),
                bark, pine, snow, red, gold, green, blue);
            CreateWinterTree(new Vector3(31f, -0.56f, -4f),
                bark, pine, snow, red, gold, green, blue);

            CreateBlock("Holiday Gift Red", new Vector3(-17f, 0.30f, -3f),
                new Vector3(1.0f, 0.62f, 0.85f), red);
            CreateBlock("Holiday Gift Gold", new Vector3(-15.7f, 0.22f, -2.7f),
                new Vector3(0.72f, 0.45f, 0.68f), gold);
            for (int i = 0; i < 16; i++)
            {
                float x = -34f + i * 4.2f;
                Material bulb = i % 3 == 0 ? redLight : (i % 3 == 1 ? green : blue);
                GameObject lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                lamp.name = "Holiday String Light";
                lamp.transform.position = new Vector3(x, 6.4f, 4.5f);
                lamp.transform.localScale = Vector3.one * 0.28f;
                Renderer lampRenderer = lamp.GetComponent<Renderer>();
                if (lampRenderer != null) lampRenderer.sharedMaterial = bulb;
                Collider lampCollider = lamp.GetComponent<Collider>();
                if (lampCollider != null) Object.Destroy(lampCollider);
                RegisterMapObject(lamp);
            }

            CreateGate(new Vector3(0f, 0f, 5f), 1, 15f, 8f, blue);
            CreateGate(new Vector3(0f, 0f, 52f), 2, 15f, 8f, green);
            CreateGate(new Vector3(0f, 0f, 108f), 3, 17f, 9f, redLight);
            CreateGate(new Vector3(0f, 0f, 178f), 4, 17f, 9f, blue);
            CreateGate(new Vector3(0f, 0f, 258f), 5, 19f, 10f, gold);
        }

        private static void CreateWinterTree(Vector3 basePosition, Material bark,
            Material pine, Material snow, Material red, Material gold,
            Material greenLight, Material blueLight)
        {
            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Winter Pine Trunk";
            trunk.transform.position = basePosition + Vector3.up * 1.15f;
            trunk.transform.localScale = new Vector3(0.34f, 1.15f, 0.34f);
            trunk.GetComponent<Renderer>().sharedMaterial = bark;
            RegisterMapObject(trunk);

            float[] radii = { 1.35f, 1.02f, 0.69f };
            float[] heights = { 1.25f, 1.15f, 1.0f };
            float[] centres = { 1.20f, 2.15f, 3.02f };
            for (int tier = 0; tier < radii.Length; tier++)
            {
                GameObject foliage = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                foliage.name = "Snowy Pine Tier";
                foliage.transform.position = basePosition + Vector3.up * centres[tier];
                foliage.transform.localScale = new Vector3(radii[tier], heights[tier] * 0.5f, radii[tier]);
                foliage.GetComponent<Renderer>().sharedMaterial = pine;
                Collider foliageCollider = foliage.GetComponent<Collider>();
                if (foliageCollider != null) Object.Destroy(foliageCollider);
                RegisterMapObject(foliage);

                GameObject snowCap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                snowCap.name = "Pine Snow Cap";
                snowCap.transform.position = basePosition +
                    Vector3.up * (centres[tier] + heights[tier] * 0.38f);
                snowCap.transform.localScale = new Vector3(radii[tier] * 1.15f, 0.17f, radii[tier] * 1.15f);
                snowCap.GetComponent<Renderer>().sharedMaterial = snow;
                Collider snowCollider = snowCap.GetComponent<Collider>();
                if (snowCollider != null) Object.Destroy(snowCollider);
                RegisterMapObject(snowCap);
            }

            Material[] bulbs = { red, gold, greenLight, blueLight };
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * 0.75f;
                float y = 0.95f + (i % 4) * 0.62f;
                float radius = 0.72f + (i % 3) * 0.20f;
                GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bulb.name = "Pine Ornament";
                bulb.transform.position = basePosition +
                    new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
                bulb.transform.localScale = Vector3.one * 0.17f;
                bulb.GetComponent<Renderer>().sharedMaterial = bulbs[i % bulbs.Length];
                Collider bulbCollider = bulb.GetComponent<Collider>();
                if (bulbCollider != null) Object.Destroy(bulbCollider);
                RegisterMapObject(bulb);
            }

            GameObject star = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            star.name = "Pine Topper Star";
            star.transform.position = basePosition + Vector3.up * 4.05f;
            star.transform.localScale = Vector3.one * 0.38f;
            star.GetComponent<Renderer>().sharedMaterial = gold;
            Collider starCollider = star.GetComponent<Collider>();
            if (starCollider != null) Object.Destroy(starCollider);
            RegisterMapObject(star);
        }

        private static void BuildClosedRoad()
        {
            Material grass = AeroForgeMaterials.CreateGrass(new Vector2(90f, 90f));
            Material asphalt = AeroForgeMaterials.CreateAsphalt(new Vector2(8f, 120f));
            Material sidewalk = AeroForgeMaterials.Create(new Color(0.43f, 0.46f, 0.48f), 0.02f, 0.25f);
            Material curb = AeroForgeMaterials.Create(new Color(0.72f, 0.74f, 0.75f), 0.02f, 0.32f);
            Material white = AeroForgeMaterials.Create(new Color(0.92f, 0.94f, 0.93f), 0.04f, 0.38f);
            Material fenceMetal = AeroForgeMaterials.Create(new Color(0.42f, 0.49f, 0.53f), 0.72f, 0.54f);
            Material lampMetal = AeroForgeMaterials.Create(new Color(0.19f, 0.23f, 0.27f), 0.78f, 0.6f);
            Material lampGlow = AeroForgeMaterials.CreateEmissive(new Color(0.92f, 0.94f, 1f), 1.6f);
            Material blueBarrier = AeroForgeMaterials.Create(new Color(0.035f, 0.25f, 0.82f), 0.08f, 0.42f);
            Material barrierWhite = AeroForgeMaterials.Create(new Color(0.9f, 0.93f, 0.94f), 0.04f, 0.32f);
            Material coneOrange = AeroForgeMaterials.Create(new Color(1f, 0.25f, 0.035f), 0.02f, 0.28f);
            Material houseWall = AeroForgeMaterials.Create(new Color(0.66f, 0.62f, 0.52f), 0.02f, 0.38f);
            Material houseWallCool = AeroForgeMaterials.Create(new Color(0.48f, 0.57f, 0.61f), 0.04f, 0.38f);
            Material roof = AeroForgeMaterials.Create(new Color(0.22f, 0.25f, 0.29f), 0.08f, 0.42f);
            Material window = AeroForgeMaterials.Create(new Color(0.12f, 0.24f, 0.31f), 0.55f, 0.72f);
            Material treeTrunk = AeroForgeMaterials.Create(new Color(0.27f, 0.17f, 0.1f), 0f, 0.18f);
            Material treeLeaves = AeroForgeMaterials.Create(new Color(0.15f, 0.35f, 0.16f), 0f, 0.22f);
            Material roadSign = AeroForgeMaterials.Create(new Color(1f, 0.45f, 0.03f), 0.02f, 0.25f);

            GameObject terrain = GameObject.CreatePrimitive(PrimitiveType.Plane);
            terrain.name = "Closed Road Green Verge";
            terrain.transform.position = new Vector3(0f, -0.78f, 108f);
            terrain.transform.localScale = new Vector3(82f, 1f, 140f);
            terrain.GetComponent<Renderer>().sharedMaterial = grass;
            RegisterMapObject(terrain);

            CreateBlock("Closed Road Asphalt", new Vector3(0f, -0.59f, 108f),
                new Vector3(18f, 0.18f, 252f), asphalt);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 9.18f;
                CreateBlock("Raised Concrete Curb", new Vector3(x, -0.37f, 108f),
                    new Vector3(0.24f, 0.22f, 252f), curb);
                float sidewalkX = side * 10.85f;
                for (int i = 0; i < 42; i++)
                {
                    float z = -14f + i * 6f;
                    CreateBlock("Paved Sidewalk Slab", new Vector3(sidewalkX, -0.49f, z),
                        new Vector3(3.05f, 0.13f, 5.86f), i % 2 == 0 ? sidewalk : curb);
                }
                CreateBlock("Road Edge Marking", new Vector3(side * 8.38f, -0.478f, 108f),
                    new Vector3(0.18f, 0.025f, 246f), white);
            }

            for (int i = 0; i < 31; i++)
            {
                float z = -5f + i * 8f;
                CreateBlock("Dashed Centre Line", new Vector3(0f, -0.477f, z),
                    new Vector3(0.17f, 0.026f, 4.1f), white);
            }
            for (int i = 0; i < 7; i++)
            {
                float z = 143f + i * 3f;
                CreateBlock("Roadwork Diagonal Paint", new Vector3(-3.4f + i * 0.95f, -0.474f, z),
                    new Vector3(0.16f, 0.024f, 2.2f), white,
                    Quaternion.Euler(0f, 27f, 0f));
            }

            // Chain-link perimeter: steel posts, horizontal wires and vertical mesh.
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 17.2f;
                for (int panel = 0; panel < 31; panel++)
                {
                    float z = -8f + panel * 8f;
                    CreateBlock("Chain Fence Post", new Vector3(x, 1.1f, z),
                        new Vector3(0.11f, 2.2f, 0.11f), fenceMetal);
                    for (int row = 0; row < 4; row++)
                    {
                        CreateBlock("Chain Fence Horizontal Wire",
                            new Vector3(x, 0.28f + row * 0.58f, z + 4f),
                            new Vector3(0.035f, 0.035f, 7.95f), fenceMetal);
                    }
                    for (int wire = 1; wire <= 3; wire++)
                    {
                        CreateBlock("Chain Fence Mesh Wire",
                            new Vector3(x, 0.8f, z + wire * 2f),
                            new Vector3(0.025f, 1.35f, 0.025f), fenceMetal);
                    }
                }
                CreateBlock("Chain Fence End Post", new Vector3(x, 1.1f, 240f),
                    new Vector3(0.11f, 2.2f, 0.11f), fenceMetal);
            }

            for (int i = 0; i < 10; i++)
            {
                float z = 4f + i * 24f;
                CreateStreetLamp(new Vector3(-10f, -0.36f, z), -1, lampMetal, lampGlow);
                CreateStreetLamp(new Vector3(10f, -0.36f, z + 10f), 1, lampMetal, lampGlow);
            }

            CreateRoadHouse(new Vector3(23f, -0.48f, 26f), houseWall, roof, window);
            CreateRoadHouse(new Vector3(26f, -0.48f, 79f), houseWallCool, roof, window);
            CreateRoadHouse(new Vector3(23f, -0.48f, 135f), houseWall, roof, window);
            CreateRoadHouse(new Vector3(28f, -0.48f, 197f), houseWallCool, roof, window);
            CreateBlock("Garden Shed", new Vector3(-24f, 1.2f, 82f),
                new Vector3(5.5f, 2.4f, 6f), houseWallCool);
            CreateBlock("Garden Shed Roof", new Vector3(-24f, 2.55f, 82f),
                new Vector3(6.1f, 0.3f, 6.5f), roof);

            for (int i = 0; i < 20; i++)
            {
                float z = 3f + i * 11.5f;
                CreateRoadTree(new Vector3(-23f - (i % 3) * 2f, -0.55f, z), treeTrunk, treeLeaves);
                if (i % 2 == 0)
                    CreateRoadTree(new Vector3(32f + (i % 3) * 1.5f, -0.55f, z + 5f),
                        treeTrunk, treeLeaves);
            }

            Vector3[] conePositions =
            {
                new Vector3(-5.4f, -0.48f, 151f),
                new Vector3(-2.7f, -0.48f, 158f),
                new Vector3(0.2f, -0.48f, 165f),
                new Vector3(3.1f, -0.48f, 172f),
                new Vector3(5.4f, -0.48f, 179f),
                new Vector3(-5.5f, -0.48f, 188f)
            };
            foreach (Vector3 cone in conePositions)
                CreateRoadCone(cone, coneOrange, barrierWhite);

            // Blue water-filled barriers partly close the right side, leaving a left lane route.
            for (int i = 0; i < 5; i++)
            {
                Vector3 position = new Vector3(3.2f + i * 1.35f, -0.05f, 190f + (i % 2) * 1.8f);
                CreateWaterBarrier(position, blueBarrier, barrierWhite);
            }
            for (int i = 0; i < 3; i++)
            {
                Vector3 position = new Vector3(7.5f + i * 1.15f, -0.05f, 203f);
                CreateWaterBarrier(position, blueBarrier, barrierWhite);
            }

            CreateRoadWarningSign(new Vector3(-8.1f, -0.35f, 145f), roadSign, white, lampMetal);
            CreateRoadWarningSign(new Vector3(8.2f, -0.35f, 151f), roadSign, white, lampMetal);
            CreateBlock("Work Zone Caution Base", new Vector3(-1.9f, 0.18f, 210f),
                new Vector3(5.2f, 0.3f, 0.45f), lampMetal);
            for (int i = 0; i < 6; i++)
            {
                CreateBlock("Work Zone Caution Stripe",
                    new Vector3(-4.05f + i * 0.86f, 0.43f, 210f),
                    new Vector3(0.42f, 0.2f, 0.12f), roadSign,
                    Quaternion.Euler(0f, 0f, -25f));
            }

            CreateRoadCheckpoint(1, 23f);
            CreateRoadCheckpoint(2, 67f);
            CreateRoadCheckpoint(3, 112f);
            CreateRoadCheckpoint(4, 151f);
            CreateRoadCheckpoint(5, 194f);
        }

        private static void CreateStreetLamp(Vector3 basePosition, int armDirection,
            Material poleMaterial, Material lightMaterial)
        {
            GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "Roadside Street Lamp Pole";
            pole.transform.position = basePosition + new Vector3(0f, 2.15f, 0f);
            pole.transform.localScale = new Vector3(0.13f, 2.15f, 0.13f);
            pole.GetComponent<Renderer>().sharedMaterial = poleMaterial;
            RegisterMapObject(pole);
            CreateBlock("Street Lamp Arm",
                basePosition + new Vector3(armDirection * 0.48f, 4.12f, 0f),
                new Vector3(1.05f, 0.09f, 0.12f), poleMaterial,
                Quaternion.Euler(0f, 0f, -armDirection * 8f));
            CreateBlock("Street Lamp Head",
                basePosition + new Vector3(armDirection * 0.95f, 4.02f, 0f),
                new Vector3(0.42f, 0.12f, 0.26f), lightMaterial);
        }

        private static void CreateRoadHouse(Vector3 basePosition, Material wall,
            Material roofMaterial, Material windowMaterial)
        {
            CreateBlock("Roadside House", basePosition + new Vector3(0f, 2.05f, 0f),
                new Vector3(9f, 4.1f, 10.5f), wall);
            CreateBlock("House Roof Left", basePosition + new Vector3(-2.2f, 4.55f, 0f),
                new Vector3(5.1f, 0.42f, 11.1f), roofMaterial, Quaternion.Euler(0f, 0f, -28f));
            CreateBlock("House Roof Right", basePosition + new Vector3(2.2f, 4.55f, 0f),
                new Vector3(5.1f, 0.42f, 11.1f), roofMaterial, Quaternion.Euler(0f, 0f, 28f));
            for (int side = -1; side <= 1; side += 2)
            {
                CreateBlock("House Window", basePosition + new Vector3(side * 2.35f, 2.55f, -5.28f),
                    new Vector3(1.55f, 1.25f, 0.08f), windowMaterial);
                CreateBlock("House Window", basePosition + new Vector3(side * 2.35f, 2.55f, 5.28f),
                    new Vector3(1.55f, 1.25f, 0.08f), windowMaterial);
            }
            CreateBlock("House Door", basePosition + new Vector3(0f, 1.25f, -5.3f),
                new Vector3(1.05f, 2.5f, 0.1f), roofMaterial);
        }

        private static void CreateRoadTree(Vector3 basePosition, Material trunkMaterial,
            Material leavesMaterial)
        {
            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Roadside Tree Trunk";
            trunk.transform.position = basePosition + new Vector3(0f, 1.65f, 0f);
            trunk.transform.localScale = new Vector3(0.42f, 1.65f, 0.42f);
            trunk.GetComponent<Renderer>().sharedMaterial = trunkMaterial;
            RegisterMapObject(trunk);
            GameObject crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            crown.name = "Roadside Tree Crown";
            crown.transform.position = basePosition + new Vector3(0f, 4f, 0f);
            crown.transform.localScale = new Vector3(3.3f, 3.8f, 3.2f);
            crown.GetComponent<Renderer>().sharedMaterial = leavesMaterial;
            RegisterMapObject(crown);
        }

        private static void CreateRoadCone(Vector3 basePosition, Material orange, Material white)
        {
            GameObject coneBase = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            coneBase.name = "Roadwork Cone Base";
            coneBase.transform.position = basePosition + new Vector3(0f, 0.07f, 0f);
            coneBase.transform.localScale = new Vector3(0.72f, 0.07f, 0.72f);
            coneBase.GetComponent<Renderer>().sharedMaterial = orange;
            RegisterMapObject(coneBase);
            GameObject cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cone.name = "Orange Traffic Cone";
            cone.transform.position = basePosition + new Vector3(0f, 0.48f, 0f);
            cone.transform.localScale = new Vector3(0.2f, 0.4f, 0.2f);
            cone.GetComponent<Renderer>().sharedMaterial = orange;
            RegisterMapObject(cone);
            GameObject band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            band.name = "Traffic Cone Reflective Band";
            band.transform.position = basePosition + new Vector3(0f, 0.53f, 0f);
            band.transform.localScale = new Vector3(0.205f, 0.075f, 0.205f);
            band.GetComponent<Renderer>().sharedMaterial = white;
            RegisterMapObject(band);
        }

        private static void CreateWaterBarrier(Vector3 position, Material blue, Material white)
        {
            CreateBlock("Blue Water Filled Road Barrier", position + new Vector3(0f, 0.52f, 0f),
                new Vector3(2.25f, 1.05f, 0.88f), blue);
            CreateBlock("Barrier Reflective White Stripe", position + new Vector3(0f, 0.85f, -0.45f),
                new Vector3(1.35f, 0.22f, 0.035f), white);
        }

        private static void CreateRoadWarningSign(Vector3 basePosition, Material orange,
            Material white, Material postMaterial)
        {
            CreateBlock("Roadworks Sign Post", basePosition + new Vector3(0f, 1.05f, 0f),
                new Vector3(0.09f, 2.1f, 0.09f), postMaterial);
            CreateBlock("Orange Roadworks Warning Sign", basePosition + new Vector3(0f, 2f, 0f),
                new Vector3(0.95f, 0.8f, 0.14f), orange, Quaternion.Euler(0f, 0f, 45f));
            CreateBlock("Roadworks Sign Reflective Stripe",
                basePosition + new Vector3(0f, 2f, -0.085f),
                new Vector3(0.82f, 0.12f, 0.03f), white, Quaternion.Euler(0f, 0f, 45f));
        }

        private static void CreateRoadCheckpoint(int checkpointId, float z)
        {
            GameObject trigger = new GameObject("Road Checkpoint " + checkpointId);
            trigger.transform.position = new Vector3(0f, 3.8f, z);
            BoxCollider collider = trigger.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.size = new Vector3(17f, 8f, 2.5f);
            TestRangeCheckpoint checkpoint = trigger.AddComponent<TestRangeCheckpoint>();
            checkpoint.Initialize(checkpointId);
            RegisterMapObject(trigger);
        }

        private static void BuildAirport()
        {
            Material grass = AeroForgeMaterials.CreateGrass(new Vector2(90f, 90f));
            Material asphalt = AeroForgeMaterials.CreateAsphalt(new Vector2(12f, 120f));
            Material concrete = AeroForgeMaterials.Create(new Color(0.42f, 0.46f, 0.49f), 0.08f, 0.28f);
            Material white = AeroForgeMaterials.Create(Color.white);
            Material blue = AeroForgeMaterials.Create(new Color(0.12f, 0.44f, 0.75f));
            Material light = AeroForgeMaterials.CreateEmissive(new Color(0.22f, 0.72f, 1f), 2f);

            // The plane root is tripled horizontally with the rest of the map.
            // A 1.2 km runway and 4.5 km ground footprint keep high-speed rollouts
            // and missed takeoffs inside the collision world instead of dropping
            // the aircraft through the edge of the procedural plane.
            CreateGround(grass, 500f);
            CreateBlock("Main Runway", new Vector3(0f, -0.43f, 160f),
                new Vector3(14f, 0.08f, 400f), asphalt);
            CreateBlock("Taxiway", new Vector3(16f, -0.45f, 12f),
                new Vector3(18f, 0.07f, 34f), concrete);

            for (int i = 0; i < 40; i++)
            {
                float z = -32f + i * 10f;
                CreateBlock("Runway Mark", new Vector3(0f, -0.375f, z),
                    new Vector3(0.24f, 0.02f, 4f), white);
                CreateLight(new Vector3(-6.3f, -0.28f, z), light);
                CreateLight(new Vector3(6.3f, -0.28f, z), light);
            }

            CreateBlock("West Hangar", new Vector3(-23f, 4f, 12f),
                new Vector3(15f, 8f, 18f), blue);
            CreateBlock("East Hangar", new Vector3(25f, 3.5f, 16f),
                new Vector3(18f, 7f, 16f), concrete);
            CreateGate(new Vector3(0f, 0f, 5f), 1, 13f, 7f, light);
            CreateGate(new Vector3(0f, 0f, 25f), 2, 13f, 7f, light);
            CreateGate(new Vector3(0f, 0f, 45f), 3, 13f, 7f, light);
            CreateGate(new Vector3(0f, 0f, 68f), 4, 13f, 7f, light);
            CreateGate(new Vector3(0f, 0f, 92f), 5, 13f, 7f, light);
        }

        private static void BuildDesert()
        {
            Material sand = AeroForgeMaterials.Create(new Color(0.58f, 0.43f, 0.25f), 0f, 0.18f);
            Material rock = AeroForgeMaterials.Create(new Color(0.28f, 0.23f, 0.19f), 0.04f, 0.22f);
            Material metal = AeroForgeMaterials.Create(new Color(0.24f, 0.31f, 0.36f), 0.62f, 0.46f);
            Material amber = AeroForgeMaterials.CreateEmissive(new Color(1f, 0.55f, 0.12f), 2.2f);

            CreateGround(sand, 65f);
            CreateBlock("Desert Test Strip", new Vector3(0f, -0.43f, 38f),
                new Vector3(15f, 0.08f, 150f), rock);
            CreateBlock("Takeoff Ramp", new Vector3(0f, 0.95f, 17f),
                new Vector3(15f, 1.8f, 14f), metal, Quaternion.Euler(-9f, 0f, 0f));
            CreateBlock("West Dune", new Vector3(-24f, 3f, 38f),
                new Vector3(18f, 6f, 34f), rock);
            CreateBlock("East Dune", new Vector3(24f, 2.4f, 61f),
                new Vector3(22f, 4.8f, 28f), rock);
            CreateBlock("Impact Wall", new Vector3(0f, 6f, 112f),
                new Vector3(32f, 12f, 1.8f), metal);
            CreateGate(new Vector3(0f, 0f, 6f), 1, 15f, 8f, amber);
            CreateGate(new Vector3(0f, 0f, 31f), 2, 17f, 8f, amber);
            CreateGate(new Vector3(-7f, 0f, 53f), 3, 14f, 8f, amber);
            CreateGate(new Vector3(7f, 0f, 77f), 4, 14f, 8f, amber);
            CreateGate(new Vector3(0f, 0f, 98f), 5, 20f, 10f, amber);
        }

        private static void BuildCanyon()
        {
            Material rock = AeroForgeMaterials.Create(new Color(0.34f, 0.29f, 0.26f), 0.02f, 0.24f);
            Material path = AeroForgeMaterials.CreateAsphalt(new Vector2(5f, 85f));
            Material cyan = AeroForgeMaterials.CreateEmissive(new Color(0.1f, 0.85f, 1f), 2.8f);

            CreateGround(rock, 62f);
            CreateBlock("Canyon Floor", new Vector3(0f, -0.52f, 42f),
                new Vector3(19f, 0.22f, 150f), path);

            for (int i = 0; i < 9; i++)
            {
                float z = -8f + i * 16f;
                float height = 22f + (i % 3) * 7f;
                CreateBlock("West Canyon Wall", new Vector3(-24f, height * 0.5f, z),
                    new Vector3(12f, height, 18f), rock, Quaternion.Euler(0f, (i % 2 == 0 ? 5f : -5f), 0f));
                CreateBlock("East Canyon Wall", new Vector3(24f, height * 0.5f, z + 4f),
                    new Vector3(12f, height + 4f, 18f), rock, Quaternion.Euler(0f, (i % 2 == 0 ? -5f : 5f), 0f));
            }

            CreateGate(new Vector3(0f, 0f, 4f), 1, 15f, 10f, cyan);
            CreateGate(new Vector3(-3f, 0f, 28f), 2, 13f, 9f, cyan);
            CreateGate(new Vector3(3f, 0f, 52f), 3, 13f, 9f, cyan);
            CreateGate(new Vector3(-2f, 0f, 77f), 4, 14f, 10f, cyan);
            CreateGate(new Vector3(0f, 0f, 102f), 5, 16f, 11f, cyan);
        }

        private static void BuildCity()
        {
            Material ground = AeroForgeMaterials.Create(new Color(0.28f, 0.31f, 0.33f), 0.08f, 0.24f);
            Material road = AeroForgeMaterials.CreateAsphalt(new Vector2(8f, 100f));
            Material buildingA = AeroForgeMaterials.Create(new Color(0.34f, 0.4f, 0.49f), 0.12f, 0.42f);
            Material buildingB = AeroForgeMaterials.Create(new Color(0.53f, 0.41f, 0.3f), 0.05f, 0.3f);
            Material signal = AeroForgeMaterials.CreateEmissive(new Color(0.95f, 0.3f, 0.12f), 2.5f);

            CreateGround(ground, 55f);
            CreateBlock("City Boulevard", new Vector3(0f, -0.47f, 42f),
                new Vector3(14f, 0.08f, 140f), road);
            CreateBlock("Cross Street", new Vector3(0f, -0.46f, 50f),
                new Vector3(110f, 0.06f, 10f), road);

            for (int i = 0; i < 8; i++)
            {
                float z = 5f + i * 15f;
                float heightA = 10f + (i % 4) * 5f;
                float heightB = 12f + ((i + 2) % 4) * 4f;
                CreateBlock("City Block West", new Vector3(-23f, heightA * 0.5f, z),
                    new Vector3(19f, heightA, 13f), (i % 2 == 0) ? buildingA : buildingB);
                CreateBlock("City Block East", new Vector3(23f, heightB * 0.5f, z + 6f),
                    new Vector3(19f, heightB, 13f), (i % 2 == 0) ? buildingB : buildingA);
            }

            CreateGate(new Vector3(0f, 0f, 4f), 1, 13f, 8f, signal);
            CreateGate(new Vector3(0f, 0f, 26f), 2, 12f, 8f, signal);
            CreateGate(new Vector3(-2f, 0f, 48f), 3, 12f, 8f, signal);
            CreateGate(new Vector3(2f, 0f, 73f), 4, 12f, 8f, signal);
            CreateGate(new Vector3(0f, 0f, 99f), 5, 14f, 9f, signal);
        }

        private static void CreateGround(Material material, float halfExtent)
        {
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Test Range Ground";
            ground.transform.position = new Vector3(0f, -0.62f, 35f);
            ground.transform.localScale = new Vector3(halfExtent * 0.2f, 1f, halfExtent * 0.3f);
            ground.GetComponent<Renderer>().sharedMaterial = material;
            RegisterMapObject(ground);
        }

        private static void CreateBlock(string name, Vector3 position, Vector3 scale,
            Material material, Quaternion rotation = default(Quaternion))
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.position = position;
            block.transform.localScale = scale;
            if (rotation != default(Quaternion))
                block.transform.rotation = rotation;
            Renderer renderer = block.GetComponent<Renderer>();
            if (renderer != null && material != null)
                renderer.sharedMaterial = material;
            RegisterMapObject(block);
        }

        private static void CreateLight(Vector3 position, Material material)
        {
            GameObject light = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            light.name = "Runway Edge Light";
            light.transform.position = position;
            light.transform.localScale = Vector3.one * 0.16f;
            light.GetComponent<Renderer>().sharedMaterial = material;
            Collider collider = light.GetComponent<Collider>();
            if (collider != null) Object.Destroy(collider);
            RegisterMapObject(light);
        }

        private static void CreateGate(Vector3 position, int checkpointId,
            float width, float height, Material material)
        {
            float postWidth = 0.42f;
            CreateBlock("Checkpoint Left Post",
                position + new Vector3(-width * 0.5f, height * 0.5f, 0f),
                new Vector3(postWidth, height, postWidth), material);
            CreateBlock("Checkpoint Right Post",
                position + new Vector3(width * 0.5f, height * 0.5f, 0f),
                new Vector3(postWidth, height, postWidth), material);
            CreateBlock("Checkpoint Top Bar",
                position + new Vector3(0f, height, 0f),
                new Vector3(width + postWidth, postWidth, postWidth), material);

            GameObject trigger = new GameObject("Checkpoint Trigger " + checkpointId);
            trigger.transform.position = position + new Vector3(0f, height * 0.5f, 0f);
            BoxCollider collider = trigger.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.size = new Vector3(width, height, 2f);
            TestRangeCheckpoint checkpoint = trigger.AddComponent<TestRangeCheckpoint>();
            checkpoint.Initialize(checkpointId);
            RegisterMapObject(trigger);
        }
    }
}