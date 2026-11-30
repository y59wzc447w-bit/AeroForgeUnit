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

    /// <summary>
    /// An aircraft module attached to the aircraft's single compound Rigidbody.
    /// A separate Rigidbody is created only when the module is detached.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CraftPart : MonoBehaviour
    {
        [Header("Module data")]
        public PartKind Kind;
        public float Strength;
        public float SurfaceArea;
        public float PartMass = 1f;
        public float MaxIntegrity = 100f;
        public float Integrity = 100f;

        private Rigidbody partBody;
        private Rigidbody craftBody;
        private CraftController owner;
        private Vector3 attachedLocalPosition;
        private Quaternion attachedLocalRotation;
        private bool hasAttachment;

        public bool IsDetached { get; private set; }
        public Rigidbody Body => IsDetached ? partBody : null;
        public float Integrity01 => MaxIntegrity <= 0f ? 0f : Mathf.Clamp01(Integrity / MaxIntegrity);

        private void Awake()
        {
            partBody = GetComponent<Rigidbody>();
        }

        /// <summary>
        /// Makes this collider part of the aircraft's compound collider. Keeping all
        /// attached modules on one Rigidbody avoids joint solver conflicts in flight.
        /// </summary>
        public void AttachTo(Rigidbody parentBody, CraftController controller)
        {
            if (parentBody == null) return;

            craftBody = parentBody;
            owner = controller;
            attachedLocalPosition = craftBody.transform.InverseTransformPoint(transform.position);
            attachedLocalRotation = Quaternion.Inverse(craftBody.rotation) * transform.rotation;
            hasAttachment = true;
            IsDetached = false;

            FixedJoint[] joints = GetComponents<FixedJoint>();
            foreach (FixedJoint joint in joints)
                Destroy(joint);

            partBody = GetComponent<Rigidbody>();
            if (partBody != null)
            {
                partBody.isKinematic = true;
                partBody.useGravity = false;
                partBody.detectCollisions = false;
                Destroy(partBody);
                partBody = null;
            }
        }

        public float ApplyDamage(float amount)
        {
            if (IsDetached) return Integrity;
            Integrity = Mathf.Max(0f, Integrity - Mathf.Max(0f, amount));
            return Integrity;
        }

        /// <summary>Attached modules move with the main Rigidbody; no per-part simulation is needed.</summary>
        public void SetFlightEnabled(bool enabled)
        {
            // Detached modules keep their own independent physics.
        }

        /// <summary>Restores the module's edited assembly transform relative to the aircraft.</summary>
        public void ResetAttachedPosition()
        {
            if (IsDetached || !hasAttachment || craftBody == null) return;
            transform.localPosition = attachedLocalPosition;
            transform.localRotation = attachedLocalRotation;
        }

        /// <summary>Separates the module and gives it an independent Rigidbody for debris physics.</summary>
        public Rigidbody DetachFromCraft()
        {
            if (IsDetached) return partBody;
            IsDetached = true;

            transform.SetParent(null, true);
            partBody = GetComponent<Rigidbody>();
            if (partBody == null)
                partBody = gameObject.AddComponent<Rigidbody>();

            partBody.mass = Mathf.Clamp(PartMass, 0.12f, 35f);
            partBody.useGravity = true;
            partBody.isKinematic = false;
            partBody.detectCollisions = true;
            partBody.interpolation = RigidbodyInterpolation.Interpolate;
            partBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            partBody.angularDrag = 0.12f;
            partBody.maxAngularVelocity = 20f;
            partBody.WakeUp();

            if (owner != null)
                owner.UnregisterPart(this);

            craftBody = null;
            owner = null;
            return partBody;
        }

        /// <summary>Edits position, rotation and size while the aircraft is in the workshop.</summary>
        public bool SetAssemblyTransform(Vector3 worldPosition, Quaternion worldRotation, Vector3 worldScale)
        {
            if (IsDetached || !hasAttachment || craftBody == null ||
                (owner != null && owner.FlightEnabled))
                return false;

            transform.position = worldPosition;
            transform.rotation = worldRotation;
            transform.localScale = worldScale;
            attachedLocalPosition = craftBody.transform.InverseTransformPoint(worldPosition);
            attachedLocalRotation = Quaternion.Inverse(craftBody.rotation) * worldRotation;
            return true;
        }

        private void OnDestroy()
        {
            if (owner != null)
                owner.UnregisterPart(this);
        }
    }
}