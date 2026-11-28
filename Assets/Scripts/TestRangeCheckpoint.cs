using UnityEngine;

namespace AeroForge
{
    /// <summary>Registers a sequential aircraft checkpoint when the main craft passes through a gate.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class TestRangeCheckpoint : MonoBehaviour
    {
        private int checkpointId;

        public void Initialize(int id)
        {
            checkpointId = Mathf.Max(1, id);
            BoxCollider trigger = GetComponent<BoxCollider>();
            trigger.isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            CraftController craft = other.GetComponentInParent<CraftController>();
            if (craft == null || !craft.FlightEnabled) return;

            GameBootstrap bootstrap = FindObjectOfType<GameBootstrap>();
            if (bootstrap != null)
                bootstrap.RegisterCheckpoint(checkpointId);
        }
    }
}