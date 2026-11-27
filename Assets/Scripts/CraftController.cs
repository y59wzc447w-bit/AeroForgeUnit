using UnityEngine;

namespace AeroForge
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CraftController : MonoBehaviour
    {
        [Header("Flight tuning")]
        [SerializeField] private float controlTorque = 22f;
        [SerializeField] private float airDrag = 0.025f;
        [SerializeField] private float throttle = 0.72f;
        [SerializeField] private float engineThrustScale = 0.20f;
        [SerializeField] private float rotorThrustScale = 0.55f;
        [SerializeField] private float liftScale = 0.08f;
        [SerializeField] private float maxSpeedKmh = 250f;
        [SerializeField] private float maxAngularSpeed = 0.8f;
        [SerializeField] private float maxAltitudeMeters = 20000f;

        private Rigidbody body;
        private bool flightEnabled;
        private float pitchInput;
        private float rollInput;
        private float yawInput;
        private bool boost;
        private bool reducePower;

        public bool FlightEnabled => flightEnabled;
        public float SpeedKmh => body == null ? 0f : body.velocity.magnitude * 3.6f;
        public float Altitude => transform.position.y;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.mass = 12f;
            body.useGravity = true;
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.angularDrag = 3.5f;
            body.maxAngularVelocity = maxAngularSpeed;
        }

        public void SetFlightEnabled(bool enabled)
        {
            flightEnabled = enabled;
            body.isKinematic = !enabled;
            body.useGravity = enabled;
            if (!enabled)
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
        }

        public void ResetCraft(Vector3 position)
        {
            SetFlightEnabled(false);
            body.position = position;
            body.rotation = Quaternion.identity;
        }

        private void Update()
        {
            if (!flightEnabled) return;

            pitchInput = 0f;
            if (Input.GetKey(KeyCode.W)) pitchInput += 1f;
            if (Input.GetKey(KeyCode.S)) pitchInput -= 1f;
            rollInput = 0f;
            if (Input.GetKey(KeyCode.D)) rollInput += 1f;
            if (Input.GetKey(KeyCode.A)) rollInput -= 1f;
            yawInput = 0f;
            if (Input.GetKey(KeyCode.Q)) yawInput -= 1f;
            if (Input.GetKey(KeyCode.E)) yawInput += 1f;
            boost = Input.GetKey(KeyCode.LeftShift);
            reducePower = Input.GetKey(KeyCode.LeftControl);
        }


        private void OnCollisionEnter(Collision collision)
        {
            if (!flightEnabled || collision.contactCount == 0) return;

            float impactSpeed = collision.relativeVelocity.magnitude;
            if (impactSpeed < 4f) return;

            float damage = Mathf.Pow(impactSpeed - 4f, 2f) * 1.65f
                         + collision.impulse.magnitude * 0.045f;
            if (damage < 8f) return;

            ContactPoint hit = collision.GetContact(0);
            CraftPart struckPart = null;

            for (int i = 0; i < collision.contactCount; i++)
            {
                Collider ownCollider = collision.GetContact(i).thisCollider;
                if (ownCollider == null) continue;
                struckPart = ownCollider.GetComponentInParent<CraftPart>();
                if (struckPart != null) break;
            }

            if (struckPart == null)
            {
                float nearestDistance = float.MaxValue;
                CraftPart[] parts = GetComponentsInChildren<CraftPart>();
                foreach (CraftPart part in parts)
                {
                    if (part.IsDetached) continue;
                    float distance = Vector3.Distance(part.transform.position, hit.point);
                    if (distance < nearestDistance)
                    {
                        nearestDistance = distance;
                        struckPart = part;
                    }
                }
            }

            // Deform the nearest visible mesh section even before optional aircraft modules
            // have been installed; the default fuselage and nose are soft-body surfaces too.
            SoftBodyDeformer nearestSoftBody = null;
            float nearestSoftBodyDistance = float.MaxValue;
            SoftBodyDeformer[] softBodies = GetComponentsInChildren<SoftBodyDeformer>();
            foreach (SoftBodyDeformer softBody in softBodies)
            {
                if (softBody == null || !softBody.isActiveAndEnabled) continue;
                float distance = Vector3.Distance(softBody.transform.position, hit.point);
                if (distance < nearestSoftBodyDistance)
                {
                    nearestSoftBodyDistance = distance;
                    nearestSoftBody = softBody;
                }
            }
            if (nearestSoftBody != null)
                nearestSoftBody.ApplyImpact(hit.point, collision.impulse, damage);

            // The basic fuselage still deforms when no optional CraftPart exists.
            if (struckPart == null || struckPart.IsDetached) return;

            float remaining = struckPart.ApplyDamage(damage);
            Renderer renderer = struckPart.GetComponent<Renderer>();
            if (renderer != null)
            {
                Color original = renderer.material.color;
                float health = struckPart.MaxIntegrity <= 0f
                    ? 0f : remaining / struckPart.MaxIntegrity;
                renderer.material.color = Color.Lerp(new Color(0.18f, 0.10f, 0.08f), original, health);
            }

            if (remaining <= 0f)
                DetachDamagedPart(struckPart, hit.point, collision.impulse);
        }

        private void DetachDamagedPart(CraftPart part, Vector3 hitPoint, Vector3 impactImpulse)
        {
            if (part == null || part.IsDetached) return;
            part.MarkDetached();

            Transform partTransform = part.transform;
            partTransform.SetParent(null, true);

            if (part.GetComponent<Collider>() == null)
                part.gameObject.AddComponent<BoxCollider>();

            Rigidbody debrisBody = part.gameObject.AddComponent<Rigidbody>();
            debrisBody.mass = Mathf.Clamp(part.PartMass, 0.12f, 18f);
            debrisBody.useGravity = true;
            debrisBody.interpolation = RigidbodyInterpolation.Interpolate;
            debrisBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            debrisBody.velocity = body.GetPointVelocity(hitPoint);

            BreakableProp breakable = part.GetComponent<BreakableProp>();
            if (breakable == null) breakable = part.gameObject.AddComponent<BreakableProp>();
            breakable.ActivatePhysics();

            debrisBody.AddForce(impactImpulse * 0.28f, ForceMode.Impulse);
            debrisBody.AddTorque(Random.insideUnitSphere * 2.5f, ForceMode.Impulse);
        }

        private void FixedUpdate()
        {
            if (!flightEnabled) return;

            CraftPart[] parts = GetComponentsInChildren<CraftPart>();
            float power = throttle;
            if (boost) power = 1f;
            if (reducePower) power = 0.35f;

            float speed = body.velocity.magnitude;
            bool hasWings = false;
            int liftingSurfaceCount = 0;
            foreach (CraftPart surface in parts)
            {
                if (surface.Kind == PartKind.Wing || surface.Kind == PartKind.Tail)
                    liftingSurfaceCount++;
            }
            float maxLiftPerSurface = body.mass * Physics.gravity.magnitude * 2f
                / Mathf.Max(1, liftingSurfaceCount);

            foreach (CraftPart part in parts)
            {
                switch (part.Kind)
                {
                    case PartKind.Engine:
                        float engineThrust = Mathf.Clamp(part.Strength * engineThrustScale, 0f, 900f);
                        body.AddForceAtPosition(transform.forward * engineThrust * power,
                            part.transform.position, ForceMode.Force);
                        break;

                    case PartKind.Rotor:
                        float rotorThrust = Mathf.Clamp(part.Strength * rotorThrustScale, 0f, 160f);
                        body.AddForceAtPosition(transform.up * rotorThrust * power,
                            part.transform.position, ForceMode.Force);
                        break;

                    case PartKind.Wing:
                    case PartKind.Tail:
                        hasWings = true;
                        if (speed > 1.5f)
                        {
                            Vector3 liftDirection = Vector3.ProjectOnPlane(transform.up, body.velocity.normalized);
                            if (liftDirection.sqrMagnitude > 0.001f)
                            {
                                liftDirection.Normalize();
                                float lift = 0.5f * 1.225f * speed * speed * part.SurfaceArea * liftScale;
                                lift = Mathf.Min(lift, maxLiftPerSurface);
                                body.AddForceAtPosition(liftDirection * lift,
                                    part.transform.position, ForceMode.Force);
                            }
                        }
                        break;
                }
            }

            if (hasWings && speed > 2f)
            {
                body.AddForce(-body.velocity * speed * airDrag, ForceMode.Force);
            }

            // Arcade-friendly-control response. It is intentionally simplified,
            // not a certified or fully realistic flight model.
            Vector3 torque = new Vector3(pitchInput, yawInput * 0.65f, -rollInput) * controlTorque;
            body.AddRelativeTorque(torque, ForceMode.Force);

            // Keep arcade aircraft controllable even with unusually powerful admin parts.
            float maxSpeed = maxSpeedKmh / 3.6f;
            if (body.velocity.sqrMagnitude > maxSpeed * maxSpeed)
                body.velocity = body.velocity.normalized * maxSpeed;

            float maxAngular = maxAngularSpeed;
            if (body.angularVelocity.sqrMagnitude > maxAngular * maxAngular)
                body.angularVelocity = body.angularVelocity.normalized * maxAngular;

            // Prevent runaway vertical acceleration from sending the craft outside the test world.
            Vector3 safePosition = body.position;
            if (safePosition.y > maxAltitudeMeters)
            {
                safePosition.y = maxAltitudeMeters;
                body.position = safePosition;
                if (body.velocity.y > 0f)
                    body.velocity = new Vector3(body.velocity.x, 0f, body.velocity.z);
            }
        }
    }
}
