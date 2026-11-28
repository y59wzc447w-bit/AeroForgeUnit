using System.Collections.Generic;
using UnityEngine;

namespace AeroForge
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CraftController : MonoBehaviour
    {
        [Header("Flight tuning")]
        [SerializeField] private float controlTorque = 22f;
        [SerializeField] private float airDrag = 0.010f;
        [SerializeField, Range(0f, 1f)] private float throttle = 1f;
        [SerializeField] private float throttleChangeRate = 0.45f;
        [SerializeField] private float engineThrustScale = 0.48f;
        [SerializeField] private float maxEngineAcceleration = 18f;
        [SerializeField] private float rotorThrustScale = 1.15f;
        [SerializeField] private float liftScale = 1.15f;
        [SerializeField] private float takeoffAssistStartSpeed = 4.5f;
        [SerializeField] private float takeoffAssistEndSpeed = 10f;
        [SerializeField, Range(0f, 1.5f)] private float takeoffAssistStrength = 0.85f;
        [SerializeField] private float gliderLaunchSpeed = 22f;
        [SerializeField] private float maxSpeedKmh = 250f;
        [SerializeField] private float maxAngularSpeed = 0.8f;
        [SerializeField] private float maxAltitudeMeters = 20000f;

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
            body.angularDrag = 3.5f;
            body.maxAngularVelocity = maxAngularSpeed;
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

            float speed = body.velocity.magnitude;
            bool hasWings = false;
            int liftingSurfaceCount = 0;
            // VehicleBuilder sets the root Rigidbody to the combined aircraft mass.
            float totalAircraftMass = Mathf.Max(5f, body.mass);
            foreach (CraftPart part in parts)
            {
                if (part == null || part.IsDetached) continue;
                // A vertical stabilizer is not a horizontal lifting surface.
                if (IsHorizontalLiftingSurface(part))
                    liftingSurfaceCount++;
            }

            // Hyper engines can advertise extremely high raw thrust. Limit the total
            // acceleration of the assembled aircraft so a single upgrade cannot make
            // the craft uncontrollable, regardless of how many engines are installed.
            float requestedEngineThrust = 0f;
            foreach (CraftPart part in parts)
            {
                if (part != null && !part.IsDetached && part.Kind == PartKind.Engine)
                    requestedEngineThrust += Mathf.Clamp(part.Strength * engineThrustScale, 0f, 900f);
            }
            float safeTotalThrust = totalAircraftMass * maxEngineAcceleration;
            float aircraftEngineScale = requestedEngineThrust > 0.001f
                ? Mathf.Min(1f, safeTotalThrust / requestedEngineThrust) : 1f;

            // Give the complete aircraft enough available lift to exceed its full weight.
            float maxLiftPerSurface = totalAircraftMass * Physics.gravity.magnitude * 2.4f
                / Mathf.Max(1, liftingSurfaceCount);

            foreach (CraftPart part in parts)
            {
                if (part == null || part.IsDetached) continue;

                switch (part.Kind)
                {
                    case PartKind.Engine:
                        float engineThrust = Mathf.Clamp(part.Strength * engineThrustScale,
                            0f, 900f) * aircraftEngineScale;
                        // Apply propulsion through the centre of mass. Individual engine
                        // mounts remain visible, but an asymmetric single hyper engine
                        // must not generate a huge yaw/roll moment that overwhelms controls.
                        body.AddForce(transform.forward * engineThrust * power, ForceMode.Force);
                        break;

                    case PartKind.Rotor:
                        float rotorThrust = Mathf.Clamp(part.Strength * rotorThrustScale, 0f, 160f);
                        body.AddForceAtPosition(transform.up * rotorThrust * power,
                            part.transform.position, ForceMode.Force);
                        break;

                    case PartKind.Wing:
                    case PartKind.Tail:
                        if (!IsHorizontalLiftingSurface(part))
                            break;
                        hasWings = true;
                        if (speed > 1.5f)
                        {
                            Vector3 liftDirection = Vector3.ProjectOnPlane(transform.up, body.velocity.normalized);
                            if (liftDirection.sqrMagnitude > 0.001f)
                            {
                                liftDirection.Normalize();
                                float airDensity = AeroForgeAtmosphere.GetAirDensity(body.worldCenterOfMass.y);
                                float lift = 0.5f * airDensity * speed * speed *
                                    part.SurfaceArea * liftScale;
                                lift = Mathf.Min(lift, maxLiftPerSurface);
                                body.AddForceAtPosition(liftDirection * lift,
                                    part.transform.position, ForceMode.Force);
                                CurrentLiftForce += lift;
                            }
                        }
                        break;
                }
            }

            if (hasWings && speed > 2f)
            {
                float airDensity = AeroForgeAtmosphere.GetAirDensity(body.worldCenterOfMass.y);
                float densityRatio = airDensity / AeroForgeAtmosphere.SeaLevelAirDensity;
                body.AddForce(-body.velocity * speed * airDrag * densityRatio, ForceMode.Force);
            }

            AircraftLandingGear landingGear = GetComponent<AircraftLandingGear>();
            bool onLandingGear = landingGear != null && landingGear.IsGrounded;

            // Extra takeoff lift is blended in only while the fixed-wing aircraft is
            // rolling on its landing gear. It disappears as soon as the wheels leave
            // the runway, so it cannot keep accelerating the aircraft upward in flight.
            if (hasWings && liftingSurfaceCount > 0 && onLandingGear &&
                speed > takeoffAssistStartSpeed)
            {
                float takeoffBlend = Mathf.InverseLerp(
                    takeoffAssistStartSpeed, takeoffAssistEndSpeed, speed);
                float assistForce = totalAircraftMass * Physics.gravity.magnitude *
                    takeoffAssistStrength * takeoffBlend;
                body.AddForce(Vector3.up * assistForce, ForceMode.Force);
                CurrentLiftForce += assistForce;
            }

            float groundControlFactor = onLandingGear && speed < 10f ? 0f : 1f;
            float pitchControl = pitchInput * groundControlFactor;
            float rollControl = rollInput * groundControlFactor;
            float yawControl = onLandingGear ? 0f : yawInput * 0.65f;

            // Use keyboard input as a desired rotation rate, not as a constant torque.
            // The feedback controller also damps unwanted rotation when no key is held,
            // keeping pitch/roll responsive on heavier high-thrust aircraft.
            Vector3 desiredLocalAngularVelocity = new Vector3(
                pitchControl * maxAngularSpeed,
                yawControl * maxAngularSpeed,
                -rollControl * maxAngularSpeed);
            Vector3 currentLocalAngularVelocity =
                transform.InverseTransformDirection(body.angularVelocity);
            Vector3 angularVelocityError =
                desiredLocalAngularVelocity - currentLocalAngularVelocity;
            float controlAuthority = Mathf.Max(1f, body.mass / 8f);
            Vector3 torque = angularVelocityError * controlTorque * controlAuthority;
            body.AddRelativeTorque(torque, ForceMode.Force);

            float maxSpeed = maxSpeedKmh / 3.6f;
            if (body.velocity.sqrMagnitude > maxSpeed * maxSpeed)
                body.velocity = body.velocity.normalized * maxSpeed;

            float maxAngular = maxAngularSpeed;
            if (body.angularVelocity.sqrMagnitude > maxAngular * maxAngular)
                body.angularVelocity = body.angularVelocity.normalized * maxAngular;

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