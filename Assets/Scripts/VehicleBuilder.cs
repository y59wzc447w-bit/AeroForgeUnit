using System;
using System.Collections.Generic;
using UnityEngine;

namespace AeroForge
{
    [Serializable]
    internal sealed class PartSnapshot
    {
        public PartKind kind;
        public Vector3 position;
        public Vector3 scale;
        public float strength;
        public float area;
        public float mass;
    }

    [Serializable]
    internal sealed class CraftSnapshot
    {
        public List<PartSnapshot> parts = new List<PartSnapshot>();
    }

    public sealed class VehicleBuilder : MonoBehaviour
    {
        private const string SaveKey = "AeroForge_Craft_v1";
        private readonly List<GameObject> partObjects = new List<GameObject>();
        private readonly Vector3[] rotorPositions =
        {
            new Vector3(-1.15f, 0.12f, 1.0f),
            new Vector3( 1.15f, 0.12f, 1.0f),
            new Vector3(-1.15f, 0.12f,-1.0f),
            new Vector3( 1.15f, 0.12f,-1.0f)
        };

        private Transform craftRoot;
        private Rigidbody craftBody;
        private CraftController controller;
        private Material wingMaterial;
        private Material engineMaterial;
        private Material rotorMaterial;
        private Material batteryMaterial;
        private Material detailMaterial;
        private int rotorIndex;
        private int batteryIndex;
        private int engineIndex;
        private int wingBuilds;

        public CraftController Controller => controller;
        public Transform CraftRoot => craftRoot;
        public int PartCount => partObjects.Count;

        public void Initialize()
        {
            CreateMaterials();
            CreateCraftRoot();
        }

        private void CreateMaterials()
        {
            wingMaterial = MakeMaterial(new Color(0.15f, 0.48f, 0.82f));
            engineMaterial = MakeMaterial(new Color(0.83f, 0.25f, 0.12f));
            rotorMaterial = MakeMaterial(new Color(0.18f, 0.2f, 0.23f));
            batteryMaterial = MakeMaterial(new Color(0.22f, 0.68f, 0.36f));
            detailMaterial = MakeMaterial(new Color(0.92f, 0.72f, 0.18f));
        }

        private Material MakeMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material material = new Material(shader);
            material.color = color;
            return material;
        }

        private void CreateCraftRoot()
        {
            GameObject root = new GameObject("PLAYER CRAFT");
            root.transform.position = new Vector3(0f, 2.2f, 0f);
            craftRoot = root.transform;

            craftBody = root.AddComponent<Rigidbody>();
            CapsuleCollider collider = root.AddComponent<CapsuleCollider>();
            collider.direction = 2;
            collider.radius = 0.34f;
            collider.height = 3.1f;
            collider.center = new Vector3(0f, 0f, -0.05f);
            controller = root.AddComponent<CraftController>();

            GameObject fuselage = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fuselage.name = "Fuselage";
            fuselage.transform.SetParent(craftRoot, false);
            fuselage.transform.localScale = new Vector3(0.55f, 0.48f, 2.8f);
            fuselage.GetComponent<Renderer>().sharedMaterial = detailMaterial;
            Destroy(fuselage.GetComponent<Collider>());

            GameObject nose = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            nose.name = "Nose";
            nose.transform.SetParent(craftRoot, false);
            nose.transform.localPosition = new Vector3(0f, 0.02f, 1.28f);
            nose.transform.localScale = new Vector3(0.48f, 0.42f, 0.55f);
            nose.GetComponent<Renderer>().sharedMaterial = wingMaterial;
            Destroy(nose.GetComponent<Collider>());
        }

        public bool AddWingPair()
        {
            if (!CanBuild()) return false;
            wingBuilds++;
            float z = 0.35f - (wingBuilds - 1) * 0.45f;
            CreatePart(PartKind.Wing, new Vector3(-1.0f, 0f, z),
                new Vector3(2.15f, 0.12f, 0.72f), 0f, 1.65f, 1.25f);
            CreatePart(PartKind.Wing, new Vector3(1.0f, 0f, z),
                new Vector3(2.15f, 0.12f, 0.72f), 0f, 1.65f, 1.25f);
            UpdateMass();
            return true;
        }

        public bool AddEngine()
        {
            if (!CanBuild()) return false;
            engineIndex++;
            float x = engineIndex % 2 == 0 ? 0.52f : -0.52f;
            float z = -0.95f - (engineIndex - 1) * 0.35f;
            CreatePart(PartKind.Engine, new Vector3(x, 0.05f, z),
                new Vector3(0.5f, 0.48f, 0.8f), 250f, 0f, 2.2f);
            UpdateMass();
            return true;
        }

        public bool AddRotor()
        {
            if (!CanBuild() || rotorIndex >= rotorPositions.Length) return false;
            Vector3 position = rotorPositions[rotorIndex++];
            CreatePart(PartKind.Rotor, position, new Vector3(0.7f, 0.12f, 0.7f),
                34f, 0f, 0.55f);
            UpdateMass();
            return true;
        }

        public bool AddBattery()
        {
            if (!CanBuild()) return false;
            batteryIndex++;
            float y = -0.34f - (batteryIndex - 1) * 0.22f;
            CreatePart(PartKind.Battery, new Vector3(0f, y, -0.1f),
                new Vector3(0.62f, 0.3f, 0.85f), 0f, 0f, 1.7f);
            UpdateMass();
            return true;
        }

        public bool AddTail()
        {
            if (!CanBuild()) return false;
            CreatePart(PartKind.Tail, new Vector3(0f, 0.24f, -1.55f),
                new Vector3(1.35f, 0.1f, 0.42f), 0f, 0.48f, 0.6f);
            CreatePart(PartKind.Tail, new Vector3(0f, 0.63f, -1.72f),
                new Vector3(0.12f, 0.75f, 0.42f), 0f, 0.2f, 0.35f);
            UpdateMass();
            return true;
        }

        public bool AddCamera()
        {
            if (!CanBuild()) return false;
            CreatePart(PartKind.Camera, new Vector3(0f, 0.33f, 0.82f),
                new Vector3(0.32f, 0.24f, 0.32f), 0f, 0f, 0.25f);
            UpdateMass();
            return true;
        }

        private bool CanBuild()
        {
            return controller != null && !controller.FlightEnabled;
        }

        private void CreatePart(PartKind kind, Vector3 localPosition, Vector3 localScale,
            float strength, float area, float mass)
        {
            PrimitiveType primitive = kind == PartKind.Rotor ? PrimitiveType.Cylinder : PrimitiveType.Cube;
            GameObject part = GameObject.CreatePrimitive(primitive);
            part.name = kind.ToString();
            part.transform.SetParent(craftRoot, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            part.GetComponent<Renderer>().sharedMaterial = MaterialFor(kind);
            CraftPart module = part.AddComponent<CraftPart>();
            module.Kind = kind;
            module.Strength = strength;
            module.SurfaceArea = area;
            module.PartMass = mass;
            module.MaxIntegrity = Mathf.Clamp(70f + mass * 24f, 75f, 155f);
            module.Integrity = module.MaxIntegrity;
            partObjects.Add(part);

            if (kind == PartKind.Rotor)
            {
                GameObject blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
                blade.name = "Rotor Blade";
                blade.transform.SetParent(part.transform, false);
                blade.transform.localPosition = new Vector3(0f, 0.8f, 0f);
                blade.transform.localScale = new Vector3(1.25f, 0.045f, 0.13f);
                blade.GetComponent<Renderer>().sharedMaterial = detailMaterial;
                Destroy(blade.GetComponent<Collider>());
            }
        }

        private Material MaterialFor(PartKind kind)
        {
            switch (kind)
            {
                case PartKind.Wing:
                case PartKind.Tail: return wingMaterial;
                case PartKind.Engine: return engineMaterial;
                case PartKind.Rotor: return rotorMaterial;
                case PartKind.Battery: return batteryMaterial;
                default: return detailMaterial;
            }
        }

        private void UpdateMass()
        {
            if (craftBody == null) return;
            float total = 5f;
            CraftPart[] parts = craftRoot.GetComponentsInChildren<CraftPart>();
            foreach (CraftPart part in parts) total += part.PartMass;
            craftBody.mass = Mathf.Max(5f, total);
        }

        public void ClearParts()
        {
            if (controller != null && controller.FlightEnabled) controller.SetFlightEnabled(false);
            for (int i = partObjects.Count - 1; i >= 0; i--)
            {
                if (partObjects[i] != null)
                {
                    partObjects[i].SetActive(false);
                    Destroy(partObjects[i]);
                }
            }
            partObjects.Clear();
            rotorIndex = batteryIndex = engineIndex = wingBuilds = 0;
            UpdateMass();
        }

        public void SaveDesign()
        {
            CraftSnapshot snapshot = new CraftSnapshot();
            foreach (CraftPart part in craftRoot.GetComponentsInChildren<CraftPart>())
            {
                snapshot.parts.Add(new PartSnapshot
                {
                    kind = part.Kind,
                    position = part.transform.localPosition,
                    scale = part.transform.localScale,
                    strength = part.Strength,
                    area = part.SurfaceArea,
                    mass = part.PartMass
                });
            }
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(snapshot));
            PlayerPrefs.Save();
        }

        public bool LoadDesign()
        {
            if (!PlayerPrefs.HasKey(SaveKey) || controller.FlightEnabled) return false;
            CraftSnapshot snapshot = JsonUtility.FromJson<CraftSnapshot>(PlayerPrefs.GetString(SaveKey));
            if (snapshot == null || snapshot.parts == null) return false;
            ClearParts();
            foreach (PartSnapshot part in snapshot.parts)
            {
                CreatePart(part.kind, part.position, part.scale, part.strength, part.area, part.mass);
                if (part.kind == PartKind.Rotor) rotorIndex++;
                if (part.kind == PartKind.Battery) batteryIndex++;
                if (part.kind == PartKind.Engine) engineIndex++;
                if (part.kind == PartKind.Wing) wingBuilds++;
            }
            rotorIndex = Mathf.Clamp(rotorIndex, 0, rotorPositions.Length);
            UpdateMass();
            return true;
        }

        public void ResetCraft()
        {
            if (controller == null) return;
            controller.ResetCraft(new Vector3(0f, 2.2f, 0f));
        }
    }
}
