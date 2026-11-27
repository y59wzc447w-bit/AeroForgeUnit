using Unity.Netcode;
using UnityEngine;

namespace AeroForge
{
    /// <summary>Network-spawned editable primitive shared by every player in the room.</summary>
    public sealed class NetworkedProp : NetworkBehaviour
    {
        public readonly NetworkVariable<int> Shape = new NetworkVariable<int>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<Color> Tint = new NetworkVariable<Color>(Color.cyan,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private int initialShape;
        private Color initialTint = Color.cyan;

        public GameObject VisualObject { get; private set; }
        public Renderer VisualRenderer { get; private set; }

        public void ConfigureBeforeSpawn(int primitive, Color color)
        {
            initialShape = Mathf.Clamp(primitive, 0, 5);
            initialTint = color;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                Shape.Value = initialShape;
                Tint.Value = initialTint;
            }

            Shape.OnValueChanged += OnShapeChanged;
            Tint.OnValueChanged += OnTintChanged;
            BuildVisual();
        }

        public override void OnNetworkDespawn()
        {
            Shape.OnValueChanged -= OnShapeChanged;
            Tint.OnValueChanged -= OnTintChanged;
            if (VisualObject != null) Destroy(VisualObject);
        }

        private void OnShapeChanged(int previous, int current)
        {
            BuildVisual();
        }

        private void OnTintChanged(Color previous, Color current)
        {
            ApplyTint(current);
        }

        private void BuildVisual()
        {
            if (VisualObject != null) Destroy(VisualObject);

            PrimitiveType primitive = (PrimitiveType)Mathf.Clamp(Shape.Value, 0, 5);
            gameObject.name = "Shared " + primitive;
            VisualObject = GameObject.CreatePrimitive(primitive);
            VisualObject.name = "Shared " + primitive;
            VisualObject.transform.SetParent(transform, false);
            VisualObject.transform.localPosition = Vector3.zero;
            VisualObject.transform.localRotation = Quaternion.identity;
            VisualObject.transform.localScale = Vector3.one;

            VisualRenderer = VisualObject.GetComponent<Renderer>();
            if (VisualRenderer != null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                Material material = new Material(shader);
                material.color = Tint.Value;
                VisualRenderer.sharedMaterial = material;
            }

            Collider childCollider = VisualObject.GetComponent<Collider>();
            if (childCollider != null) Destroy(childCollider);

            BoxCollider rootCollider = GetComponent<BoxCollider>();
            if (rootCollider == null) rootCollider = gameObject.AddComponent<BoxCollider>();
            rootCollider.size = primitive == PrimitiveType.Plane
                ? new Vector3(10f, 0.1f, 10f) : Vector3.one;
        }

        private void ApplyTint(Color color)
        {
            if (VisualRenderer != null)
                VisualRenderer.material.color = color;
        }

        [ServerRpc(RequireOwnership = false)]
        public void RequestEditOwnershipServerRpc(ServerRpcParams rpc = default)
        {
            if (!IsServer) return;
            ulong sender = rpc.Receive.SenderClientId;
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.ConnectedClients.ContainsKey(sender) &&
                NetworkObject.OwnerClientId != sender)
                NetworkObject.ChangeOwnership(sender);
        }

        [ServerRpc(RequireOwnership = false)]
        public void RequestSetTintServerRpc(Color color)
        {
            if (IsServer)
                Tint.Value = color;
        }

        [ServerRpc(RequireOwnership = false)]
        public void RequestDeleteServerRpc(ServerRpcParams rpc = default)
        {
            if (!IsServer) return;
            ulong sender = rpc.Receive.SenderClientId;
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.ConnectedClients.ContainsKey(sender))
                NetworkObject.Despawn(true);
        }
    }
}