using System.Collections.Generic;
using UnityEngine;

namespace AeroForge
{
    /// <summary>
    /// Lightweight spring-mass surface deformation for runtime-created meshes.
    /// The Rigidbody/collider handles world motion; this component simulates the visible
    /// mesh surface with elastic vertex springs and a small amount of permanent damage.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter))]
    public sealed class SoftBodyDeformer : MonoBehaviour
    {
        [Header("Soft-body response")]
        [SerializeField] private float shapeStiffness = 38f;
        [SerializeField] private float edgeStiffness = 18f;
        [SerializeField] private float damping = 8.5f;
        [SerializeField] private float maxLocalDisplacement = 0.28f;
        [SerializeField] private float impactImpulseScale = 0.20f;
        [SerializeField] private float permanentDentPerDamage = 0.00022f;

        private struct Spring
        {
            public int A;
            public int B;
            public float RestLength;
        }

        private MeshFilter meshFilter;
        private Mesh softMesh;
        private Vector3[] restVertices;
        private Vector3[] vertices;
        private Vector3[] velocities;
        private Vector3[] accelerations;
        private Spring[] springs;
        private bool simulating;
        private bool initialized;

        public bool IsDeforming => simulating;

        private void Awake()
        {
            Initialize();
        }

        /// <summary>Creates a private runtime mesh and builds its surface spring network.</summary>
        public void Initialize()
        {
            if (initialized) return;

            meshFilter = GetComponent<MeshFilter>();
            if (meshFilter == null || meshFilter.sharedMesh == null) return;

            softMesh = Instantiate(meshFilter.sharedMesh);
            softMesh.name = meshFilter.sharedMesh.name + " (AeroForge Soft Body)";
            softMesh.MarkDynamic();
            meshFilter.sharedMesh = softMesh;

            restVertices = softMesh.vertices;
            vertices = (Vector3[])restVertices.Clone();
            velocities = new Vector3[vertices.Length];
            accelerations = new Vector3[vertices.Length];
            BuildSprings(softMesh);

            initialized = true;
        }

        private void BuildSprings(Mesh source)
        {
            List<Spring> result = new List<Spring>();
            HashSet<ulong> uniqueEdges = new HashSet<ulong>();
            int[] triangles = source.triangles;

            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                AddSpring(result, uniqueEdges, triangles[i], triangles[i + 1]);
                AddSpring(result, uniqueEdges, triangles[i + 1], triangles[i + 2]);
                AddSpring(result, uniqueEdges, triangles[i + 2], triangles[i]);
            }

            // Unity primitive meshes often duplicate vertices at hard-normal seams.
            // Zero-length springs keep those matching surface nodes moving together.
            Dictionary<Vector3Int, List<int>> coincident = new Dictionary<Vector3Int, List<int>>();
            for (int i = 0; i < restVertices.Length; i++)
            {
                Vector3 v = restVertices[i];
                Vector3Int key = new Vector3Int(
                    Mathf.RoundToInt(v.x * 10000f),
                    Mathf.RoundToInt(v.y * 10000f),
                    Mathf.RoundToInt(v.z * 10000f));

                List<int> group;
                if (!coincident.TryGetValue(key, out group))
                {
                    group = new List<int>();
                    coincident.Add(key, group);
                }

                for (int j = 0; j < group.Count; j++)
                    AddSpring(result, uniqueEdges, group[j], i);
                group.Add(i);
            }

            springs = result.ToArray();
        }

        private void AddSpring(List<Spring> result, HashSet<ulong> uniqueEdges, int a, int b)
        {
            if (a == b || a < 0 || b < 0 || a >= restVertices.Length || b >= restVertices.Length)
                return;

            int min = Mathf.Min(a, b);
            int max = Mathf.Max(a, b);
            ulong key = ((ulong)(uint)min << 32) | (uint)max;
            if (!uniqueEdges.Add(key)) return;

            result.Add(new Spring
            {
                A = a,
                B = b,
                RestLength = Vector3.Distance(restVertices[a], restVertices[b])
            });
        }

        /// <summary>
        /// Applies a collision impulse to nearby mesh nodes. A small permanent rest-shape
        /// offset models creasing, while the velocity impulse produces elastic rebound.
        /// </summary>
        public void ApplyImpact(Vector3 worldPoint, Vector3 worldImpulse, float impactDamage)
        {
            Initialize();
            if (!initialized || vertices == null || vertices.Length == 0) return;

            Vector3 impulseDirection = worldImpulse.sqrMagnitude > 0.0001f
                ? worldImpulse.normalized
                : transform.up;
            Vector3 localDirection = transform.InverseTransformDirection(impulseDirection).normalized;

            Vector3 worldSize = Vector3.Scale(softMesh.bounds.size,
                new Vector3(Mathf.Abs(transform.lossyScale.x),
                    Mathf.Abs(transform.lossyScale.y),
                    Mathf.Abs(transform.lossyScale.z)));
            float radius = Mathf.Clamp(worldSize.magnitude * 0.55f, 0.28f, 2.2f);
            float kick = Mathf.Clamp(Mathf.Sqrt(Mathf.Max(0f, worldImpulse.magnitude))
                * impactImpulseScale, 0.2f, 3.2f);
            float permanentDent = Mathf.Clamp(impactDamage * permanentDentPerDamage,
                0.002f, 0.12f);

            bool affected = false;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 worldVertex = transform.TransformPoint(vertices[i]);
                float distance = Vector3.Distance(worldVertex, worldPoint);
                if (distance >= radius) continue;

                float falloff = 1f - distance / radius;
                float weight = falloff * falloff;
                velocities[i] += localDirection * (kick * weight);
                restVertices[i] += localDirection * (permanentDent * weight);
                affected = true;
            }

            if (!affected)
            {
                // Very small meshes can have no vertex directly inside the contact radius.
                int nearest = 0;
                float nearestDistance = float.MaxValue;
                for (int i = 0; i < vertices.Length; i++)
                {
                    float distance = (transform.TransformPoint(vertices[i]) - worldPoint).sqrMagnitude;
                    if (distance < nearestDistance)
                    {
                        nearestDistance = distance;
                        nearest = i;
                    }
                }

                velocities[nearest] += localDirection * (kick * 0.35f);
                restVertices[nearest] += localDirection * (permanentDent * 0.35f);
            }

            // Update spring rest lengths around the new damaged shape so severe dents remain.
            for (int i = 0; i < springs.Length; i++)
            {
                Spring spring = springs[i];
                spring.RestLength = Vector3.Distance(
                    restVertices[spring.A], restVertices[spring.B]);
                springs[i] = spring;
            }

            simulating = true;
        }

        private void FixedUpdate()
        {
            if (!initialized || !simulating || vertices == null) return;

            float deltaTime = Time.fixedDeltaTime;
            if (deltaTime <= 0f) return;

            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 offset = restVertices[i] - vertices[i];
                accelerations[i] = offset * shapeStiffness - velocities[i] * damping;
            }

            for (int i = 0; i < springs.Length; i++)
            {
                Spring spring = springs[i];
                Vector3 delta = vertices[spring.B] - vertices[spring.A];
                float length = delta.magnitude;
                if (length <= 0.00001f) continue;

                Vector3 springAcceleration = delta / length
                    * ((length - spring.RestLength) * edgeStiffness);
                accelerations[spring.A] += springAcceleration;
                accelerations[spring.B] -= springAcceleration;
            }

            bool stillMoving = false;
            for (int i = 0; i < vertices.Length; i++)
            {
                velocities[i] += accelerations[i] * deltaTime;
                velocities[i] = Vector3.ClampMagnitude(velocities[i], 5f);
                vertices[i] += velocities[i] * deltaTime;

                Vector3 displacement = vertices[i] - restVertices[i];
                if (displacement.sqrMagnitude > maxLocalDisplacement * maxLocalDisplacement)
                {
                    vertices[i] = restVertices[i]
                        + displacement.normalized * maxLocalDisplacement;
                    velocities[i] *= 0.25f;
                }

                if (velocities[i].sqrMagnitude > 0.0004f ||
                    (vertices[i] - restVertices[i]).sqrMagnitude > 0.000004f)
                    stillMoving = true;
                else
                {
                    vertices[i] = restVertices[i];
                    velocities[i] = Vector3.zero;
                }
            }

            softMesh.vertices = vertices;
            softMesh.RecalculateNormals();
            softMesh.RecalculateBounds();
            simulating = stillMoving;
        }

        private void OnDestroy()
        {
            if (softMesh == null) return;

            if (Application.isPlaying) Destroy(softMesh);
            else DestroyImmediate(softMesh);
            softMesh = null;
        }
    }
}
