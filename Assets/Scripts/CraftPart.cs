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

    /// <summary>Physical data attached to every construction module.</summary>
    public sealed class CraftPart : MonoBehaviour
    {
        public PartKind Kind;
        public float Strength;
        public float SurfaceArea;
        public float PartMass = 1f;
    }
}
