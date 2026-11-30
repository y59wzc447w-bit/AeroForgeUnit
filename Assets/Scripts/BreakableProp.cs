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
            CraftPart detachedModule = GetComponent<CraftPart>();
            body.mass = detachedModule != null && detachedModule.IsDetached
                ? Mathf.Clamp(detachedModule.PartMass, 0.12f, 35f)
                : Mathf.Clamp(volume * 1.4f, 0.25f, 90f);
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

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!physicsActive || broken || body == null || body.isKinematic ||
                collision == null || collision.contactCount == 0)
                return;
            if (Time.time - lastImpactTime < 0.12f) return;

            ContactPoint contact = collision.GetContact(0);
            Rigidbody otherBody = collision.rigidbody;
            Vector3 pointVelocity = body.GetPointVelocity(contact.point);
            if (otherBody != null)
                pointVelocity -= otherBody.GetPointVelocity(contact.point);

            float normalSpeed = Mathf.Abs(
                Vector3.Dot(pointVelocity, contact.normal));
            float normalImpulseMagnitude = Mathf.Abs(
                Vector3.Dot(collision.impulse, contact.normal));
            if (!IsFinite(normalSpeed) || !IsFinite(normalImpulseMagnitude) ||
                normalSpeed < 3.2f)
                return;

            float effectiveMass = normalImpulseMagnitude / Mathf.Max(0.1f, normalSpeed);
            effectiveMass = Mathf.Clamp(effectiveMass, 0.1f,
                Mathf.Max(0.1f, body.mass));
            float impactEnergy = 0.5f * effectiveMass * normalSpeed * normalSpeed;
            float impactDamage = Mathf.Max(0f, impactEnergy - 18f) *
                damageMultiplier * 0.06f;
            if (impactDamage < 5f) return;

            Vector3 normalImpulse = Vector3.Dot(
                collision.impulse, contact.normal) * contact.normal;
            lastImpactTime = Time.time;
            integrity = Mathf.Max(0f, integrity - impactDamage);

            if (softBody != null)
                softBody.ApplyImpact(contact.point, normalImpulse, impactDamage);

            if (integrity <= 0f)
                Fracture(contact.point, normalImpulse);
        }

        private void Fracture(Vector3 point, Vector3 impactImpulse)
        {
            if (broken) return;
            broken = true;

            Renderer sourceRenderer = GetComponent<Renderer>();
            Material debrisMaterial = sourceRenderer != null ? sourceRenderer.sharedMaterial : null;
            Vector3 size = GetApproximateWorldSize();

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
                shardBody.mass = Mathf.Clamp(
                    body != null ? body.mass / Mathf.Max(1, debrisPieces) : 0.2f,
                    0.05f, 8f);
                shardBody.drag = 0f;
                shardBody.velocity = body != null
                    ? body.GetPointVelocity(shard.transform.position)
                    : Vector3.zero;
                shard.AddComponent<AeroForgeAtmosphericDrag>().Configure(1.15f);
                shardBody.collisionDetectionMode = CollisionDetectionMode.Continuous;

                // Share the collision impulse between fragments at the original hit
                // point, so debris leaves with the parent body's velocity and spin.
                if (impactImpulse.sqrMagnitude > 0.001f)
                {
                    shardBody.AddForceAtPosition(
                        impactImpulse * (0.45f / Mathf.Max(1, debrisPieces)),
                        point, ForceMode.Impulse);
                }
                shardBody.AddTorque(Random.insideUnitSphere * 2f, ForceMode.Impulse);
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