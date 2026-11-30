using System.Collections.Generic;
using UnityEngine;

namespace AeroForge
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CraftController : MonoBehaviour
    {
        [Header("Flight tuning")]
        [SerializeField] private float fixedWingPitchRate = 0.38f;
        [SerializeField] private float fixedWingRollRate = 0.65f;
        [SerializeField] private float fixedWingYawRate = 0.28f;
        [SerializeField] private float fixedWingRateResponse = 4f;
        [SerializeField] private float rotorLevelResponse = 0.8f;
        [SerializeField] private float rotorRateResponse = 5f;
        [SerializeField, Range(0f, 1f)] private float throttle = 1f;
        [SerializeField] private float throttleChangeRate = 0.45f;
        [SerializeField] private float engineThrustScale = 0.48f;
        [SerializeField] private float rotorThrustScale = 1.8f;
        [SerializeField] private float liftScale = 0.25f;
        [SerializeField] private float gliderLaunchSpeed = 22f;

        [Header("Aerodynamics")]
        [SerializeField] private float fuselageDragCoefficient = 0.22f;
        [SerializeField] private float fuselageReferenceArea = 0.55f;
        [SerializeField] private float wingZeroLiftCoefficient = 0.20f;
        [SerializeField] private float wingLiftSlopePerRadian = 4.8f;
        [SerializeField] private float wingStallAngle = 15f;
        [SerializeField] private float wingPostStallCoefficient = 0.35f;
        [SerializeField] private float wingProfileDragCoefficient = 0.012f;
        [SerializeField] private float aerodynamicAngularDamping = 0.004f;

        private const float MaximumSafeCoordinate = 100000f;
        private const float MaximumSafeSpeed = 350f;
        private const float MaximumSafeAngularSpeed = 20f;
        private const float MaximumWingLiftPerSideG = 3f;
        private const float StandardEngineAccelerationLimit = 12f;
        private const float SuperEngineAccelerationLimit = 26f;
        private const float HyperEngineAccelerationLimit = 45f;
        private const float StandardRotorAccelerationLimit = 18f;
        private const float SuperRotorAccelerationLimit = 28f;
        private const float MaximumRotorLevelRate = 1f;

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
                landingGear.SetControls(yawInput,
                    !Application.isMobilePlatform && Input.GetKey(KeyCode.Space));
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
            DetachDamagedPart(part, part.transform.position, Vector3.zero,
                "structural-joint-break", 0f, 0f);
        }

        private void HandleCollision(CraftPart directPart, Collision collision)
        {
            if (!flightEnabled || collision == null || collision.contactCount == 0) return;

            ContactPoint hit = collision.GetContact(0);

            // Only the velocity component into the contact surface is an impact.
            // Tangential speed is normal during a runway roll and must not destroy
            // wings, engines or batteries simply because the aircraft is moving fast.
            float normalImpactSpeed = Mathf.Abs(
                Vector3.Dot(collision.relativeVelocity, hit.normal));
            float normalImpulseMagnitude = Mathf.Abs(
                Vector3.Dot(collision.impulse, hit.normal));
            if (!IsFinite(normalImpactSpeed) || !IsFinite(normalImpulseMagnitude) ||
                normalImpactSpeed < 2.2f)
                return;

            Vector3 normalImpactImpulse = Vector3.Dot(collision.impulse, hit.normal) *
                hit.normal;
            float damage = Mathf.Pow(Mathf.Max(0f, normalImpactSpeed - 3.2f), 2f) * 1.65f
                         + normalImpulseMagnitude * 0.045f;

            // Damage only the module whose collider actually received this contact.
            // Picking the globally nearest module could tear off an engine when the
            // fuselage or landing gear merely touched the runway nearby.
            CraftPart struckPart = directPart;
            if (struckPart == null || struckPart.IsDetached)
            {
                Collider contactedCollider = hit.thisCollider;
                if (contactedCollider != null)
                {
                    CraftPart contactPart = contactedCollider.GetComponentInParent<CraftPart>();
                    if (contactPart != null && !contactPart.IsDetached &&
                        contactPart.transform.IsChildOf(transform))
                        struckPart = contactPart;
                }
            }

            SoftBodyDeformer nearestSoftBody = FindNearestSoftBody(directPart, hit.point);
            if (nearestSoftBody != null)
                nearestSoftBody.ApplyImpact(hit.point, normalImpactImpulse,
                    Mathf.Max(5f, damage));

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
                DetachDamagedPart(struckPart, hit.point, normalImpactImpulse,
                    "impact", normalImpactSpeed, damage);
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

        private void DetachDamagedPart(CraftPart part, Vector3 hitPoint,
            Vector3 impactImpulse, string reason, float normalImpactSpeed,
            float appliedDamage)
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

            Rigidbody detachedBody = part.DetachFromCraft();
            if (detachedBody == null) return;

            RecalculateMassProperties();

            detachedBody.velocity = body.GetPointVelocity(hitPoint);
            detachedBody.angularVelocity = body.angularVelocity;
            detachedBody.AddForce(impactImpulse * 0.12f, ForceMode.Impulse);
            detachedBody.AddTorque(Random.insideUnitSphere * 1.2f, ForceMode.Impulse);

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

        private void ApplyVerticalTailStability(CraftPart part, float airDensity)
        {
            if (part == null || body == null || part.SurfaceArea <= 0.001f)
                return;

            Vector3 surfaceVelocity = body.GetPointVelocity(part.transform.position);
            float surfaceSpeed = surfaceVelocity.magnitude;
            if (!IsFinite(surfaceVelocity) || !IsFinite(surfaceSpeed) ||
                surfaceSpeed < 4f || surfaceSpeed > MaximumSafeSpeed)
                return;

            Vector3 localAirVelocity =
                part.transform.InverseTransformDirection(surfaceVelocity);
            if (localAirVelocity.z <= 0.5f)
                return;

            // A vertical fin creates a restoring weathercock force when the aircraft
            // moves sideways relative to its nose. It stabilizes heading, not roll.
            float sideslip = Mathf.Atan2(localAirVelocity.x,
                Mathf.Max(0.5f, localAirVelocity.z));
            float sideLiftCoefficient = Mathf.Clamp(
                wingLiftSlopePerRadian * sideslip, -1.2f, 1.2f);
            float dynamicPressure = Mathf.Min(
                0.5f * airDensity * surfaceSpeed * surfaceSpeed, 75000f);
            float sideForceMagnitude = Mathf.Min(12000f,
                dynamicPressure * Mathf.Clamp(part.SurfaceArea, 0.01f, 4f) *
                sideLiftCoefficient * 0.7f);
            Vector3 sideForce = -part.transform.right * sideForceMagnitude;

            if (IsFinite(sideForce))
                body.AddForceAtPosition(sideForce, part.transform.position, ForceMode.Force);
        }

        private void FixedUpdate()
        {
            if (!flightEnabled) return;

            if (!EnsureValidPhysicsState())
                return;

            StoreSafePoseIfValid();
            CurrentWingLiftForce = 0f;
            CurrentRotorLiftForce = 0f;
            CurrentEngineThrustForce = 0f;
            CurrentRotorThrustForce = 0f;
            List<CraftPart> parts = GetAttachedParts();
            float power = Mathf.Clamp01(throttle);
            Vector3 velocity = body.velocity;
            float speed = velocity.magnitude;
            float airDensity = AeroForgeAtmosphere.GetAirDensity(body.worldCenterOfMass.y);
            if (!IsFinite(airDensity) || airDensity <= 0f)
                airDensity = AeroForgeAtmosphere.SeaLevelAirDensity;
            float dynamicPressure = Mathf.Min(0.5f * airDensity * speed * speed, 75000f);
            Vector3 dragDirection = speed > 0.01f ? -velocity / speed : Vector3.zero;
            float totalAircraftMass = Mathf.Max(5f, body.mass);

            // Limit total propulsion by aircraft mass and engine class. This keeps
            // standard trainers controllable while preserving the stronger upgrade tiers.
            bool hasRotor = false;
            float requestedEngineThrust = 0f;
            float requestedRotorThrust = 0f;
            float maximumEngineStrength = 0f;
            float maximumRotorStrength = 0f;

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
            }

            float engineAccelerationLimit = maximumEngineStrength >= 2500f
                ? HyperEngineAccelerationLimit
                : (maximumEngineStrength >= 1000f
                    ? SuperEngineAccelerationLimit : StandardEngineAccelerationLimit);
            float maximumEngineThrust = totalAircraftMass * engineAccelerationLimit;
            float engineOutputScale = requestedEngineThrust > maximumEngineThrust &&
                requestedEngineThrust > 0.001f
                ? maximumEngineThrust / requestedEngineThrust : 1f;

            float rotorAccelerationLimit = maximumRotorStrength >= 100f
                ? SuperRotorAccelerationLimit : StandardRotorAccelerationLimit;
            float maximumRotorThrust = totalAircraftMass * rotorAccelerationLimit;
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
                        // Keep the real mount point so custom builds retain physical
                        // moments, while the stock Trainer aligns its thrust line near CG.
                        float engineThrust = Mathf.Max(0f,
                            part.Strength * engineThrustScale * power * engineOutputScale);
                        Vector3 engineForce = part.transform.forward * engineThrust;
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
                        float rotorThrust = Mathf.Max(0f,
                            part.Strength * rotorThrustScale * power * rotorOutputScale);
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
                        if (part.Kind == PartKind.Tail && !IsHorizontalLiftingSurface(part))
                        {
                            ApplyVerticalTailStability(part, airDensity);
                            break;
                        }

                        if (!IsHorizontalLiftingSurface(part) || part.SurfaceArea <= 0.001f)
                            break;

                        // Sample local airflow at the wing itself. GetPointVelocity includes
                        // airspeed caused by aircraft rotation, not only forward translation.
                        Vector3 surfaceVelocity = body.GetPointVelocity(part.transform.position);
                        float surfaceSpeed = surfaceVelocity.magnitude;
                        if (!IsFinite(surfaceVelocity) || !IsFinite(surfaceSpeed) ||
                            surfaceSpeed < 1f || surfaceSpeed > MaximumSafeSpeed)
                            break;

                        float surfaceDynamicPressure = Mathf.Min(
                            0.5f * airDensity * surfaceSpeed * surfaceSpeed, 75000f);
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
                            float lift = surfaceDynamicPressure *
                                Mathf.Clamp(part.SurfaceArea, 0.01f, 20f) *
                                liftCoefficient * liftScale;
                            float perWingLimit = Mathf.Max(50f,
                                totalAircraftMass * Physics.gravity.magnitude *
                                MaximumWingLiftPerSideG);
                            lift = Mathf.Clamp(lift, -perWingLimit, perWingLimit);

                            Vector3 liftForce = liftDirection * lift;
                            if (IsFinite(liftForce))
                            {
                                body.AddForceAtPosition(liftForce,
                                    part.transform.position, ForceMode.Force);
                                CurrentWingLiftForce += Mathf.Max(0f,
                                    Vector3.Dot(liftForce, Vector3.up));
                            }

                            // Profile drag and lift-induced drag both rise with angle of
                            // attack; the stall adds a substantial drag penalty.
                            float profileCd = wingProfileDragCoefficient +
                                0.08f * angleOfAttack * angleOfAttack +
                                0.18f * stallBlend;
                            float profileDrag = Mathf.Min(50000f,
                                surfaceDynamicPressure *
                                Mathf.Clamp(part.SurfaceArea, 0.01f, 20f) * profileCd);
                            float inducedDenominator = surfaceDynamicPressure *
                                Mathf.Max(0.1f, part.SurfaceArea) *
                                Mathf.PI * 5.5f * 0.8f;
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

            // Fuselage parasite drag is computed from dynamic pressure. The aircraft
            // now reaches its speed by balancing thrust and drag, not by a speed clamp.
            if (speed > 0.5f)
            {
                float fuselageDrag = Mathf.Min(50000f,
                    dynamicPressure * fuselageReferenceArea * fuselageDragCoefficient);
                Vector3 fuselageDragForce = dragDirection * fuselageDrag;
                if (IsFinite(fuselageDragForce))
                    body.AddForce(fuselageDragForce, ForceMode.Force);
            }

            AircraftLandingGear landingGear = GetComponent<AircraftLandingGear>();
            bool onLandingGear = landingGear != null && landingGear.IsGrounded;

            // Fixed-wing controls command a bounded rotation rate, not unlimited torque.
            // On the runway roll is locked while pitch remains available for takeoff rotation.
            // Releasing controls damps angular velocity but never levels fixed wings in flight.
            // Rotorcraft additionally use a separate attitude controller to hold hover.
            float controlAuthority = Mathf.Clamp(dynamicPressure / 600f, 0f, 1.1f);
            if (hasRotor)
                controlAuthority = 1f;

            float pitchControl = onLandingGear && speed < 10f ? 0f : pitchInput;
            // Keep aileron roll commands locked out until every wheel is airborne.
            // This prevents a held A/D key from tipping the aircraft onto a wing during
            // the takeoff roll or while it is transitioning between one and two wheels.
            float rollControl = onLandingGear ? 0f : rollInput;
            float yawControl = onLandingGear ? 0f : yawInput;

            Vector3 desiredLocalAngularVelocity = new Vector3(
                pitchControl * fixedWingPitchRate,
                yawControl * fixedWingYawRate,
                -rollControl * fixedWingRollRate) * controlAuthority;

            Vector3 localAngularVelocity =
                transform.InverseTransformDirection(body.angularVelocity);

            if (hasRotor && !onLandingGear)
            {
                Quaternion levelCorrection = Quaternion.FromToRotation(
                    transform.up, Vector3.up);
                levelCorrection.ToAngleAxis(out float correctionAngle,
                    out Vector3 correctionAxis);

                if (IsFinite(correctionAngle) && IsFinite(correctionAxis) &&
                    correctionAngle > 0.05f && correctionAxis.sqrMagnitude > 0.001f)
                {
                    float correctionRate = Mathf.Min(
                        correctionAngle * Mathf.Deg2Rad * rotorLevelResponse,
                        MaximumRotorLevelRate);
                    Vector3 correctionWorldRate = correctionAxis.normalized * correctionRate;
                    desiredLocalAngularVelocity +=
                        transform.InverseTransformDirection(correctionWorldRate);
                }
            }

            float rateResponse = hasRotor
                ? rotorRateResponse
                : fixedWingRateResponse * controlAuthority;
            if (rateResponse > 0.001f)
            {
                Vector3 rateError = desiredLocalAngularVelocity - localAngularVelocity;
                body.AddRelativeTorque(rateError * rateResponse, ForceMode.Acceleration);
            }

            // Aerodynamic damping adds drag to rotation at speed, but does not level a
            // fixed-wing aircraft. Rotor attitude stabilization is handled separately above.
            float massAuthority = Mathf.Clamp(totalAircraftMass / 20f, 0.5f, 1.5f);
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