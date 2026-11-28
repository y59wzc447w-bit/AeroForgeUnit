using UnityEngine;

namespace AeroForge
{
    /// <summary>Procedural flight test maps with collision obstacles and timed checkpoints.</summary>
    public static class TestRangeMapBuilder
    {
        public const int MapCount = 4;

        public static string GetMapName(int map)
        {
            switch (Mathf.Clamp(map, 0, MapCount - 1))
            {
                case 0: return "АЭРОДРОМ";
                case 1: return "ПУСТЫНЯ";
                case 2: return "КАНЬОН";
                default: return "ГОРОД";
            }
        }

        public static string GetMapDescription(int map)
        {
            switch (Mathf.Clamp(map, 0, MapCount - 1))
            {
                case 0: return "Классическая взлётная полоса, ангары и учебные ворота";
                case 1: return "Песчаный полигон с трамплинами, башнями и скоростными воротами";
                case 2: return "Узкий каньон с каменными стенами и точными воздушными проходами";
                default: return "Городской маршрут между зданиями, дорогами и препятствиями";
            }
        }

        public static int GetCheckpointCount(int map)
        {
            return 5;
        }

        public static void Build(int map)
        {
            int selected = Mathf.Clamp(map, 0, MapCount - 1);
            switch (selected)
            {
                case 0: BuildAirport(); break;
                case 1: BuildDesert(); break;
                case 2: BuildCanyon(); break;
                default: BuildCity(); break;
            }
        }

        private static void BuildAirport()
        {
            Material grass = AeroForgeMaterials.CreateGrass(new Vector2(90f, 90f));
            Material asphalt = AeroForgeMaterials.CreateAsphalt(new Vector2(12f, 120f));
            Material concrete = AeroForgeMaterials.Create(new Color(0.42f, 0.46f, 0.49f), 0.08f, 0.28f);
            Material white = AeroForgeMaterials.Create(Color.white);
            Material blue = AeroForgeMaterials.Create(new Color(0.12f, 0.44f, 0.75f));
            Material light = AeroForgeMaterials.CreateEmissive(new Color(0.22f, 0.72f, 1f), 2f);

            CreateGround(grass, 60f);
            CreateBlock("Main Runway", new Vector3(0f, -0.43f, 35f),
                new Vector3(12f, 0.08f, 150f), asphalt);
            CreateBlock("Taxiway", new Vector3(16f, -0.45f, 12f),
                new Vector3(18f, 0.07f, 34f), concrete);

            for (int i = 0; i < 21; i++)
            {
                float z = -32f + i * 6.4f;
                CreateBlock("Runway Mark", new Vector3(0f, -0.375f, z),
                    new Vector3(0.24f, 0.02f, 3f), white);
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
        }
    }
}