using System.Collections.Generic;
using UnityEngine;

namespace AeroForge
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CraftController : MonoBehaviour
    {
        [Header("Flight tuning")]
        [SerializeField] private float controlTorque = 32f;
        [SerializeField, Range(0f, 1f)] private float throttle = 1f;
        [SerializeField] private float throttleChangeRate = 0.45f;
        [SerializeField] private float engineThrustScale = 0.48f;
        [SerializeField] private float rotorThrustScale = 1.15f;
        [SerializeField] private float liftScale = 1f;
        [SerializeField] private float gliderLaunchSpeed = 22f;

        [Header("Aerodynamics")]
        [SerializeField] private float fuselageDragCoefficient = 0.22f;
        [SerializeField] private float fuselageReferenceArea = 0.55f;
        [SerializeField] private float wingZeroLiftCoefficient = 0.20f;
        [SerializeField] private float wingLiftSlopePerRadian = 4.8f;
        [SerializeField] private float wingStallAngle = 15f;
        [SerializeField] private float wingPostStallCoefficient = 0.35f;
        [SerializeField] private float wingProfileDragCoefficient = 0.012f;
        [SerializeField] private float aerodynamicAngularDamping = 0.012f;

        private readonly List<CraftPart> aircraftParts = new List<CraftPart>();
        private Rigidbody body;
        private bool flightEnabled;
        private float pitchInput;
        private float rollInput;
        private float yawInput;


        public bool FlightEnabled => flightEnabled;
        public float SpeedKmh => body == null ? 0f : body.velocity.magnitude * 3.6f;
        public int ThrottlePercent => Mathf.RoundToInt(Mathf.Clamp01(throttle) * 100f);
        public float CurrentLiftForce { get; private set; }
        public float Altitude => transform.position.y;
        public int AttachedPartCount => GetAttachedParts().Count;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.mass = 5f;
            body.useGravity = true;
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            // Do not use Unity's strong global angular drag as an auto-stabilizer.
            // Rotational damping is calculated from airspeed in FixedUpdate instead.
            body.angularDrag = 0f;
            body.maxAngularVelocity = 20f;
        }

        public void RegisterPart(CraftPart part)
        {
            if (part != null && !aircraftParts.Contains(part))
                aircraftParts.Add(part);
        }

        public void UnregisterPart(CraftPart part)
        {
            if (part != null)
                aircraftParts.Remove(part);
        }

        private List<CraftPart> GetAttachedParts()
        {
            for (int i = aircraftParts.Count - 1; i >= 0; i--)
            {
                CraftPart part = aircraftParts[i];
                if (part == null || part.IsDetached)
                    aircraftParts.RemoveAt(i);
            }
            return aircraftParts;
        }

        public void SetFlightEnabled(bool enabled)
        {
            List<CraftPart> parts = GetAttachedParts();
            if (!enabled)
            {
                foreach (CraftPart part in parts)
                    part.SetFlightEnabled(false);
            }

            flightEnabled = enabled;
            body.isKinematic = !enabled;
            body.useGravity = enabled;

            if (!enabled)
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            else
            {
                bool hasEngine = false;
                bool hasRotor = false;
                bool hasWings = false;

                foreach (CraftPart part in parts)
                {
                    if (part == null || part.IsDetached) continue;
                    part.SetFlightEnabled(true);
                    hasEngine |= part.Kind == PartKind.Engine;
                    hasRotor |= part.Kind == PartKind.Rotor;
                    hasWings |= part.Kind == PartKind.Wing || part.Kind == PartKind.Tail;
                }

                // A glider has no engine: give it an initial airspeed so the wings can work.
                if (!hasEngine && !hasRotor && hasWings)
                    body.velocity = transform.forward * gliderLaunchSpeed + Vector3.up * 1.5f;
            }
        }

        public void ResetCraft(Vector3 position)
        {
            SetFlightEnabled(false);
            body.position = position;
            body.rotation = Quaternion.identity;

            foreach (CraftPart part in GetAttachedParts())
                part.ResetAttachedPosition();
        }

        private void Update()
        {
            if (!flightEnabled) return;

            // W raises the nose (negative local X rotation in Unity's +Z-forward convention).
            pitchInput = 0f;
            if (Input.GetKey(KeyCode.W)) pitchInput -= 1f;
            if (Input.GetKey(KeyCode.S)) pitchInput += 1f;
            rollInput = 0f;
            if (Input.GetKey(KeyCode.D)) rollInput += 1f;
            if (Input.GetKey(KeyCode.A)) rollInput -= 1f;
            yawInput = 0f;
            if (Input.GetKey(KeyCode.Q)) yawInput -= 1f;
            if (Input.GetKey(KeyCode.E)) yawInput += 1f;
            // Shift and Ctrl smoothly adjust the engine / rotor throttle instead of
            // forcing short-lived fixed power presets.
            bool increaseThrottle = Input.GetKey(KeyCode.LeftShift);
            bool decreaseThrottle = Input.GetKey(KeyCode.LeftControl);
            if (increaseThrottle != decreaseThrottle)
            {
                float direction = increaseThrottle ? 1f : -1f;
                throttle = Mathf.Clamp01(throttle + direction * throttleChangeRate * Time.deltaTime);
            }

            AircraftLandingGear landingGear = GetComponent<AircraftLandingGear>();
            if (landingGear != null)
                landingGear.SetControls(yawInput, Input.GetKey(KeyCode.Space));
        }

        private void OnCollisionEnter(Collision collision)
        {
            HandleCollision(null, collision);
        }

        public void HandleModuleCollision(CraftPart part, Collision collision)
        {
            HandleCollision(part, collision);
        }

        public void HandleStructuralJointBreak(CraftPart part)
        {
            if (part == null || part.IsDetached) return;
            DetachDamagedPart(part, part.transform.position, Vector3.zero);
        }

        private void HandleCollision(CraftPart directPart, Collision collision)
        {
            if (!flightEnabled || collision == null || collision.contactCount == 0) return;

            float impactSpeed = collision.relativeVelocity.magnitude;
            if (impactSpeed < 2.2f) return;

            ContactPoint hit = collision.GetContact(0);
            float damage = Mathf.Pow(Mathf.Max(0f, impactSpeed - 3.2f), 2f) * 1.65f
                         + collision.impulse.magnitude * 0.045f;

            CraftPart struckPart = directPart;
            if (struckPart == null || struckPart.IsDetached)
            {
                float nearestDistance = float.MaxValue;
                foreach (CraftPart part in GetAttachedParts())
                {
                    if (part == null || part.IsDetached) continue;
                    float distance = Vector3.Distance(part.transform.position, hit.point);
                    if (distance < nearestDistance)
                    {
                        nearestDistance = distance;
                        struckPart = part;
                    }
                }
            }

            SoftBodyDeformer nearestSoftBody = FindNearestSoftBody(directPart, hit.point);
            if (nearestSoftBody != null)
                nearestSoftBody.ApplyImpact(hit.point, collision.impulse, Mathf.Max(5f, damage));

            if (struckPart == null || struckPart.IsDetached || damage < 8f) return;

            float remaining = struckPart.ApplyDamage(damage);
            Renderer renderer = struckPart.GetComponent<Renderer>();
            if (renderer != null)
            {
                Color original = renderer.material.color;
                renderer.material.color = Color.Lerp(
                    new Color(0.12f, 0.055f, 0.035f), original, struckPart.Integrity01);
            }

            if (remaining <= 0f)
                DetachDamagedPart(struckPart, hit.point, collision.impulse);
        }

        private SoftBodyDeformer FindNearestSoftBody(CraftPart directPart, Vector3 hitPoint)
        {
            SoftBodyDeformer nearest = null;
            float nearestDistance = float.MaxValue;

            if (directPart != null)
            {
                SoftBodyDeformer[] local = directPart.GetComponentsInChildren<SoftBodyDeformer>();
                foreach (SoftBodyDeformer candidate in local)
                {
                    if (candidate == null) continue;
                    float distance = Vector3.Distance(candidate.transform.position, hitPoint);
                    if (distance < nearestDistance)
                    {
                        nearestDistance = distance;
                        nearest = candidate;
                    }
                }
                if (nearest != null) return nearest;
            }

            SoftBodyDeformer[] hullSurfaces = GetComponentsInChildren<SoftBodyDeformer>();
            foreach (SoftBodyDeformer candidate in hullSurfaces)
            {
                if (candidate == null) continue;
                float distance = Vector3.Distance(candidate.transform.position, hitPoint);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = candidate;
                }
            }

            foreach (CraftPart part in GetAttachedParts())
            {
                SoftBodyDeformer[] moduleSurfaces = part.GetComponentsInChildren<SoftBodyDeformer>();
                foreach (SoftBodyDeformer candidate in moduleSurfaces)
                {
                    if (candidate == null) continue;
                    float distance = Vector3.Distance(candidate.transform.position, hitPoint);
                    if (distance < nearestDistance)
                    {
                        nearestDistance = distance;
                        nearest = candidate;
                    }
                }
            }

            return nearest;
        }

        private void DetachDamagedPart(CraftPart part, Vector3 hitPoint, Vector3 impactImpulse)
        {
            if (part == null || part.IsDetached) return;

            Rigidbody detachedBody = part.DetachFromCraft();
            if (detachedBody == null) return;

            detachedBody.velocity = body.GetPointVelocity(hitPoint);
            detachedBody.angularVelocity = body.angularVelocity;
            detachedBody.AddForce(impactImpulse * 0.12f, ForceMode.Impulse);
            detachedBody.AddTorque(Random.insideUnitSphere * 1.2f, ForceMode.Impulse);

            BreakableProp breakable = part.GetComponent<BreakableProp>();
            if (breakable == null)
                breakable = part.gameObject.AddComponent<BreakableProp>();
            breakable.ActivatePhysics();
        }

        private static bool IsHorizontalLiftingSurface(CraftPart part)
        {
            if (part == null) return false;
            if (part.Kind == PartKind.Wing) return true;
            if (part.Kind != PartKind.Tail) return false;

            Vector3 size = part.transform.localScale;
            return size.y <= size.x;
        }

        private void FixedUpdate()
        {
            if (!flightEnabled) return;

            CurrentLiftForce = 0f;
            List<CraftPart> parts = GetAttachedParts();
            float power = Mathf.Clamp01(throttle);
            Vector3 velocity = body.velocity;
            float speed = velocity.magnitude;
            float airDensity = AeroForgeAtmosphere.GetAirDensity(body.worldCenterOfMass.y);
            float dynamicPressure = 0.5f * airDensity * speed * speed;
            Vector3 dragDirection = speed > 0.01f ? -velocity / speed : Vector3.zero;
            float totalAircraftMass = Mathf.Max(5f, body.mass);

            bool hasRotor = false;
            foreach (CraftPart part in parts)
            {
                if (part != null && !part.IsDetached && part.Kind == PartKind.Rotor)
                    hasRotor = true;
            }

            foreach (CraftPart part in parts)
            {
                if (part == null || part.IsDetached) continue;

                switch (part.Kind)
                {
                    case PartKind.Engine:
                    {
                        // Apply thrust at the real engine mount, so off-centre engines
                        // produce their physical pitching / yawing moment.
                        float engineThrust = Mathf.Max(0f, part.Strength * engineThrustScale);
                        body.AddForceAtPosition(part.transform.forward * engineThrust * power,
                            part.transform.position, ForceMode.Force);
                        break;
                    }

                    case PartKind.Rotor:
                    {
                        float rotorThrust = Mathf.Max(0f, part.Strength * rotorThrustScale);
                        body.AddForceAtPosition(part.transform.up * rotorThrust * power,
                            part.transform.position, ForceMode.Force);
                        break;
                    }

                    case PartKind.Wing:
                    case PartKind.Tail:
                    {
                        if (!IsHorizontalLiftingSurface(part) || part.SurfaceArea <= 0.001f)
                            break;

                        // Sample local airflow at the wing itself. GetPointVelocity includes
                        // airspeed caused by aircraft rotation, not only forward translation.
                        Vector3 surfaceVelocity = body.GetPointVelocity(part.transform.position);
                        float surfaceSpeed = surfaceVelocity.magnitude;
                        if (surfaceSpeed < 1f)
                            break;

                        float surfaceDynamicPressure = 0.5f * airDensity *
                            surfaceSpeed * surfaceSpeed;
                        Vector3 surfaceDragDirection = -surfaceVelocity / surfaceSpeed;
                        Vector3 localAirVelocity =
                            part.transform.InverseTransformDirection(surfaceVelocity);
                        if (localAirVelocity.z <= 0.5f)
                            break;

                        // Positive angle of attack grows when the nose rises above the
                        // local flight path seen by this specific wing or tail surface.
                        float angleOfAttack = Mathf.Atan2(-localAirVelocity.y,
                            localAirVelocity.z);
                        float angleDegrees = Mathf.Abs(angleOfAttack) * Mathf.Rad2Deg;

                        // A nearly linear lift curve transitions into a clear stall and
                        // reduced post-stall lift instead of unlimited lift at every attitude.
                        float linearLiftCoefficient = wingZeroLiftCoefficient +
                            wingLiftSlopePerRadian * angleOfAttack;
                        linearLiftCoefficient = Mathf.Clamp(linearLiftCoefficient, -1.5f, 1.5f);
                        float stallBlend = Mathf.InverseLerp(
                            wingStallAngle, wingStallAngle + 12f, angleDegrees);
                        float postStallCoefficient = Mathf.Sign(linearLiftCoefficient) *
                            wingPostStallCoefficient;
                        float liftCoefficient = Mathf.Lerp(
                            linearLiftCoefficient, postStallCoefficient, stallBlend);

                        Vector3 liftDirection = Vector3.ProjectOnPlane(
                            part.transform.up, surfaceVelocity.normalized);
                        if (liftDirection.sqrMagnitude > 0.001f)
                        {
                            liftDirection.Normalize();
                            float lift = surfaceDynamicPressure * part.SurfaceArea *
                                liftCoefficient * liftScale;
                            body.AddForceAtPosition(liftDirection * lift,
                                part.transform.position, ForceMode.Force);
                            CurrentLiftForce += lift;

                            // Profile drag and lift-induced drag both rise with angle of
                            // attack; the stall adds a substantial drag penalty.
                            float profileCd = wingProfileDragCoefficient +
                                0.08f * angleOfAttack * angleOfAttack +
                                0.18f * stallBlend;
                            float profileDrag = surfaceDynamicPressure *
                                part.SurfaceArea * profileCd;
                            float inducedDrag = surfaceDynamicPressure > 0.01f
                                ? lift * lift / (surfaceDynamicPressure * part.SurfaceArea *
                                    Mathf.PI * 5.5f * 0.8f)
                                : 0f;
                            body.AddForce(surfaceDragDirection * (profileDrag + inducedDrag),
                                ForceMode.Force);
                        }
                        break;
                    }
                }
            }

            // Fuselage parasite drag is computed from dynamic pressure. The aircraft
            // now reaches its speed by balancing thrust and drag, not by a speed clamp.
            if (speed > 0.5f)
            {
                float fuselageDrag = dynamicPressure * fuselageReferenceArea *
                    fuselageDragCoefficient;
                body.AddForce(dragDirection * fuselageDrag, ForceMode.Force);
            }

            AircraftLandingGear landingGear = GetComponent<AircraftLandingGear>();
            bool onLandingGear = landingGear != null && landingGear.IsGrounded;

            // Fixed-wing control authority depends on airflow. Rotorcraft retain control
            // at hover because rotor thrust can rotate the craft without forward airspeed.
            float controlAuthority = Mathf.Clamp(dynamicPressure / 250f, 0f, 1.5f);
            if (hasRotor)
                controlAuthority = Mathf.Max(controlAuthority, 0.75f);

            float pitchControl = onLandingGear && speed < 10f ? 0f : pitchInput;
            float rollControl = onLandingGear && speed < 10f ? 0f : rollInput;
            float yawControl = onLandingGear ? 0f : yawInput;

            Vector3 control = new Vector3(pitchControl, yawControl, -rollControl);
            float massAuthority = Mathf.Clamp(totalAircraftMass / 8f, 0.5f, 3f);
            if (control.sqrMagnitude > 0.001f && controlAuthority > 0.001f)
            {
                body.AddRelativeTorque(control * controlTorque *
                    controlAuthority * massAuthority, ForceMode.Force);
            }

            // Airflow damps rotation gradually, but never commands the aircraft to level
            // itself. With little or no airspeed, collision-induced rotation is preserved.
            Vector3 localAngularVelocity = transform.InverseTransformDirection(body.angularVelocity);
            float dampingTorqueScale = dynamicPressure *
                aerodynamicAngularDamping * massAuthority;
            if (dampingTorqueScale > 0.001f)
            {
                body.AddRelativeTorque(-localAngularVelocity * dampingTorqueScale,
                    ForceMode.Force);
            }
        }
    }
}