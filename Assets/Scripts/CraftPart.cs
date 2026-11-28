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
    /// A detachable aircraft module with its own rigidbody and a breakable structural joint.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CraftPart : MonoBehaviour
    {
        [Header("Module data")]
        public PartKind Kind;
        public float Strength;
        public float SurfaceArea;
        public float PartMass = 1f;
        public float MaxIntegrity = 100f;
        public float Integrity = 100f;

        [Header("Structural connection")]
        [SerializeField] private float baseBreakForce = 14500f;
        [SerializeField] private float baseBreakTorque = 9000f;

        private Rigidbody partBody;
        private Rigidbody craftBody;
        private FixedJoint structuralJoint;
        private CraftController owner;
        private Vector3 attachedLocalPosition;
        private Quaternion attachedLocalRotation;
        private bool hasAttachment;

        public bool IsDetached { get; private set; }
        public Rigidbody Body => partBody;
        public float Integrity01 => MaxIntegrity <= 0f ? 0f : Mathf.Clamp01(Integrity / MaxIntegrity);

        private void Awake()
        {
            partBody = GetComponent<Rigidbody>();
        }

        /// <summary>Creates a separate physical module connected to the main aircraft body.</summary>
        public void AttachTo(Rigidbody parentBody, CraftController controller)
        {
            if (parentBody == null) return;

            partBody = GetComponent<Rigidbody>();
            if (partBody == null) partBody = gameObject.AddComponent<Rigidbody>();

            craftBody = parentBody;
            owner = controller;
            attachedLocalPosition = craftBody.transform.InverseTransformPoint(transform.position);
            attachedLocalRotation = Quaternion.Inverse(craftBody.rotation) * transform.rotation;
            hasAttachment = true;

            partBody.mass = Mathf.Clamp(PartMass, 0.12f, 35f);
            partBody.useGravity = false;
            partBody.isKinematic = true;
            partBody.interpolation = RigidbodyInterpolation.Interpolate;
            partBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            partBody.angularDrag = 0.8f;
            partBody.maxAngularVelocity = 12f;

            CreateOrConfigureJoint();
        }

        private void CreateOrConfigureJoint()
        {
            if (craftBody == null || IsDetached) return;

            structuralJoint = GetComponent<FixedJoint>();
            if (structuralJoint == null)
                structuralJoint = gameObject.AddComponent<FixedJoint>();

            structuralJoint.connectedBody = craftBody;
            structuralJoint.autoConfigureConnectedAnchor = true;
            structuralJoint.enableCollision = false;
            structuralJoint.enablePreprocessing = true;
            UpdateJointStrength();
        }

        private void UpdateJointStrength()
        {
            if (structuralJoint == null) return;

            float health = Integrity01;
            float remainingStrength = Mathf.Lerp(0.035f, 1f, health);
            structuralJoint.breakForce = Mathf.Max(250f, baseBreakForce * remainingStrength);
            structuralJoint.breakTorque = Mathf.Max(180f, baseBreakTorque * remainingStrength);
        }

        public float ApplyDamage(float amount)
        {
            if (IsDetached) return Integrity;

            Integrity = Mathf.Max(0f, Integrity - Mathf.Max(0f, amount));
            UpdateJointStrength();
            return Integrity;
        }

        /// <summary>Switches this connected module between assembly and flight simulation.</summary>
        public void SetFlightEnabled(bool enabled)
        {
            if (IsDetached || partBody == null) return;

            partBody.useGravity = enabled;
            partBody.isKinematic = !enabled;
            if (enabled)
                partBody.WakeUp();
            else
            {
                partBody.velocity = Vector3.zero;
                partBody.angularVelocity = Vector3.zero;
            }
        }

        /// <summary>Moves an attached module back to its saved assembly position after reset.</summary>
        public void ResetAttachedPosition()
        {
            if (IsDetached || !hasAttachment || craftBody == null) return;

            if (partBody == null) partBody = GetComponent<Rigidbody>();
            if (partBody == null) return;

            partBody.isKinematic = true;
            partBody.useGravity = false;
            partBody.velocity = Vector3.zero;
            partBody.angularVelocity = Vector3.zero;
            partBody.position = craftBody.transform.TransformPoint(attachedLocalPosition);
            partBody.rotation = craftBody.rotation * attachedLocalRotation;

            if (structuralJoint == null)
                CreateOrConfigureJoint();
            else
            {
                structuralJoint.connectedBody = craftBody;
                structuralJoint.enabled = true;
                UpdateJointStrength();
            }
        }

        /// <summary>Breaks the connection and lets this module become an independent rigidbody.</summary>
        public Rigidbody DetachFromCraft()
        {
            if (IsDetached) return partBody;
            IsDetached = true;

            if (structuralJoint != null)
            {
                structuralJoint.connectedBody = null;
                Destroy(structuralJoint);
                structuralJoint = null;
            }

            transform.SetParent(null, true);

            if (partBody == null) partBody = GetComponent<Rigidbody>();
            if (partBody != null)
            {
                partBody.isKinematic = false;
                partBody.useGravity = true;
                partBody.detectCollisions = true;
                partBody.WakeUp();
            }

            if (owner != null)
                owner.UnregisterPart(this);

            craftBody = null;
            owner = null;
            return partBody;
        }

        /// <summary>Edits position, rotation and size while the aircraft is in the workshop.</summary>
        public bool SetAssemblyTransform(Vector3 worldPosition, Quaternion worldRotation, Vector3 worldScale)
        {
            if (IsDetached || !hasAttachment || partBody == null || !partBody.isKinematic)
                return false;

            transform.position = worldPosition;
            transform.rotation = worldRotation;
            transform.localScale = worldScale;

            if (structuralJoint != null && craftBody != null)
            {
                structuralJoint.autoConfigureConnectedAnchor = false;
                structuralJoint.anchor = Vector3.zero;
                structuralJoint.connectedAnchor = craftBody.transform.InverseTransformPoint(worldPosition);
                UpdateJointStrength();
            }

            return true;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (IsDetached || owner == null) return;
            owner.HandleModuleCollision(this, collision);
        }

        private void OnJointBreak(float breakForce)
        {
            if (IsDetached || owner == null) return;
            owner.HandleStructuralJointBreak(this);
        }

        private void OnDestroy()
        {
            if (owner != null)
                owner.UnregisterPart(this);
        }
    }
}