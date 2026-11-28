using UnityEngine;

namespace AeroForge
{
    /// <summary>
    /// Impact damage, spring-mass mesh deformation and debris fracture for editor props.
    /// The deformer updates convex mesh collision where Unity's dynamic collider limits allow it.
    /// </summary>
    public sealed class BreakableProp : MonoBehaviour
    {
        [SerializeField] private float maxIntegrity = 100f;
        [SerializeField] private float damageMultiplier = 0.9f;
        [SerializeField] private int debrisPieces = 7;

        private float integrity;
        private Rigidbody body;
        private MeshFilter meshFilter;
        private SoftBodyDeformer softBody;
        private bool physicsActive;
        private bool broken;
        private float lastImpactTime = -1f;

        public float Integrity => integrity;
        public float Integrity01 => maxIntegrity <= 0f ? 0f : Mathf.Clamp01(integrity / maxIntegrity);
        public bool IsBroken => broken;

        private void Awake()
        {
            integrity = maxIntegrity;
            body = GetComponent<Rigidbody>();
            meshFilter = GetComponent<MeshFilter>();
            softBody = GetComponent<SoftBodyDeformer>();
            if (softBody == null)
                softBody = gameObject.AddComponent<SoftBodyDeformer>();
            softBody.Initialize();
        }

        public void ActivatePhysics()
        {
            if (broken) return;
            if (body == null) body = GetComponent<Rigidbody>();
            if (body == null) body = gameObject.AddComponent<Rigidbody>();

            MeshCollider meshCollider = GetComponent<MeshCollider>();
            if (meshCollider != null && !meshCollider.convex)
            {
                Vector3 colliderSize = meshFilter != null && meshFilter.sharedMesh != null
                    ? meshFilter.sharedMesh.bounds.size : Vector3.one;
                colliderSize.x = Mathf.Max(0.05f, colliderSize.x);
                colliderSize.y = Mathf.Max(0.05f, colliderSize.y);
                colliderSize.z = Mathf.Max(0.05f, colliderSize.z);
                meshCollider.enabled = false;
                Destroy(meshCollider);
                BoxCollider replacement = GetComponent<BoxCollider>();
                if (replacement == null) replacement = gameObject.AddComponent<BoxCollider>();
                replacement.size = colliderSize;
            }

            Vector3 size = GetApproximateWorldSize();
            float volume = Mathf.Max(0.08f, size.x * size.y * size.z);
            body.mass = Mathf.Clamp(volume * 1.4f, 0.25f, 90f);
            body.drag = 0f;
            body.angularDrag = 0.08f;
            body.useGravity = true;
            body.isKinematic = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            AeroForgeAtmosphericDrag atmosphericDrag =
                GetComponent<AeroForgeAtmosphericDrag>();
            if (atmosphericDrag == null)
                atmosphericDrag = gameObject.AddComponent<AeroForgeAtmosphericDrag>();
            atmosphericDrag.Configure(1.05f);
            physicsActive = true;
        }

        public void DeactivatePhysics()
        {
            if (body == null) body = GetComponent<Rigidbody>();
            if (body != null)
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
                body.useGravity = false;
            }

            FixedJoint[] joints = GetComponents<FixedJoint>();
            foreach (FixedJoint joint in joints)
                Destroy(joint);

            physicsActive = false;
        }

        private Vector3 GetApproximateWorldSize()
        {
            if (meshFilter != null && meshFilter.sharedMesh != null)
                return Vector3.Scale(meshFilter.sharedMesh.bounds.size, transform.lossyScale);
            return transform.lossyScale;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!physicsActive || broken || body == null || body.isKinematic) return;
            if (Time.time - lastImpactTime < 0.12f) return;

            float speed = collision.relativeVelocity.magnitude;
            if (speed < 3.2f) return;

            float impactDamage = Mathf.Pow(speed - 3.2f, 2f) * damageMultiplier
                               + collision.impulse.magnitude * 0.025f;
            if (impactDamage < 5f) return;

            lastImpactTime = Time.time;
            integrity = Mathf.Max(0f, integrity - impactDamage);
            ContactPoint contact = collision.contactCount > 0
                ? collision.GetContact(0)
                : default(ContactPoint);

            if (collision.contactCount > 0 && softBody != null)
                softBody.ApplyImpact(contact.point, collision.impulse, impactDamage);

            if (integrity <= 0f)
                Fracture(contact.point, collision.impulse);
        }

        private void Fracture(Vector3 point, Vector3 impactImpulse)
        {
            if (broken) return;
            broken = true;

            Renderer sourceRenderer = GetComponent<Renderer>();
            Material debrisMaterial = sourceRenderer != null ? sourceRenderer.sharedMaterial : null;
            Vector3 size = GetApproximateWorldSize();
            Vector3 inheritedVelocity = body != null ? body.velocity : Vector3.zero;

            for (int i = 0; i < debrisPieces; i++)
            {
                GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shard.name = "Debris";
                shard.transform.position = transform.position
                    + Random.insideUnitSphere * Mathf.Max(0.12f, size.magnitude * 0.16f);
                shard.transform.rotation = Random.rotation;
                shard.transform.localScale = new Vector3(
                    Mathf.Clamp(size.x * Random.Range(0.18f, 0.42f), 0.08f, 1.5f),
                    Mathf.Clamp(size.y * Random.Range(0.18f, 0.42f), 0.08f, 1.5f),
                    Mathf.Clamp(size.z * Random.Range(0.18f, 0.42f), 0.08f, 1.5f));

                Renderer shardRenderer = shard.GetComponent<Renderer>();
                if (debrisMaterial != null) shardRenderer.sharedMaterial = debrisMaterial;

                Rigidbody shardBody = shard.AddComponent<Rigidbody>();
                shardBody.mass = Mathf.Clamp(body != null ? body.mass / debrisPieces : 0.2f, 0.05f, 8f);
                shardBody.drag = 0f;
                shardBody.velocity = inheritedVelocity;
                shard.AddComponent<AeroForgeAtmosphericDrag>().Configure(1.15f);
                shardBody.collisionDetectionMode = CollisionDetectionMode.Continuous;
                shardBody.AddExplosionForce(
                    Mathf.Clamp(impactImpulse.magnitude * 0.85f, 5f, 45f),
                    point, 3.5f, 0.8f, ForceMode.Impulse);
                shardBody.AddTorque(Random.insideUnitSphere * 7f, ForceMode.Impulse);
                Destroy(shard, 22f);
            }

            Collider ownCollider = GetComponent<Collider>();
            if (ownCollider != null) ownCollider.enabled = false;
            if (sourceRenderer != null) sourceRenderer.enabled = false;
            if (body != null)
            {
                body.velocity = Vector3.zero;
                body.isKinematic = true;
            }
            Destroy(gameObject, 0.15f);
        }
    }
}