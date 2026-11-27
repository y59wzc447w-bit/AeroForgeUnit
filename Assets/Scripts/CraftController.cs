using UnityEngine;

namespace AeroForge
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CraftController : MonoBehaviour
    {
        [Header("Flight tuning")]
        [SerializeField] private float controlTorque = 95f;
        [SerializeField] private float airDrag = 0.018f;
        [SerializeField] private float throttle = 0.72f;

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

        private void FixedUpdate()
        {
            if (!flightEnabled) return;

            CraftPart[] parts = GetComponentsInChildren<CraftPart>();
            float power = throttle;
            if (boost) power = 1f;
            if (reducePower) power = 0.35f;

            float speed = body.velocity.magnitude;
            bool hasWings = false;

            foreach (CraftPart part in parts)
            {
                switch (part.Kind)
                {
                    case PartKind.Engine:
                        body.AddForceAtPosition(transform.forward * part.Strength * power,
                            part.transform.position, ForceMode.Force);
                        break;

                    case PartKind.Rotor:
                        body.AddForceAtPosition(transform.up * part.Strength * power,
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
                                float lift = 0.5f * 1.225f * speed * speed * part.SurfaceArea * 0.72f;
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
        }
    }
}
