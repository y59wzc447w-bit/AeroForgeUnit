using System.Collections.Generic;
using UnityEngine;

namespace AeroForge
{
    public sealed class GameBootstrap : MonoBehaviour
    {
        private VehicleBuilder builder;
        private Camera mainCamera;
        private Transform menuPreview;
        private bool gameStarted;
        private bool showMultiplayerMenu;
        private bool showSettings;
        private bool showMapSelection;
        private int selectedTestMap;
        private int checkpointProgress;
        private int checkpointCount;
        private float mapStartedAt;
        private float mapCompletedAt;
        private string multiplayerLobbyName = "AeroForge Room";
        private string multiplayerStatus = "Загружаю список открытых комнат...";
        private Vector2 multiplayerLobbyScroll;
        private Vector2 constructorScroll;
        private float nextLobbyRefreshTime;
        private readonly HashSet<int> menuRootInstanceIds = new HashSet<int>();
        private GameObject adminPlacementPreview;
        private AdminItemType? placingAdminItem;
        private AeroForgeAutoUpdater autoUpdater;
        private Quaternion adminPlacementRotation = Quaternion.identity;

        public bool IsGameStarted => gameStarted;
        public bool IsPlacingAdminItem => placingAdminItem.HasValue;

        private GUIStyle titleStyle;
        private GUIStyle labelStyle;
        private GUIStyle hintStyle;
        private GUIStyle buttonStyle;
        private GUIStyle menuPanelStyle;
        private GUIStyle menuTitleStyle;
        private GUIStyle menuSubtitleStyle;
        private GUIStyle menuBodyStyle;
        private GUIStyle menuButtonStyle;
        private GUIStyle menuExitButtonStyle;
        private GUIStyle menuFooterStyle;

        private Texture2D panelTexture;
        private Texture2D overlayTexture;
        private Texture2D primaryButtonTexture;
        private Texture2D primaryHoverTexture;
        private Texture2D secondaryButtonTexture;
        private Texture2D secondaryHoverTexture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureBootstrap()
        {
            if (FindObjectOfType<GameBootstrap>() != null) return;
            new GameObject("AeroForge Bootstrap").AddComponent<GameBootstrap>();
        }

        private void Start()
        {
            autoUpdater = gameObject.AddComponent<AeroForgeAutoUpdater>();
            if (AdminItemInventory.Instance == null)
                gameObject.AddComponent<AdminItemInventory>();
            AdminAbusePanel adminPanel = gameObject.AddComponent<AdminAbusePanel>();
            adminPanel.Initialize(this);
            SetupMainMenu();
        }

        private void Update()
        {
            if (gameStarted && placingAdminItem.HasValue)
                UpdateAdminItemPlacement();

            if (!gameStarted && menuPreview != null)
                menuPreview.Rotate(Vector3.up, 10f * Time.deltaTime, Space.World);

            if (!gameStarted && showMultiplayerMenu && Time.unscaledTime >= nextLobbyRefreshTime)
            {
                nextLobbyRefreshTime = Time.unscaledTime + 15f;
                NetworkSession session = NetworkSession.Instance;
                if (session != null && session.ServicesReady && !session.IsBusy)
                    session.RefreshPublicLobbiesAsync();
            }
        }

        private void SetupMainMenu()
        {
            RenderSettings.ambientLight = new Color(0.42f, 0.48f, 0.58f);

            Light light = null;
            Light[] sceneLights = FindObjectsOfType<Light>();
            foreach (Light candidate in sceneLights)
            {
                if (candidate.type == LightType.Directional)
                {
                    light = candidate;
                    break;
                }
            }

            if (light == null)
            {
                GameObject sun = new GameObject("AeroForge Sun");
                light = sun.AddComponent<Light>();
                light.type = LightType.Directional;
            }

            light.intensity = 1.35f;
            light.color = new Color(1f, 0.91f, 0.79f);
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.88f;
            light.shadowBias = 0.045f;
            light.shadowNormalBias = 0.35f;
            light.transform.rotation = Quaternion.Euler(38f, -28f, 0f);
            AeroForgeGraphics.ConfigureWorldLighting(light);

            mainCamera = FindOrCreateMainCamera();
            mainCamera.fieldOfView = 42f;
            mainCamera.nearClipPlane = 0.1f;
            mainCamera.farClipPlane = 500f;
            // Avoid a magenta fallback when a device cannot compile the optional custom skybox shader.
            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = new Color(0.36f, 0.60f, 0.82f);
            mainCamera.allowHDR = true;
            mainCamera.allowMSAA = true;
            AeroForgeGraphics.Apply(mainCamera);
            mainCamera.transform.position = new Vector3(7f, 4.2f, -9.5f);
            mainCamera.transform.LookAt(Vector3.zero);

            CreateMenuPreview();
        }

        private Camera FindOrCreateMainCamera()
        {
            Camera[] cameras = FindObjectsOfType<Camera>();
            Camera selected = Camera.main;
            if (selected == null && cameras.Length > 0)
                selected = cameras[0];

            if (selected == null)
            {
                GameObject cameraObject = new GameObject("Main Camera");
                selected = cameraObject.AddComponent<Camera>();
            }

            selected.enabled = true;
            selected.tag = "MainCamera";

            // The scene template may already contain a camera and AudioListener.
            // Keep only the selected camera/listener active to prevent duplicate rendering/audio.
            foreach (Camera candidate in cameras)
            {
                if (candidate != selected)
                    candidate.enabled = false;
            }

            AudioListener[] listeners = FindObjectsOfType<AudioListener>();
            bool hasListener = false;
            foreach (AudioListener listener in listeners)
            {
                if (listener.gameObject == selected.gameObject && !hasListener)
                {
                    listener.enabled = true;
                    hasListener = true;
                }
                else
                {
                    listener.enabled = false;
                }
            }

            if (!hasListener)
                selected.gameObject.AddComponent<AudioListener>();

            return selected;
        }

        private void CreateMenuPreview()
        {
            menuPreview = new GameObject("Main Menu Aircraft Preview").transform;
            menuPreview.position = new Vector3(0f, 0.2f, 0f);
            menuPreview.rotation = Quaternion.Euler(8f, -18f, -5f);

            Material body = MakeMaterial(new Color(0.82f, 0.86f, 0.91f));
            Material accent = MakeMaterial(new Color(0.12f, 0.55f, 0.88f));
            Material dark = MakeMaterial(new Color(0.12f, 0.16f, 0.22f));

            AddPreviewPart(PrimitiveType.Cube, "Fuselage", menuPreview, Vector3.zero,
                new Vector3(0.58f, 0.5f, 3.8f), body);
            AddPreviewPart(PrimitiveType.Sphere, "Nose", menuPreview,
                new Vector3(0f, 0.02f, 1.86f), new Vector3(0.58f, 0.44f, 0.62f), accent);
            AddPreviewPart(PrimitiveType.Cube, "Main Wing", menuPreview,
                new Vector3(0f, 0.02f, 0.15f), new Vector3(5.2f, 0.12f, 0.92f), accent);
            AddPreviewPart(PrimitiveType.Cube, "Tail Wing", menuPreview,
                new Vector3(0f, 0.05f, -1.55f), new Vector3(2.0f, 0.1f, 0.55f), body);
            AddPreviewPart(PrimitiveType.Cube, "Tail Fin", menuPreview,
                new Vector3(0f, 0.42f, -1.6f), new Vector3(0.12f, 0.82f, 0.5f), accent);
            AddPreviewPart(PrimitiveType.Cylinder, "Left Engine", menuPreview,
                new Vector3(-1.35f, -0.22f, -0.1f), new Vector3(0.2f, 0.18f, 0.65f), dark);
            AddPreviewPart(PrimitiveType.Cylinder, "Right Engine", menuPreview,
                new Vector3(1.35f, -0.22f, -0.1f), new Vector3(0.2f, 0.18f, 0.65f), dark);
        }

        private static void AddPreviewPart(PrimitiveType primitive, string objectName,
            Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(primitive);
            part.name = objectName;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            Collider partCollider = part.GetComponent<Collider>();
            if (partCollider != null) Destroy(partCollider);
        }

        private static Material MakeMaterial(Color color)
        {
            return AeroForgeMaterials.Create(color);
        }

        private void BeginGame()
        {
            if (gameStarted) return;
            CaptureMenuRootObjects();
            gameStarted = true;

            if (menuPreview != null)
            {
                menuPreview.gameObject.SetActive(false);
                Destroy(menuPreview.gameObject);
            }

            checkpointProgress = 0;
            checkpointCount = TestRangeMapBuilder.GetCheckpointCount(selectedTestMap);
            mapStartedAt = Time.time;
            mapCompletedAt = 0f;
            TestRangeMapBuilder.Build(selectedTestMap);
            GameObject builderObject = new GameObject("Vehicle Builder");
            builder = builderObject.AddComponent<VehicleBuilder>();
            builder.Initialize(TestRangeMapBuilder.GetLandingSurfaceHeight(selectedTestMap));
            SetupGameCamera();
        }


        private void BeginCreativeEditor()
        {
            if (gameStarted) return;
            CaptureMenuRootObjects();
            gameStarted = true;

            if (menuPreview != null)
            {
                menuPreview.gameObject.SetActive(false);
                Destroy(menuPreview.gameObject);
            }

            RenderSettings.fog = false;
            RenderSettings.ambientLight = new Color(0.55f, 0.59f, 0.66f);
            AeroForgeGraphics.Apply(mainCamera);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Creative Ground";
            ground.transform.position = new Vector3(0f, -0.1f, 0f);
            ground.transform.localScale = new Vector3(12f, 1f, 12f);
            ground.GetComponent<Renderer>().sharedMaterial = AeroForgeMaterials.CreateGrass(new Vector2(24f, 24f));

            Material gridMaterial = MakeMaterial(new Color(0.31f, 0.37f, 0.43f));
            for (int i = -10; i <= 10; i++)
            {
                GameObject lineX = GameObject.CreatePrimitive(PrimitiveType.Cube);
                lineX.name = "Grid Line";
                lineX.transform.position = new Vector3(i * 5f, -0.045f, 0f);
                lineX.transform.localScale = new Vector3(0.025f, 0.012f, 100f);
                lineX.GetComponent<Renderer>().sharedMaterial = gridMaterial;
                Destroy(lineX.GetComponent<Collider>());

                GameObject lineZ = GameObject.CreatePrimitive(PrimitiveType.Cube);
                lineZ.name = "Grid Line";
                lineZ.transform.position = new Vector3(0f, -0.044f, i * 5f);
                lineZ.transform.localScale = new Vector3(100f, 0.012f, 0.025f);
                lineZ.GetComponent<Renderer>().sharedMaterial = gridMaterial;
                Destroy(lineZ.GetComponent<Collider>());
            }

            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = new Color(0.10f, 0.14f, 0.20f);
            mainCamera.fieldOfView = 55f;
            ChaseCamera chase = mainCamera.GetComponent<ChaseCamera>();
            if (chase != null) Destroy(chase);

            CreativeEditor editor = gameObject.AddComponent<CreativeEditor>();
            editor.Initialize(mainCamera);
        }


        private void CaptureMenuRootObjects()
        {
            menuRootInstanceIds.Clear();
            Transform[] existing = FindObjectsOfType<Transform>();
            foreach (Transform item in existing)
            {
                if (item != null && item.parent == null)
                    menuRootInstanceIds.Add(item.gameObject.GetInstanceID());
            }
        }

        /// <summary>Returns from any gameplay/editor mode to the main menu.</summary>
        public void ReturnToMainMenu()
        {
            CancelAdminItemPlacement();

            NetworkSession session = NetworkSession.Instance;
            if (session != null && session.IsOnline)
                session.Disconnect();

            CreativeEditor editor = GetComponent<CreativeEditor>();
            if (editor != null)
                Destroy(editor);

            if (mainCamera != null)
            {
                ChaseCamera chase = mainCamera.GetComponent<ChaseCamera>();
                if (chase != null)
                {
                    chase.enabled = false;
                    Destroy(chase);
                }
            }

            // Preserve the menu camera, bootstrap, lights and services; remove everything
            // that was spawned after the player entered this game/editor session.
            HashSet<GameObject> generatedRoots = new HashSet<GameObject>();
            Transform[] allTransforms = FindObjectsOfType<Transform>();
            foreach (Transform item in allTransforms)
            {
                if (item == null) continue;
                GameObject root = item.root.gameObject;
                if (root == gameObject || menuRootInstanceIds.Contains(root.GetInstanceID()))
                    continue;
                generatedRoots.Add(root);
            }

            foreach (GameObject root in generatedRoots)
            {
                if (root != null)
                    Destroy(root);
            }

            builder = null;
            menuPreview = null;
            gameStarted = false;
            showMultiplayerMenu = false;
            showSettings = false;
            showMapSelection = false;
            checkpointProgress = 0;
            checkpointCount = 0;
            mapStartedAt = 0f;
            mapCompletedAt = 0f;
            Time.timeScale = 1f;
            RenderSettings.fog = false;
            adminItemStatus = "Выдай предметы через F8";
            SetupMainMenu();
        }

        private void RespawnAircraft()
        {
            if (builder == null || !builder.RespawnCraft())
            {
                adminItemStatus = "Не удалось восстановить самолёт";
                return;
            }

            if (mainCamera != null)
            {
                ChaseCamera chase = mainCamera.GetComponent<ChaseCamera>();
                if (chase == null) chase = mainCamera.gameObject.AddComponent<ChaseCamera>();
                chase.Target = builder.CraftRoot;
                chase.LocalOffset = selectedTestMap == 4
                    ? new Vector3(0f, 1.7f, -6.2f)
                    : new Vector3(0f, 4.5f, -11f);
                chase.LookHeight = selectedTestMap == 4 ? 0.65f : 0.4f;
                chase.FollowSmoothness = selectedTestMap == 4 ? 8f : 5f;
            }

            CancelAdminItemPlacement();
            adminItemStatus = "Самолёт восстановлен на стартовой площадке";
            checkpointProgress = 0;
            mapStartedAt = Time.time;
            mapCompletedAt = 0f;
        }

        private void BeginAdminItemPlacement(AdminItemType item)
        {
            AdminItemInventory inventory = AdminItemInventory.Instance;
            if (inventory == null || inventory.GetCount(item) <= 0)
            {
                adminItemStatus = "Нет предмета в инвентаре";
                return;
            }

            CancelAdminItemPlacement();
            placingAdminItem = item;
            adminPlacementPreview = CreateAdminItemVisual(item, true);
            adminItemStatus = "Наведи курсор и нажми ЛКМ. Esc или ПКМ — отмена.";
        }

        private void CancelAdminItemPlacement()
        {
            placingAdminItem = null;
            if (adminPlacementPreview != null)
            {
                Destroy(adminPlacementPreview);
                adminPlacementPreview = null;
            }
        }

        private static Vector3 GetAdminItemSize(AdminItemType item)
        {
            switch (item)
            {
                case AdminItemType.SuperEngine: return new Vector3(0.82f, 0.72f, 1.18f);
                case AdminItemType.HyperEngine: return new Vector3(1.05f, 0.92f, 1.5f);
                case AdminItemType.TitanWing: return new Vector3(3.35f, 0.18f, 1.05f);
                case AdminItemType.SuperRotor: return new Vector3(1.05f, 0.18f, 1.05f);
                default: return Vector3.one;
            }
        }

        private static Color GetAdminItemColor(AdminItemType item)
        {
            switch (item)
            {
                case AdminItemType.SuperEngine: return new Color(0.05f, 0.85f, 1f);
                case AdminItemType.HyperEngine: return new Color(1f, 0.12f, 0.68f);
                case AdminItemType.TitanWing: return new Color(0.2f, 0.95f, 0.42f);
                case AdminItemType.SuperRotor: return new Color(1f, 0.78f, 0.08f);
                default: return Color.white;
            }
        }

        private GameObject CreateAdminItemVisual(AdminItemType item, bool preview)
        {
            PrimitiveType shape = item == AdminItemType.SuperRotor
                ? PrimitiveType.Cylinder : PrimitiveType.Cube;
            GameObject root = GameObject.CreatePrimitive(shape);
            root.name = AdminItemInventory.DisplayName(item);
            Vector3 itemSize = GetAdminItemSize(item);
            root.transform.localScale = itemSize;

            Color tint = GetAdminItemColor(item);
            if (preview) tint = Color.Lerp(tint, Color.white, 0.18f);
            Renderer rootRenderer = root.GetComponent<Renderer>();
            if (rootRenderer != null)
                rootRenderer.sharedMaterial = AeroForgeMaterials.CreateAircraftPaint(tint);

            PartKind kind = item == AdminItemType.SuperRotor ? PartKind.Rotor
                : (item == AdminItemType.TitanWing ? PartKind.Wing : PartKind.Engine);
            Material metal = AeroForgeMaterials.CreateBrushedMetal(new Color(0.38f, 0.42f, 0.45f));
            AeroForgeModelFactory.BuildPartAppearance(root, kind, false,
                metal, AeroForgeMaterials.CreateBrushedMetal(new Color(0.12f, 0.14f, 0.16f)),
                AeroForgeMaterials.CreateAircraftPaint(new Color(0.12f, 0.15f, 0.18f)),
                metal, AeroForgeMaterials.CreateGlass(new Color(0.025f, 0.11f, 0.17f)),
                AeroForgeMaterials.CreateRubber(),
                AeroForgeMaterials.CreateEmissive(new Color(1f, 0.025f, 0.012f), 2.2f),
                AeroForgeMaterials.CreateEmissive(new Color(0.025f, 1f, 0.14f), 2f),
                AeroForgeMaterials.CreateEmissive(new Color(0.85f, 0.94f, 1f), 1.8f));
            root.AddComponent<SoftBodyDeformer>();

            if (preview)
            {
                Collider[] colliders = root.GetComponentsInChildren<Collider>();
                foreach (Collider collider in colliders)
                    collider.enabled = false;
            }
            else
            {
                BreakableProp breakable = root.AddComponent<BreakableProp>();
                breakable.ActivatePhysics();
            }

            return root;
        }

        private bool IsPointerOverPlacementUi()
        {
            Vector3 mouse = Input.mousePosition;
            if (mouse.x < 355f) return true;
            if (mouse.x > Screen.width - 355f && mouse.y < 315f) return true;
            if (mouse.x > Screen.width - 260f && mouse.y > Screen.height - 155f) return true;
            return false;
        }

        private void UpdateAdminItemPlacement()
        {
            if (adminPlacementPreview == null || !placingAdminItem.HasValue || mainCamera == null)
            {
                CancelAdminItemPlacement();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
            {
                CancelAdminItemPlacement();
                adminItemStatus = "Размещение отменено";
                return;
            }

            if (IsPointerOverPlacementUi()) return;

            Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
            RaycastHit[] hits = Physics.RaycastAll(ray, 1200f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            bool foundSurface = false;
            RaycastHit closestHit = default(RaycastHit);
            float closestDistance = float.MaxValue;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null) continue;
                if (adminPlacementPreview != null &&
                    hit.collider.transform.IsChildOf(adminPlacementPreview.transform))
                    continue;
                if (hit.distance < closestDistance)
                {
                    closestDistance = hit.distance;
                    closestHit = hit;
                    foundSurface = true;
                }
            }

            AdminItemType item = placingAdminItem.Value;
            Vector3 normal = foundSurface ? closestHit.normal : Vector3.up;
            Vector3 position;
            if (foundSurface)
            {
                Vector3 size = GetAdminItemSize(item);
                float supportOffset = Mathf.Abs(normal.x) * size.x * 0.5f
                    + Mathf.Abs(normal.y) * size.y * 0.5f
                    + Mathf.Abs(normal.z) * size.z * 0.5f;
                position = closestHit.point + normal * supportOffset;
            }
            else
            {
                // In open space, place the item in front of the camera instead of
                // forcing it onto an invisible floor plane.
                position = ray.GetPoint(24f);
            }

            adminPlacementRotation = Quaternion.FromToRotation(Vector3.up, normal);
            adminPlacementPreview.transform.SetPositionAndRotation(position, adminPlacementRotation);

            if (Input.GetMouseButtonDown(0))
                PlaceAdminItemAtPreview(item);
        }

        private void PlaceAdminItemAtPreview(AdminItemType item)
        {
            AdminItemInventory inventory = AdminItemInventory.Instance;
            if (inventory == null || !inventory.TryConsume(item))
            {
                CancelAdminItemPlacement();
                adminItemStatus = "Предмет закончился";
                return;
            }

            GameObject placed = CreateAdminItemVisual(item, false);
            placed.transform.SetPositionAndRotation(
                adminPlacementPreview.transform.position, adminPlacementRotation);

            NetworkSession session = NetworkSession.Instance;
            adminItemStatus = session != null && session.IsOnline
                ? "Поставлено локально: " + AdminItemInventory.DisplayName(item) +
                  " (физика предметов пока не синхронизируется)"
                : "Поставлено: " + AdminItemInventory.DisplayName(item);

            if (inventory.GetCount(item) <= 0)
                CancelAdminItemPlacement();
        }

        private void DrawAdminItemRow(AdminItemType item, bool canInstall, bool previousEnabled)
        {
            AdminItemInventory inventory = AdminItemInventory.Instance;
            if (inventory == null) return;
            int count = inventory.GetCount(item);

            GUILayout.BeginHorizontal();
            GUI.enabled = previousEnabled && canInstall && count > 0;
            if (GUILayout.Button("НА САМОЛЁТ", buttonStyle, GUILayout.Width(102f),
                GUILayout.Height(32f)))
                InstallAdminItem(item);

            GUI.enabled = previousEnabled && count > 0;
            string marker = placingAdminItem.HasValue && placingAdminItem.Value == item
                ? "✓ " : "В МИР: ";
            if (GUILayout.Button(marker + AdminItemInventory.DisplayName(item) + " ×" + count,
                buttonStyle, GUILayout.Height(32f)))
                BeginAdminItemPlacement(item);
            GUI.enabled = previousEnabled;
            GUILayout.EndHorizontal();
        }

        private void DrawUpdateControls(GUIStyle style, bool showStatus)
        {
            if (autoUpdater == null) return;

            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && !autoUpdater.IsChecking && !autoUpdater.IsDownloading;

            string buttonLabel = autoUpdater.IsDownloading
                ? "СКАЧИВАЮ ОБНОВЛЕНИЕ..."
                : (autoUpdater.IsChecking ? "ПРОВЕРЯЮ ОБНОВЛЕНИЯ..."
                    : (autoUpdater.UpdateAvailable
                        ? "УСТАНОВИТЬ v" + autoUpdater.LatestVersion
                        : "ПРОВЕРИТЬ ОБНОВЛЕНИЯ"));

            if (GUILayout.Button(buttonLabel, style, GUILayout.Height(32f)))
            {
                if (autoUpdater.UpdateAvailable)
                    autoUpdater.DownloadAndInstall();
                else
                    autoUpdater.CheckForUpdates();
            }

            GUI.enabled = previousEnabled;
            if (showStatus)
                GUILayout.Label(autoUpdater.StatusMessage, hintStyle, GUILayout.MinHeight(20f));
        }

        private void DrawSessionMenuButton()
        {
            GUI.Box(new Rect(Screen.width - 244f, 18f, 226f, 174f), GUIContent.none,
                menuPanelStyle);
            GUILayout.BeginArea(new Rect(Screen.width - 230f, 27f, 198f, 156f));
            GUILayout.Label("ГРАФИКА  " + AeroForgeGraphics.CurrentPresetName, menuSubtitleStyle);
            GUILayout.Label("AEROFORGE  v" + Application.version, hintStyle);
            if (GUILayout.Button("← В ГЛАВНОЕ МЕНЮ", menuExitButtonStyle,
                GUILayout.Height(34f)))
                ReturnToMainMenu();
            DrawUpdateControls(menuExitButtonStyle, true);
            GUILayout.EndArea();
        }

        private void CreateEnvironment()
        {
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Test Range Ground";
            ground.transform.position = new Vector3(0f, -0.55f, 18f);
            ground.transform.localScale = new Vector3(24f, 1f, 38f);
            ground.GetComponent<Renderer>().sharedMaterial = AeroForgeMaterials.CreateGrass(new Vector2(48f, 64f));

            GameObject runway = GameObject.CreatePrimitive(PrimitiveType.Cube);
            runway.name = "Runway";
            runway.transform.position = new Vector3(0f, -0.39f, 18f);
            runway.transform.localScale = new Vector3(11f, 0.08f, 75f);
            runway.GetComponent<Renderer>().sharedMaterial = AeroForgeMaterials.CreateAsphalt(new Vector2(12f, 70f));

            for (int i = 0; i < 10; i++)
            {
                GameObject mark = GameObject.CreatePrimitive(PrimitiveType.Cube);
                mark.name = "Runway Marking";
                mark.transform.position = new Vector3(0f, -0.33f, -14f + i * 7f);
                mark.transform.localScale = new Vector3(0.18f, 0.025f, 3.2f);
                mark.GetComponent<Renderer>().sharedMaterial = AeroForgeMaterials.Create(Color.white);
                Destroy(mark.GetComponent<Collider>());
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.54f, 0.68f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.47f, 0.51f, 0.53f);
            RenderSettings.ambientGroundColor = new Color(0.19f, 0.23f, 0.18f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.66f, 0.76f, 0.84f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.00115f;
            Material runwayLight = AeroForgeMaterials.CreateEmissive(new Color(0.22f, 0.67f, 1f), 1.8f);
            Material runwayWarmLight = AeroForgeMaterials.CreateEmissive(new Color(1f, 0.68f, 0.25f), 1.5f);
            for (int i = 0; i < 18; i++)
            {
                float z = -16f + i * 4.2f;
                CreateRunwayLight(new Vector3(-5.65f, -0.22f, z), runwayLight);
                CreateRunwayLight(new Vector3(5.65f, -0.22f, z), runwayLight);
            }
            for (int i = 0; i < 4; i++)
            {
                float z = -19f + i * 2.1f;
                CreateRunwayLight(new Vector3(-5.25f, -0.21f, z), runwayWarmLight, 0.16f);
                CreateRunwayLight(new Vector3(5.25f, -0.21f, z), runwayWarmLight, 0.16f);
            }
        }

        private static void CreateRunwayLight(Vector3 position, Material material,
            float scale = 0.12f)
        {
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = "Runway Edge Light";
            marker.transform.position = position;
            marker.transform.localScale = Vector3.one * scale;
            marker.GetComponent<Renderer>().sharedMaterial = material;
            Collider markerCollider = marker.GetComponent<Collider>();
            if (markerCollider != null) Destroy(markerCollider);
        }

        private void SetupGameCamera()
        {
            if (mainCamera == null)
                mainCamera = FindOrCreateMainCamera();

            mainCamera.fieldOfView = selectedTestMap == 4 ? 84f : 70f;
            mainCamera.nearClipPlane = 0.1f;
            mainCamera.farClipPlane = 1200f;
            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = new Color(0.36f, 0.60f, 0.82f);
            AeroForgeGraphics.Apply(mainCamera);

            ChaseCamera chase = mainCamera.GetComponent<ChaseCamera>();
            if (chase == null) chase = mainCamera.gameObject.AddComponent<ChaseCamera>();
            chase.Target = builder.CraftRoot;
            chase.LocalOffset = selectedTestMap == 4
                ? new Vector3(0f, 1.7f, -6.2f)
                : new Vector3(0f, 4.5f, -11f);
            chase.LookHeight = selectedTestMap == 4 ? 0.65f : 0.4f;
            chase.FollowSmoothness = selectedTestMap == 4 ? 8f : 5f;
            mainCamera.transform.position = selectedTestMap == 4
                ? new Vector3(0f, 4f, -7f)
                : new Vector3(0f, 7f, -13f);
            mainCamera.transform.LookAt(builder.CraftRoot.position);
        }

        private void EnsureStyles()
        {
            if (titleStyle != null) return;

            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 21,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };
            labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                normal = { textColor = Color.white }
            };
            hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = true,
                normal = { textColor = new Color(0.82f, 0.88f, 0.94f) }
            };
            buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 13,
                fixedHeight = 31
            };

            panelTexture = MakeTexture(new Color(0.035f, 0.065f, 0.11f, 0.94f));
            overlayTexture = MakeTexture(new Color(0.015f, 0.03f, 0.055f, 0.38f));
            primaryButtonTexture = MakeTexture(new Color(0.08f, 0.42f, 0.72f, 1f));
            primaryHoverTexture = MakeTexture(new Color(0.12f, 0.53f, 0.86f, 1f));
            secondaryButtonTexture = MakeTexture(new Color(0.13f, 0.18f, 0.25f, 1f));
            secondaryHoverTexture = MakeTexture(new Color(0.20f, 0.27f, 0.36f, 1f));
            buttonStyle.normal.background = secondaryButtonTexture;
            buttonStyle.hover.background = secondaryHoverTexture;
            buttonStyle.active.background = primaryHoverTexture;

            menuPanelStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = panelTexture },
                border = new RectOffset(18, 18, 18, 18)
            };
            menuTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 44,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };
            menuSubtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.25f, 0.68f, 0.98f) }
            };
            menuBodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                wordWrap = true,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.82f, 0.87f, 0.93f) }
            };
            menuButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                fixedHeight = 54,
                alignment = TextAnchor.MiddleCenter,
                normal = { background = primaryButtonTexture, textColor = Color.white },
                hover = { background = primaryHoverTexture, textColor = Color.white },
                active = { background = primaryHoverTexture, textColor = Color.white }
            };
            menuExitButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                fixedHeight = 44,
                alignment = TextAnchor.MiddleCenter,
                normal = { background = secondaryButtonTexture, textColor = new Color(0.86f, 0.9f, 0.95f) },
                hover = { background = secondaryHoverTexture, textColor = Color.white },
                active = { background = secondaryHoverTexture, textColor = Color.white }
            };
            menuFooterStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.55f, 0.62f, 0.7f) }
            };
        }

        private static Texture2D MakeTexture(Color color)
        {
            Texture2D texture = new Texture2D(1, 1);
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }

        public void RegisterCheckpoint(int checkpointId)
        {
            if (!gameStarted || checkpointId != checkpointProgress + 1 ||
                checkpointId > checkpointCount || mapCompletedAt > 0f)
                return;

            checkpointProgress = checkpointId;
            if (checkpointProgress >= checkpointCount)
                mapCompletedAt = Time.time;
        }

        private void DrawMapSelectionMenu()
        {
            EnsureStyles();
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), overlayTexture);
            float panelWidth = Mathf.Min(620f, Screen.width - 32f);
            float panelHeight = Mathf.Min(660f, Screen.height - 32f);
            Rect panel = new Rect((Screen.width - panelWidth) * 0.5f,
                (Screen.height - panelHeight) * 0.5f, panelWidth, panelHeight);
            GUI.Box(panel, GUIContent.none, menuPanelStyle);

            GUILayout.BeginArea(new Rect(panel.x + 38f, panel.y + 24f,
                panel.width - 76f, panel.height - 48f));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("← НАЗАД", menuExitButtonStyle, GUILayout.Width(136f)))
                showMapSelection = false;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Space(10f);
            GUILayout.Label("КАРТЫ ИСПЫТАНИЙ", menuTitleStyle, GUILayout.Height(58f));
            GUILayout.Label("Выбери полигон, собери аппарат и пройди пять контрольных ворот.",
                menuBodyStyle, GUILayout.MinHeight(45f));

            for (int i = 0; i < TestRangeMapBuilder.MapCount; i++)
            {
                bool selected = selectedTestMap == i;
                if (GUILayout.Button((selected ? "▶  " : "") + TestRangeMapBuilder.GetMapName(i),
                    selected ? menuButtonStyle : menuExitButtonStyle, GUILayout.Height(42f)))
                    selectedTestMap = i;
                GUILayout.Label(TestRangeMapBuilder.GetMapDescription(i), hintStyle,
                    GUILayout.MinHeight(24f));
                GUILayout.Space(4f);
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label("ВЫБРАНО: " + TestRangeMapBuilder.GetMapName(selectedTestMap),
                menuSubtitleStyle);
            if (GUILayout.Button("СОБРАТЬ САМОЛЁТ НА ЭТОЙ КАРТЕ", menuButtonStyle,
                GUILayout.Height(46f)))
            {
                showMapSelection = false;
                BeginGame();
            }
            GUILayout.EndArea();
        }

        private void DrawMainMenu()
        {
            EnsureStyles();
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), overlayTexture);

            float panelWidth = Mathf.Min(540f, Screen.width - 32f);
            float panelHeight = Mathf.Min(620f, Screen.height - 32f);
            Rect panel = new Rect((Screen.width - panelWidth) * 0.5f,
                (Screen.height - panelHeight) * 0.5f, panelWidth, panelHeight);
            GUI.Box(panel, GUIContent.none, menuPanelStyle);

            float inset = Mathf.Min(44f, panelWidth * 0.09f);
            GUILayout.BeginArea(new Rect(panel.x + inset, panel.y + 24f,
                panel.width - inset * 2f, panel.height - 48f));
            GUILayout.Space(22f);
            GUILayout.Label("AEROFORGE", menuTitleStyle, GUILayout.Height(58f));
            GUILayout.Space(3f);
            GUILayout.Label("FLIGHT ENGINEERING SANDBOX", menuSubtitleStyle, GUILayout.Height(25f));
            GUILayout.Space(24f);
            GUILayout.Label("Собирай самолёты и дроны или создавай собственные 3D-миры.",
                menuBodyStyle, GUILayout.Height(58f));
            GUILayout.Space(18f);

            if (GUILayout.Button("КОНСТРУКТОР И КАРТЫ ИСПЫТАНИЙ", menuButtonStyle))
                showMapSelection = true;

            GUILayout.Space(10f);
            if (GUILayout.Button("СВОБОДНЫЙ РЕДАКТОР", menuButtonStyle))
                BeginCreativeEditor();

            GUILayout.Space(10f);
            if (GUILayout.Button("СЕТЕВАЯ ИГРА", menuButtonStyle))
                OpenMultiplayerMenu();

            GUILayout.Space(8f);
            if (GUILayout.Button("НАСТРОЙКИ ГРАФИКИ", menuExitButtonStyle))
                showSettings = true;

            GUILayout.Space(8f);
            DrawUpdateControls(menuExitButtonStyle, true);

            if (GUILayout.Button("ВЫХОД", menuExitButtonStyle))
                Application.Quit();

            GUILayout.FlexibleSpace();
            GUILayout.Label("AEROFORGE  •  v" + Application.version + "  •  FLIGHT ENGINEERING", menuFooterStyle,
                GUILayout.Height(20f));
            GUILayout.EndArea();
        }


        private void DrawSettingsMenu()
        {
            EnsureStyles();
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), overlayTexture);
            float panelWidth = Mathf.Min(620f, Screen.width - 32f);
            float panelHeight = Mathf.Min(600f, Screen.height - 32f);
            Rect panel = new Rect((Screen.width - panelWidth) * 0.5f,
                (Screen.height - panelHeight) * 0.5f, panelWidth, panelHeight);
            GUI.Box(panel, GUIContent.none, menuPanelStyle);
            float inset = 42f;
            GUILayout.BeginArea(new Rect(panel.x + inset, panel.y + 26f,
                panel.width - inset * 2f, panel.height - 52f));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("← НАЗАД", menuExitButtonStyle, GUILayout.Width(136f)))
                showSettings = false;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Space(14f);
            GUILayout.Label("ГРАФИКА И ЭКРАН", menuTitleStyle, GUILayout.Height(58f));
            GUILayout.Label("Настрой визуальное качество и производительность.",
                menuBodyStyle, GUILayout.Height(44f));
            GUILayout.Space(16f);
            GUILayout.Label("ПРЕСЕТ КАЧЕСТВА", menuSubtitleStyle, GUILayout.Height(28f));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("ПРОИЗВОДИТЕЛЬНОСТЬ", menuExitButtonStyle))
                AeroForgeGraphics.SetPreset(0, mainCamera);
            if (GUILayout.Button("ВЫСОКОЕ", menuExitButtonStyle))
                AeroForgeGraphics.SetPreset(1, mainCamera);
            if (GUILayout.Button("УЛЬТРА", menuButtonStyle))
                AeroForgeGraphics.SetPreset(2, mainCamera);
            GUILayout.EndHorizontal();
            GUILayout.Space(12f);
            GUILayout.Label("СЕЙЧАС: " + AeroForgeGraphics.CurrentPresetName,
                menuSubtitleStyle, GUILayout.Height(28f));
            GUILayout.Label(AeroForgeGraphics.CurrentPresetDescription,
                hintStyle, GUILayout.MinHeight(48f));
            GUILayout.Space(18f);
            string screenMode = Screen.fullScreen ? "ПОЛНЫЙ ЭКРАН: ВКЛ" : "ПОЛНЫЙ ЭКРАН: ВЫКЛ";
            if (GUILayout.Button(screenMode, menuExitButtonStyle))
                Screen.fullScreen = !Screen.fullScreen;
            GUILayout.Space(14f);
            GUILayout.Label("ОБНОВЛЕНИЯ", menuSubtitleStyle, GUILayout.Height(26f));
            DrawUpdateControls(menuExitButtonStyle, true);
            GUILayout.FlexibleSpace();
            GUILayout.Label("Настройки сохраняются автоматически.", menuFooterStyle,
                GUILayout.Height(22f));
            GUILayout.EndArea();
        }

        private void OpenMultiplayerMenu()
        {
            showMultiplayerMenu = true;
            NetworkSession session = NetworkSession.Create(this);
            nextLobbyRefreshTime = Time.unscaledTime + 15f;
            session.InitializeLobbyBrowser(this);
        }

        private void DrawMultiplayerMenu()
        {
            EnsureStyles();
            NetworkSession session = NetworkSession.Create(this);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), overlayTexture);

            float panelWidth = Mathf.Min(700f, Screen.width - 32f);
            float panelHeight = Mathf.Min(650f, Screen.height - 32f);
            Rect panel = new Rect((Screen.width - panelWidth) * 0.5f,
                (Screen.height - panelHeight) * 0.5f, panelWidth, panelHeight);
            GUI.Box(panel, GUIContent.none, menuPanelStyle);

            float inset = Mathf.Min(38f, panelWidth * 0.07f);
            GUILayout.BeginArea(new Rect(panel.x + inset, panel.y + 20f,
                panel.width - inset * 2f, panel.height - 40f));

            // Keep the back control at the top so it remains visible with long lobby lists.
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("← НАЗАД", menuExitButtonStyle, GUILayout.Width(136f)))
            {
                showMultiplayerMenu = false;
                multiplayerStatus = "Список комнат закрыт";
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);

            GUILayout.Label("ПУБЛИЧНЫЕ КОМНАТЫ", menuTitleStyle, GUILayout.Height(58f));
            GUILayout.Label("Игроки со всего мира могут найти твоё лобби", menuSubtitleStyle,
                GUILayout.Height(26f));
            GUILayout.Space(10f);

            GUILayout.Label(session.Status, menuBodyStyle, GUILayout.MinHeight(38f));

            if (session.CurrentLobby != null && session.IsOnline)
            {
                GUILayout.Label("ТЫ В КОМНАТЕ: " + session.CurrentLobby.Name, menuSubtitleStyle);
                GUILayout.Label("Код приглашения: " + session.CurrentLobby.LobbyCode, menuBodyStyle);
                GUILayout.Label("Подключённых игроков: " + session.PlayerCount + " / " +
                    session.CurrentLobby.MaxPlayers, hintStyle);
                if (GUILayout.Button("ОТКЛЮЧИТЬСЯ И ЗАКРЫТЬ КОМНАТУ", menuExitButtonStyle))
                    session.Disconnect();
            }
            else
            {
                GUILayout.Label("СОЗДАТЬ ОТКРЫТУЮ КОМНАТУ", menuSubtitleStyle);
                multiplayerLobbyName = GUILayout.TextField(multiplayerLobbyName,
                    GUILayout.Height(34f));

                GUILayout.BeginHorizontal();
                GUI.enabled = !session.IsBusy;
                if (GUILayout.Button("СОЗДАТЬ ЛОББИ", menuButtonStyle))
                    session.CreatePublicLobbyAsync(multiplayerLobbyName, this);

                if (GUILayout.Button("ОБНОВИТЬ СПИСОК", menuExitButtonStyle))
                    session.RefreshPublicLobbiesAsync();
                GUI.enabled = true;
                GUILayout.EndHorizontal();

                GUILayout.Space(10f);
                GUILayout.Label("НАЙДЕННЫЕ КОМНАТЫ", menuSubtitleStyle);
                GUILayout.BeginVertical(menuPanelStyle);
                multiplayerLobbyScroll = GUILayout.BeginScrollView(
                    multiplayerLobbyScroll, GUILayout.Height(260f));

                if (session.PublicLobbies.Count == 0)
                {
                    GUILayout.Label("Пока нет открытых комнат. Нажми «Обновить список» или создай свою.",
                        menuBodyStyle, GUILayout.MinHeight(56f));
                }
                else
                {
                    foreach (var lobby in session.PublicLobbies)
                    {
                        GUILayout.BeginHorizontal();
                        GUILayout.BeginVertical();
                        GUILayout.Label(lobby.Name, menuSubtitleStyle);
                        int currentPlayers = lobby.MaxPlayers - lobby.AvailableSlots;
                        GUILayout.Label("Игроков: " + currentPlayers + " / " +
                            lobby.MaxPlayers + "   •   " + lobby.LobbyCode, hintStyle);
                        GUILayout.EndVertical();

                        GUI.enabled = !session.IsBusy;
                        if (GUILayout.Button("ВОЙТИ", menuButtonStyle, GUILayout.Width(118f)))
                            session.JoinPublicLobbyAsync(lobby.Id, this);
                        GUI.enabled = true;
                        GUILayout.EndHorizontal();
                        GUILayout.Space(6f);
                    }
                }

                GUILayout.EndScrollView();
                GUILayout.EndVertical();
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label("Комнаты видны пользователям той же сборки и Unity Cloud Project.",
                hintStyle, GUILayout.MinHeight(28f));
            GUILayout.EndArea();
        }

        public void OnNetworkConnected()
        {
            multiplayerStatus = NetworkSession.Instance != null
                ? NetworkSession.Instance.Status : "Подключено";
            showMultiplayerMenu = false;
            BeginCreativeEditor();
        }

        public void OnNetworkConnectionFailed(string message)
        {
            multiplayerStatus = message;
        }


        private string adminItemStatus = "Выдай предметы через F8";

        private void DrawAdminItemQuickbar(bool flying)
        {
            AdminItemInventory inventory = AdminItemInventory.Instance;
            if (inventory == null) return;

            float width = Mathf.Min(330f, Mathf.Max(250f, Screen.width - 360f));
            const float height = 292f;
            float x = Mathf.Max(350f, Screen.width - width - 18f);
            float y = Mathf.Max(140f, Screen.height - height - 18f);
            GUI.Box(new Rect(x, y, width, height), GUIContent.none, menuPanelStyle);

            GUILayout.BeginArea(new Rect(x + 12f, y + 9f, width - 24f, height - 18f));
            GUILayout.Label("ИНВЕНТАРЬ ADMIN", menuSubtitleStyle);
            GUILayout.Label("«На самолёт» крепит модуль. «В мир» — ставит его в выбранную точку.", hintStyle);
            GUILayout.Space(4f);

            bool previousEnabled = GUI.enabled;
            bool canInstall = builder != null && builder.Controller != null && !flying;
            DrawAdminItemRow(AdminItemType.SuperEngine, canInstall, previousEnabled);
            DrawAdminItemRow(AdminItemType.HyperEngine, canInstall, previousEnabled);
            DrawAdminItemRow(AdminItemType.TitanWing, canInstall, previousEnabled);
            DrawAdminItemRow(AdminItemType.SuperRotor, canInstall, previousEnabled);
            GUI.enabled = previousEnabled;

            if (placingAdminItem.HasValue)
            {
                GUILayout.Space(3f);
                if (GUILayout.Button("ОТМЕНИТЬ РАЗМЕЩЕНИЕ  (Esc)", menuExitButtonStyle,
                    GUILayout.Height(30f)))
                    CancelAdminItemPlacement();
            }

            GUILayout.Space(3f);
            GUILayout.Label(adminItemStatus, hintStyle);
            GUILayout.EndArea();
        }

        private void InstallAdminItem(AdminItemType item)
        {
            if (builder == null || builder.Controller == null ||
                builder.Controller.FlightEnabled)
            {
                adminItemStatus = "Чтобы крепить модуль, вернись в конструктор";
                return;
            }

            if (builder.TryInstallAdminItem(item))
                adminItemStatus = "Установлено на самолёт: " + AdminItemInventory.DisplayName(item);
            else
                adminItemStatus = "Нет предмета или слот ротора заполнен";
        }

        private void OnGUI()
        {
            if (!gameStarted)
            {
                if (showMultiplayerMenu) DrawMultiplayerMenu();
                else if (showMapSelection) DrawMapSelectionMenu();
                else if (showSettings) DrawSettingsMenu();
                else DrawMainMenu();
                return;
            }

            EnsureStyles();
            if (builder == null || builder.Controller == null)
            {
                DrawAdminItemQuickbar(false);
                DrawSessionMenuButton();
                return;
            }
            CraftController craft = builder.Controller;
            bool flying = craft.FlightEnabled;

            float hudHeight = flying ? 350f : Mathf.Min(Screen.height - 36f, 760f);
            GUI.Box(new Rect(18f, 18f, 326f, hudHeight), GUIContent.none, menuPanelStyle);
            GUILayout.BeginArea(new Rect(34f, 28f, 294f, hudHeight - 22f));
            constructorScroll = GUILayout.BeginScrollView(constructorScroll);
            GUILayout.Label("AEROFORGE  /  FLIGHT DECK", menuSubtitleStyle);
            GUILayout.Label(flying ? "ПОЛЁТНЫЕ ИСПЫТАНИЯ" : "СБОРКА ЛЕТАТЕЛЬНОГО АППАРАТА", titleStyle, GUILayout.Height(36f));
            GUILayout.Label(flying ? "СИСТЕМЫ ПОЛЁТА" : "МОДУЛИ КОНСТРУКЦИИ", menuSubtitleStyle);
            GUILayout.Space(6f);
            if (!flying)
            {
                GUILayout.Label("Добавляй секции и проверяй свою конструкцию.", hintStyle);
                GUILayout.Space(8f);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("+ КРЫЛО", buttonStyle)) builder.AddWingPair();
                if (GUILayout.Button("+ ДВИГАТЕЛЬ", buttonStyle)) builder.AddEngine();
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("+ РОТОР", buttonStyle)) builder.AddRotor();
                if (GUILayout.Button("+ АКБ", buttonStyle)) builder.AddBattery();
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("+ ХВОСТ", buttonStyle)) builder.AddTail();
                if (GUILayout.Button("+ КАМЕРА", buttonStyle)) builder.AddCamera();
                GUILayout.EndHorizontal();

                GUILayout.Space(8f);
                GUILayout.Label("ГОТОВЫЕ КОНСТРУКЦИИ", menuSubtitleStyle);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("ТРЕНЕР", buttonStyle)) builder.ApplyPreset(0);
                if (GUILayout.Button("КВАДРОКОПТЕР", buttonStyle)) builder.ApplyPreset(1);
                if (GUILayout.Button("ПЛАНЁР", buttonStyle)) builder.ApplyPreset(2);
                GUILayout.EndHorizontal();

                GUILayout.Space(8f);
                GUILayout.Label("РЕДАКТОР МОДУЛЕЙ", menuSubtitleStyle);
                GUILayout.Label("Выбрано: " + builder.SelectedPartName, hintStyle);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("◀ ПРЕД.", buttonStyle)) builder.SelectPart(-1);
                if (GUILayout.Button("СЛЕД. ▶", buttonStyle)) builder.SelectPart(1);
                if (GUILayout.Button("ЗЕРКАЛО", buttonStyle)) builder.MirrorSelected();
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("X−", buttonStyle)) builder.MoveSelected(Vector3.left * 0.15f);
                if (GUILayout.Button("X+", buttonStyle)) builder.MoveSelected(Vector3.right * 0.15f);
                if (GUILayout.Button("Y−", buttonStyle)) builder.MoveSelected(Vector3.down * 0.15f);
                if (GUILayout.Button("Y+", buttonStyle)) builder.MoveSelected(Vector3.up * 0.15f);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Z−", buttonStyle)) builder.MoveSelected(Vector3.back * 0.15f);
                if (GUILayout.Button("Z+", buttonStyle)) builder.MoveSelected(Vector3.forward * 0.15f);
                if (GUILayout.Button("ПОВЕРНУТЬ −", buttonStyle)) builder.RotateSelected(Vector3.up * -5f);
                if (GUILayout.Button("ПОВЕРНУТЬ +", buttonStyle)) builder.RotateSelected(Vector3.up * 5f);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("МАСШТАБ −", buttonStyle)) builder.ScaleSelected(0.92f);
                if (GUILayout.Button("МАСШТАБ +", buttonStyle)) builder.ScaleSelected(1.08f);
                if (GUILayout.Button("УДАЛИТЬ МОДУЛЬ", menuExitButtonStyle)) builder.RemoveSelected();
                GUILayout.EndHorizontal();
                Vector3 centerOfMass = builder.EstimatedCenterOfMassLocal;
                GUILayout.Label("МАССА: " + builder.EstimatedTotalMass.ToString("0.0") + " кг  •  ЦТ: " +
                    centerOfMass.x.ToString("0.00") + ", " + centerOfMass.y.ToString("0.00") + ", " +
                    centerOfMass.z.ToString("0.00"), hintStyle);
                GUILayout.Space(7f);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("СОХРАНИТЬ", buttonStyle)) builder.SaveDesign();
                if (GUILayout.Button("ЗАГРУЗИТЬ", buttonStyle)) builder.LoadDesign();
                GUILayout.EndHorizontal();
                if (GUILayout.Button("ОЧИСТИТЬ КОНСТРУКЦИЮ", menuExitButtonStyle)) builder.ClearParts();
                if (GUILayout.Button("ВОССТАНОВИТЬ САМОЛЁТ", menuExitButtonStyle)) RespawnAircraft();
                GUILayout.Space(8f);
                GUILayout.Label("УСТАНОВЛЕНО МОДУЛЕЙ", menuSubtitleStyle);
                GUILayout.Label(builder.PartCount.ToString(), menuTitleStyle, GUILayout.Height(48f));
                if (GUILayout.Button("▶  НАЧАТЬ ИСПЫТАНИЯ", menuButtonStyle)) craft.SetFlightEnabled(true);
            }
            else
            {
                GUILayout.BeginVertical(menuPanelStyle);
                GUILayout.Label("СКОРОСТЬ", menuSubtitleStyle);
                GUILayout.Label(craft.SpeedKmh.ToString("0") + "  км/ч", menuTitleStyle, GUILayout.Height(48f));
                GUILayout.Label("ГАЗ: " + craft.ThrottlePercent +
                    "%  •  Shift / Ctrl", menuSubtitleStyle);
                GUILayout.Label("ПОДЪЁМ: " + craft.CurrentLiftForce.ToString("0") +
                    " Н  •  ВЕС: " + craft.CurrentWeightNewtons.ToString("0") + " Н", hintStyle);
                GUILayout.Label("КРЫЛЬЯ: " + craft.CurrentWingLiftForce.ToString("0") +
                    " Н  •  РОТОРЫ: " + craft.CurrentRotorLiftForce.ToString("0") + " Н",
                    hintStyle);
                GUILayout.Label("ТЯГА ДВИГАТЕЛЕЙ: " +
                    craft.CurrentEngineThrustForce.ToString("0") + " Н", hintStyle);
                GUILayout.Label("ТЯГА РОТОРОВ: " +
                    craft.CurrentRotorThrustForce.ToString("0") + " Н", hintStyle);
                GUILayout.Label("ВЫСОТА  " + craft.Altitude.ToString("0.0") + " м", labelStyle);
                GUILayout.Label("МОДУЛЕЙ  " + builder.PartCount + "  •  ДВИГАТЕЛИ / КРЫЛЬЯ", hintStyle);
                AircraftLandingGear gear = builder.LandingGear;
                if (gear != null)
                    GUILayout.Label("КОЛЁСА: " + gear.GroundedWheelCount + "/3  •  " +
                        (gear.IsGrounded ? "КОНТАКТ С ПОЛОСОЙ" : "В ВОЗДУХЕ"), hintStyle);
                GUILayout.Label(TestRangeMapBuilder.GetMapName(selectedTestMap) + "  •  КП " +
                    checkpointProgress + "/" + checkpointCount, menuSubtitleStyle);
                float elapsed = (mapCompletedAt > 0f ? mapCompletedAt : Time.time) - mapStartedAt;
                GUILayout.Label(mapCompletedAt > 0f
                    ? "МАРШРУТ ПРОЙДЕН  •  " + elapsed.ToString("0.0") + " сек"
                    : "ВРЕМЯ  " + elapsed.ToString("0.0") + " сек", hintStyle);
                GUILayout.EndVertical();
                GUILayout.Space(8f);
                if (GUILayout.Button("ВЕРНУТЬСЯ В КОНСТРУКТОР", menuExitButtonStyle)) craft.SetFlightEnabled(false);
                if (GUILayout.Button("РЕСПАВН САМОЛЁТА", menuButtonStyle)) RespawnAircraft();
                GUILayout.Space(8f);
                GUILayout.Label("W / S — тангаж     A / D — крен", hintStyle);
                GUILayout.Label("Shift — увеличить газ     Ctrl — уменьшить газ", hintStyle);
                GUILayout.Label("Q / E — рыскание", hintStyle);
                GUILayout.Label("Space — тормоз     Q / E — руление на земле", hintStyle);
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            DrawAdminItemQuickbar(flying);
            DrawSessionMenuButton();
            GUI.Label(new Rect(18f, Screen.height - 30f, 760f, 22f), "AeroForge  •  W/S тангаж  •  A/D крен  •  Q/E рыскание  •  Shift/Ctrl тяга", hintStyle);
        }
    }
}