using UnityEngine;

namespace AeroForge
{
    public enum PartKind
    {
        Wing,
        Engine,
        Rotor,
        Battery,
        Tail,
        Camera
    }

    /// <summary>Physical data and structural integrity for one aircraft module.</summary>
    public sealed class CraftPart : MonoBehaviour
    {
        public PartKind Kind;
        public float Strength;
        public float SurfaceArea;
        public float PartMass = 1f;
        public float MaxIntegrity = 100f;
        public float Integrity = 100f;
        public bool IsDetached { get; private set; }

        public float ApplyDamage(float amount)
        {
            if (IsDetached) return Integrity;
            Integrity = Mathf.Max(0f, Integrity - Mathf.Max(0f, amount));
            return Integrity;
        }

        public void MarkDetached()
        {
            IsDetached = true;
        }
    }
}