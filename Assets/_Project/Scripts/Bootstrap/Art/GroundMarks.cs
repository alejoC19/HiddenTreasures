using System.Collections.Generic;
using UnityEngine;
using HuesoOxido.Digging;
using HuesoOxido.Vehicle;

namespace HuesoOxido.Core
{
    /// <summary>
    /// La tierra reacciona: al cavar se abre un pozo que crece con el progreso y sale tierra (particulas con la foto de suelo del juego),
    /// el pozo queda abierto un buen rato; y la camioneta deja huellas de ruedas en la tierra blanda. Calcomanias baratas en pool
    /// (como las huellas de botas): sin Decal Renderer Feature.
    /// </summary>
    public sealed class GroundMarks : MonoBehaviour
    {
        const int MaxHoles = 16, MaxTracks = 140;
        const float HoleLife = 240f, TrackLife = 45f;

        sealed class Mark { public Transform T; public MeshRenderer R; public float Born, Life, Alpha; public bool Used; public float Scale; }

        WorldData _world; DigController _dig; VehicleController _vehicle;
        Mark[] _holes, _tracks; int _nextHole, _nextTrack;
        Material _holeMat, _trackMat; Mesh _quad;
        ParticleSystem _puff;
        MaterialPropertyBlock _mpb;
        Mark _active; Vector3 _lastTrack; bool _lastLeft;
        // Tierra removida: montoncito junto al pozo y labio levantado alrededor. Crecen con el progreso del cavado y se asientan al final de su vida.
        sealed class Mound { public Transform Root, Heap, Rim; public float Born; public bool Used; public float Growth; }
        Mound[] _mounds; int _nextMound; Mound _activeMound; Mesh[] _heapMeshes; Mesh _rimMesh; Material _soilMat;
        static readonly int ColorId = Shader.PropertyToID("_Color");

        public void Initialize(WorldData world, DigController dig, VehicleController vehicle)
        {
            _world = world; _dig = dig; _vehicle = vehicle; _mpb = new MaterialPropertyBlock();
            _quad = Quad(1f);
            _holeMat = DecalMaterial(HoleTexture(), new Color(0.12f, 0.08f, 0.05f, 0.95f));
            _trackMat = DecalMaterial(TrackTexture(), new Color(0.10f, 0.07f, 0.045f, 0.7f));
            var root = new GameObject("GroundMarks").transform; root.SetParent(transform, false);
            _holes = Pool(root, MaxHoles, _holeMat); _tracks = Pool(root, MaxTracks, _trackMat);
            BuildPuff(root);
            BuildMounds(root);
            if (dig != null) { dig.Stroke += OnStroke; dig.FindUnearthed += (_, __) => Burst(_lastStroke + Vector3.up * 0.05f, 26); dig.DigCancelled += _ => _active = null; }
        }

        Vector3 _lastStroke;

        // ---------- calcomanias ----------
        Mark[] Pool(Transform root, int n, Material mat)
        {
            var arr = new Mark[n];
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject("Mark"); go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = _quad;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                go.SetActive(false);
                arr[i] = new Mark { T = go.transform, R = r };
            }
            return arr;
        }

        static Mesh Quad(float s)
        {
            var m = new Mesh { name = "MarkQuad" };
            m.vertices = new[] { new Vector3(-s / 2, 0, -s / 2), new Vector3(s / 2, 0, -s / 2), new Vector3(s / 2, 0, s / 2), new Vector3(-s / 2, 0, s / 2) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        static Material DecalMaterial(Texture2D tex, Color c)
        {
            var sh = Shader.Find("HuesoOxido/AtmosphereSoft");
            Material m;
            if (sh != null)
            {
                m = new Material(sh);
                m.SetTexture("_MainTex", tex); m.SetColor("_Color", c);
                m.SetFloat("_SrcBlend", 5f); m.SetFloat("_DstBlend", 10f);
                m.SetVector("_NearFade", new Vector4(0f, 0.05f, 0f, 0f));
                m.renderQueue = 2455;
            }
            else m = new Material(MaterialUtil.ParticleShader()) { mainTexture = tex, color = c };
            return m;
        }

        /// <summary>Mancha redonda: centro oscuro y borde de tierra removida que se difumina.</summary>
        static Texture2D HoleTexture()
        {
            const int n = 64; var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "HoleMask" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float u = (x / (n - 1f) - 0.5f) * 2f, v = (y / (n - 1f) - 0.5f) * 2f, r = Mathf.Sqrt(u * u + v * v);
                float a = r < 0.62f ? 1f : Mathf.Clamp01(1f - (r - 0.62f) / 0.38f);
                float shade = r < 0.62f ? 0.55f + 0.45f * (r / 0.62f) : 1f;            // el fondo del pozo mas oscuro
                px[y * n + x] = new Color(shade, shade, shade, a);
            }
            t.SetPixels32(px); t.Apply(); return t;
        }

        /// <summary>Huella de rueda: banda con tacos cruzados.</summary>
        static Texture2D TrackTexture()
        {
            const int w = 32, h = 64; var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "WheelTrack" };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float u = Mathf.Abs(x / (w - 1f) - 0.5f) * 2f;
                float edge = Mathf.Clamp01((1f - u) / 0.25f);
                float lug = (y % 8) < 5 ? 1f : 0.35f;
                px[y * w + x] = new Color(1f, 1f, 1f, edge * lug);
            }
            t.SetPixels32(px); t.Apply(); return t;
        }

        // ---------- particulas de tierra ----------
        void BuildPuff(Transform root)
        {
            var go = new GameObject("DirtPuff"); go.transform.SetParent(root, false);
            _puff = go.AddComponent<ParticleSystem>();
            var main = _puff.main; main.loop = false; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f); main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.09f); main.gravityModifier = 1.6f; main.maxParticles = 300;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startColor = new Color(0.55f, 0.42f, 0.30f, 1f);
            var shape = _puff.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 38f; shape.radius = 0.12f; shape.rotation = new Vector3(-90f, 0f, 0f);
            var em = _puff.emission; em.enabled = false;
            var col = _puff.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            // Fisica de la tierra: los terrones chocan con el suelo, rebotan un poco y se frenan (colision contra el mundo).
            var cl = _puff.collision; cl.enabled = true; cl.type = ParticleSystemCollisionType.World; cl.mode = ParticleSystemCollisionMode.Collision3D;
            cl.bounce = 0.18f; cl.dampen = 0.55f; cl.lifetimeLoss = 0.25f; cl.quality = ParticleSystemCollisionQuality.Medium; cl.radiusScale = 0.6f;
            var r = _puff.GetComponent<ParticleSystemRenderer>();
            var soil = Resources.Load<Texture2D>("Art/Textures/forest_floor_diff");
            r.sharedMaterial = new Material(MaterialUtil.ParticleShader()) { mainTexture = soil, color = Color.white, name = "DirtPuff" };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Burst(Vector3 at, int count)
        {
            if (_puff == null) return;
            _puff.transform.position = at;
            _puff.Emit(count);
        }

        // ---------- tierra removida (monton + labio) ----------
        void BuildMounds(Transform root)
        {
            _soilMat = ArtMaterials.TexturedPath("Art/Textures/forest_floor_diff", "Art/Textures/forest_floor_nor", new Color(0.40f, 0.36f, 0.29f), 0.04f);
            _heapMeshes = new Mesh[3];
            for (int i = 0; i < 3; i++) _heapMeshes[i] = DiscMesh("MoundHeap" + i, 0.62f, 0.20f, 100 + i * 17, true);
            _rimMesh = RingMesh("MoundRim", 0.30f, 0.52f, 0.035f);
            _mounds = new Mound[MaxHoles];
            for (int i = 0; i < MaxHoles; i++)
            {
                var m = new Mound { Root = new GameObject("Mound").transform };
                m.Root.SetParent(root, false);
                m.Heap = MeshObject("Heap", m.Root, _heapMeshes[i % 3]);
                m.Rim = MeshObject("Rim", m.Root, _rimMesh);
                m.Root.gameObject.SetActive(false);
                _mounds[i] = m;
            }
        }

        Transform MeshObject(string name, Transform parent, Mesh mesh)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = _soilMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go.transform;
        }

        /// <summary>Malla radial del monton (campana irregular). Termina un poco bajo tierra para que no se vea el borde.</summary>
        static Mesh DiscMesh(string name, float radius, float height, int seed, bool lumpy)
        {
            const int rings = 9, segs = 22;
            var v = new Vector3[1 + rings * segs]; var uv = new Vector2[v.Length];
            v[0] = new Vector3(0f, MoundProfile.Heap(0f, radius, height, lumpy ? 0.12f : 0f), 0f); uv[0] = new Vector2(0.5f, 0.5f);
            for (int r = 1; r <= rings; r++)
                for (int s = 0; s < segs; s++)
                {
                    float a = s / (float)segs * Mathf.PI * 2f, rr = r / (float)rings * radius;
                    float lump = lumpy ? (Mathf.PerlinNoise(seed + Mathf.Cos(a) * 1.7f + 3f, seed + Mathf.Sin(a) * 1.7f + 3f) - 0.5f) * 0.45f + (Mathf.PerlinNoise(rr * 9f + seed, a * 2f) - 0.5f) * 0.2f : 0f;
                    float rj = rr * (1f + (lumpy ? lump * 0.35f : 0f));
                    float h = MoundProfile.Heap(rr, radius, height, lump) - (r == rings ? 0.04f : 0f);
                    int i = 1 + (r - 1) * segs + s;
                    v[i] = new Vector3(Mathf.Cos(a) * rj, h, Mathf.Sin(a) * rj); uv[i] = new Vector2(v[i].x * 1.6f + 0.5f, v[i].z * 1.6f + 0.5f);
                }
            var t = new System.Collections.Generic.List<int>();
            for (int s = 0; s < segs; s++) { int a = 1 + s, b = 1 + (s + 1) % segs; t.Add(0); t.Add(b); t.Add(a); }
            for (int r = 1; r < rings; r++)
                for (int s = 0; s < segs; s++)
                {
                    int a = 1 + (r - 1) * segs + s, b = 1 + (r - 1) * segs + (s + 1) % segs, c = a + segs, d = b + segs;
                    t.Add(a); t.Add(b); t.Add(c); t.Add(b); t.Add(d); t.Add(c);
                }
            var m = new Mesh { name = name, vertices = v, uv = uv, triangles = t.ToArray() };
            m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        /// <summary>Anillo bajo de tierra levantada alrededor del hoyo.</summary>
        static Mesh RingMesh(string name, float inner, float outer, float height)
        {
            const int cols = 6, segs = 24;
            var v = new Vector3[cols * segs]; var uv = new Vector2[v.Length];
            for (int c = 0; c < cols; c++)
                for (int s = 0; s < segs; s++)
                {
                    float a = s / (float)segs * Mathf.PI * 2f, r = Mathf.Lerp(inner - 0.02f, outer, c / (cols - 1f)) * (1f + (Mathf.PerlinNoise(a * 1.5f + 40f, 7f) - 0.5f) * 0.35f);
                    float wob = 0.55f + Mathf.PerlinNoise(Mathf.Cos(a) * 2.6f + 9f, Mathf.Sin(a) * 2.6f + 9f) * 0.9f;
                    float h = MoundProfile.Rim(r, inner - 0.02f, outer, height) * wob;
                    v[c * segs + s] = new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r); uv[c * segs + s] = new Vector2(v[c * segs + s].x * 1.6f + 0.5f, v[c * segs + s].z * 1.6f + 0.5f);
                }
            var t = new System.Collections.Generic.List<int>();
            for (int c = 0; c < cols - 1; c++)
                for (int s = 0; s < segs; s++)
                {
                    int a = c * segs + s, b = c * segs + (s + 1) % segs, cc = a + segs, d = b + segs;
                    t.Add(a); t.Add(b); t.Add(cc); t.Add(b); t.Add(d); t.Add(cc);
                }
            var m = new Mesh { name = name, vertices = v, uv = uv, triangles = t.ToArray() };
            m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        Mound PlaceMound(Vector3 pos)
        {
            var m = _mounds[_nextMound]; _nextMound = (_nextMound + 1) % MaxHoles;
            m.Born = Time.time; m.Used = true; m.Growth = 0f;
            float ang = Random.Range(0f, Mathf.PI * 2f);
            Vector3 hp = new Vector3(pos.x + Mathf.Cos(ang) * 0.72f, 0f, pos.z + Mathf.Sin(ang) * 0.72f);
            m.Root.gameObject.SetActive(true);
            m.Root.position = new Vector3(pos.x, _world.HeightAt(pos.x, pos.z), pos.z); m.Root.rotation = Quaternion.identity;
            m.Rim.localPosition = Vector3.up * 0.01f; m.Rim.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            m.Heap.position = new Vector3(hp.x, _world.HeightAt(hp.x, hp.z), hp.z); m.Heap.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            SetGrowth(m, MoundProfile.Growth(0f));
            return m;
        }

        static void SetGrowth(Mound m, float g)
        {
            m.Growth = g;
            m.Heap.localScale = new Vector3(0.55f + 0.45f * g, g, 0.55f + 0.45f * g);
            m.Rim.localScale = new Vector3(0.7f + 0.3f * g, g, 0.7f + 0.3f * g);
        }

        void UpdateMounds()
        {
            foreach (var m in _mounds)
            {
                if (!m.Used) continue;
                float age = (Time.time - m.Born) / HoleLife;
                if (age >= 1f) { m.Used = false; m.Root.gameObject.SetActive(false); continue; }
                if (age > 0.7f && m != _activeMound) SetGrowth(m, m.Growth * (1f - 0.6f * Time.deltaTime / (HoleLife * 0.3f)));   // la tierra se va asentando
            }
        }

        // ---------- eventos ----------
        void OnStroke(Vector3 pos)
        {
            _lastStroke = pos;
            Burst(pos + Vector3.up * 0.05f, 9);
            if (_active == null || !_active.Used || (_active.T.position - pos).sqrMagnitude > 1.2f) { _active = PlaceHole(pos); _activeMound = PlaceMound(pos); }
        }

        /// <summary>Solo para las tomas de control del editor: abre un pozo con ese avance (0..1) sin necesitar el controlador de cavado.</summary>
        public void PreviewDig(Vector3 pos, float progress)
        {
            var hole = PlaceHole(pos); var mound = PlaceMound(pos);
            hole.Scale = Mathf.Lerp(0.3f, 1.05f, progress); hole.T.localScale = Vector3.one * hole.Scale;
            SetGrowth(mound, MoundProfile.Growth(progress));
        }

        Mark PlaceHole(Vector3 pos)
        {
            var m = _holes[_nextHole]; _nextHole = (_nextHole + 1) % MaxHoles;
            m.Born = Time.time; m.Life = HoleLife; m.Alpha = 1f; m.Used = true; m.Scale = 0.3f;
            m.T.gameObject.SetActive(true);
            m.T.SetPositionAndRotation(new Vector3(pos.x, _world.HeightAt(pos.x, pos.z) + 0.03f, pos.z), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            m.T.localScale = Vector3.one * m.Scale;
            return m;
        }

        void Update()
        {
            if (_world == null) return;
            if (_active != null && _active.Used && _dig != null && _dig.IsDigging) { _active.Scale = Mathf.Lerp(0.3f, 1.05f, Mathf.Clamp01(_dig.Progress)); _active.T.localScale = Vector3.one * _active.Scale; }
            if (_activeMound != null && _activeMound.Used && _dig != null && _dig.IsDigging) SetGrowth(_activeMound, MoundProfile.Growth(_dig.Progress));
            UpdateMounds();
            Fade(_holes, HoleLife); Fade(_tracks, TrackLife);
            Tracks();
        }

        void Tracks()
        {
            if (_vehicle == null || _vehicle.SpeedKmh < 4f) return;
            var vt = _vehicle.transform; Vector3 p = vt.position;
            if ((p - _lastTrack).sqrMagnitude < 0.8f * 0.8f) return;
            _lastTrack = p; _lastLeft = !_lastLeft;
            Vector3 fwd = vt.forward; fwd.y = 0f; if (fwd.sqrMagnitude < 0.01f) return; fwd.Normalize();
            foreach (var side in new[] { -0.85f, 0.85f })
                foreach (var along in new[] { -1.3f, 1.3f })
                {
                    Vector3 wp = p + vt.right * side + fwd * along;
                    if (!_world.IsSoftGround(wp.x, wp.z)) continue;
                    var m = _tracks[_nextTrack]; _nextTrack = (_nextTrack + 1) % MaxTracks;
                    m.Born = Time.time; m.Life = TrackLife; m.Alpha = 0.7f; m.Used = true;
                    m.T.gameObject.SetActive(true);
                    m.T.SetPositionAndRotation(new Vector3(wp.x, _world.HeightAt(wp.x, wp.z) + 0.02f, wp.z), Quaternion.LookRotation(fwd, Vector3.up));
                    m.T.localScale = new Vector3(0.3f, 1f, 1.0f);
                }
        }

        void Fade(Mark[] pool, float life)
        {
            foreach (var m in pool)
            {
                if (!m.Used) continue;
                float age = (Time.time - m.Born) / m.Life;
                if (age >= 1f) { m.Used = false; m.T.gameObject.SetActive(false); continue; }
                float k = 1f - Mathf.SmoothStep(0.6f, 1f, age);
                var baseCol = pool == _holes ? new Color(0.12f, 0.08f, 0.05f) : new Color(0.10f, 0.07f, 0.045f);
                _mpb.SetColor(ColorId, new Color(baseCol.r, baseCol.g, baseCol.b, m.Alpha * k));
                m.R.SetPropertyBlock(_mpb);
            }
        }
    }
}
