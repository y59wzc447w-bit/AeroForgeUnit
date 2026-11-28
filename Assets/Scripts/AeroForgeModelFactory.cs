using UnityEngine;

namespace AeroForge
{
    /// <summary>Procedural aircraft meshes and visual hardware. Detail objects have no colliders.</summary>
    public static class AeroForgeModelFactory
    {
        private struct Station
        {
            public float z, rx, ry, y;
            public Station(float zValue, float xRadius, float yRadius, float centerY)
            { z = zValue; rx = xRadius; ry = yRadius; y = centerY; }
        }

        public static GameObject CreateFuselage(Transform parent, Material paint,
            Material accent, Material glass, Material metal, Material rubber,
            Material red, Material green, Material white)
        {
            GameObject body = new GameObject("Fuselage Shell");
            body.transform.SetParent(parent, false);
            body.AddComponent<MeshFilter>().sharedMesh = BuildFuselageMesh();
            body.AddComponent<MeshRenderer>().sharedMaterial = paint;
            body.AddComponent<SoftBodyDeformer>();

            Visual(body.transform, PrimitiveType.Sphere, "Cockpit Canopy",
                new Vector3(0f, 0.205f, 0.43f), new Vector3(0.34f, 0.205f, 0.79f), glass);
            Visual(body.transform, PrimitiveType.Cube, "Canopy Front Frame",
                new Vector3(0f, 0.275f, 0.78f), new Vector3(0.355f, 0.025f, 0.055f), metal);
            Visual(body.transform, PrimitiveType.Cube, "Canopy Rear Frame",
                new Vector3(0f, 0.275f, 0.03f), new Vector3(0.35f, 0.023f, 0.045f), metal);
            Visual(body.transform, PrimitiveType.Sphere, "Nose Radome",
                new Vector3(0f, 0.015f, 1.49f), new Vector3(0.19f, 0.17f, 0.28f), accent);

            for (int side = -1; side <= 1; side += 2)
            {
                Visual(body.transform, PrimitiveType.Cube, "Fuselage Accent Stripe",
                    new Vector3(side * 0.205f, -0.045f, -0.42f),
                    new Vector3(0.016f, 0.035f, 1.18f), accent);
                Visual(body.transform, PrimitiveType.Cube, "Service Hatch",
                    new Vector3(side * 0.218f, 0.035f, -0.82f),
                    new Vector3(0.012f, 0.17f, 0.25f), metal);
                for (int i = 0; i < 5; i++)
                    Visual(body.transform, PrimitiveType.Sphere, "Fuselage Rivet",
                        new Vector3(side * 0.226f, 0.045f, -0.91f + i * 0.045f),
                        Vector3.one * 0.018f, metal);
            }

            LandingGear(body.transform, metal, rubber);
            Visual(body.transform, PrimitiveType.Sphere, "Tail Beacon",
                new Vector3(0f, 0.12f, -1.42f), Vector3.one * 0.045f, white);
            // The navigation lights sit at the outboard tips of the main wings.
            Visual(body.transform, PrimitiveType.Sphere, "Left Wingtip Light",
                new Vector3(-1.0f, 0.10f, 0.35f), Vector3.one * 0.07f, red);
            Visual(body.transform, PrimitiveType.Sphere, "Right Wingtip Light",
                new Vector3(1.0f, 0.10f, 0.35f), Vector3.one * 0.07f, green);
            return body;
        }

        public static void BuildPartAppearance(GameObject part, PartKind kind,
            bool verticalTail, Material engineMetal, Material rotorMetal,
            Material batteryPaint, Material trim, Material glass, Material rubber,
            Material red, Material green, Material white)
        {
            if (part == null) return;
            MeshFilter filter = part.GetComponent<MeshFilter>();
            if (filter != null)
            {
                if (kind == PartKind.Wing || kind == PartKind.Tail)
                    filter.sharedMesh = Airfoil(verticalTail);
                else if (kind == PartKind.Engine)
                    filter.sharedMesh = EngineNacelle();
            }

            switch (kind)
            {
                case PartKind.Wing: WingDetails(part.transform, false, trim, red, green); break;
                case PartKind.Tail: WingDetails(part.transform, verticalTail, trim, red, green); break;
                case PartKind.Engine: EngineDetails(part.transform, engineMetal, trim); break;
                case PartKind.Rotor: RotorDetails(part.transform, rotorMetal, trim, green); break;
                case PartKind.Battery: BatteryDetails(part.transform, batteryPaint, trim); break;
                case PartKind.Camera: CameraDetails(part.transform, engineMetal, trim, glass); break;
            }
        }

        private static Mesh BuildFuselageMesh()
        {
            Station[] s =
            {
                new Station(-1.55f,0.045f,0.055f,0f), new Station(-1.34f,0.105f,0.105f,0f),
                new Station(-0.96f,0.17f,0.16f,0f), new Station(-0.48f,0.235f,0.205f,0f),
                new Station(0.18f,0.25f,0.215f,0.015f), new Station(0.78f,0.205f,0.18f,0.025f),
                new Station(1.23f,0.145f,0.13f,0.02f), new Station(1.58f,0.012f,0.018f,0.012f)
            };
            const int sides = 12;
            int baseCount = s.Length * sides;
            Vector3[] vertices = new Vector3[baseCount + 2];
            Vector2[] uv = new Vector2[vertices.Length];
            for (int ring = 0; ring < s.Length; ring++)
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    int index = ring * sides + i;
                    vertices[index] = new Vector3(Mathf.Cos(a) * s[ring].rx,
                        s[ring].y + Mathf.Sin(a) * s[ring].ry, s[ring].z);
                    uv[index] = new Vector2(i / (float)sides, ring / (float)(s.Length - 1));
                }

            int[] triangles = new int[(s.Length - 1) * sides * 6 + sides * 6];
            int t = 0;
            for (int ring = 0; ring < s.Length - 1; ring++)
                for (int i = 0; i < sides; i++)
                {
                    int next = (i + 1) % sides;
                    int a = ring * sides + i, b = ring * sides + next;
                    int c = (ring + 1) * sides + i, d = (ring + 1) * sides + next;
                    triangles[t++] = a; triangles[t++] = b; triangles[t++] = c;
                    triangles[t++] = b; triangles[t++] = d; triangles[t++] = c;
                }
            int tail = baseCount, nose = baseCount + 1;
            vertices[tail] = new Vector3(0f, 0f, s[0].z);
            vertices[nose] = new Vector3(0f, 0f, s[s.Length - 1].z);
            int last = (s.Length - 1) * sides;
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                triangles[t++] = tail; triangles[t++] = next; triangles[t++] = i;
                triangles[t++] = nose; triangles[t++] = last + i; triangles[t++] = last + next;
            }
            Mesh mesh = new Mesh();
            mesh.name = "Sculpted AeroForge Fuselage";
            mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = triangles;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        // NACA-style rounded airfoil, with taper and a small swept tip.
        private static Mesh Airfoil(bool vertical)
        {
            const int spanSteps = 10, chordSteps = 12;
            int sideCount = (spanSteps + 1) * (chordSteps + 1);
            Vector3[] vertices = new Vector3[sideCount * 2];
            Vector2[] uv = new Vector2[vertices.Length];
            int[] triangles = new int[spanSteps * chordSteps * 4 * 3];
            for (int side = 0; side < 2; side++)
                for (int span = 0; span <= spanSteps; span++)
                {
                    float u = span / (float)spanSteps;
                    float xSpan = u - 0.5f;
                    float edge = Mathf.Abs(xSpan) * 2f;
                    float taper = 1f - edge * 0.13f;
                    float sweep = edge * 0.055f;
                    for (int chord = 0; chord <= chordSteps; chord++)
                    {
                        float x = chord / (float)chordSteps;
                        float thick = 5f * 0.12f * (0.2969f * Mathf.Sqrt(Mathf.Max(0.001f, x))
                            - 0.126f*x - 0.3516f*x*x + 0.2843f*x*x*x - 0.1015f*x*x*x*x);
                        float y = (side == 0 ? 1f : -1f) * Mathf.Clamp01(thick / 0.12f)
                            * 0.49f * Mathf.Lerp(1f, 0.82f, edge);
                        Vector3 p = new Vector3(xSpan, y, 0.5f - x * taper + sweep);
                        if (vertical) p = new Vector3(p.y, p.x, p.z);
                        int idx = side * sideCount + span * (chordSteps + 1) + chord;
                        vertices[idx] = p; uv[idx] = new Vector2(u, x);
                    }
                }
            int t = 0;
            for (int side = 0; side < 2; side++)
                for (int span = 0; span < spanSteps; span++)
                    for (int chord = 0; chord < chordSteps; chord++)
                    {
                        int a = side * sideCount + span * (chordSteps + 1) + chord;
                        int b = a + chordSteps + 1, c = a + 1, d = b + 1;
                        if (side == 0)
                        {
                            triangles[t++] = a; triangles[t++] = b; triangles[t++] = c;
                            triangles[t++] = b; triangles[t++] = d; triangles[t++] = c;
                        }
                        else
                        {
                            triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;
                            triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
                        }
                    }
            Mesh mesh = new Mesh();
            mesh.name = vertical ? "Vertical Airfoil" : "Sculpted Airfoil";
            mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = triangles;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh EngineNacelle()
        {
            const int sides = 16;
            float[] z = { -0.5f,-0.42f,-0.24f,0.22f,0.40f,0.50f };
            float[] r = { 0.29f,0.39f,0.46f,0.46f,0.39f,0.31f };
            int rings = z.Length;
            Vector3[] vertices = new Vector3[rings * sides + 2];
            Vector2[] uv = new Vector2[vertices.Length];
            for (int ring = 0; ring < rings; ring++)
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    int idx = ring * sides + i;
                    vertices[idx] = new Vector3(Mathf.Cos(a) * r[ring], Mathf.Sin(a) * r[ring], z[ring]);
                    uv[idx] = new Vector2(i / (float)sides, ring / (float)(rings - 1));
                }
            int[] tri = new int[(rings - 1) * sides * 6 + sides * 6];
            int t = 0;
            for (int ring = 0; ring < rings - 1; ring++)
                for (int i = 0; i < sides; i++)
                {
                    int next = (i + 1) % sides, a = ring * sides + i, b = ring * sides + next;
                    int c = (ring + 1) * sides + i, d = (ring + 1) * sides + next;
                    tri[t++] = a; tri[t++] = b; tri[t++] = c;
                    tri[t++] = b; tri[t++] = d; tri[t++] = c;
                }
            int rear = rings * sides, front = rear + 1, last = (rings - 1) * sides;
            vertices[rear] = new Vector3(0f,0f,z[0]);
            vertices[front] = new Vector3(0f,0f,z[rings - 1]);
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                tri[t++] = rear; tri[t++] = next; tri[t++] = i;
                tri[t++] = front; tri[t++] = last + i; tri[t++] = last + next;
            }
            Mesh mesh = new Mesh();
            mesh.name = "Detailed Engine Nacelle";
            mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = tri;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        private static void WingDetails(Transform p, bool vertical, Material metal, Material red, Material green)
        {
            if (vertical)
            {
                Visual(p, PrimitiveType.Cube, "Rudder", new Vector3(0f,-0.27f,-0.34f),
                    new Vector3(0.08f,0.52f,0.08f), metal);
                for (int i = 0; i < 5; i++)
                    Visual(p, PrimitiveType.Sphere, "Rudder Hinge",
                        new Vector3(0.51f,-0.36f+i*0.16f,-0.32f), Vector3.one*0.035f, metal);
                return;
            }
            Visual(p, PrimitiveType.Cube, "Left Aileron", new Vector3(-0.23f,0.045f,-0.39f),
                new Vector3(0.42f,0.026f,0.18f), metal);
            Visual(p, PrimitiveType.Cube, "Right Aileron", new Vector3(0.23f,0.045f,-0.39f),
                new Vector3(0.42f,0.026f,0.18f), metal);
            for (int i = 0; i < 6; i++)
            {
                float x = -0.39f + i * 0.156f;
                Visual(p, PrimitiveType.Sphere, "Wing Rivet", new Vector3(x,0.49f,0.12f),
                    Vector3.one*0.018f, metal);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Visual(p, PrimitiveType.Cylinder, "Aileron Hinge",
                    new Vector3(side*0.23f,0.02f,-0.30f), new Vector3(0.035f,0.11f,0.035f),
                    Quaternion.Euler(0f,0f,90f), metal);
                Visual(p, PrimitiveType.Sphere, "Wingtip Light",
                    new Vector3(side*0.48f,0.03f,0.02f), Vector3.one*0.085f,
                    side < 0 ? red : green);
            }
        }

        private static void EngineDetails(Transform p, Material metal, Material trim)
        {
            Visual(p, PrimitiveType.Cylinder, "Exhaust Ring", new Vector3(0f,0f,-0.48f),
                new Vector3(0.30f,0.035f,0.30f), Quaternion.Euler(90f,0f,0f), trim);
            Visual(p, PrimitiveType.Cylinder, "Intake Lip", new Vector3(0f,0f,0.43f),
                new Vector3(0.42f,0.025f,0.42f), Quaternion.Euler(90f,0f,0f), metal);
            Visual(p, PrimitiveType.Sphere, "Propeller Spinner", new Vector3(0f,0f,0.51f),
                new Vector3(0.22f,0.22f,0.22f), trim);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                Visual(p, PrimitiveType.Sphere, "Nacelle Fastener",
                    new Vector3(Mathf.Cos(a)*0.405f,Mathf.Sin(a)*0.405f,0.18f),
                    Vector3.one*0.035f, trim);
            }
            Propeller(p,new Vector3(0f,0f,0.59f),Vector3.forward,3,1650f,metal);
        }

        private static void RotorDetails(Transform p, Material motor, Material trim, Material led)
        {
            Visual(p, PrimitiveType.Cylinder, "Rotor Motor Can", new Vector3(0f,-0.36f,0f),
                new Vector3(0.37f,0.25f,0.37f), motor);
            Visual(p, PrimitiveType.Cylinder, "Rotor Mount Ring", new Vector3(0f,0.38f,0f),
                new Vector3(0.47f,0.055f,0.47f), trim);
            Visual(p, PrimitiveType.Sphere, "Rotor Motor Cap", new Vector3(0f,0.43f,0f),
                new Vector3(0.28f,0.10f,0.28f), motor);
            Visual(p, PrimitiveType.Sphere, "Rotor Status LED", new Vector3(0.32f,0.02f,0.26f),
                Vector3.one*0.07f, led);
            Propeller(p,new Vector3(0f,0.80f,0f),Vector3.up,2,1450f,trim);
        }

        private static void BatteryDetails(Transform p, Material battery, Material metal)
        {
            for (int i = -1; i <= 1; i++)
                Visual(p, PrimitiveType.Cylinder, "Battery Cell Cap", new Vector3(i*0.28f,0.52f,0.06f),
                    new Vector3(0.14f,0.08f,0.14f), metal);
            for (int i = -1; i <= 1; i += 2)
                Visual(p, PrimitiveType.Cube, "Battery Strap", new Vector3(i*0.28f,0.52f,-0.03f),
                    new Vector3(0.075f,0.06f,0.88f), metal);
            Visual(p, PrimitiveType.Cube, "Positive Terminal", new Vector3(-0.32f,0.58f,0.34f),
                new Vector3(0.16f,0.12f,0.13f), metal);
            Visual(p, PrimitiveType.Cube, "Negative Terminal", new Vector3(0.32f,0.58f,0.34f),
                new Vector3(0.16f,0.12f,0.13f), metal);
            Visual(p, PrimitiveType.Cube, "Battery Label", new Vector3(0f,0.08f,0.506f),
                new Vector3(0.62f,0.28f,0.015f), battery);
            Cable(p,new Vector3(-0.30f,0.57f,0.38f),new Vector3(-0.42f,0.38f,0.54f),metal);
            Cable(p,new Vector3(0.30f,0.57f,0.38f),new Vector3(0.42f,0.38f,0.54f),metal);
        }

        private static void CameraDetails(Transform p, Material housing, Material metal, Material glass)
        {
            Visual(p, PrimitiveType.Cylinder, "Lens Bezel", new Vector3(0f,0f,0.52f),
                new Vector3(0.31f,0.09f,0.31f), Quaternion.Euler(90f,0f,0f), metal);
            Visual(p, PrimitiveType.Cylinder, "Optical Glass", new Vector3(0f,0f,0.59f),
                new Vector3(0.235f,0.035f,0.235f), Quaternion.Euler(90f,0f,0f), glass);
            Visual(p, PrimitiveType.Cylinder, "Gimbal Joint", new Vector3(0f,-0.64f,-0.02f),
                new Vector3(0.19f,0.11f,0.19f), metal);
            Visual(p, PrimitiveType.Cube, "Camera Mount Plate", new Vector3(0f,-0.86f,-0.02f),
                new Vector3(0.64f,0.12f,0.64f), housing);
            for (int i = 0; i < 4; i++)
            {
                float x = i%2==0 ? -0.38f : 0.38f, y = i<2 ? -0.35f : 0.35f;
                Visual(p, PrimitiveType.Sphere, "Camera Screw", new Vector3(x,y,0.36f),
                    Vector3.one*0.055f, metal);
            }
        }

        private static void LandingGear(Transform p, Material metal, Material rubber)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Line(p,new Vector3(side*0.17f,-0.12f,-0.58f),
                    new Vector3(side*0.30f,-0.77f,-0.62f),0.025f,metal);
                Wheel(p,new Vector3(side*0.31f,-0.80f,-0.62f),rubber,metal,0.115f);
            }
            Line(p,new Vector3(0f,-0.12f,0.88f),new Vector3(0f,-0.58f,1f),0.022f,metal);
            Wheel(p,new Vector3(0f,-0.63f,1f),rubber,metal,0.085f);
        }

        private static void Wheel(Transform p, Vector3 pos, Material rubber, Material metal, float radius)
        {
            Visual(p,PrimitiveType.Cylinder,"Tyre",pos,
                new Vector3(radius,radius*0.42f,radius),Quaternion.Euler(0f,0f,90f),rubber);
            Visual(p,PrimitiveType.Cylinder,"Wheel Hub",pos,
                new Vector3(radius*0.48f,radius*0.47f,radius*0.48f),Quaternion.Euler(0f,0f,90f),metal);
        }

        private static void Propeller(Transform parent, Vector3 pos, Vector3 axis,
            int count, float rpm, Material material)
        {
            GameObject hub = new GameObject("Animated Propeller");
            hub.transform.SetParent(parent,false);
            hub.transform.localPosition = pos;
            for (int i = 0; i < count; i++)
            {
                GameObject blade = new GameObject("Propeller Blade");
                blade.transform.SetParent(hub.transform,false);
                blade.transform.localRotation = axis == Vector3.up
                    ? Quaternion.AngleAxis(i*360f/count,Vector3.up)*Quaternion.Euler(90f,0f,14f)
                    : Quaternion.Euler(0f,0f,i*360f/count);
                blade.AddComponent<MeshFilter>().sharedMesh = BladeMesh();
                blade.AddComponent<MeshRenderer>().sharedMaterial = material;
            }
            Visual(hub.transform,PrimitiveType.Sphere,"Propeller Hub",Vector3.zero,
                Vector3.one*0.11f,material);
            AircraftSpinner spinner = hub.AddComponent<AircraftSpinner>();
            spinner.LocalAxis = axis;
            spinner.RevolutionsPerMinute = rpm;
        }

        private static Mesh BladeMesh()
        {
            Vector3[] outline =
            {
                new Vector3(-0.055f,0.04f,0f),new Vector3(0.055f,0.04f,0f),
                new Vector3(0.066f,0.24f,0f),new Vector3(0.005f,0.52f,0f),
                new Vector3(-0.035f,0.54f,0f),new Vector3(-0.078f,0.25f,0f)
            };
            int n=outline.Length;
            Vector3[] v=new Vector3[n*2];
            for(int i=0;i<n;i++){v[i]=outline[i]+Vector3.forward*0.012f;v[i+n]=outline[i]-Vector3.forward*0.012f;}
            int[] tri=new int[((n-2)*2+n*2)*3];
            int t=0;
            for(int i=1;i<n-1;i++)
            {
                tri[t++]=0;tri[t++]=i;tri[t++]=i+1;
                tri[t++]=n;tri[t++]=n+i+1;tri[t++]=n+i;
            }
            for(int i=0;i<n;i++)
            {
                int next=(i+1)%n;
                tri[t++]=i;tri[t++]=next;tri[t++]=i+n;
                tri[t++]=next;tri[t++]=next+n;tri[t++]=i+n;
            }
            Mesh mesh=new Mesh();mesh.name="Tapered Propeller Blade";
            mesh.vertices=v;mesh.triangles=tri;mesh.RecalculateNormals();mesh.RecalculateBounds();
            return mesh;
        }

        private static void Cable(Transform p,Vector3 start,Vector3 end,Material mat)
        { Line(p,start,end,0.022f,mat); }

        private static void Line(Transform p,Vector3 start,Vector3 end,float radius,Material mat)
        {
            Vector3 d=end-start;
            if(d.sqrMagnitude<0.0001f)return;
            Visual(p,PrimitiveType.Cylinder,"Metal Strut",(start+end)*0.5f,
                new Vector3(radius,d.magnitude*0.5f,radius),
                Quaternion.FromToRotation(Vector3.up,d.normalized),mat);
        }

        private static GameObject Visual(Transform parent,PrimitiveType type,string name,
            Vector3 pos,Vector3 scale,Material material)
        { return Visual(parent,type,name,pos,scale,Quaternion.identity,material); }

        private static GameObject Visual(Transform parent,PrimitiveType type,string name,
            Vector3 pos,Vector3 scale,Quaternion rotation,Material material)
        {
            GameObject item=GameObject.CreatePrimitive(type);
            item.name=name;item.transform.SetParent(parent,false);
            item.transform.localPosition=pos;item.transform.localRotation=rotation;item.transform.localScale=scale;
            Collider collider=item.GetComponent<Collider>();if(collider!=null)collider.enabled=false;
            Renderer renderer=item.GetComponent<Renderer>();if(renderer!=null&&material!=null)renderer.sharedMaterial=material;
            return item;
        }
    }
}