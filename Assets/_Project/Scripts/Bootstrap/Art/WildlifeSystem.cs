using System.Collections.Generic;
using UnityEngine;
using HuesoOxido.Survival;

namespace HuesoOxido.Core
{
    /// <summary>
    /// Fauna del bosque, poca y discreta: una o dos manadas de alces, un oso lejos, liebres y pajaros que vuelan en circulos de dia.
    /// Modelos reales animados (Sketchfab, CC BY: ver CREDITS_ASSETS.md). El comportamiento es <see cref="WanderBrain"/> (camina, se queda quieto, huye
    /// si te acercas). Los lejanos se apagan para no gastar.
    /// </summary>
    public sealed class WildlifeSystem : MonoBehaviour
    {
        sealed class Land
        {
            public Transform T; public Animation Anim; public WanderBrain Brain; public string Idle, Walk, Run; public string Playing;
            public float Yaw; public bool Fleeing;
        }
        sealed class Bird { public Transform T; public Animation Anim; public float Cx, Cz, Radius, Height, Angle, Speed; }

        readonly List<Land> _land = new List<Land>();
        readonly List<Bird> _birds = new List<Bird>();
        WorldData _world; Transform _player; GameClock _clock;
        System.Random _rng;
        const float ActiveDistance = 140f;

        public int LandCount => _land.Count;

        /// <summary>Todos los animales creados (para las herramientas de comprobacion en modo edicion).</summary>
        public IEnumerable<Transform> Animals() { foreach (var l in _land) yield return l.T; foreach (var b in _birds) yield return b.T; }
        public int BirdCount => _birds.Count;

        /// <summary>Ruido actual del jugador (<see cref="HearingModel"/>); null = distancia fija de siempre.</summary>
        System.Func<float> _noise;

        public void Initialize(WorldData world, Transform player, GameClock clock, int seed = 4242, System.Func<float> noise = null)
        {
            _noise = noise;
            _world = world; _player = player; _clock = clock; _rng = new System.Random(seed);
            var root = new GameObject("Wildlife").transform; root.SetParent(transform, false);
            Vector3 camp = world.CampPosition;

            // manadas de alces (1 a 3 por manada), lejos del campamento
            for (int g = 0; g < 2; g++)
            {
                if (!TryFindSpot(camp, 55f, 120f, out var c)) continue;
                int n = 1 + _rng.Next(3);
                for (int i = 0; i < n; i++) SpawnLand(root, "alce", 1.55f, c.x + (float)(_rng.NextDouble() - 0.5) * 8f, c.z + (float)(_rng.NextDouble() - 0.5) * 8f, 5.0f, 1.0f);
            }
            if (TryFindSpot(camp, 110f, 150f, out var b)) SpawnLand(root, "oso", 1.15f, b.x, b.z, 3.2f, 0.9f);     // un oso a lo lejos: se aleja si lo ves
            for (int i = 0; i < 6; i++) if (TryFindSpot(camp, 35f, 130f, out var h)) SpawnLand(root, "liebre", 0.30f, h.x, h.z, 4.5f, 1.0f);
            for (int i = 0; i < 4; i++) if (TryFindSpot(camp, 15f, 110f, out var p)) SpawnBird(root, i % 2 == 0 ? "pajaro" : "paloma", p);
            Debug.Log("[FAUNA] terrestres=" + _land.Count + " aves=" + _birds.Count);
        }

        /// <summary>Punto de la orilla (seco, junto al agua) mas cercano en un radio de 35 m; para que los animales vayan a beber.</summary>
        (bool, float, float) FindShore(float x, float z)
        {
            for (float r = 6f; r <= 35f; r += 5f)
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI * 2f / 12f + r * 0.37f, wx = x + Mathf.Cos(a) * r, wz = z + Mathf.Sin(a) * r;
                    if (_world.WaterDepthAt(wx, wz) <= 0.15f) continue;
                    float bx = x + Mathf.Cos(a) * (r - 1.6f), bz = z + Mathf.Sin(a) * (r - 1.6f);        // un paso antes del agua
                    if (_world.WaterDepthAt(bx, bz) <= 0.02f && Allowed(bx, bz)) return (true, bx, bz);
                }
            return (false, 0f, 0f);
        }

        bool Allowed(float x, float z)
        {
            if (_world.Field.EdgeValue(x, z) > 0.86f) return false;
            float h = _world.HeightAt(x, z);
            if (h < _world.WaterLevel + 0.7f) return false;
            if (_world.Field.River != null && _world.Field.River.DistanceTo(x, z) < 6f) return false;
            if (_world.Field.SlopeDegrees(x, z) >= 18f) return false;
            // Obstaculos reales (troncos, rocas, ruinas, camioneta, objetos del campamento): un cuerpo de ~0.5 m de radio no puede pasar por ahi.
            return !Physics.CheckSphere(new Vector3(x, h + 1.0f, z), 0.5f, ~0, QueryTriggerInteraction.Ignore);
        }

        bool TryFindSpot(Vector3 camp, float minD, float maxD, out Vector3 pos)
        {
            for (int i = 0; i < 60; i++)
            {
                double a = _rng.NextDouble() * Mathf.PI * 2, d = minD + _rng.NextDouble() * (maxD - minD);
                float x = camp.x + (float)(System.Math.Cos(a) * d), z = camp.z + (float)(System.Math.Sin(a) * d);
                if (Allowed(x, z)) { pos = new Vector3(x, _world.HeightAt(x, z), z); return true; }
            }
            pos = default; return false;
        }

        GameObject Make(Transform parent, string asset, float targetSize, bool bySpan = false)
        {
            var prefab = Resources.Load<GameObject>("Art/Animals/" + asset);
            if (prefab == null) return null;
            var go = Instantiate(prefab, parent);
            go.name = asset;

            GltfMaterials.ConvertToLit(go, 0.3f, false);
ApplyTextures(go, asset);
            // escala: la altura real del modelo (sin la animacion) pasa a la altura pedida; y se apoya en el piso
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) { Destroy(go); return null; }
            var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
            float basis = bySpan ? Mathf.Max(bb.size.x, Mathf.Max(bb.size.y, bb.size.z)) : bb.size.y;     // aves: por envergadura (con las alas abiertas la altura es minima)
            if (basis > 1e-4f) go.transform.localScale *= targetSize / basis;
            return go;
        }

        // Las texturas incrustadas en los .glb se leen mal en el importador (quedan en 4x4 y se ven como manchas), asi que las imagenes de color
        // se extrajeron de cada modelo a Resources/Art/Animals/Tex y se asignan aqui por nombre de material.
        static readonly Dictionary<string, string> TexByMaterial = new Dictionary<string, string>
        {
            { "alce/Head", "alce_0" }, { "alce/material", "alce_2" }, { "alce/Body", "alce_3" }, { "alce/Chifre", "alce_5" },
            { "oso/Material_003", "oso_0" }, { "oso/Material_001", "oso_2" }, { "oso/Material_002", "oso_4" },
            { "liebre/puple", "liebre_1" }, { "liebre/emission", "liebre_1" },
            { "pajaro/Material", "pajaro_0" }, { "paloma/Material0-material", "paloma_0" },
        };

        static void ApplyTextures(GameObject go, string asset)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    string key = asset + "/" + m.name.Replace("_Lit", "");
                    if (!TexByMaterial.TryGetValue(key, out var texName)) continue;
                    var tex = Resources.Load<Texture2D>("Art/Animals/Tex/" + texName);
                    if (tex == null) continue;
                    if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.12f);              // pelaje y plumas: casi mate
                }
        }

        static string Pick(Animation a, params string[] keys)
        {
            foreach (var k in keys) foreach (AnimationState s in a) if (s.name.ToLowerInvariant().Contains(k)) return s.name;
            foreach (AnimationState s in a) return s.name;
            return null;
        }

        void SpawnLand(Transform root, string asset, float height, float x, float z, float walkSpeed, float runScale)
        {
            if (!Allowed(x, z)) return;
            var go = Make(root, asset, height); if (go == null) return;
            var anim = go.GetComponentInChildren<Animation>();
            var l = new Land { T = go.transform, Anim = anim, Brain = new WanderBrain(_rng.Next(), x, z) { FindWater = FindShore, WalkSpeed = walkSpeed * 0.28f, RunSpeed = walkSpeed * 1.5f * runScale } };
            if (anim != null)
            {
                l.Idle = Pick(anim, "stand_idle", "stand_breathing", "idle", "breath");
                l.Walk = Pick(anim, "walk", "hop");
                l.Run = Pick(anim, "trot", "run", "gallop", "walk");
                foreach (AnimationState s in anim) s.wrapMode = WrapMode.Loop;
                anim.cullingType = AnimationCullingType.AlwaysAnimate;
                Play(l, l.Idle);
            }
            l.Yaw = (float)_rng.NextDouble() * 360f;
            go.transform.SetPositionAndRotation(new Vector3(x, _world.HeightAt(x, z), z), Quaternion.Euler(0f, l.Yaw, 0f));
            _land.Add(l);
        }

        void SpawnBird(Transform root, string asset, Vector3 center)
        {
            var go = Make(root, asset, asset == "paloma" ? 0.65f : 0.45f, true); if (go == null) return;
            var anim = go.GetComponentInChildren<Animation>();
            if (anim != null) { foreach (AnimationState s in anim) s.wrapMode = WrapMode.Loop; anim.cullingType = AnimationCullingType.AlwaysAnimate; var n = Pick(anim, "fly", "action", "anim"); if (n != null) anim.Play(n); }
            _birds.Add(new Bird { T = go.transform, Anim = anim, Cx = center.x, Cz = center.z, Radius = 22f + (float)_rng.NextDouble() * 24f, Height = 13f + (float)_rng.NextDouble() * 12f,
                                  Angle = (float)_rng.NextDouble() * 6.28f, Speed = (asset == "paloma" ? 0.35f : 0.28f) * (_rng.Next(2) == 0 ? 1f : -1f) });
        }

        static void Play(Land l, string clip)
        {
            if (l.Anim == null || clip == null || l.Playing == clip) return;
            l.Anim.CrossFade(clip, 0.25f); l.Playing = clip;
        }

        void Update()
        {
            if (_world == null || _player == null) return;
            float dt = Time.deltaTime; Vector3 pp = _player.position;
            bool day = _clock == null || NightLight.NightFactor(_clock.Hour) < 0.6f;
            float flee = _noise != null ? HearingModel.FleeDistance(_noise()) : -1f;

            foreach (var l in _land)
            {
                Vector3 p = l.T.position;
                float dd = (p - pp).sqrMagnitude;
                bool near = dd < ActiveDistance * ActiveDistance;
                if (l.T.gameObject.activeSelf != near) l.T.gameObject.SetActive(near);
                if (!near) continue;
                if (flee > 0f && !l.Fleeing) l.Brain.FleeDistance = flee;
                l.Brain.Update(dt, p.x, p.z, pp.x, pp.z, Allowed);
                if (!l.Brain.IsStill)
                {
                    float dx = l.Brain.TargetX - p.x, dz = l.Brain.TargetZ - p.z, len = Mathf.Sqrt(dx * dx + dz * dz);
                    if (len > 0.05f)
                    {
                        float want = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
                        l.Yaw = Mathf.MoveTowardsAngle(l.Yaw, want, (l.Brain.Mode == WanderMode.Flee ? 360f : 140f) * dt);
                        float step = Mathf.Min(l.Brain.Speed * dt, len);
                        p += new Vector3(dx / len, 0f, dz / len) * step;
                    }
                }
                p.y = _world.HeightAt(p.x, p.z);
                l.T.SetPositionAndRotation(p, Quaternion.Euler(0f, l.Yaw, 0f));
                Play(l, l.Brain.IsStill ? l.Idle : (l.Brain.Mode == WanderMode.Flee ? l.Run : l.Walk));
            }

            foreach (var b in _birds)
            {
                if (b.T.gameObject.activeSelf != day) b.T.gameObject.SetActive(day);
                if (!day) continue;
                b.Angle += b.Speed * dt;
                float x = b.Cx + Mathf.Cos(b.Angle) * b.Radius, z = b.Cz + Mathf.Sin(b.Angle) * b.Radius;
                float y = _world.HeightAt(x, z) + b.Height + Mathf.Sin(b.Angle * 3f) * 1.2f;
                Vector3 next = new Vector3(b.Cx + Mathf.Cos(b.Angle + 0.05f * Mathf.Sign(b.Speed)) * b.Radius, y, b.Cz + Mathf.Sin(b.Angle + 0.05f * Mathf.Sign(b.Speed)) * b.Radius);
                var pos = new Vector3(x, y, z);
                b.T.SetPositionAndRotation(pos, Quaternion.LookRotation((next - pos).normalized + Vector3.up * 0.001f, Vector3.up));
            }
        }
    }
}
