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
        public Vector3 rotation;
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
        private Transform modulesRoot;
        private Rigidbody craftBody;
        private CraftController controller;
        private Material fuselageMaterial;
        private Material wingMaterial;
        private Material engineMaterial;
        private Material rotorMaterial;
        private Material batteryMaterial;
        private Material detailMaterial;
        private Material glassMaterial;
        private Material rubberMaterial;
        private Material navRedMaterial;
        private Material navGreenMaterial;
        private Material whiteLightMaterial;
        private Material superEngineMaterial;
        private Material hyperEngineMaterial;
        private Material titanWingMaterial;
        private Material superRotorMaterial;
        private int rotorIndex;
        private int batteryIndex;
        private int engineIndex;
        private int wingBuilds;
        private CraftPart selectedPart;
        private float landingSurfaceHeight = -0.39f;

        public AircraftLandingGear LandingGear =>
            craftRoot != null ? craftRoot.GetComponent<AircraftLandingGear>() : null;

        public CraftController Controller => controller;
        public CraftPart SelectedPart => selectedPart;
        public string SelectedPartName => selectedPart == null ? "НЕТ ВЫБОРА" : selectedPart.name;
        public float EstimatedTotalMass
        {
            get
            {
                float mass = 5f;
                foreach (GameObject item in partObjects)
                {
                    if (item == null) continue;
                    CraftPart part = item.GetComponent<CraftPart>();
                    if (part != null && !part.IsDetached) mass += part.PartMass;
                }
                return mass;
            }
        }
        public Vector3 EstimatedCenterOfMassLocal
        {
            get
            {
                if (craftBody == null || craftRoot == null) return Vector3.zero;
                float total = 5f;
                Vector3 weighted = craftRoot.position * 5f;
                foreach (GameObject item in partObjects)
                {
                    if (item == null) continue;
                    CraftPart part = item.GetComponent<CraftPart>();
                    if (part == null || part.IsDetached) continue;
                    weighted += part.transform.position * part.PartMass;
                    total += part.PartMass;
                }
                return craftRoot.InverseTransformPoint(weighted / Mathf.Max(0.1f, total));
            }
        }
        public Transform CraftRoot => craftRoot;
        public int PartCount
        {
            get
            {
                int count = 0;
                foreach (GameObject item in partObjects)
                {
                    if (item == null) continue;
                    CraftPart part = item.GetComponent<CraftPart>();
                    if (part != null && !part.IsDetached) count++;
                }
                return count;
            }
        }

        public void Initialize(float runwaySurfaceHeight = -0.39f)
        {
            landingSurfaceHeight = runwaySurfaceHeight;
            CreateMaterials();
            CreateCraftRoot();

            // Start with a flyable trainer by default, while restoring the player's
            // saved aircraft whenever a valid non-empty design exists.
            bool restored = PlayerPrefs.HasKey(SaveKey) && LoadDesign();
            if (restored && (IsLegacyTrainerPreset() || IsUnbalancedTrainerPreset() ||
                IsOutdatedTrainerComposition()))
            {
                // Upgrade only recognized stock Trainer layouts. Custom aircraft designs
                // are kept, while old wing / engine positions are rebuilt around the CG.
                ApplyPreset(0);
                return;
            }

            if (!restored || PartCount == 0)
                ApplyPreset(0);
        }

        private bool IsLegacyTrainerPreset()
        {
            List<CraftPart> attached = GetAttachedPartsForWorkshop();
            if (attached.Count != 8) return false;

            int wingCount = 0;
            int engineCount = 0;
            int tailCount = 0;
            int batteryCount = 0;
            int cameraCount = 0;
            bool leftWing = false;
            bool rightWing = false;
            bool leftEngine = false;
            bool rightEngine = false;

            foreach (CraftPart part in attached)
            {
                if (part == null) return false;
                Vector3 position = part.transform.localPosition;
                Vector3 scale = part.transform.localScale;

                switch (part.Kind)
                {
                    case PartKind.Wing:
                        wingCount++;
                        if (Mathf.Abs(part.SurfaceArea - 1.65f) < 0.05f &&
                            Vector3.Distance(scale, new Vector3(2.15f, 0.12f, 0.72f)) < 0.05f)
                        {
                            if (Vector3.Distance(position, new Vector3(-1f, 0f, 0.35f)) < 0.05f)
                                leftWing = true;
                            if (Vector3.Distance(position, new Vector3(1f, 0f, 0.35f)) < 0.05f)
                                rightWing = true;
                        }
                        break;

                    case PartKind.Engine:
                        engineCount++;
                        if (Mathf.Abs(part.Strength - 320f) < 0.5f &&
                            Mathf.Abs(part.PartMass - 2.2f) < 0.05f)
                        {
                            if (Vector3.Distance(position, new Vector3(-0.52f, 0.05f, -0.95f)) < 0.05f)
                                leftEngine = true;
                            if (Vector3.Distance(position, new Vector3(0.52f, 0.05f, -1.3f)) < 0.05f)
                                rightEngine = true;
                        }
                        break;

                    case PartKind.Tail:
                        tailCount++;
                        break;
                    case PartKind.Battery:
                        batteryCount++;
                        break;
                    case PartKind.Camera:
                        cameraCount++;
                        break;
                }
            }

            return wingCount == 2 && engineCount == 2 && tailCount == 2 &&
                   batteryCount == 1 && cameraCount == 1 &&
                   leftWing && rightWing && leftEngine && rightEngine;
        }

        private bool IsUnbalancedTrainerPreset()
        {
            // v0.6.14 widened the Trainer wings but left the original far-forward wing /
            // far-aft engine layout. Detect only that exact eight-part stock design.
            List<CraftPart> attached = GetAttachedPartsForWorkshop();
            if (attached.Count != 8) return false;

            int wingCount = 0;
            int engineCount = 0;
            int tailCount = 0;
            int batteryCount = 0;
            int cameraCount = 0;
            bool leftWing = false;
            bool rightWing = false;
            bool leftEngine = false;
            bool rightEngine = false;

            foreach (CraftPart part in attached)
            {
                if (part == null) return false;
                Vector3 position = part.transform.localPosition;
                Vector3 scale = part.transform.localScale;

                switch (part.Kind)
                {
                    case PartKind.Wing:
                        wingCount++;
                        if (Mathf.Abs(part.SurfaceArea - 2.35f) < 0.05f &&
                            Vector3.Distance(scale, new Vector3(2.55f, 0.12f, 0.92f)) < 0.05f)
                        {
                            if (Vector3.Distance(position, new Vector3(-1.15f, 0f, 0.35f)) < 0.05f)
                                leftWing = true;
                            if (Vector3.Distance(position, new Vector3(1.15f, 0f, 0.35f)) < 0.05f)
                                rightWing = true;
                        }
                        break;

                    case PartKind.Engine:
                        engineCount++;
                        if (Mathf.Abs(part.Strength - 380f) < 0.5f &&
                            Mathf.Abs(part.PartMass - 2.3f) < 0.05f)
                        {
                            if (Vector3.Distance(position, new Vector3(-0.52f, 0.05f, -0.95f)) < 0.05f)
                                leftEngine = true;
                            if (Vector3.Distance(position, new Vector3(0.52f, 0.05f, -1.3f)) < 0.05f)
                                rightEngine = true;
                        }
                        break;

                    case PartKind.Tail:
                        tailCount++;
                        break;
                    case PartKind.Battery:
                        batteryCount++;
                        break;
                    case PartKind.Camera:
                        cameraCount++;
                        break;
                }
            }

            return wingCount == 2 && engineCount == 2 && tailCount == 2 &&
                   batteryCount == 1 && cameraCount == 1 &&
                   leftWing && rightWing && leftEngine && rightEngine;
        }

        private bool IsOutdatedTrainerComposition()
        {
            // Migrate only exact eight-module stock Trainer layouts. The v0.6.35 stock
            // engines were below the aircraft CG, creating an avoidable nose-up moment.
            List<CraftPart> attached = GetAttachedPartsForWorkshop();
            if (attached.Count != 8) return false;

            int wingCount = 0;
            int engineCount = 0;
            int tailCount = 0;
            int batteryCount = 0;
            int cameraCount = 0;
            bool leftOldWing = false;
            bool rightOldWing = false;
            bool leftOldEngine = false;
            bool rightOldEngine = false;
            bool leftCurrentWing = false;
            bool rightCurrentWing = false;
            bool leftCurrentEngine = false;
            bool rightCurrentEngine = false;

            foreach (CraftPart part in attached)
            {
                if (part == null) return false;
                Vector3 position = part.transform.localPosition;
                Vector3 scale = part.transform.localScale;

                switch (part.Kind)
                {
                    case PartKind.Wing:
                        wingCount++;
                        if (Mathf.Abs(part.SurfaceArea - 2.35f) < 0.05f &&
                            Vector3.Distance(scale, new Vector3(2.55f, 0.12f, 0.92f)) < 0.05f)
                        {
                            if (Vector3.Distance(position, new Vector3(-1.15f, 0f, -0.30f)) < 0.05f)
                                leftOldWing = true;
                            if (Vector3.Distance(position, new Vector3(1.15f, 0f, -0.30f)) < 0.05f)
                                rightOldWing = true;
                            if (Vector3.Distance(position, new Vector3(-1.15f, 0f, -0.50f)) < 0.05f)
                                leftCurrentWing = true;
                            if (Vector3.Distance(position, new Vector3(1.15f, 0f, -0.50f)) < 0.05f)
                                rightCurrentWing = true;
                        }
                        break;

                    case PartKind.Engine:
                        engineCount++;
                        if (Mathf.Abs(part.Strength - 380f) < 0.5f &&
                            Mathf.Abs(part.PartMass - 2.3f) < 0.05f)
                        {
                            if (Vector3.Distance(position, new Vector3(-1.35f, -0.30f, -0.5f)) < 0.05f)
                                leftOldEngine = true;
                            if (Vector3.Distance(position, new Vector3(1.35f, -0.30f, -0.5f)) < 0.05f)
                                rightOldEngine = true;
                            if (Vector3.Distance(position, new Vector3(-1.35f, -0.10f, -0.5f)) < 0.05f)
                                leftCurrentEngine = true;
                            if (Vector3.Distance(position, new Vector3(1.35f, -0.10f, -0.5f)) < 0.05f)
                                rightCurrentEngine = true;
                        }
                        break;

                    case PartKind.Tail: tailCount++; break;
                    case PartKind.Battery: batteryCount++; break;
                    case PartKind.Camera: cameraCount++; break;
                }
            }

            bool stockInventory = wingCount == 2 && engineCount == 2 &&
                tailCount == 2 && batteryCount == 1 && cameraCount == 1;
            bool oldGeometry = leftOldWing && rightOldWing &&
                leftOldEngine && rightOldEngine;
            bool v0635Geometry = leftCurrentWing && rightCurrentWing &&
                leftCurrentEngine && rightCurrentEngine;
            return stockInventory && (oldGeometry || v0635Geometry);
        }

        private void CreateMaterials()
        {
            fuselageMaterial = AeroForgeMaterials.CreateAircraftPaint(new Color(0.78f, 0.82f, 0.84f));
            wingMaterial = AeroForgeMaterials.CreateAircraftPaint(new Color(0.16f, 0.31f, 0.43f));
            engineMaterial = AeroForgeMaterials.CreateBrushedMetal(new Color(0.32f, 0.36f, 0.39f));
            rotorMaterial = AeroForgeMaterials.CreateBrushedMetal(new Color(0.10f, 0.12f, 0.14f));
            batteryMaterial = AeroForgeMaterials.CreateAircraftPaint(new Color(0.13f, 0.16f, 0.18f));
            detailMaterial = AeroForgeMaterials.CreateBrushedMetal(new Color(0.66f, 0.70f, 0.72f));
            glassMaterial = AeroForgeMaterials.CreateGlass(new Color(0.025f, 0.11f, 0.17f));
            rubberMaterial = AeroForgeMaterials.CreateRubber();
            navRedMaterial = AeroForgeMaterials.CreateEmissive(new Color(1f, 0.025f, 0.012f), 2.4f);
            navGreenMaterial = AeroForgeMaterials.CreateEmissive(new Color(0.025f, 1f, 0.14f), 2f);
            whiteLightMaterial = AeroForgeMaterials.CreateEmissive(new Color(0.85f, 0.94f, 1f), 1.8f);
            superEngineMaterial = AeroForgeMaterials.CreateAircraftPaint(new Color(0.05f, 0.55f, 0.68f));
            hyperEngineMaterial = AeroForgeMaterials.CreateAircraftPaint(new Color(0.63f, 0.08f, 0.38f));
            titanWingMaterial = AeroForgeMaterials.CreateAircraftPaint(new Color(0.20f, 0.48f, 0.27f));
            superRotorMaterial = AeroForgeMaterials.CreateBrushedMetal(new Color(0.62f, 0.43f, 0.08f));
        }

        private Material MakeMaterial(Color color)
        {
            return AeroForgeMaterials.CreateAircraftPaint(color);
        }

        private void CreateCraftRoot()
        {
            GameObject root = new GameObject("PLAYER CRAFT");
            // Main tyre centre is 0.80 m below the fuselage origin.
            // Start the aircraft with its wheels resting on the selected runway.
            root.transform.position = new Vector3(0f, landingSurfaceHeight + 0.915f, 0f);
            craftRoot = root.transform;

            craftBody = root.AddComponent<Rigidbody>();
            CapsuleCollider collider = root.AddComponent<CapsuleCollider>();
            collider.direction = 2;
            collider.radius = 0.34f;
            collider.height = 3.1f;
            collider.center = new Vector3(0f, 0f, -0.05f);
            controller = root.AddComponent<CraftController>();

            GameObject modulesGroup = new GameObject("Aircraft Modules");
            modulesRoot = modulesGroup.transform;
            modulesRoot.SetParent(craftRoot, false);
            modulesRoot.localPosition = Vector3.zero;
            modulesRoot.localRotation = Quaternion.identity;

            AeroForgeModelFactory.CreateFuselage(craftRoot, fuselageMaterial, wingMaterial,
                glassMaterial, detailMaterial, rubberMaterial, navRedMaterial,
                navGreenMaterial, whiteLightMaterial);

            AircraftLandingGear landingGear = root.AddComponent<AircraftLandingGear>();
            landingGear.Initialize(detailMaterial, rubberMaterial);
        }

        public bool AddWingPair()
        {
            if (!CanBuild()) return false;
            float z = 0.35f - wingBuilds * 0.45f;
            return AddWingPairAt(z);
        }

        private bool AddWingPairAt(float z)
        {
            if (!CanBuild()) return false;
            wingBuilds++;
            CreatePart(PartKind.Wing, new Vector3(-1.15f, 0f, z),
                new Vector3(2.55f, 0.12f, 0.92f), 0f, 2.35f, 1.45f);
            CreatePart(PartKind.Wing, new Vector3(1.15f, 0f, z),
                new Vector3(2.55f, 0.12f, 0.92f), 0f, 2.35f, 1.45f);
            UpdateMass();
            return true;
        }

        public bool AddEngine()
        {
            if (!CanBuild()) return false;
            engineIndex++;
            int engineRow = (engineIndex - 1) / 2;
            float x = engineIndex % 2 == 0 ? 1.35f : -1.35f;
            x += Mathf.Sign(x) * engineRow * 0.55f;
            float z = -0.5f - engineRow * 0.85f;
            // Keep the stock pusher engines symmetric. Align the thrust line close to
            // the loaded aircraft CG to avoid a strong nose-up moment under full power.
            CreatePart(PartKind.Engine, new Vector3(x, -0.04f, z),
                new Vector3(0.5f, 0.48f, 0.8f), 380f, 0f, 2.3f);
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


        public bool TryInstallAdminItem(AdminItemType item)
        {
            if (!CanBuild()) return false;

            AdminItemInventory inventory = AdminItemInventory.Instance;
            if (inventory == null || inventory.GetCount(item) <= 0) return false;
            if (item == AdminItemType.SuperRotor && rotorIndex >= rotorPositions.Length)
                return false;

            if (!inventory.TryConsume(item)) return false;

            switch (item)
            {
                case AdminItemType.SuperEngine:
                    engineIndex++;
                    CreatePart(PartKind.Engine,
                        new Vector3(engineIndex % 2 == 0 ? 0.72f : -0.72f, 0.08f,
                            -1.05f - (engineIndex - 1) * 0.46f),
                        new Vector3(0.82f, 0.72f, 1.18f), 1500f, 0f, 4.2f,
                        superEngineMaterial, "SUPER ENGINE");
                    break;

                case AdminItemType.HyperEngine:
                    engineIndex++;
                    CreatePart(PartKind.Engine,
                        new Vector3(engineIndex % 2 == 0 ? 0.82f : -0.82f, 0.12f,
                            -1.1f - (engineIndex - 1) * 0.52f),
                        new Vector3(1.05f, 0.92f, 1.5f), 3600f, 0f, 6.5f,
                        hyperEngineMaterial, "HYPER ENGINE");
                    break;

                case AdminItemType.TitanWing:
                    wingBuilds++;
                    float wingZ = 0.15f - (wingBuilds - 1) * 0.5f;
                    CreatePart(PartKind.Wing, new Vector3(-1.65f, 0.03f, wingZ),
                        new Vector3(3.35f, 0.18f, 1.05f), 0f, 5.2f, 2.4f,
                        titanWingMaterial, "TITAN WING");
                    CreatePart(PartKind.Wing, new Vector3(1.65f, 0.03f, wingZ),
                        new Vector3(3.35f, 0.18f, 1.05f), 0f, 5.2f, 2.4f,
                        titanWingMaterial, "TITAN WING");
                    break;

                case AdminItemType.SuperRotor:
                    Vector3 rotorPosition = rotorPositions[rotorIndex++];
                    CreatePart(PartKind.Rotor, rotorPosition,
                        new Vector3(1.05f, 0.18f, 1.05f), 185f, 0f, 1.35f,
                        superRotorMaterial, "SUPER ROTOR");
                    break;

                default:
                    return false;
            }

            UpdateMass();
            return true;
        }

        private bool CanBuild()
        {
            return controller != null && !controller.FlightEnabled;
        }

        private void CreatePart(PartKind kind, Vector3 localPosition, Vector3 localScale,
            float strength, float area, float mass, Material customMaterial = null,
            string customName = null, Quaternion? localRotation = null)
        {
            PrimitiveType primitive = kind == PartKind.Rotor ? PrimitiveType.Cylinder : PrimitiveType.Cube;
            GameObject part = GameObject.CreatePrimitive(primitive);
            part.name = string.IsNullOrEmpty(customName)
                ? DisplayPartName(kind, strength, area) : customName;
            if (modulesRoot == null)
            {
                GameObject modulesGroup = new GameObject("Aircraft Modules");
                modulesRoot = modulesGroup.transform;
            }
            part.transform.SetParent(modulesRoot, false);
            part.transform.position = craftRoot.TransformPoint(localPosition);
            part.transform.rotation = craftRoot.rotation *
                (localRotation.HasValue ? localRotation.Value : Quaternion.identity);
            part.transform.localScale = localScale;
            Renderer partRenderer = part.GetComponent<Renderer>();
            Material bodyMaterial = customMaterial != null
                ? customMaterial : MaterialFor(kind, strength, area);
            if (partRenderer != null) partRenderer.sharedMaterial = bodyMaterial;

            bool verticalTail = kind == PartKind.Tail && localScale.y > localScale.x;
            AeroForgeModelFactory.BuildPartAppearance(part, kind, verticalTail,
                engineMaterial, rotorMaterial, batteryMaterial, detailMaterial,
                glassMaterial, rubberMaterial, navRedMaterial, navGreenMaterial,
                whiteLightMaterial);
            part.AddComponent<SoftBodyDeformer>();
            CraftPart module = part.AddComponent<CraftPart>();
            module.Kind = kind;
            module.Strength = strength;
            module.SurfaceArea = area;
            module.PartMass = mass;

            float baseIntegrity = Mathf.Clamp(70f + mass * 24f, 75f, 220f);
            float engineIntegrityMultiplier = kind == PartKind.Engine && strength > 0f
                ? Mathf.Sqrt(Mathf.Clamp(strength / 380f, 1f, 9f))
                : 1f;
            module.MaxIntegrity = Mathf.Clamp(
                baseIntegrity * engineIntegrityMultiplier, 75f, 600f);
            module.Integrity = module.MaxIntegrity;
            module.AttachTo(craftBody, controller);
            controller.RegisterPart(module);
            partObjects.Add(part);
            selectedPart = module;

            // Visual-only hardware is added by AeroForgeModelFactory; the module root
            // retains the only collider so decorative screws, wiring and blades cannot snag.
        }

        public bool SelectPart(int direction)
        {
            List<CraftPart> attached = GetAttachedPartsForWorkshop();
            if (attached.Count == 0)
            {
                selectedPart = null;
                return false;
            }

            int currentIndex = attached.IndexOf(selectedPart);
            if (currentIndex < 0) currentIndex = direction >= 0 ? -1 : 0;
            currentIndex = (currentIndex + (direction >= 0 ? 1 : attached.Count - 1)) % attached.Count;
            selectedPart = attached[currentIndex];
            return true;
        }

        public bool SelectPart(CraftPart target)
        {
            if (!CanBuild()) return false;
            if (target == null)
            {
                selectedPart = null;
                return true;
            }

            if (target.IsDetached || !partObjects.Contains(target.gameObject))
                return false;

            selectedPart = target;
            return true;
        }

        public bool MoveSelected(Vector3 localDelta)
        {
            if (!CanBuild() || selectedPart == null || selectedPart.IsDetached) return false;
            Vector3 worldDelta = craftRoot.TransformDirection(localDelta);
            return selectedPart.SetAssemblyTransform(
                selectedPart.transform.position + worldDelta,
                selectedPart.transform.rotation, selectedPart.transform.localScale);
        }

        public bool RotateSelected(Vector3 localEulerDelta)
        {
            if (!CanBuild() || selectedPart == null || selectedPart.IsDetached) return false;
            Quaternion rotation = selectedPart.transform.rotation * Quaternion.Euler(localEulerDelta);
            return selectedPart.SetAssemblyTransform(
                selectedPart.transform.position, rotation, selectedPart.transform.localScale);
        }

        public bool ScaleSelected(float scaleMultiplier)
        {
            if (!CanBuild() || selectedPart == null || selectedPart.IsDetached) return false;
            Vector3 scale = Vector3.Max(Vector3.one * 0.08f,
                selectedPart.transform.localScale * Mathf.Clamp(scaleMultiplier, 0.8f, 1.2f));
            return selectedPart.SetAssemblyTransform(
                selectedPart.transform.position, selectedPart.transform.rotation, scale);
        }

        public bool MirrorSelected()
        {
            if (!CanBuild() || selectedPart == null || selectedPart.IsDetached) return false;
            Vector3 localPosition = craftRoot.InverseTransformPoint(selectedPart.transform.position);
            localPosition.x = -localPosition.x;
            CreatePart(selectedPart.Kind, localPosition, selectedPart.transform.localScale,
                selectedPart.Strength, selectedPart.SurfaceArea, selectedPart.PartMass);
            UpdateMass();
            return true;
        }

        public bool RemoveSelected()
        {
            if (!CanBuild() || selectedPart == null || selectedPart.IsDetached) return false;
            CraftPart target = selectedPart;
            GameObject targetObject = target.gameObject;
            if (controller != null)
                controller.UnregisterPart(target);
            partObjects.Remove(targetObject);
            selectedPart = null;
            targetObject.SetActive(false);
            Destroy(targetObject);
            UpdateMass();
            return true;
        }

        public void ApplyPreset(int preset)
        {
            if (!CanBuild()) return;
            ClearParts();

            switch (Mathf.Clamp(preset, 0, 2))
            {
                case 0: // Trainer aircraft
                    // Keep the wing slightly aft of the CG for positive static margin.
                    // The rear tail then provides a restoring pitch moment without auto-leveling.
                    AddWingPairAt(-0.50f);
                    AddEngine();
                    AddEngine();
                    AddTail();
                    AddBattery();
                    AddCamera();
                    break;
                case 1: // Quadcopter
                    AddRotor();
                    AddRotor();
                    AddRotor();
                    AddRotor();
                    AddBattery();
                    AddCamera();
                    break;
                case 2: // Glider
                    AddWingPair();
                    AddWingPair();
                    AddTail();
                    AddCamera();
                    AddBattery();
                    break;
            }

            SelectPart(-1);
            SaveDesign();
        }

        private List<CraftPart> GetAttachedPartsForWorkshop()
        {
            List<CraftPart> attached = new List<CraftPart>();
            foreach (GameObject item in partObjects)
            {
                if (item == null) continue;
                CraftPart part = item.GetComponent<CraftPart>();
                if (part != null && !part.IsDetached)
                    attached.Add(part);
            }
            return attached;
        }

        private Material MaterialFor(PartKind kind, float strength = 0f, float area = 0f)
        {
            if (kind == PartKind.Engine && strength >= 2500f) return hyperEngineMaterial;
            if (kind == PartKind.Engine && strength >= 1000f) return superEngineMaterial;
            if (kind == PartKind.Wing && area >= 4f) return titanWingMaterial;
            if (kind == PartKind.Rotor && strength >= 100f) return superRotorMaterial;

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

        private static string DisplayPartName(PartKind kind, float strength, float area)
        {
            if (kind == PartKind.Engine && strength >= 2500f) return "HYPER ENGINE";
            if (kind == PartKind.Engine && strength >= 1000f) return "SUPER ENGINE";
            if (kind == PartKind.Wing && area >= 4f) return "TITAN WING";
            if (kind == PartKind.Rotor && strength >= 100f) return "SUPER ROTOR";
            return kind.ToString();
        }

        private void UpdateMass()
        {
            if (craftBody == null) return;

            // The aircraft is one compound Rigidbody: include the fuselage and all
            // attached module masses, then use their weighted positions for balance.
            craftBody.mass = Mathf.Max(5f, EstimatedTotalMass);
            craftBody.centerOfMass = EstimatedCenterOfMassLocal;
            // Recompute rotational inertia after updating module mass and balance.
            craftBody.ResetInertiaTensor();
        }

        public void ClearParts()
        {
            if (controller != null && controller.FlightEnabled) controller.SetFlightEnabled(false);
            for (int i = partObjects.Count - 1; i >= 0; i--)
            {
                if (partObjects[i] != null)
                {
                    CraftPart part = partObjects[i].GetComponent<CraftPart>();
                    if (part != null && controller != null)
                        controller.UnregisterPart(part);
                    partObjects[i].SetActive(false);
                    Destroy(partObjects[i]);
                }
            }
            partObjects.Clear();
            selectedPart = null;
            rotorIndex = batteryIndex = engineIndex = wingBuilds = 0;
            UpdateMass();
        }

        public void SaveDesign()
        {
            CraftSnapshot snapshot = new CraftSnapshot();
            foreach (GameObject item in partObjects)
            {
                if (item == null) continue;
                CraftPart part = item.GetComponent<CraftPart>();
                if (part == null || part.IsDetached) continue;

                snapshot.parts.Add(new PartSnapshot
                {
                    kind = part.Kind,
                    position = craftRoot.InverseTransformPoint(part.transform.position),
                    rotation = (Quaternion.Inverse(craftRoot.rotation) * part.transform.rotation).eulerAngles,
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
                CreatePart(part.kind, part.position, part.scale, part.strength, part.area, part.mass,
                    null, null, Quaternion.Euler(part.rotation));
                if (part.kind == PartKind.Rotor) rotorIndex++;
                if (part.kind == PartKind.Battery) batteryIndex++;
                if (part.kind == PartKind.Engine) engineIndex++;
                if (part.kind == PartKind.Wing) wingBuilds++;
            }
            rotorIndex = Mathf.Clamp(rotorIndex, 0, rotorPositions.Length);
            UpdateMass();
            return true;
        }

        /// <summary>
        /// Rebuilds the aircraft at the spawn point, restoring its intact hull and every
        /// module that was still attached. Detached debris from the old aircraft is removed.
        /// </summary>
        public bool RespawnCraft()
        {
            if (craftRoot == null || controller == null) return false;

            List<PartSnapshot> intactDesign = new List<PartSnapshot>();
            foreach (GameObject item in partObjects)
            {
                if (item == null) continue;
                CraftPart part = item.GetComponent<CraftPart>();
                if (part == null || part.IsDetached) continue;

                intactDesign.Add(new PartSnapshot
                {
                    kind = part.Kind,
                    position = craftRoot.InverseTransformPoint(part.transform.position),
                    rotation = (Quaternion.Inverse(craftRoot.rotation) * part.transform.rotation).eulerAngles,
                    scale = part.transform.localScale,
                    strength = part.Strength,
                    area = part.SurfaceArea,
                    mass = part.PartMass
                });
            }

            // Destroy attached modules and detached fragments from the previous aircraft.
            for (int i = partObjects.Count - 1; i >= 0; i--)
            {
                if (partObjects[i] != null)
                    Destroy(partObjects[i]);
            }
            partObjects.Clear();
            if (modulesRoot != null) Destroy(modulesRoot.gameObject);
            if (craftRoot != null) Destroy(craftRoot.gameObject);

            craftRoot = null;
            modulesRoot = null;
            craftBody = null;
            controller = null;
            selectedPart = null;
            rotorIndex = batteryIndex = engineIndex = wingBuilds = 0;

            CreateCraftRoot();
            foreach (PartSnapshot part in intactDesign)
            {
                CreatePart(part.kind, part.position, part.scale, part.strength, part.area,
                    part.mass, null, null, Quaternion.Euler(part.rotation));
                if (part.kind == PartKind.Rotor) rotorIndex++;
                if (part.kind == PartKind.Battery) batteryIndex++;
                if (part.kind == PartKind.Engine) engineIndex++;
                if (part.kind == PartKind.Wing) wingBuilds++;
            }

            rotorIndex = Mathf.Clamp(rotorIndex, 0, rotorPositions.Length);
            UpdateMass();
            SaveDesign();
            return true;
        }

        public void ResetCraft()
        {
            if (controller == null) return;
            controller.ResetCraft(new Vector3(0f, landingSurfaceHeight + 0.915f, 0f));
        }
    }
}
