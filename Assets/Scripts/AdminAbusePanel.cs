using UnityEngine;

namespace AeroForge
{
    /// <summary>
    /// Host-only chaos tools for private fun in AeroForge sessions.
    /// Network commands are validated by the server before being broadcast.
    /// </summary>
    public sealed class AdminAbusePanel : MonoBehaviour
    {
        private const int ExplosionCommand = 0;
        private const int MeteorCommand = 1;
        private const int GravityCommand = 2;
        private const int LaunchCommand = 3;
        private const int TurboCommand = 4;
        private const int GiantCommand = 5;
        private const int ResetCommand = 6;

        private static Vector3 defaultGravity;
        private static bool gravityCaptured;
        private static bool lowGravityActive;
        private static bool turboActive;
        private static bool giantActive;

        private GameBootstrap bootstrap;
        private bool isOpen;
        private string statusMessage = "Админ-команды готовы";
        private GUIStyle panelStyle;
        private GUIStyle headingStyle;
        private GUIStyle hintStyle;
        private GUIStyle buttonStyle;
        private GUIStyle statusStyle;
        private Texture2D panelTexture;
        private Texture2D buttonTexture;
        private Texture2D buttonHoverTexture;
        private Vector2 adminScroll;

        public bool IsOpen => isOpen;

        public void Initialize(GameBootstrap owner)
        {
            bootstrap = owner;
            CaptureDefaultGravity();
        }

        private void Awake()
        {
            AeroForgeAtmosphere.Initialize();
            CaptureDefaultGravity();
        }

        private static void CaptureDefaultGravity()
        {
            if (gravityCaptured) return;
            defaultGravity = Physics.gravity;
            gravityCaptured = true;
        }

        private bool CanUseAdmin
        {
            get
            {
                if (bootstrap == null || !bootstrap.IsGameStarted) return false;

                NetworkSession session = NetworkSession.Instance;
                if (session != null && session.IsOnline)
                    return NetworkPlayerAvatar.Local != null &&
                        NetworkPlayerAvatar.Local.HasAdminRank;

                return true;
            }
        }

        private void Update()
        {
            if (!CanUseAdmin)
            {
                isOpen = false;
                return;
            }

            if (Input.GetKeyDown(KeyCode.F8))
                isOpen = !isOpen;

            if (isOpen && Input.GetKeyDown(KeyCode.Escape))
                isOpen = false;
        }

        private void OnGUI()
        {
            if (!CanUseAdmin) return;
            EnsureStyles();

            if (!isOpen)
            {
                float toggleY = Mathf.Min(204f, Mathf.Max(48f, Screen.height - 76f));
                if (GUI.Button(new Rect(Screen.width - 142f, toggleY, 126f, 30f),
                    "ADMIN  •  F8", buttonStyle))
                    isOpen = true;
                return;
            }

            float width = Mathf.Min(390f, Screen.width - 24f);
            float y = Mathf.Min(204f, Mathf.Max(48f, Screen.height - 76f));
            float height = Mathf.Max(160f, Mathf.Min(540f, Screen.height - y - 18f));
            float x = Screen.width - width - 12f;
            GUI.Box(new Rect(x, y, width, height), GUIContent.none, panelStyle);

            GUILayout.BeginArea(new Rect(x + 16f, y + 12f, width - 32f, height - 24f));
            adminScroll = GUILayout.BeginScrollView(adminScroll);
            GUILayout.BeginHorizontal();
            GUILayout.Label("ADMIN ABUSE", headingStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("ЗАКРЫТЬ", buttonStyle, GUILayout.Width(82f), GUILayout.Height(28f)))
                isOpen = false;
            GUILayout.EndHorizontal();

            GUILayout.Label(GetLocalRankText() + "  •  F8 — открыть / закрыть", hintStyle);
            GUILayout.Space(10f);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("ВЗРЫВ ВОКРУГ", buttonStyle, GUILayout.Height(42f)))
                Execute(ExplosionCommand);
            if (GUILayout.Button("МЕТЕОРИТНЫЙ УДАР", buttonStyle, GUILayout.Height(42f)))
                Execute(MeteorCommand);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(lowGravityActive ? "ВЕРНУТЬ ГРАВИТАЦИЮ" : "ЛУННАЯ ГРАВИТАЦИЯ",
                buttonStyle, GUILayout.Height(42f)))
                Execute(GravityCommand);
            if (GUILayout.Button("ЗАПУСТИТЬ ВСЕХ", buttonStyle, GUILayout.Height(42f)))
                Execute(LaunchCommand);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(turboActive ? "ВЫКЛЮЧИТЬ ТУРБО" : "ТУРБО x3",
                buttonStyle, GUILayout.Height(42f)))
                Execute(TurboCommand);
            if (GUILayout.Button(giantActive ? "ВЕРНУТЬ РАЗМЕР" : "ГИГАНТСКИЕ ПИЛОТЫ",
                buttonStyle, GUILayout.Height(42f)))
                Execute(GiantCommand);
            GUILayout.EndHorizontal();

            GUILayout.Space(5f);
            if (GUILayout.Button("СБРОСИТЬ ВСЕ ЭФФЕКТЫ", buttonStyle, GUILayout.Height(38f)))
                Execute(ResetCommand);

            GUILayout.Space(12f);
            GUILayout.Label("ЛИМИТИРОВАННЫЕ ПРЕДМЕТЫ", headingStyle);
            NetworkSession session = NetworkSession.Instance;
            bool online = session != null && session.IsOnline;
            bool roomOwner = !online || (session.Manager != null && session.Manager.IsHost);

            if (!online)
            {
                GUILayout.Label("Одиночная игра: предметы добавляются тебе.", hintStyle);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("СУПЕРДВИГАТЕЛЬ +1", buttonStyle, GUILayout.Height(38f)))
                    GrantItem(AdminItemType.SuperEngine);
                if (GUILayout.Button("ГИПЕРДВИГАТЕЛЬ +1", buttonStyle, GUILayout.Height(38f)))
                    GrantItem(AdminItemType.HyperEngine);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("ТИТАН-КРЫЛО +1", buttonStyle, GUILayout.Height(38f)))
                    GrantItem(AdminItemType.TitanWing);
                if (GUILayout.Button("СУПЕРРОТОР +1", buttonStyle, GUILayout.Height(38f)))
                    GrantItem(AdminItemType.SuperRotor);
                GUILayout.EndHorizontal();
            }
            else if (roomOwner)
            {
                DrawPlayerManagement();
            }
            else
            {
                GUILayout.Label("Выдавать предметы и ранги может только владелец комнаты.", hintStyle);
            }

            GUILayout.Space(7f);
            GUILayout.Label(statusMessage, statusStyle);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }



        private ulong selectedPlayerClientId;
        private bool hasSelectedPlayer;

        private string GetLocalRankText()
        {
            NetworkSession session = NetworkSession.Instance;
            if (session == null || !session.IsOnline) return "РАНГ: АДМИН (ОДИНОЧНАЯ ИГРА)";
            NetworkPlayerAvatar local = NetworkPlayerAvatar.Local;
            if (local == null) return "РАНГ: ПРОВЕРКА...";
            return "РАНГ: " + (local.IsRoomOwner ? "ВЛАДЕЛЕЦ / АДМИН" :
                (local.HasAdminRank ? "АДМИН" : "ИГРОК"));
        }

        private void DrawPlayerManagement()
        {
            GUILayout.Label("УПРАВЛЕНИЕ ИГРОКАМИ", headingStyle);
            GUILayout.Label("Выбери игрока, чтобы выдать ему предмет или ранг.", hintStyle);

            NetworkPlayerAvatar[] players = FindObjectsOfType<NetworkPlayerAvatar>();
            NetworkPlayerAvatar selected = null;

            foreach (NetworkPlayerAvatar player in players)
            {
                if (player == null || !player.IsSpawned) continue;

                GUILayout.BeginHorizontal();
                string rank = player.IsRoomOwner ? "ВЛАДЕЛЕЦ" :
                    (player.HasAdminRank ? "АДМИН" : "ИГРОК");
                GUILayout.Label("#" + player.PlayerClientId + "  " + rank,
                    hintStyle, GUILayout.Width(178f));

                if (!player.IsRoomOwner)
                {
                    if (GUILayout.Button(player.HasAdminRank ? "СНЯТЬ АДМИНА" : "ВЫДАТЬ АДМИНКУ",
                        buttonStyle, GUILayout.Height(30f), GUILayout.Width(116f)))
                        SetPlayerAdmin(player.PlayerClientId, !player.HasAdminRank);
                }
                else
                {
                    GUILayout.Label("ТЫ", hintStyle, GUILayout.Width(116f));
                }
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(selectedPlayerClientId == player.PlayerClientId &&
                    hasSelectedPlayer ? "ВЫБРАН" : "ВЫБРАТЬ",
                    buttonStyle, GUILayout.Height(26f), GUILayout.Width(116f)))
                {
                    selectedPlayerClientId = player.PlayerClientId;
                    hasSelectedPlayer = true;
                }
                GUILayout.EndHorizontal();

                if (hasSelectedPlayer && selectedPlayerClientId == player.PlayerClientId)
                    selected = player;
            }

            if (hasSelectedPlayer && selected == null)
                hasSelectedPlayer = false;

            if (selected != null)
            {
                GUILayout.Space(5f);
                GUILayout.Label("ВЫДАЧА ДЛЯ ИГРОКА #" + selected.PlayerClientId, hintStyle);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("СУПЕРДВИГАТЕЛЬ +1", buttonStyle, GUILayout.Height(34f)))
                    GrantItemToPlayer(selected.PlayerClientId, AdminItemType.SuperEngine);
                if (GUILayout.Button("ГИПЕРДВИГАТЕЛЬ +1", buttonStyle, GUILayout.Height(34f)))
                    GrantItemToPlayer(selected.PlayerClientId, AdminItemType.HyperEngine);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("ТИТАН-КРЫЛО +1", buttonStyle, GUILayout.Height(34f)))
                    GrantItemToPlayer(selected.PlayerClientId, AdminItemType.TitanWing);
                if (GUILayout.Button("СУПЕРРОТОР +1", buttonStyle, GUILayout.Height(34f)))
                    GrantItemToPlayer(selected.PlayerClientId, AdminItemType.SuperRotor);
                GUILayout.EndHorizontal();
            }
        }

        private void SetPlayerAdmin(ulong clientId, bool makeAdmin)
        {
            NetworkPlayerAvatar local = NetworkPlayerAvatar.Local;
            NetworkSession session = NetworkSession.Instance;
            if (local == null || session == null || session.Manager == null ||
                !session.Manager.IsHost)
            {
                statusMessage = "Ранг может менять только владелец комнаты";
                return;
            }

            local.RequestSetAdminRoleServerRpc(clientId, makeAdmin);
            statusMessage = makeAdmin
                ? "Назначение ранга АДМИН отправлено серверу"
                : "Снятие ранга АДМИН отправлено серверу";
        }

        private void GrantItemToPlayer(ulong clientId, AdminItemType item)
        {
            NetworkPlayerAvatar local = NetworkPlayerAvatar.Local;
            NetworkSession session = NetworkSession.Instance;
            if (local == null || session == null || session.Manager == null ||
                !session.Manager.IsHost)
            {
                statusMessage = "Предметы выдаёт только владелец комнаты";
                return;
            }

            local.RequestGrantAdminItemServerRpc(clientId, (int)item, 1);
            statusMessage = AdminItemInventory.DisplayName(item) + " отправлен игроку #" + clientId;
        }

        private void GrantItem(AdminItemType item)
        {
            AdminItemInventory inventory = AdminItemInventory.Instance;
            if (inventory == null)
            {
                statusMessage = "Инвентарь ещё не создан";
                return;
            }

            inventory.AddItem(item, 1);
            statusMessage = "Получен предмет: " + AdminItemInventory.DisplayName(item);
        }

        private void Execute(int command)
        {
            Vector3 origin = GetActionOrigin();
            NetworkSession session = NetworkSession.Instance;

            if (session != null && session.IsOnline)
            {
                if (session.Manager == null || NetworkPlayerAvatar.Local == null ||
                    !NetworkPlayerAvatar.Local.HasAdminRank)
                {
                    statusMessage = "Команда доступна только администраторам";
                    return;
                }

                NetworkPlayerAvatar.Local.RequestAdminCommandServerRpc(command, origin);
                statusMessage = "Команда отправлена всем игрокам";
                return;
            }

            ApplyCommandLocally(command, origin);
            statusMessage = GetCommandStatus(command);
        }

        private static Vector3 GetActionOrigin()
        {
            if (NetworkPlayerAvatar.Local != null)
                return NetworkPlayerAvatar.Local.transform.position;

            Camera camera = Camera.main;
            return camera != null
                ? camera.transform.position + camera.transform.forward * 10f
                : Vector3.zero;
        }

        public static void ApplyCommandLocally(int command, Vector3 origin)
        {
            CaptureDefaultGravity();

            switch (command)
            {
                case ExplosionCommand:
                    ApplyExplosion(origin);
                    break;

                case MeteorCommand:
                    SpawnMeteor(origin);
                    break;

                case GravityCommand:
                    lowGravityActive = !lowGravityActive;
                    Physics.gravity = lowGravityActive
                        ? new Vector3(defaultGravity.x, -1.62f, defaultGravity.z)
                        : defaultGravity;
                    break;

                case LaunchCommand:
                    LaunchPlayersAndProps(origin);
                    break;

                case TurboCommand:
                    turboActive = !turboActive;
                    ApplyAvatarModifiers();
                    if (turboActive) BoostRigidbodies();
                    break;

                case GiantCommand:
                    giantActive = !giantActive;
                    ApplyAvatarModifiers();
                    break;

                case ResetCommand:
                    ResetEffects();
                    break;
            }
        }

        private static void ApplyExplosion(Vector3 origin)
        {
            Rigidbody[] bodies = FindObjectsOfType<Rigidbody>();
            foreach (Rigidbody body in bodies)
            {
                if (body == null || body.isKinematic) continue;
                if (Vector3.Distance(body.worldCenterOfMass, origin) > 65f) continue;
                body.AddExplosionForce(2200f, origin, 65f, 9f, ForceMode.Impulse);
            }

            GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "Admin Explosion Flash";
            flash.transform.position = origin;
            flash.transform.localScale = Vector3.one * 2.4f;
            Renderer renderer = flash.GetComponent<Renderer>();
            if (renderer != null)
                renderer.sharedMaterial = AeroForgeMaterials.Create(new Color(1f, 0.43f, 0.08f));
            Collider collider = flash.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            Destroy(flash, 0.22f);
        }

        private static void SpawnMeteor(Vector3 origin)
        {
            Vector3 spawnPosition = origin + new Vector3(
                Random.Range(-13f, 13f), 46f, Random.Range(-13f, 13f));

            GameObject meteor = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            meteor.name = "Admin Meteor";
            meteor.transform.position = spawnPosition;
            meteor.transform.localScale = Vector3.one * 3.2f;

            Renderer renderer = meteor.GetComponent<Renderer>();
            if (renderer != null)
                renderer.sharedMaterial = AeroForgeMaterials.Create(new Color(1f, 0.19f, 0.025f));

            BreakableProp breakable = meteor.AddComponent<BreakableProp>();
            breakable.ActivatePhysics();

            Rigidbody body = meteor.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.mass = 90f;
                body.drag = 0.025f;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                Vector3 target = origin + Vector3.up * 1.2f;
                body.velocity = (target - spawnPosition).normalized * 34f;
                body.angularVelocity = Random.insideUnitSphere * 7f;
                meteor.AddComponent<AeroForgeAtmosphericDrag>().Configure(0.47f);
            }

            Destroy(meteor, 20f);
        }

        private static void LaunchPlayersAndProps(Vector3 origin)
        {
            NetworkPlayerAvatar[] avatars = FindObjectsOfType<NetworkPlayerAvatar>();
            foreach (NetworkPlayerAvatar avatar in avatars)
                if (avatar != null) avatar.LaunchByAdmin();

            Rigidbody[] bodies = FindObjectsOfType<Rigidbody>();
            foreach (Rigidbody body in bodies)
            {
                if (body == null || body.isKinematic) continue;
                if (Vector3.Distance(body.worldCenterOfMass, origin) > 55f) continue;
                body.AddExplosionForce(1050f, origin - Vector3.down * 2f, 55f, 15f,
                    ForceMode.Impulse);
            }
        }

        private static void BoostRigidbodies()
        {
            Rigidbody[] bodies = FindObjectsOfType<Rigidbody>();
            foreach (Rigidbody body in bodies)
            {
                if (body == null || body.isKinematic) continue;
                body.velocity *= 1.8f;
            }
        }

        private static void ApplyAvatarModifiers()
        {
            NetworkPlayerAvatar[] avatars = FindObjectsOfType<NetworkPlayerAvatar>();
            foreach (NetworkPlayerAvatar avatar in avatars)
            {
                if (avatar == null) continue;
                avatar.SetAdminSpeedMultiplier(turboActive ? 3f : 1f);
                avatar.SetAdminGiantMode(giantActive);
            }
        }

        private static void ResetEffects()
        {
            Physics.gravity = defaultGravity;
            lowGravityActive = false;
            turboActive = false;
            giantActive = false;

            NetworkPlayerAvatar[] avatars = FindObjectsOfType<NetworkPlayerAvatar>();
            foreach (NetworkPlayerAvatar avatar in avatars)
                if (avatar != null) avatar.ResetAdminEffects();
        }

        private static string GetCommandStatus(int command)
        {
            switch (command)
            {
                case ExplosionCommand: return "БА-БАХ! Объекты отброшены взрывной волной";
                case MeteorCommand: return "Метеорит уже летит к площадке";
                case GravityCommand: return lowGravityActive ? "Лунная гравитация включена" : "Обычная гравитация восстановлена";
                case LaunchCommand: return "Все пилоты и объекты отправлены в полёт";
                case TurboCommand: return turboActive ? "Турбо x3 включено" : "Турбо выключено";
                case GiantCommand: return giantActive ? "Пилоты увеличены" : "Размер пилотов восстановлен";
                case ResetCommand: return "Все эффекты сброшены";
                default: return "Команда выполнена";
            }
        }

        private void EnsureStyles()
        {
            if (panelStyle != null) return;

            panelTexture = MakeTexture(new Color(0.018f, 0.035f, 0.06f, 0.97f));
            buttonTexture = MakeTexture(new Color(0.07f, 0.25f, 0.4f, 1f));
            buttonHoverTexture = MakeTexture(new Color(0.11f, 0.42f, 0.63f, 1f));

            panelStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = panelTexture },
                border = new RectOffset(14, 14, 14, 14),
                padding = new RectOffset(12, 12, 12, 12)
            };

            headingStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 19,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };

            hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                normal = { textColor = new Color(0.68f, 0.79f, 0.89f) }
            };

            buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { background = buttonTexture, textColor = Color.white },
                hover = { background = buttonHoverTexture, textColor = Color.white },
                active = { background = buttonHoverTexture, textColor = Color.white }
            };

            statusStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                wordWrap = true,
                normal = { textColor = new Color(0.35f, 0.82f, 1f) }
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

        private void OnDestroy()
        {
            if (panelTexture != null) Destroy(panelTexture);
            if (buttonTexture != null) Destroy(buttonTexture);
            if (buttonHoverTexture != null) Destroy(buttonHoverTexture);
        }
    }
}
