using System.Collections.Generic;
using UnityEngine;

namespace AeroForge
{
    /// <summary>
    /// Spring-mass surface deformation with optional convex MeshCollider updates.
    /// This is a lightweight real-time approximation, not a full volumetric FEM solver.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter))]
    public sealed class SoftBodyDeformer : MonoBehaviour
    {
        [Header("Soft-body response")]
        [SerializeField] private float shapeStiffness = 40f;
        [SerializeField] private float edgeStiffness = 24f;
        [SerializeField] private float damping = 10f;
        [SerializeField] private float maxLocalDisplacement = 0.25f;
        [SerializeField] private float impactImpulseScale = 0.36f;
        [SerializeField] private float permanentDentPerDamage = 0.0014f;
        [SerializeField] private float colliderRefreshInterval = 0.06f;

        private struct Spring
        {
            public int A;
            public int B;
            public float RestLength;
        }

        private MeshFilter meshFilter;
        private Mesh softMesh;
        private MeshCollider deformingCollider;
        private Vector3[] restVertices;
        private Vector3[] vertices;
        private Vector3[] velocities;
        private Vector3[] accelerations;
        private Spring[] springs;
        private int[][] coincidentVertexGroups = new int[0][];
        private bool simulating;
        private bool initialized;
        private float nextColliderRefresh;

        public bool IsDeforming => simulating;
        public bool HasDeformingCollider => deformingCollider != null;

        private void Awake()
        {
            Initialize();
        }

        /// <summary>Creates a private, tessellated mesh and a surface spring network.</summary>
        public void Initialize()
        {
            if (initialized) return;

            meshFilter = GetComponent<MeshFilter>();
            if (meshFilter == null || meshFilter.sharedMesh == null) return;

            softMesh = BuildTessellatedMesh(meshFilter.sharedMesh);
            softMesh.name = meshFilter.sharedMesh.name + " (AeroForge Soft Body)";
            softMesh.MarkDynamic();
            meshFilter.sharedMesh = softMesh;

            restVertices = softMesh.vertices;
            vertices = (Vector3[])restVertices.Clone();
            velocities = new Vector3[vertices.Length];
            accelerations = new Vector3[vertices.Length];
            BuildSprings(softMesh);
            initialized = true;

            SetupDeformingCollider();
        }

        /// <summary>
        /// Adds two levels of triangles to simple meshes so a dent affects a local patch,
        /// not just the eight corners of an unsubdivided cube.
        /// </summary>
        private static Mesh BuildTessellatedMesh(Mesh source)
        {
            Vector3[] sourceVertices = source.vertices;
            Vector2[] sourceUv = source.uv;
            List<Vector3> meshVertices = new List<Vector3>(sourceVertices);
            List<Vector2> meshUv = new List<Vector2>();
            bool hasUv = sourceUv != null && sourceUv.Length == sourceVertices.Length;
            if (hasUv) meshUv.AddRange(sourceUv);

            List<int> triangles = new List<int>(source.triangles);
            int triangleCount = triangles.Count / 3;
            int subdivisionLevels = triangleCount <= 20 ? 2 : (triangleCount <= 60 ? 1 : 0);

            for (int level = 0; level < subdivisionLevels; level++)
            {
                Dictionary<ulong, int> midpointCache = new Dictionary<ulong, int>();
                List<int> refined = new List<int>(triangles.Count * 4);

                for (int i = 0; i + 2 < triangles.Count; i += 3)
                {
                    int a = triangles[i];
                    int b = triangles[i + 1];
                    int c = triangles[i + 2];
                    int ab = GetMidpoint(a, b, meshVertices, meshUv, hasUv, midpointCache);
                    int bc = GetMidpoint(b, c, meshVertices, meshUv, hasUv, midpointCache);
                    int ca = GetMidpoint(c, a, meshVertices, meshUv, hasUv, midpointCache);

                    refined.Add(a);  refined.Add(ab); refined.Add(ca);
                    refined.Add(ab); refined.Add(b);  refined.Add(bc);
                    refined.Add(ca); refined.Add(bc); refined.Add(c);
                    refined.Add(ab); refined.Add(bc); refined.Add(ca);
                }

                triangles = refined;
            }

            Mesh result = new Mesh();
            result.vertices = meshVertices.ToArray();
            if (hasUv && meshUv.Count == meshVertices.Count)
                result.uv = meshUv.ToArray();
            result.triangles = triangles.ToArray();
            result.RecalculateNormals();
            result.RecalculateBounds();
            return result;
        }

        private static int GetMidpoint(int a, int b, List<Vector3> meshVertices,
            List<Vector2> meshUv, bool hasUv, Dictionary<ulong, int> midpointCache)
        {
            int min = Mathf.Min(a, b);
            int max = Mathf.Max(a, b);
            ulong key = ((ulong)(uint)min << 32) | (uint)max;

            int cached;
            if (midpointCache.TryGetValue(key, out cached))
                return cached;

            Vector3 midpoint = (meshVertices[a] + meshVertices[b]) * 0.5f;
            int index = meshVertices.Count;
            meshVertices.Add(midpoint);

            if (hasUv)
                meshUv.Add((meshUv[a] + meshUv[b]) * 0.5f);

            midpointCache.Add(key, index);
            return index;
        }

        private void SetupDeformingCollider()
        {
            if (softMesh == null) return;

            int triangleCount = softMesh.triangles.Length / 3;
            Vector3 size = softMesh.bounds.size;

            // Unity limits convex MeshColliders to 255 triangles. Flat surfaces also
            // remain on their normal primitive/box collider rather than a degenerate hull.
            if (triangleCount == 0 || triangleCount > 255 ||
                Mathf.Min(size.x, Mathf.Min(size.y, size.z)) < 0.015f)
                return;

            MeshCollider candidate = GetComponent<MeshCollider>();
            if (candidate == null)
                candidate = gameObject.AddComponent<MeshCollider>();

            candidate.convex = true;
            candidate.sharedMesh = null;
            candidate.sharedMesh = softMesh;
            candidate.enabled = true;
            deformingCollider = candidate;

            // The deforming convex mesh replaces the primitive's static Box/Capsule collider.
            Collider[] colliders = GetComponents<Collider>();
            foreach (Collider other in colliders)
            {
                if (other != null && other != candidate)
                    other.enabled = false;
            }

            nextColliderRefresh = 0f;
        }

        private void RefreshDeformingCollider()
        {
            if (deformingCollider == null || softMesh == null) return;
            if (Time.time < nextColliderRefresh) return;

            // Reassigning the mesh forces PhysX to recook the convex hull from the new shape.
            deformingCollider.sharedMesh = null;
            deformingCollider.sharedMesh = softMesh;
            nextColliderRefresh = Time.time + colliderRefreshInterval;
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

            // Primitive meshes duplicate vertices at hard-normal/UV seams. Zero-length
            // springs cannot constrain those duplicates, so explicitly weld their simulated
            // positions and velocities after every solver step.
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
                group.Add(i);
            }

            List<int[]> seamGroups = new List<int[]>();
            foreach (KeyValuePair<Vector3Int, List<int>> entry in coincident)
            {
                if (entry.Value.Count > 1)
                    seamGroups.Add(entry.Value.ToArray());
            }
            coincidentVertexGroups = seamGroups.ToArray();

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

            float restLength = Vector3.Distance(restVertices[a], restVertices[b]);
            if (restLength <= 0.00001f) return;

            result.Add(new Spring
            {
                A = a,
                B = b,
                RestLength = restLength
            });
        }

        /// <summary>Applies an inward collision pulse and adds a lasting crease at the impact point.</summary>
        public void ApplyImpact(Vector3 worldPoint, Vector3 worldImpulse, float impactDamage)
        {
            Initialize();
            if (!initialized || vertices == null || vertices.Length == 0) return;

            // Collision.impulse is the reaction applied to the object, so the deformation
            // direction is inverted to push the struck surface inward.
            Vector3 impulseDirection = worldImpulse.sqrMagnitude > 0.0001f
                ? -worldImpulse.normalized
                : -transform.up;
            Vector3 localDirection = transform.InverseTransformDirection(impulseDirection).normalized;

            Vector3 worldSize = Vector3.Scale(softMesh.bounds.size,
                new Vector3(Mathf.Abs(transform.lossyScale.x),
                    Mathf.Abs(transform.lossyScale.y),
                    Mathf.Abs(transform.lossyScale.z)));
            float radius = Mathf.Clamp(worldSize.magnitude * 0.62f, 0.30f, 2.4f);
            float kick = Mathf.Clamp(Mathf.Sqrt(Mathf.Max(0f, worldImpulse.magnitude))
                * impactImpulseScale, 0.35f, 5f);
            float permanentDent = Mathf.Clamp(impactDamage * permanentDentPerDamage,
                0.006f, 0.14f);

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

                velocities[nearest] += localDirection * kick * 0.45f;
                restVertices[nearest] += localDirection * permanentDent * 0.45f;
            }

            for (int i = 0; i < springs.Length; i++)
            {
                Spring spring = springs[i];
                spring.RestLength = Vector3.Distance(restVertices[spring.A], restVertices[spring.B]);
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

            // Keep duplicate face-seam vertices together so local dents do not create cracks.
            for (int groupIndex = 0; groupIndex < coincidentVertexGroups.Length; groupIndex++)
            {
                int[] group = coincidentVertexGroups[groupIndex];
                Vector3 averagePosition = Vector3.zero;
                Vector3 averageVelocity = Vector3.zero;
                for (int i = 0; i < group.Length; i++)
                {
                    averagePosition += vertices[group[i]];
                    averageVelocity += velocities[group[i]];
                }

                float inverseCount = 1f / group.Length;
                averagePosition *= inverseCount;
                averageVelocity *= inverseCount;
                for (int i = 0; i < group.Length; i++)
                {
                    vertices[group[i]] = averagePosition;
                    velocities[group[i]] = averageVelocity;
                }
            }

            softMesh.vertices = vertices;
            softMesh.RecalculateNormals();
            softMesh.RecalculateBounds();
            RefreshDeformingCollider();
            simulating = stillMoving;
        }

        private void OnDestroy()
        {
            if (softMesh == null) return;

            if (deformingCollider != null && deformingCollider.sharedMesh == softMesh)
                deformingCollider.sharedMesh = null;

            if (Application.isPlaying) Destroy(softMesh);
            else DestroyImmediate(softMesh);
            softMesh = null;
        }
    }
}
