using System.Collections.Generic;
using UnityEngine;

namespace AeroForge
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CraftController : MonoBehaviour
    {
        [Header("Flight tuning")]
        [SerializeField] private float rotorLevelResponse = 0.8f;
        [SerializeField] private float rotorRateResponse = 5f;
        [SerializeField, Range(0f, 1f)] private float throttle = 1f;
        [SerializeField] private float throttleChangeRate = 0.45f;
        [SerializeField] private float engineThrustScale = 1.0f;
        [SerializeField] private float rotorThrustScale = 1.8f;
        [SerializeField] private float liftScale = 0.48f;
        [SerializeField] private float gliderLaunchSpeed = 22f;

        [Header("Aerodynamics")]
        [SerializeField] private float fuselageDragCoefficient = 0.30f;
        [SerializeField] private float fuselageReferenceArea = 0.55f;
        [SerializeField] private float wingZeroLiftCoefficient = 0.08f;
        [SerializeField] private float wingLiftSlopePerRadian = 5.2f;
        [SerializeField] private float wingStallAngle = 14f;
        [SerializeField] private float wingPostStallCoefficient = 0.32f;
        [SerializeField] private float wingProfileDragCoefficient = 0.018f;
        [SerializeField] private float aerodynamicAngularDamping = 0.055f;

        private const float MaximumSafeCoordinate = 100000f;
        private const float MaximumSafeSpeed = 350f;
        private const float MaximumSafeAngularSpeed = 8f;
        private const float MaximumAircraftWingLoadFactor = 2.4f;
        private const float StandardEngineAccelerationLimit = 8.5f;
        private const float SuperEngineAccelerationLimit = 12f;
        private const float HyperEngineAccelerationLimit = 16f;
        private const float StandardRotorAccelerationLimit = 18f;
        private const float SuperRotorAccelerationLimit = 28f;

        private readonly List<CraftPart> aircraftParts = new List<CraftPart>();
        private Rigidbody body;
        private bool flightEnabled;
        private Vector3 lastSafePosition;
        private Quaternion lastSafeRotation = Quaternion.identity;
        private bool hasSafePose;
        private float pitchInput;
        private float rollInput;
        private float yawInput;
        private const float MobileStickRadius = 76f;
        private int mobileLeftFingerId = -1;
        private int mobileRightFingerId = -1;
        private Vector2 mobileLeftStick;
        private Vector2 mobileRightStick;


        public bool FlightEnabled => flightEnabled;
        public float SpeedKmh => body == null || !IsFinite(body.velocity)
            ? 0f : body.velocity.magnitude * 3.6f;
        public int ThrottlePercent => Mathf.RoundToInt(Mathf.Clamp01(throttle) * 100f);
        public float CurrentWingLiftForce { get; private set; }
        public float CurrentRotorLiftForce { get; private set; }
        public float CurrentEngineThrustForce { get; private set; }
        public float CurrentRotorThrustForce { get; private set; }
        public float CurrentLiftForce => CurrentWingLiftForce + CurrentRotorLiftForce;
        public float CurrentWeightNewtons => body == null || !IsFinite(body.mass)
            ? 5f * Physics.gravity.magnitude
            : body.mass * Physics.gravity.magnitude;
        public float Altitude => body == null || !IsFinite(body.position.y)
            ? 0f : body.position.y;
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
            body.maxAngularVelocity = MaximumSafeAngularSpeed;
            if (IsSafeWorldPosition(body.position) && IsFinite(body.rotation))
            {
                lastSafePosition = body.position;
                lastSafeRotation = body.rotation;
                hasSafePose = true;
            }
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

            if (enabled && (!IsSafeWorldPosition(body.position) || !IsFinite(body.rotation)))
                RecoverFromInvalidPhysicsState();

            flightEnabled = enabled;
            body.isKinematic = !enabled;
            body.useGravity = enabled;

            if (!enabled)
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                CurrentWingLiftForce = 0f;
                CurrentRotorLiftForce = 0f;
                CurrentEngineThrustForce = 0f;
                CurrentRotorThrustForce = 0f;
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
            body.position = IsSafeWorldPosition(position) ? position : Vector3.up * 2f;
            body.rotation = Quaternion.identity;
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            lastSafePosition = body.position;
            lastSafeRotation = body.rotation;
            hasSafePose = true;

            foreach (CraftPart part in GetAttachedParts())
                part.ResetAttachedPosition();
        }

                private void Update()
        {
            if (!flightEnabled)
            {
                mobileLeftFingerId = -1;
                mobileRightFingerId = -1;
                mobileLeftStick = Vector2.zero;
                mobileRightStick = Vector2.zero;
                return;
            }

            if (Application.isMobilePlatform)
                ReadMobileFlightControls();
            else
            {
                mobileLeftStick = Vector2.zero;
                mobileRightStick = Vector2.zero;
            }

            if (Application.isMobilePlatform)
            {
                pitchInput = -mobileLeftStick.y;
                rollInput = mobileLeftStick.x;
                yawInput = mobileRightStick.x;
            }
            else
            {
                pitchInput = 0f;
                if (Input.GetKey(KeyCode.W)) pitchInput -= 1f;
                if (Input.GetKey(KeyCode.S)) pitchInput += 1f;
                rollInput = 0f;
                if (Input.GetKey(KeyCode.D)) rollInput += 1f;
                if (Input.GetKey(KeyCode.A)) rollInput -= 1f;
                yawInput = 0f;
                if (Input.GetKey(KeyCode.Q)) yawInput -= 1f;
                if (Input.GetKey(KeyCode.E)) yawInput += 1f;
            }

            float throttleDirection = Application.isMobilePlatform
                ? mobileRightStick.y
                : ((Input.GetKey(KeyCode.LeftShift) ? 1f : 0f) -
                   (Input.GetKey(KeyCode.LeftControl) ? 1f : 0f));
            if (Mathf.Abs(throttleDirection) > 0.05f)
                throttle = Mathf.Clamp01(throttle +
                    throttleDirection * throttleChangeRate * Time.deltaTime);

            AircraftLandingGear landingGear = GetComponent<AircraftLandingGear>();
            if (landingGear != null)
            {
                // A/D steers the aircraft on the runway; Q/E remains the rudder input.
                float groundSteering = Mathf.Clamp(yawInput + rollInput, -1f, 1f);
                landingGear.SetControls(groundSteering,
                    !Application.isMobilePlatform && Input.GetKey(KeyCode.Space));
            }
        }

        private void ReadMobileFlightControls()
        {
            Vector2 leftCentre = new Vector2(Screen.width * 0.16f, Screen.height * 0.20f);
            Vector2 rightCentre = new Vector2(Screen.width * 0.84f, Screen.height * 0.20f);

            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.phase == TouchPhase.Began)
                {
                    if (mobileLeftFingerId < 0 && touch.position.x < Screen.width * 0.5f &&
                        touch.position.y < Screen.height * 0.58f &&
                        Vector2.Distance(touch.position, leftCentre) < MobileStickRadius * 1.8f)
                        mobileLeftFingerId = touch.fingerId;
                    else if (mobileRightFingerId < 0 && touch.position.x >= Screen.width * 0.5f &&
                             touch.position.y < Screen.height * 0.58f &&
                             Vector2.Distance(touch.position, rightCentre) < MobileStickRadius * 1.8f)
                        mobileRightFingerId = touch.fingerId;
                }

                if (touch.fingerId == mobileLeftFingerId)
                {
                    if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                    {
                        mobileLeftFingerId = -1;
                        mobileLeftStick = Vector2.zero;
                    }
                    else
                    {
                        mobileLeftStick = Vector2.ClampMagnitude(
                            (touch.position - leftCentre) / MobileStickRadius, 1f);
                        if (mobileLeftStick.sqrMagnitude < 0.025f)
                            mobileLeftStick = Vector2.zero;
                    }
                }

                if (touch.fingerId == mobileRightFingerId)
                {
                    if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                    {
                        mobileRightFingerId = -1;
                        mobileRightStick = Vector2.zero;
                    }
                    else
                    {
                        mobileRightStick = Vector2.ClampMagnitude(
                            (touch.position - rightCentre) / MobileStickRadius, 1f);
                        if (mobileRightStick.sqrMagnitude < 0.025f)
                            mobileRightStick = Vector2.zero;
                    }
                }
            }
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
            DetachDamagedPart(part, part.transform.position,
                "structural-joint-break", 0f, 0f);
        }

        private void HandleCollision(CraftPart directPart, Collision collision)
        {
            if (!flightEnabled || collision == null || collision.contactCount == 0)
                return;

            ContactPoint hit = collision.GetContact(0);
            Rigidbody otherBody = collision.rigidbody;
            Vector3 pointVelocity = body.GetPointVelocity(hit.point);
            if (otherBody != null)
                pointVelocity -= otherBody.GetPointVelocity(hit.point);

            float normalImpactSpeed = Mathf.Abs(
                Vector3.Dot(pointVelocity, hit.normal));
            float normalImpulseMagnitude = Mathf.Abs(
                Vector3.Dot(collision.impulse, hit.normal));
            if (!IsFinite(normalImpactSpeed) || !IsFinite(normalImpulseMagnitude) ||
                normalImpactSpeed < 2.8f)
                return;

            // Damage follows normal impact energy; tangential runway speed is not
            // treated as a crash load.
            float effectiveMass = normalImpulseMagnitude /
                Mathf.Max(0.1f, normalImpactSpeed);
            effectiveMass = Mathf.Clamp(effectiveMass, 0.25f,
                Mathf.Max(0.25f, body.mass));
            float impactEnergy = 0.5f * effectiveMass *
                normalImpactSpeed * normalImpactSpeed;
            float damage = Mathf.Max(0f, impactEnergy - 20f) * 0.05f;
            Vector3 normalImpactImpulse =
                Vector3.Dot(collision.impulse, hit.normal) * hit.normal;

            CraftPart struckPart = directPart;
            if (struckPart == null || struckPart.IsDetached)
            {
                Collider contactedCollider = hit.thisCollider;
                if (contactedCollider != null)
                {
                    CraftPart contactPart =
                        contactedCollider.GetComponentInParent<CraftPart>();
                    if (contactPart != null && !contactPart.IsDetached &&
                        contactPart.transform.IsChildOf(transform))
                        struckPart = contactPart;
                }
            }

            if (impactEnergy > 50f)
            {
                SoftBodyDeformer impactedSurface = FindNearestSoftBody(struckPart, hit.point);
                if (impactedSurface != null)
                {
                    impactedSurface.ApplyImpact(hit.point, normalImpactImpulse,
                        Mathf.Clamp(impactEnergy * 0.025f, 5f, 400f));

                    // If the hull capsule receives the initial contact, use the nearest
                    // deforming module surface to find the joint that actually took the hit.
                    if (struckPart == null)
                    {
                        CraftPart surfacePart =
                            impactedSurface.GetComponentInParent<CraftPart>();
                        if (surfacePart != null && !surfacePart.IsDetached &&
                            surfacePart.transform.IsChildOf(transform))
                            struckPart = surfacePart;
                    }
                }
            }

            if (struckPart == null || struckPart.IsDetached || damage < 6f)
                return;

            float remaining = struckPart.ApplyDamage(damage);
            Renderer renderer = struckPart.GetComponent<Renderer>();
            if (renderer != null)
            {
                Color original = renderer.material.color;
                renderer.material.color = Color.Lerp(
                    new Color(0.12f, 0.055f, 0.035f), original,
                    struckPart.Integrity01);
            }

            if (remaining <= 0f)
                DetachDamagedPart(struckPart, hit.point,
                    "impact", normalImpactSpeed, damage);
        }

        private static float GetSoftBodySurfaceDistanceSquared(
            SoftBodyDeformer candidate, Vector3 hitPoint)
        {
            if (candidate == null) return float.MaxValue;
            Collider surfaceCollider = candidate.GetComponent<Collider>();
            Vector3 closestPoint = surfaceCollider != null && surfaceCollider.enabled
                ? surfaceCollider.ClosestPoint(hitPoint)
                : candidate.transform.position;
            return (closestPoint - hitPoint).sqrMagnitude;
        }

        private SoftBodyDeformer FindNearestSoftBody(CraftPart directPart, Vector3 hitPoint)
        {
            SoftBodyDeformer nearest = null;
            float nearestDistance = float.MaxValue;

            if (directPart != null)
            {
                SoftBodyDeformer[] local =
                    directPart.GetComponentsInChildren<SoftBodyDeformer>();
                foreach (SoftBodyDeformer candidate in local)
                {
                    float distance = GetSoftBodySurfaceDistanceSquared(candidate, hitPoint);
                    if (distance < nearestDistance)
                    {
                        nearestDistance = distance;
                        nearest = candidate;
                    }
                }
                if (nearest != null) return nearest;
            }

            // Compare actual collider surfaces, not transform origins, so wingtip
            // damage is not assigned to a distant mesh whose pivot sits nearer the hit.
            SoftBodyDeformer[] surfaces = GetComponentsInChildren<SoftBodyDeformer>();
            foreach (SoftBodyDeformer candidate in surfaces)
            {
                float distance = GetSoftBodySurfaceDistanceSquared(candidate, hitPoint);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = candidate;
                }
            }

            return nearest;
        }

        private void DetachDamagedPart(CraftPart part, Vector3 hitPoint,
            string reason, float normalImpactSpeed, float appliedDamage)
        {
            if (part == null || part.IsDetached) return;

            Debug.LogWarning("AeroForge module detached: " + part.name +
                " | kind=" + part.Kind +
                " | strength=" + part.Strength.ToString("0") +
                " | integrity=" + part.Integrity.ToString("0") + "/" +
                    part.MaxIntegrity.ToString("0") +
                " | reason=" + reason +
                " | normalImpact=" + normalImpactSpeed.ToString("0.0") + " m/s" +
                " | damage=" + appliedDamage.ToString("0.0"));

            // Collision response is already reflected in the aircraft velocity.
            // Sample the module's centre velocity before removing it from the compound body.
            Vector3 releaseVelocity = body.GetPointVelocity(part.transform.position);
            Vector3 releaseAngularVelocity = body.angularVelocity;
            Vector3 separationDirection = part.transform.position - hitPoint;
            if (separationDirection.sqrMagnitude < 0.01f)
                separationDirection = part.transform.position - body.worldCenterOfMass;

            Rigidbody detachedBody = part.DetachFromCraft();
            if (detachedBody == null) return;

            RecalculateMassProperties();
            detachedBody.velocity = releaseVelocity;
            detachedBody.angularVelocity = releaseAngularVelocity;

            // A small outward split impulse avoids immediate collider overlap without
            // replaying the entire collision impulse a second time.
            if (separationDirection.sqrMagnitude > 0.0001f)
                detachedBody.AddForce(separationDirection.normalized *
                    (part.PartMass * 0.35f), ForceMode.Impulse);

            BreakableProp breakable = part.GetComponent<BreakableProp>();
            if (breakable == null)
                breakable = part.gameObject.AddComponent<BreakableProp>();
            breakable.ActivatePhysics();
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private static bool IsFinite(Quaternion value)
        {
            return IsFinite(value.x) && IsFinite(value.y) &&
                   IsFinite(value.z) && IsFinite(value.w);
        }

        private static bool IsSafeWorldPosition(Vector3 position)
        {
            return IsFinite(position) &&
                   Mathf.Abs(position.x) <= MaximumSafeCoordinate &&
                   Mathf.Abs(position.y) <= MaximumSafeCoordinate &&
                   Mathf.Abs(position.z) <= MaximumSafeCoordinate;
        }

        private bool EnsureValidPhysicsState()
        {
            if (!IsSafeWorldPosition(body.position) || !IsFinite(body.rotation) ||
                !IsFinite(body.velocity) || !IsFinite(body.angularVelocity))
            {
                RecoverFromInvalidPhysicsState();
                return false;
            }

            float speed = body.velocity.magnitude;
            float angularSpeed = body.angularVelocity.magnitude;
            if (!IsFinite(speed) || !IsFinite(angularSpeed))
            {
                RecoverFromInvalidPhysicsState();
                return false;
            }

            if (speed > MaximumSafeSpeed)
                body.velocity = Vector3.ClampMagnitude(body.velocity, MaximumSafeSpeed);
            if (angularSpeed > MaximumSafeAngularSpeed)
                body.angularVelocity = Vector3.ClampMagnitude(
                    body.angularVelocity, MaximumSafeAngularSpeed);

            return true;
        }

        private void StoreSafePoseIfValid()
        {
            if (!IsSafeWorldPosition(body.position) || !IsFinite(body.rotation))
                return;

            lastSafePosition = body.position;
            lastSafeRotation = body.rotation;
            hasSafePose = true;
        }

        private void RecoverFromInvalidPhysicsState()
        {
            Vector3 recoveryPosition = hasSafePose &&
                IsSafeWorldPosition(lastSafePosition)
                ? lastSafePosition : Vector3.up * 2f;
            Quaternion recoveryRotation = hasSafePose && IsFinite(lastSafeRotation)
                ? lastSafeRotation : Quaternion.identity;

            body.position = recoveryPosition;
            body.rotation = recoveryRotation;
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.Sleep();
            body.WakeUp();
            CurrentWingLiftForce = 0f;
            CurrentRotorLiftForce = 0f;
            CurrentEngineThrustForce = 0f;
            CurrentRotorThrustForce = 0f;

            lastSafePosition = recoveryPosition;
            lastSafeRotation = recoveryRotation;
            hasSafePose = true;
            Debug.LogWarning("AeroForge: invalid aircraft physics state detected; " +
                "restored the last safe pose and cleared invalid velocity.");
        }

        private void RecalculateMassProperties()
        {
            if (body == null) return;

            // Keep the five-kilogram fuselage in the mass model and remove any module
            // that has just separated. The compound collider's inertia must follow suit.
            float totalMass = 5f;
            Vector3 weightedLocalCenter = Vector3.zero;
            foreach (CraftPart attachedPart in GetAttachedParts())
            {
                if (attachedPart == null || attachedPart.IsDetached) continue;

                float partMass = Mathf.Max(0.01f, attachedPart.PartMass);
                Vector3 localPosition = transform.InverseTransformPoint(
                    attachedPart.transform.position);
                totalMass += partMass;
                weightedLocalCenter += localPosition * partMass;
            }

            body.mass = Mathf.Max(5f, totalMass);
            body.centerOfMass = weightedLocalCenter / body.mass;
            body.ResetInertiaTensor();
        }

        private static bool IsHorizontalLiftingSurface(CraftPart part)
        {
            if (part == null) return false;
            if (part.Kind == PartKind.Wing) return true;
            if (part.Kind != PartKind.Tail) return false;

            Vector3 size = part.transform.localScale;
            return size.y <= size.x;
        }

        private void ApplyVerticalTailStability(CraftPart part, float airDensity,
            float yawControl)
        {
            if (part == null || body == null || part.SurfaceArea <= 0.001f)
                return;

            Vector3 surfaceVelocity = body.GetPointVelocity(part.transform.position);
            float surfaceSpeed = surfaceVelocity.magnitude;
            if (!IsFinite(surfaceVelocity) || !IsFinite(surfaceSpeed) ||
                surfaceSpeed < 2f || surfaceSpeed > MaximumSafeSpeed)
                return;

            Vector3 localAirVelocity =
                part.transform.InverseTransformDirection(surfaceVelocity);
            if (localAirVelocity.z <= 0.5f)
                return;

            // Sideslip creates a weather-vane restoring force on the aft fin.
            // Rudder input adds a commanded side-force at the same real lever arm.
            float sideslip = Mathf.Atan2(localAirVelocity.x,
                Mathf.Max(0.5f, localAirVelocity.z));
            float sideForceCoefficient = Mathf.Clamp(
                wingLiftSlopePerRadian * sideslip + yawControl * 1.15f,
                -1.5f, 1.5f);
            float dynamicPressure = Mathf.Min(
                0.5f * airDensity * surfaceSpeed * surfaceSpeed, 75000f);
            float sideForceMagnitude = Mathf.Min(12000f,
                dynamicPressure * Mathf.Clamp(part.SurfaceArea, 0.01f, 4f) *
                liftScale * sideForceCoefficient * 0.8f);
            Vector3 sideForce = -part.transform.right * sideForceMagnitude;

            if (IsFinite(sideForce))
                body.AddForceAtPosition(sideForce,
                    part.transform.position, ForceMode.Force);
        }


        /// <summary>
        /// Rate-command flight controls provide a dependable response even on simple
        /// wing meshes whose visual ailerons/elevator are not individually animated.
        /// Control authority fades with airspeed and dynamic pressure, so the aircraft
        /// remains controllable in flight without behaving like a powered toy at rest.
        /// </summary>
        private void ApplyFixedWingControlMoments(float pitch, float roll, float yaw,
            float airspeed, float dynamicPressure, Vector3 localAngularVelocity)
        {
            float speedAuthority = Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(5f, 20f, airspeed));
            float pressureAuthority = Mathf.Clamp(dynamicPressure / 300f, 0.20f, 1f);
            float authority = speedAuthority * pressureAuthority;
            if (authority <= 0.001f) return;

            // Local +X pitches the nose down, +Y yaws right and +Z raises the
            // right wing. Reverse roll so D banks right and A banks left.
            // Command moderate aircraft rotation rates instead of near-vertical
            // pitch snaps. Aerodynamic lift and drag should determine the trajectory.
            Vector3 desiredRates = new Vector3(
                pitch * 0.32f,
                yaw * 0.42f,
                -roll * 0.75f) * authority;

            Vector3 rateError = desiredRates - localAngularVelocity;
            Vector3 angularAcceleration = new Vector3(
                rateError.x * 2.4f,
                rateError.y * 2.2f,
                rateError.z * 2.8f);
            angularAcceleration = Vector3.ClampMagnitude(angularAcceleration, 5f);
            if (IsFinite(angularAcceleration))
                body.AddRelativeTorque(angularAcceleration, ForceMode.Acceleration);
        }

        private void FixedUpdate()
        {
            if (!flightEnabled) return;
            if (!EnsureValidPhysicsState()) return;

            StoreSafePoseIfValid();
            CurrentWingLiftForce = 0f;
            CurrentRotorLiftForce = 0f;
            CurrentEngineThrustForce = 0f;
            CurrentRotorThrustForce = 0f;

            List<CraftPart> parts = GetAttachedParts();
            float aircraftMass = Mathf.Max(5f, body.mass);
            Vector3 aircraftVelocity = body.velocity;
            float aircraftSpeed = aircraftVelocity.magnitude;
            float altitude = body.worldCenterOfMass.y;
            float airDensity = AeroForgeAtmosphere.GetAirDensity(altitude);
            if (!IsFinite(airDensity) || airDensity <= 0f)
                airDensity = AeroForgeAtmosphere.SeaLevelAirDensity;

            float dynamicPressure = Mathf.Min(
                0.5f * airDensity * aircraftSpeed * aircraftSpeed, 75000f);
            Vector3 dragDirection = aircraftSpeed > 0.01f
                ? -aircraftVelocity / aircraftSpeed : Vector3.zero;
            float power = Mathf.Clamp01(throttle);

            AircraftLandingGear landingGear = GetComponent<AircraftLandingGear>();
            bool onLandingGear = landingGear != null && landingGear.IsGrounded;
            // Keep the nose-wheel / runway transition predictable. Elevator remains
            // available once the aircraft has enough airflow to rotate for take-off.
            // Do not disable flight controls simply because one WheelCollider still
            // touches the runway. Wheel contact can persist through rotation and lift-off.
            float pitchControl = aircraftSpeed >= 6f ? pitchInput : 0f;
            float rollControl = aircraftSpeed >= 9f ? rollInput : 0f;
            float yawControl = aircraftSpeed >= 7f ? yawInput : 0f;
            // Blend a little rudder into bank commands for coordinated fixed-wing turns.
            float rudderControl = Mathf.Clamp(yawControl + rollControl * 0.30f, -1f, 1f);

            bool hasRotor = false;
            float requestedEngineThrust = 0f;
            float requestedRotorThrust = 0f;
            float maximumEngineStrength = 0f;
            float maximumRotorStrength = 0f;
            float totalLiftingArea = 0f;

            foreach (CraftPart part in parts)
            {
                if (part == null || part.IsDetached) continue;

                if (part.Kind == PartKind.Engine)
                {
                    requestedEngineThrust += Mathf.Max(0f,
                        part.Strength * engineThrustScale * power);
                    maximumEngineStrength = Mathf.Max(maximumEngineStrength, part.Strength);
                }
                else if (part.Kind == PartKind.Rotor)
                {
                    hasRotor = true;
                    requestedRotorThrust += Mathf.Max(0f,
                        part.Strength * rotorThrustScale * power);
                    maximumRotorStrength = Mathf.Max(maximumRotorStrength, part.Strength);
                }

                if ((part.Kind == PartKind.Wing ||
                    (part.Kind == PartKind.Tail && IsHorizontalLiftingSurface(part))) &&
                    part.SurfaceArea > 0.001f)
                {
                    totalLiftingArea += Mathf.Clamp(part.SurfaceArea, 0.01f, 20f);
                }
            }

            // Propulsion is bounded by the mass of the complete aircraft, not by the
            // number of modules alone. Upgrade engines retain a higher acceleration cap.
            float engineAccelerationLimit = maximumEngineStrength >= 2500f
                ? HyperEngineAccelerationLimit
                : (maximumEngineStrength >= 1000f
                    ? SuperEngineAccelerationLimit : StandardEngineAccelerationLimit);
            float maximumEngineThrust = aircraftMass * engineAccelerationLimit;
            float engineOutputScale = requestedEngineThrust > maximumEngineThrust &&
                requestedEngineThrust > 0.001f
                ? maximumEngineThrust / requestedEngineThrust : 1f;

            float rotorAccelerationLimit = maximumRotorStrength >= 100f
                ? SuperRotorAccelerationLimit : StandardRotorAccelerationLimit;
            float maximumRotorThrust = aircraftMass * rotorAccelerationLimit;
            float rotorOutputScale = requestedRotorThrust > maximumRotorThrust &&
                requestedRotorThrust > 0.001f
                ? maximumRotorThrust / requestedRotorThrust : 1f;

            foreach (CraftPart part in parts)
            {
                if (part == null || part.IsDetached) continue;

                switch (part.Kind)
                {
                    case PartKind.Engine:
                    {
                        float engineThrust = Mathf.Max(0f,
                            part.Strength * engineThrustScale * power * engineOutputScale);
                        // The stock engine behaves like a propeller: thrust falls gradually
                        // as forward airspeed approaches the useful propeller regime.
                        float propellerEfficiency = Mathf.Lerp(
                            1f, 0.72f, Mathf.InverseLerp(30f, 140f, aircraftSpeed));
                        // Propulsion always follows the aircraft's nose axis. This avoids
                        // accidentally cancelling thrust if a placed engine module is rotated.
                        Vector3 engineForce = transform.forward *
                            (engineThrust * propellerEfficiency);
                        if (IsFinite(engineForce))
                        {
                            body.AddForceAtPosition(engineForce,
                                part.transform.position, ForceMode.Force);
                            CurrentEngineThrustForce += engineForce.magnitude;
                        }
                        break;
                    }

                    case PartKind.Rotor:
                    {
                        float baseThrust = Mathf.Max(0f,
                            part.Strength * rotorThrustScale * power * rotorOutputScale);
                        Vector3 rotorPosition = transform.InverseTransformPoint(
                            part.transform.position);

                        // A quadcopter steers by changing the thrust of individual motors.
                        // Front/rear and left/right motors receive opposite corrections,
                        // creating pitch and roll moments through their real arm length.
                        float pitchMix = -pitchControl *
                            Mathf.Clamp(rotorPosition.z / 1.15f, -1f, 1f) * 0.22f;
                        float rollMix = -rollControl *
                            Mathf.Clamp(rotorPosition.x / 1.35f, -1f, 1f) * 0.22f;
                        float spinDirection = rotorPosition.x * rotorPosition.z >= 0f
                            ? 1f : -1f;
                        float yawMix = yawControl * spinDirection * 0.10f;
                        float rotorThrust = baseThrust *
                            Mathf.Clamp(1f + pitchMix + rollMix + yawMix, 0.35f, 1.65f);

                        Vector3 rotorForce = part.transform.up * rotorThrust;
                        if (IsFinite(rotorForce))
                        {
                            body.AddForceAtPosition(rotorForce,
                                part.transform.position, ForceMode.Force);
                            CurrentRotorThrustForce += rotorForce.magnitude;
                            CurrentRotorLiftForce += Mathf.Max(0f,
                                Vector3.Dot(rotorForce, Vector3.up));
                        }
                        break;
                    }

                    case PartKind.Wing:
                    case PartKind.Tail:
                    {
                        if (part.Kind == PartKind.Tail &&
                            !IsHorizontalLiftingSurface(part))
                        {
                            ApplyVerticalTailStability(part, airDensity, rudderControl);
                            break;
                        }

                        if (!IsHorizontalLiftingSurface(part) ||
                            part.SurfaceArea <= 0.001f)
                            break;

                        // Point velocity includes rotational airflow at the wingtip, so
                        // asymmetric lift, stalls and control input generate real moments.
                        Vector3 surfaceVelocity =
                            body.GetPointVelocity(part.transform.position);
                        float surfaceSpeed = surfaceVelocity.magnitude;
                        if (!IsFinite(surfaceVelocity) || !IsFinite(surfaceSpeed) ||
                            surfaceSpeed < 1f || surfaceSpeed > MaximumSafeSpeed)
                            break;

                        float surfaceDynamicPressure = Mathf.Min(
                            0.5f * airDensity * surfaceSpeed * surfaceSpeed, 75000f);
                        Vector3 surfaceDragDirection = -surfaceVelocity / surfaceSpeed;
                        Vector3 localAirVelocity =
                            part.transform.InverseTransformDirection(surfaceVelocity);
                        if (localAirVelocity.z <= 0.5f) break;

                        // Angle of attack is calculated in the local reference frame of
                        // each lifting module instead of using only the fuselage attitude.
                        float angleOfAttack = Mathf.Atan2(
                            -localAirVelocity.y, localAirVelocity.z);
                        float angleDegrees = Mathf.Abs(angleOfAttack) * Mathf.Rad2Deg;

                        float linearLiftCoefficient = wingZeroLiftCoefficient +
                            wingLiftSlopePerRadian * angleOfAttack;
                        linearLiftCoefficient = Mathf.Clamp(
                            linearLiftCoefficient, -1.6f, 1.6f);
                        float stallBlend = Mathf.SmoothStep(0f, 1f,
                            Mathf.InverseLerp(wingStallAngle,
                                wingStallAngle + 10f, angleDegrees));
                        float postStallCoefficient =
                            Mathf.Sign(linearLiftCoefficient) * wingPostStallCoefficient;
                        float liftCoefficient = Mathf.Lerp(
                            linearLiftCoefficient, postStallCoefficient, stallBlend);

                        // Elevator changes tail lift; ailerons change left/right wing lift.
                        // Their force is applied at each module, so the resulting torque
                        // depends on the actual aircraft geometry and centre of mass.
                        Vector3 localPosition = transform.InverseTransformPoint(
                            part.transform.position);
                        float pitchEffectiveness = part.Kind == PartKind.Tail
                            ? 0.52f : 0.035f;
                        float rollEffectiveness = part.Kind == PartKind.Tail
                            ? 0.015f : 0.18f;
                        float controlLift = pitchControl * pitchEffectiveness -
                            rollControl * Mathf.Sign(localPosition.x) * rollEffectiveness;
                        liftCoefficient += controlLift;

                        Vector3 liftDirection = Vector3.ProjectOnPlane(
                            part.transform.up, surfaceVelocity / surfaceSpeed);
                        if (liftDirection.sqrMagnitude > 0.001f)
                        {
                            liftDirection.Normalize();
                            float effectiveArea = Mathf.Clamp(
                                part.SurfaceArea, 0.01f, 20f) * liftScale;
                            float lift = surfaceDynamicPressure * effectiveArea *
                                liftCoefficient;
                            // Share one aircraft-level load limit between every wing and
                            // horizontal tail surface. Two wing halves must not each get an
                            // independent 3-g allowance during a pull-up.
                            float areaShare = totalLiftingArea > 0.001f
                                ? Mathf.Clamp(part.SurfaceArea, 0.01f, 20f) / totalLiftingArea
                                : 1f;
                            float totalLiftLimit = aircraftMass *
                                Physics.gravity.magnitude * MaximumAircraftWingLoadFactor;
                            float perSurfaceLimit = Mathf.Max(1f, totalLiftLimit * areaShare);
                            lift = Mathf.Clamp(lift, -perSurfaceLimit, perSurfaceLimit);

                            Vector3 liftForce = liftDirection * lift;
                            if (IsFinite(liftForce))
                            {
                                body.AddForceAtPosition(liftForce,
                                    part.transform.position, ForceMode.Force);
                                CurrentWingLiftForce += Mathf.Max(0f,
                                    Vector3.Dot(liftForce, Vector3.up));
                            }

                            float soundSpeed = AeroForgeAtmosphere.GetSpeedOfSound(altitude);
                            float mach = surfaceSpeed / Mathf.Max(1f, soundSpeed);
                            float waveDrag = Mathf.Pow(Mathf.Max(0f, mach - 0.72f), 2f) * 0.85f;
                            float profileCd = wingProfileDragCoefficient +
                                0.045f * angleOfAttack * angleOfAttack +
                                0.42f * stallBlend + waveDrag;
                            float profileDrag = Mathf.Min(50000f,
                                surfaceDynamicPressure *
                                Mathf.Clamp(part.SurfaceArea, 0.01f, 20f) * profileCd);

                            // Induced drag follows lift squared and rises sharply near stall.
                            float inducedDenominator = surfaceDynamicPressure *
                                Mathf.Max(0.05f, effectiveArea) * Mathf.PI * 5.2f * 0.78f;
                            float inducedDrag = inducedDenominator > 0.01f
                                ? Mathf.Min(50000f, lift * lift / inducedDenominator)
                                : 0f;
                            Vector3 dragForce = surfaceDragDirection *
                                (profileDrag + inducedDrag);
                            if (IsFinite(dragForce))
                                body.AddForce(dragForce, ForceMode.Force);
                        }
                        break;
                    }
                }
            }

            // Parasite drag uses dynamic pressure and adds a transonic drag rise.
            if (aircraftSpeed > 0.5f)
            {
                float soundSpeed = AeroForgeAtmosphere.GetSpeedOfSound(altitude);
                float mach = aircraftSpeed / Mathf.Max(1f, soundSpeed);
                float waveDrag = Mathf.Pow(Mathf.Max(0f, mach - 0.72f), 2f) * 0.85f;
                float fuselageCd = fuselageDragCoefficient + waveDrag * 1.4f;
                float fuselageDrag = Mathf.Min(50000f,
                    dynamicPressure * fuselageReferenceArea * fuselageCd);
                Vector3 fuselageForce = dragDirection * fuselageDrag;
                if (IsFinite(fuselageForce))
                    body.AddForce(fuselageForce, ForceMode.Force);
            }

            Vector3 localAngularVelocity =
                transform.InverseTransformDirection(body.angularVelocity);
            if (hasRotor)
            {
                // Rotorcraft retain a rate damper and a gentle self-levelling assist,
                // while the actual control moments come from differential motor thrust.
                float rotorRateDamping = Mathf.Max(0.55f,
                    rotorRateResponse * 0.18f + dynamicPressure * 0.0015f);
                body.AddRelativeTorque(-localAngularVelocity * rotorRateDamping,
                    ForceMode.Acceleration);

                if (!onLandingGear && Mathf.Abs(pitchControl) < 0.08f &&
                    Mathf.Abs(rollControl) < 0.08f)
                {
                    Quaternion levelCorrection = Quaternion.FromToRotation(
                        transform.up, Vector3.up);
                    levelCorrection.ToAngleAxis(
                        out float correctionAngle, out Vector3 correctionAxis);
                    if (IsFinite(correctionAngle) && IsFinite(correctionAxis) &&
                        correctionAngle > 0.05f && correctionAxis.sqrMagnitude > 0.001f)
                    {
                        Vector3 correctionWorld = correctionAxis.normalized *
                            (correctionAngle * Mathf.Deg2Rad * rotorLevelResponse);
                        body.AddRelativeTorque(
                            transform.InverseTransformDirection(correctionWorld),
                            ForceMode.Acceleration);
                    }
                }
            }
            else if (IsFinite(localAngularVelocity))
            {
                // Aerodynamic damping opposes rotation but never auto-levels a fixed wing.
                // Its strength rises with airspeed and dynamic pressure.
                float dampingScale = dynamicPressure * aerodynamicAngularDamping *
                    Mathf.Clamp(aircraftMass / 15f, 0.65f, 2f);
                if (dampingScale > 0.001f)
                    body.AddRelativeTorque(-localAngularVelocity * dampingScale,
                        ForceMode.Force);

                ApplyFixedWingControlMoments(pitchControl, rollControl, yawControl,
                    aircraftSpeed, dynamicPressure, localAngularVelocity);
            }
        }
    }
}