using UnityEngine;

namespace AeroForge
{
    /// <summary>Animates aircraft propellers while the parent aircraft is flying.</summary>
    public sealed class AircraftSpinner : MonoBehaviour
    {
        public Vector3 LocalAxis = Vector3.forward;
        public float RevolutionsPerMinute = 1500f;
        private CraftController controller;

        private void Update()
        {
            if (controller == null) controller = GetComponentInParent<CraftController>();
            if (controller == null || !controller.FlightEnabled) return;
            Vector3 axis = LocalAxis.sqrMagnitude > 0.001f ? LocalAxis.normalized : Vector3.forward;
            transform.Rotate(axis, RevolutionsPerMinute * 6f * Time.deltaTime, Space.Self);
        }
    }
}