using UnityEngine;

namespace AeroForge
{
    /// <summary>
    /// Shared Earth-gravity and standard-atmosphere helpers used by aircraft and debris.
    /// </summary>
    public static class AeroForgeAtmosphere
    {
        public const float StandardGravity = 9.80665f;
        public const float SeaLevelAirDensity = 1.225f;

        public static void Initialize()
        {
            // Establish the Earth-gravity baseline before Admin Abuse captures its reset value.
            Physics.gravity = Vector3.down * StandardGravity;
            Physics.defaultSolverIterations = Mathf.Max(12, Physics.defaultSolverIterations);
            Physics.defaultSolverVelocityIterations =
                Mathf.Max(4, Physics.defaultSolverVelocityIterations);
        }

        /// <summary>Approximate ISA air density from sea level through the lower stratosphere.</summary>
        public static float GetAirDensity(float altitudeMeters)
        {
            float altitude = Mathf.Clamp(altitudeMeters, 0f, 32000f);
            const float seaLevelTemperature = 288.15f;
            const float lapseRate = 0.0065f;
            const float tropopauseAltitude = 11000f;
            const float tropopauseDensity = 0.3639f;
            const float scaleHeight = 6341.6f;

            if (altitude <= tropopauseAltitude)
            {
                float temperature = seaLevelTemperature - lapseRate * altitude;
                return SeaLevelAirDensity *
                    Mathf.Pow(temperature / seaLevelTemperature, 4.255879f);
            }

            return tropopauseDensity *
                Mathf.Exp(-(altitude - tropopauseAltitude) / scaleHeight);
        }
    }

    /// <summary>
    /// Applies quadratic aerodynamic drag to detached modules, props and debris.
    /// Air resistance grows with the square of speed, unlike linear Rigidbody.drag.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class AeroForgeAtmosphericDrag : MonoBehaviour
    {
        [SerializeField, Range(0.1f, 2.5f)] private float dragCoefficient = 1.05f;

        private Rigidbody body;
        private Collider[] colliders;

        public void Configure(float coefficient)
        {
            dragCoefficient = Mathf.Clamp(coefficient, 0.1f, 2.5f);
            if (body == null) body = GetComponent<Rigidbody>();
            if (colliders == null || colliders.Length == 0)
                colliders = GetComponentsInChildren<Collider>();
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            colliders = GetComponentsInChildren<Collider>();
        }

        private void FixedUpdate()
        {
            if (body == null || body.isKinematic) return;

            Vector3 velocity = body.velocity;
            if (!IsFinite(velocity) || !IsFinite(body.position))
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                if (!IsFinite(body.position))
                    body.position = Vector3.up * 2f;
                return;
            }

            float speed = velocity.magnitude;
            if (!IsFinite(speed) || speed < 0.25f) return;
            if (speed > 350f)
            {
                velocity = Vector3.ClampMagnitude(velocity, 350f);
                body.velocity = velocity;
                speed = velocity.magnitude;
            }

            float projectedArea = GetProjectedArea(velocity / speed);
            if (projectedArea <= 0.001f) return;

            float density = AeroForgeAtmosphere.GetAirDensity(body.worldCenterOfMass.y);
            if (!IsFinite(density) || density <= 0f) return;
            float dragForce = Mathf.Min(50000f, 0.5f * density * dragCoefficient *
                projectedArea * speed * speed);
            Vector3 force = -velocity / speed * dragForce;
            if (IsFinite(force))
                body.AddForce(force, ForceMode.Force);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private float GetProjectedArea(Vector3 direction)
        {
            if (colliders == null || colliders.Length == 0)
                colliders = GetComponentsInChildren<Collider>();

            Bounds bounds = new Bounds(transform.position, Vector3.zero);
            bool hasBounds = false;
            foreach (Collider item in colliders)
            {
                if (item == null || !item.enabled || item.isTrigger) continue;
                if (!hasBounds)
                {
                    bounds = item.bounds;
                    hasBounds = true;
                }
                else bounds.Encapsulate(item.bounds);
            }

            if (!hasBounds) return 0f;

            Vector3 size = bounds.size;
            float area =
                Mathf.Abs(direction.x) * size.y * size.z +
                Mathf.Abs(direction.y) * size.x * size.z +
                Mathf.Abs(direction.z) * size.x * size.y;
            return Mathf.Clamp(area * 0.65f, 0.01f, 40f);
        }
    }
}
