using UnityEngine;

namespace AeroForge
{
    /// <summary>
    /// Three-wheel aircraft landing gear using WheelColliders for suspension,
    /// runway contact, nose steering and braking. Decorative wheel meshes follow physics.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class AircraftLandingGear : MonoBehaviour
    {
        private sealed class WheelUnit
        {
            public WheelCollider Collider;
            public Transform Visual;
            public Transform Strut;
            public Vector3 StrutTop;
            public bool Steering;
            public float StrutRadius;
        }

        [SerializeField] private float noseSteeringAngle = 22f;
        [SerializeField] private float highSpeedSteeringAngle = 6.5f;
        [SerializeField] private float steeringFadeStartSpeed = 4f;
        [SerializeField] private float steeringFadeEndSpeed = 28f;
        [SerializeField] private float groundYawDamping = 0.28f;
        [SerializeField] private float groundSideSlipDamping = 0.18f;
        [SerializeField] private float brakeTorque = 900f;

        private Rigidbody body;
        private WheelUnit[] wheels;
        private float steeringInput;
        private bool brakesApplied;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
        }

        public bool IsGrounded
        {
            get
            {
                if (wheels == null) return false;
                for (int i = 0; i < wheels.Length; i++)
                    if (wheels[i] != null && wheels[i].Collider != null &&
                        wheels[i].Collider.isGrounded)
                        return true;
                return false;
            }
        }

        public int GroundedWheelCount
        {
            get
            {
                if (wheels == null) return 0;
                int count = 0;
                for (int i = 0; i < wheels.Length; i++)
                    if (wheels[i] != null && wheels[i].Collider != null &&
                        wheels[i].Collider.isGrounded)
                        count++;
                return count;
            }
        }

        /// <summary>Creates left/right main wheels plus a steerable nose wheel.</summary>
        public void Initialize(Material metal, Material rubber)
        {
            if (wheels != null && wheels.Length == 3) return;
            RemoveOldStaticGearVisuals();

            wheels = new[]
            {
                CreateWheel("Left Main Wheel", new Vector3(-0.68f, -0.80f, -0.62f),
                    0.115f, false, new Vector3(-0.48f, -0.12f, -0.58f), metal, rubber),
                CreateWheel("Right Main Wheel", new Vector3(0.68f, -0.80f, -0.62f),
                    0.115f, false, new Vector3(0.48f, -0.12f, -0.58f), metal, rubber),
                CreateWheel("Steerable Nose Wheel", new Vector3(0f, -0.815f, 1.0f),
                    0.10f, true, new Vector3(0f, -0.12f, 0.88f), metal, rubber)
            };

            // Vehicle sub-stepping makes wheel contact more stable at taxi and landing speeds.
            if (wheels[0].Collider != null)
                wheels[0].Collider.ConfigureVehicleSubsteps(5f, 12, 15);
        }

        private void RemoveOldStaticGearVisuals()
        {
            // The fuselage model originally had display-only wheels and struts. Replace
            // those meshes with wheel visuals driven by the live WheelCollider poses.
            Transform shell = transform.Find("Fuselage Shell");
            if (shell == null) return;

            Transform[] children = shell.GetComponentsInChildren<Transform>(true);
            foreach (Transform child in children)
            {
                if (child == shell) continue;
                if (child.name == "Tyre" || child.name == "Wheel Hub" ||
                    child.name == "Metal Strut")
                    Destroy(child.gameObject);
            }
        }

        private WheelUnit CreateWheel(string wheelName, Vector3 center, float radius,
            bool steering, Vector3 strutTop, Material metal, Material rubber)
        {
            GameObject colliderObject = new GameObject(wheelName + " Collider");
            colliderObject.transform.SetParent(transform, false);
            colliderObject.transform.localPosition = center;
            colliderObject.transform.localRotation = Quaternion.identity;

            WheelCollider wheel = colliderObject.AddComponent<WheelCollider>();
            wheel.radius = radius;
            wheel.suspensionDistance = 0.16f;
            wheel.mass = 2f;
            wheel.wheelDampingRate = 1.8f;
            wheel.forceAppPointDistance = 0.05f;
            wheel.suspensionSpring = new JointSpring
            {
                spring = 5200f,
                damper = 420f,
                targetPosition = 0.55f
            };

            WheelFrictionCurve forward = wheel.forwardFriction;
            forward.extremumSlip = 0.32f;
            forward.extremumValue = 1f;
            forward.asymptoteSlip = 0.78f;
            forward.asymptoteValue = 0.78f;
            forward.stiffness = 1.05f;
            wheel.forwardFriction = forward;

            WheelFrictionCurve sideways = wheel.sidewaysFriction;
            sideways.extremumSlip = 0.24f;
            sideways.extremumValue = 1f;
            sideways.asymptoteSlip = 0.52f;
            sideways.asymptoteValue = 0.78f;
            sideways.stiffness = 1.05f;
            wheel.sidewaysFriction = sideways;

            GameObject visualObject = new GameObject(wheelName + " Visual");
            visualObject.transform.SetParent(transform, false);
            BuildWheelMesh(visualObject.transform, radius, metal, rubber);

            GameObject strutObject = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            strutObject.name = wheelName + " Suspension Strut";
            strutObject.transform.SetParent(transform, false);
            Collider strutCollider = strutObject.GetComponent<Collider>();
            if (strutCollider != null) strutCollider.enabled = false;
            Renderer strutRenderer = strutObject.GetComponent<Renderer>();
            if (strutRenderer != null && metal != null) strutRenderer.sharedMaterial = metal;

            return new WheelUnit
            {
                Collider = wheel,
                Visual = visualObject.transform,
                Strut = strutObject.transform,
                StrutTop = strutTop,
                Steering = steering,
                StrutRadius = steering ? 0.022f : 0.026f
            };
        }

        private static void BuildWheelMesh(Transform parent, float radius,
            Material metal, Material rubber)
        {
            GameObject tyre = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tyre.name = "Rubber Tyre";
            tyre.transform.SetParent(parent, false);
            tyre.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            tyre.transform.localScale = new Vector3(radius * 2f, radius * 0.28f, radius * 2f);
            AssignMaterialAndRemoveCollider(tyre, rubber);

            GameObject hub = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            hub.name = "Metal Wheel Hub";
            hub.transform.SetParent(parent, false);
            hub.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            hub.transform.localScale = new Vector3(radius * 1.08f, radius * 0.15f,
                radius * 1.08f);
            AssignMaterialAndRemoveCollider(hub, metal);

            GameObject brakeDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            brakeDisc.name = "Brake Disc";
            brakeDisc.transform.SetParent(parent, false);
            brakeDisc.transform.localPosition = new Vector3(radius * 0.12f, 0f, 0f);
            brakeDisc.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            brakeDisc.transform.localScale = new Vector3(radius * 1.25f, radius * 0.07f,
                radius * 1.25f);
            AssignMaterialAndRemoveCollider(brakeDisc, metal);

            for (int side = -1; side <= 1; side += 2)
            {
                for (int bolt = 0; bolt < 5; bolt++)
                {
                    float angle = bolt * Mathf.PI * 2f / 5f;
                    GameObject fastener = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    fastener.name = "Wheel Hub Bolt";
                    fastener.transform.SetParent(parent, false);
                    fastener.transform.localPosition = new Vector3(
                        side * radius * 0.19f,
                        Mathf.Cos(angle) * radius * 0.43f,
                        Mathf.Sin(angle) * radius * 0.43f);
                    fastener.transform.localScale = Vector3.one * Mathf.Max(0.009f, radius * 0.12f);
                    AssignMaterialAndRemoveCollider(fastener, metal);
                }
            }
        }

        private static void AssignMaterialAndRemoveCollider(GameObject item, Material material)
        {
            Renderer renderer = item.GetComponent<Renderer>();
            if (renderer != null && material != null) renderer.sharedMaterial = material;
            Collider collider = item.GetComponent<Collider>();
            if (collider != null) collider.enabled = false;
        }

        /// <summary>Called by the aircraft controller using Q/E and Space input.</summary>
        public void SetControls(float steering, bool brakes)
        {
            steeringInput = Mathf.Clamp(steering, -1f, 1f);
            brakesApplied = brakes;
        }

        private void FixedUpdate()
        {
            if (wheels == null) return;

            float speed = body != null && IsFinite(body.velocity)
                ? body.velocity.magnitude : 0f;
            float steeringFade = Mathf.InverseLerp(
                steeringFadeStartSpeed, steeringFadeEndSpeed, speed);
            float availableSteeringAngle = Mathf.Lerp(
                noseSteeringAngle, highSpeedSteeringAngle, steeringFade);

            int groundedWheels = GroundedWheelCount;
            bool hasGroundContact = groundedWheels > 0;
            if (body != null && hasGroundContact && speed > steeringFadeStartSpeed)
            {
                Vector3 localVelocity = transform.InverseTransformDirection(body.velocity);
                Vector3 localAngularVelocity =
                    transform.InverseTransformDirection(body.angularVelocity);
                if (IsFinite(localVelocity) && IsFinite(localAngularVelocity))
                {
                    float highSpeedBlend = Mathf.InverseLerp(
                        steeringFadeStartSpeed, steeringFadeEndSpeed, speed);
                    float contactBlend = groundedWheels >= 2 ? 1f : 0.45f;
                    float yawDamping = groundYawDamping *
                        Mathf.Lerp(0.7f, 1.4f, highSpeedBlend) * contactBlend;
                    body.AddRelativeTorque(
                        Vector3.up * (-localAngularVelocity.y * yawDamping),
                        ForceMode.Acceleration);

                    // WheelColliders can generate too little yaw on a light aircraft
                    // at taxi speed. Add a bounded steering moment while a wheel is
                    // actually on the runway so Q/E produces an immediate heading change.
                    float steeringMoment = steeringInput *
                        Mathf.Lerp(0.22f, 0.72f, highSpeedBlend) * contactBlend;
                    body.AddRelativeTorque(Vector3.up * steeringMoment,
                        ForceMode.Acceleration);

                    // Dampen lateral drift as soon as the first wheel touches down,
                    // including one-wheel takeoff / landing transitions.
                    Vector3 sideSlipCorrection = -transform.right *
                        (localVelocity.x * groundSideSlipDamping *
                         highSpeedBlend * contactBlend);
                    body.AddForce(sideSlipCorrection, ForceMode.Acceleration);
                }
            }

            for (int i = 0; i < wheels.Length; i++)
            {
                WheelUnit unit = wheels[i];
                if (unit == null || unit.Collider == null) continue;

                // Do not carry a steering angle through flight: the nose wheel only
                // steers while the aircraft is actually in contact with the ground.
                unit.Collider.steerAngle = unit.Steering && hasGroundContact
                    ? steeringInput * availableSteeringAngle : 0f;
                unit.Collider.brakeTorque = brakesApplied ? brakeTorque : 0f;
                unit.Collider.motorTorque = 0f;
            }
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private void LateUpdate()
        {
            if (wheels == null) return;

            for (int i = 0; i < wheels.Length; i++)
            {
                WheelUnit unit = wheels[i];
                if (unit == null || unit.Collider == null) continue;

                unit.Collider.GetWorldPose(out Vector3 position, out Quaternion rotation);
                if (unit.Visual != null)
                    unit.Visual.SetPositionAndRotation(position, rotation);

                if (unit.Strut != null)
                {
                    Vector3 top = transform.TransformPoint(unit.StrutTop);
                    Vector3 direction = position - top;
                    float length = direction.magnitude;
                    if (length > 0.001f)
                    {
                        unit.Strut.position = (top + position) * 0.5f;
                        unit.Strut.rotation = Quaternion.FromToRotation(Vector3.up, direction / length);
                        unit.Strut.localScale = new Vector3(unit.StrutRadius * 2f,
                            length * 0.5f, unit.StrutRadius * 2f);
                    }
                }
            }
        }
    }
}