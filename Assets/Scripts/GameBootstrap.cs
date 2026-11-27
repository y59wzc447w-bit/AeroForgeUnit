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
        private string multiplayerLobbyName = "AeroForge Room";
        private string multiplayerStatus = "Загружаю список открытых комнат...";
        private Vector2 multiplayerLobbyScroll;
        private float nextLobbyRefreshTime;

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
            SetupMainMenu();
        }

        private void Update()
        {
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

            GameObject sun = new GameObject("Menu Sun");
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.25f;
            sun.transform.rotation = Quaternion.Euler(38f, -28f, 0f);

            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            mainCamera = cameraObject.AddComponent<Camera>();
            mainCamera.fieldOfView = 42f;
            mainCamera.nearClipPlane = 0.1f;
            mainCamera.farClipPlane = 500f;
            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = new Color(0.055f, 0.09f, 0.15f);
            cameraObject.AddComponent<AudioListener>();
            cameraObject.transform.position = new Vector3(7f, 4.2f, -9.5f);
            cameraObject.transform.LookAt(Vector3.zero);

            CreateMenuPreview();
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
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material material = new Material(shader);
            material.color = color;
            return material;
        }

        private void BeginGame()
        {
            if (gameStarted) return;
            gameStarted = true;

            if (menuPreview != null)
            {
                menuPreview.gameObject.SetActive(false);
                Destroy(menuPreview.gameObject);
            }

            CreateEnvironment();
            GameObject builderObject = new GameObject("Vehicle Builder");
            builder = builderObject.AddComponent<VehicleBuilder>();
            builder.Initialize();
            SetupGameCamera();
        }


        private void BeginCreativeEditor()
        {
            if (gameStarted) return;
            gameStarted = true;

            if (menuPreview != null)
            {
                menuPreview.gameObject.SetActive(false);
                Destroy(menuPreview.gameObject);
            }

            RenderSettings.fog = false;
            RenderSettings.ambientLight = new Color(0.55f, 0.59f, 0.66f);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Creative Ground";
            ground.transform.position = new Vector3(0f, -0.1f, 0f);
            ground.transform.localScale = new Vector3(12f, 1f, 12f);
            ground.GetComponent<Renderer>().material.color = new Color(0.19f, 0.23f, 0.28f);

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

        private void CreateEnvironment()
        {
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Test Range Ground";
            ground.transform.position = new Vector3(0f, -0.55f, 18f);
            ground.transform.localScale = new Vector3(24f, 1f, 38f);
            ground.GetComponent<Renderer>().material.color = new Color(0.24f, 0.34f, 0.27f);

            GameObject runway = GameObject.CreatePrimitive(PrimitiveType.Cube);
            runway.name = "Runway";
            runway.transform.position = new Vector3(0f, -0.39f, 18f);
            runway.transform.localScale = new Vector3(11f, 0.08f, 75f);
            runway.GetComponent<Renderer>().material.color = new Color(0.19f, 0.2f, 0.22f);

            for (int i = 0; i < 10; i++)
            {
                GameObject mark = GameObject.CreatePrimitive(PrimitiveType.Cube);
                mark.name = "Runway Marking";
                mark.transform.position = new Vector3(0f, -0.33f, -14f + i * 7f);
                mark.transform.localScale = new Vector3(0.18f, 0.025f, 3.2f);
                mark.GetComponent<Renderer>().material.color = Color.white;
                Destroy(mark.GetComponent<Collider>());
            }

            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.66f, 0.76f, 0.84f);
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.0025f;
        }

        private void SetupGameCamera()
        {
            if (mainCamera == null)
            {
                GameObject cameraObject = new GameObject("Main Camera");
                cameraObject.tag = "MainCamera";
                mainCamera = cameraObject.AddComponent<Camera>();
                cameraObject.AddComponent<AudioListener>();
            }

            mainCamera.fieldOfView = 70f;
            mainCamera.nearClipPlane = 0.1f;
            mainCamera.farClipPlane = 1200f;
            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = new Color(0.66f, 0.76f, 0.84f);

            ChaseCamera chase = mainCamera.GetComponent<ChaseCamera>();
            if (chase == null) chase = mainCamera.gameObject.AddComponent<ChaseCamera>();
            chase.Target = builder.CraftRoot;
            mainCamera.transform.position = new Vector3(0f, 7f, -13f);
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

            menuPanelStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = panelTexture },
                border = new RectOffset(18, 18, 18, 18)
            };
            menuTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 42,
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
                fontSize = 19,
                fontStyle = FontStyle.Bold,
                fixedHeight = 58,
                alignment = TextAnchor.MiddleCenter,
                normal = { background = primaryButtonTexture, textColor = Color.white },
                hover = { background = primaryHoverTexture, textColor = Color.white },
                active = { background = primaryHoverTexture, textColor = Color.white }
            };
            menuExitButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 15,
                fixedHeight = 46,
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

            if (GUILayout.Button("КОНСТРУКТОР САМОЛЁТОВ", menuButtonStyle))
                BeginGame();

            GUILayout.Space(10f);
            if (GUILayout.Button("СВОБОДНЫЙ РЕДАКТОР", menuButtonStyle))
                BeginCreativeEditor();

            GUILayout.Space(10f);
            if (GUILayout.Button("СЕТЕВАЯ ИГРА", menuButtonStyle))
                OpenMultiplayerMenu();

            GUILayout.Space(10f);
            if (GUILayout.Button("ВЫХОД", menuExitButtonStyle))
                Application.Quit();

            GUILayout.FlexibleSpace();
            GUILayout.Label("AEROForge  •  РАННЯЯ ВЕРСИЯ 0.1", menuFooterStyle,
                GUILayout.Height(20f));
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
                        GUILayout.Label(lobby.Name, selectedStyle);
                        int currentPlayers = lobby.MaxPlayers - lobby.AvailableSlots;
                        GUILayout.Label("Игроков: " + currentPlayers + " / " +
                            lobby.MaxPlayers + "   •   " + lobby.LobbyCode, smallStyle);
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

        private void OnGUI()
        {
            if (!gameStarted)
            {
                if (showMultiplayerMenu) DrawMultiplayerMenu();
                else DrawMainMenu();
                return;
            }

            if (builder == null || builder.Controller == null) return;
            EnsureStyles();
            CraftController craft = builder.Controller;
            bool flying = craft.FlightEnabled;

            GUI.Box(new Rect(14f, 14f, 290f, flying ? 184f : 440f), GUIContent.none);
            GUILayout.BeginArea(new Rect(27f, 22f, 264f, flying ? 168f : 422f));
            GUILayout.Label("AEROFORGE", titleStyle);
            GUILayout.Label(flying ? "РЕЖИМ ИСПЫТАНИЙ" : "КОНСТРУКТОР ТЕХНИКИ", labelStyle);
            GUILayout.Space(5f);

            if (!flying)
            {
                GUILayout.Label("Добавляй детали — собирай самолёт или дрон.", hintStyle);
                GUILayout.Space(7f);
                if (GUILayout.Button("+ Пара крыльев", buttonStyle)) builder.AddWingPair();
                if (GUILayout.Button("+ Двигатель", buttonStyle)) builder.AddEngine();
                if (GUILayout.Button("+ Ротор (до 4 шт.)", buttonStyle)) builder.AddRotor();
                if (GUILayout.Button("+ Батарея / аккумулятор", buttonStyle)) builder.AddBattery();
                if (GUILayout.Button("+ Хвостовое оперение", buttonStyle)) builder.AddTail();
                if (GUILayout.Button("+ Камера", buttonStyle)) builder.AddCamera();
                GUILayout.Space(5f);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Сохранить", buttonStyle)) builder.SaveDesign();
                if (GUILayout.Button("Загрузить", buttonStyle)) builder.LoadDesign();
                GUILayout.EndHorizontal();
                if (GUILayout.Button("ОЧИСТИТЬ СБОРКУ", buttonStyle)) builder.ClearParts();
                GUILayout.Space(6f);
                if (GUILayout.Button("▶ НАЧАТЬ ИСПЫТАНИЯ", buttonStyle)) craft.SetFlightEnabled(true);
                GUILayout.Label("Модулей установлено: " + builder.PartCount, hintStyle);
            }
            else
            {
                GUILayout.Label("Скорость: " + craft.SpeedKmh.ToString("0") + " км/ч", labelStyle);
                GUILayout.Label("Высота: " + craft.Altitude.ToString("0.0") + " м", labelStyle);
                GUILayout.Space(8f);
                if (GUILayout.Button("Вернуться в конструктор", buttonStyle)) craft.SetFlightEnabled(false);
                if (GUILayout.Button("Сбросить на площадку", buttonStyle)) builder.ResetCraft();
                GUILayout.Space(8f);
                GUILayout.Label("W / S — тангаж    A / D — крен", hintStyle);
                GUILayout.Label("Q / E — рыскание", hintStyle);
                GUILayout.Label("Shift — полный газ", hintStyle);
                GUILayout.Label("Ctrl — уменьшить тягу", hintStyle);
            }
            GUILayout.EndArea();

            GUI.Label(new Rect(16f, Screen.height - 28f, 600f, 22f),
                "AeroForge Prototype  •  Unity 3D  •  Упрощённая физика полёта", hintStyle);
        }
    }
}