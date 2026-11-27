using Unity.Netcode;
using UnityEngine;

namespace AeroForge
{
    /// <summary>Visible multiplayer pilot avatar with owner-authoritative movement.</summary>
    public sealed class NetworkPlayerAvatar : NetworkBehaviour
    {
        public static NetworkPlayerAvatar Local { get; private set; }

        public static int ActivePlayerCount
        {
            get
            {
                NetworkPlayerAvatar[] avatars = FindObjectsOfType<NetworkPlayerAvatar>();
                int count = 0;
                foreach (NetworkPlayerAvatar avatar in avatars)
                    if (avatar != null && avatar.IsSpawned) count++;
                return count;
            }
        }

        [SerializeField] private float moveSpeed = 7f;
        [SerializeField] private float fastMoveSpeed = 13f;
        [SerializeField] private float turnSpeed = 105f;

        private GameObject visualRoot;
        private GUIStyle labelStyle;
        private float adminSpeedMultiplier = 1f;
        private bool adminGiantMode;

        public override void OnNetworkSpawn()
        {
            // Derive the same spawn position on every peer; the owner then drives the transform.
            transform.position = new Vector3((float)(OwnerClientId % 4) * 3.5f, 0.1f,
                (float)(OwnerClientId / 4) * 3.5f);
            CreateVisual();

            if (IsOwner)
                Local = this;
        }

        public override void OnNetworkDespawn()
        {
            if (Local == this) Local = null;
            if (visualRoot != null) Destroy(visualRoot);
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner) return;

            float speed = (Input.GetKey(KeyCode.LeftShift) ? fastMoveSpeed : moveSpeed)
                * adminSpeedMultiplier;
            Vector3 direction = Vector3.zero;
            if (Input.GetKey(KeyCode.J)) direction.x -= 1f;
            if (Input.GetKey(KeyCode.L)) direction.x += 1f;
            if (Input.GetKey(KeyCode.I)) direction.z += 1f;
            if (Input.GetKey(KeyCode.K)) direction.z -= 1f;

            if (direction.sqrMagnitude > 1f) direction.Normalize();
            transform.Translate(direction * speed * Time.deltaTime, Space.Self);

            if (Input.GetKey(KeyCode.U))
                transform.Rotate(Vector3.up, -turnSpeed * Time.deltaTime, Space.World);
            if (Input.GetKey(KeyCode.O))
                transform.Rotate(Vector3.up, turnSpeed * Time.deltaTime, Space.World);
            if (Input.GetKey(KeyCode.T))
                transform.position += Vector3.up * speed * 0.65f * Time.deltaTime;
            if (Input.GetKey(KeyCode.G))
                transform.position -= Vector3.up * speed * 0.65f * Time.deltaTime;
        }

        private void CreateVisual()
        {
            if (visualRoot != null) return;

            visualRoot = new GameObject("Pilot Visual");
            visualRoot.transform.SetParent(transform, false);

            float hue = (OwnerClientId * 0.173f) % 1f;
            Color color = Color.HSVToRGB(hue, 0.72f, 0.96f);

            AddShape(PrimitiveType.Capsule, "Pilot Body", new Vector3(0f, 0.95f, 0f),
                new Vector3(0.65f, 0.95f, 0.65f), color);
            AddShape(PrimitiveType.Sphere, "Pilot Head", new Vector3(0f, 1.95f, 0f),
                new Vector3(0.48f, 0.48f, 0.48f), Color.white);
            AddShape(PrimitiveType.Cube, "Pilot Visor", new Vector3(0f, 1.98f, 0.205f),
                new Vector3(0.32f, 0.13f, 0.08f), new Color(0.08f, 0.15f, 0.22f));
            AddShape(PrimitiveType.Cube, "Pilot Backpack", new Vector3(0f, 0.98f, -0.42f),
                new Vector3(0.7f, 0.78f, 0.32f), new Color(0.12f, 0.16f, 0.2f));

            GameObject label = new GameObject("Player Label");
            label.transform.SetParent(visualRoot.transform, false);
            label.transform.localPosition = new Vector3(0f, 2.55f, 0f);
            TextMesh text = label.AddComponent<TextMesh>();
            text.text = IsOwner ? "YOU" : "PLAYER " + OwnerClientId;
            text.fontSize = 48;
            text.characterSize = 0.08f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = Color.white;
        }

        private void AddShape(PrimitiveType type, string objectName, Vector3 position,
            Vector3 scale, Color color)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = objectName;
            part.transform.SetParent(visualRoot.transform, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;

            Renderer renderer = part.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = AeroForgeMaterials.Create(color);
            }

            Collider collider = part.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
        }

        [ServerRpc]
        public void RequestCreatePropServerRpc(int primitive, Vector3 position,
            Quaternion rotation, Vector3 scale, Color color)
        {
            if (!IsServer || NetworkSession.Instance == null ||
                NetworkSession.Instance.PropPrefab == null) return;

            GameObject instance = Instantiate(NetworkSession.Instance.PropPrefab,
                position, rotation);
            instance.transform.localScale = scale;

            NetworkedProp prop = instance.GetComponent<NetworkedProp>();
            prop.ConfigureBeforeSpawn(primitive, color);
            NetworkObject networkObject = instance.GetComponent<NetworkObject>();
            networkObject.DontDestroyWithOwner = true;
            networkObject.SpawnWithOwnership(OwnerClientId);
        }


        [ServerRpc]
        public void RequestAdminCommandServerRpc(int command, Vector3 origin,
            ServerRpcParams rpcParams = default)
        {
            // Only the server host may use admin powers. This check is enforced on the server,
            // so hiding the panel from clients is not the security boundary.
            if (!IsServer || NetworkManager == null ||
                rpcParams.Receive.SenderClientId != Unity.Netcode.NetworkManager.ServerClientId)
                return;

            if (command < 0 || command > 6) return;
            BroadcastAdminCommandClientRpc(command, origin);
        }

        [ClientRpc]
        private void BroadcastAdminCommandClientRpc(int command, Vector3 origin)
        {
            AdminAbusePanel.ApplyCommandLocally(command, origin);
        }

        public void SetAdminSpeedMultiplier(float multiplier)
        {
            adminSpeedMultiplier = Mathf.Clamp(multiplier, 1f, 5f);
        }

        public void SetAdminGiantMode(bool enabled)
        {
            adminGiantMode = enabled;
            if (visualRoot != null)
                visualRoot.transform.localScale = enabled ? Vector3.one * 1.75f : Vector3.one;
        }

        public void LaunchByAdmin()
        {
            if (!IsOwner) return;
            transform.position += Vector3.up * 26f;
            transform.Rotate(Vector3.up, Random.Range(-150f, 150f), Space.World);
        }

        public void ResetAdminEffects()
        {
            adminSpeedMultiplier = 1f;
            SetAdminGiantMode(false);
        }

        private void OnGUI()
        {
            if (!IsSpawned || !IsOwner) return;
            if (labelStyle == null)
            {
                labelStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    alignment = TextAnchor.MiddleRight,
                    normal = { textColor = new Color(0.85f, 0.93f, 1f) }
                };
            }

            GUI.Label(new Rect(Screen.width - 290f, 12f, 270f, 24f),
                "ОНЛАЙН: IJKL — движение, U/O — поворот, T/G — высота  •  Игроков: " +
                ActivePlayerCount,
                labelStyle);
        }
    }
}