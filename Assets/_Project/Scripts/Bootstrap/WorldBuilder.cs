using System.Collections.Generic;
using UnityEngine;
using HuesoOxido.Detection;
using HuesoOxido.Discovery;

namespace HuesoOxido.Core
{
    /// <summary>
    /// Arma el bosque con ruinas del MVP con geometria placeholder y un diseño fijo (misma semilla = mismo mundo).
    /// Reemplazar por arte definitivo segun ASSETS_TODO.md.
    /// </summary>
    public sealed class WorldBuilder
    {
        public const float Size = HeightField.Size;
        readonly BiomeProfile _bp;
        string ZoneId => _bp.ZoneId;

        readonly System.Random _rng;
        readonly int _seed;
        readonly PerlinNoise _noise;
        HeightField _field;
        Vector2 _camp = new Vector2(WorldLayout.CampX, WorldLayout.CampZ);
        Vector2 _ruins = new Vector2(WorldLayout.RuinsX, WorldLayout.RuinsZ);
        readonly List<Vector2> _treePositions = new List<Vector2>();
        InstancedVegetation _veg;
        int MaxTrees => _bp.MaxTrees;
        float[,] _forestMask;
        const int MapRes = 256;

        public WorldBuilder(int seed, BiomeProfile biome = null) { _bp = biome ?? Biomes.Forest; _seed = seed; _rng = new System.Random(seed); _noise = new PerlinNoise(seed); }

        public BiomeProfile Biome => _bp;
        /// <summary>0 = disposicion fija de siempre (guardados viejos). Distinto de 0 = sitios y chatarra segun esta semilla.</summary>
        public int SiteSeed;
        static Color C(Rgb c) => new Color(c.R, c.G, c.B);

        public WorldData Build(IReadOnlyList<IItemInfo> items, Transform parent, HuesoOxido.Survival.GameClock clock = null)
        {
            var data = new WorldData { SiteSeed = SiteSeed };
            _night = clock != null ? (System.Func<float>)(() => HuesoOxido.Survival.NightLight.NightFactor(clock.Hour)) : null;
            _forestMask = new float[MapRes, MapRes];
            data.Road = WorldLayout.CreateRoad(_noise);
            _field = HeightField.Generate(_seed, WorldLayout.CampX, WorldLayout.CampZ, WorldLayout.RuinsX, WorldLayout.RuinsZ, data.Road, _bp);
            data.Field = _field;
            data.Ground = GroundBuilder.BuildMesh(_field, parent);
            BuildBounds(parent);
            BuildSkirt(parent);
            BuildWater(parent, data);
            BuildRiver(parent);
            _veg = new GameObject("Vegetation").AddComponent<InstancedVegetation>();
            data.Vegetation = _veg;
            _veg.transform.SetParent(parent, false);
            ScatterTrees(parent);
            BlurForestMask();
            ScatterRocks(parent);
            new VegetationBuilder(_field, _forestMask, _noise, _seed, _bp) { WaterLevel = _waterLevel }.Build(parent, _veg);
            _veg.Finish();
            Debug.Log("[VEG] instancias GPU totales=" + _veg.InstanceCount + " en " + _veg.LayerCount + " capas");
            BuildRuins(parent, data);
            var camp = CampBuilder.Build(parent, GroundAt(_camp), data, clock);
            data.CampPosition = camp;
            data.PlayerSpawn = GroundAt(_camp + new Vector2(4f, 5f)) + Vector3.up * 0.2f;
            data.VehicleSpawn = GroundAt(_camp + new Vector2(11f, 2f)) + Vector3.up * 1.2f;
            data.RuinsCenter = GroundAt(_ruins);
            PlaceSites(parent, data, items);
            BuildLighting(parent, data);
            GroundBuilder.ApplyMaterial(data.Ground, _field, _forestMask, _noise, _bp);
            data.Biome = _bp;
            data.MapTexture = BuildMapTexture(data);
            data.MapBounds = new Rect(-Size * 0.5f, -Size * 0.5f, Size, Size);
            return data;
        }

        /// <summary>Plano enorme verde oscuro bajo el borde: desde las alturas no se ve el vacio fuera del mundo.</summary>
        void BuildSkirt(Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
            go.name = "Skirt";
            MaterialUtil.Dispose(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0f, 1f, 0f);
            go.transform.localScale = new Vector3(400f, 1f, 400f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = MaterialUtil.Lit(C(_bp.Skirt), 0.02f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        float _waterLevel = float.NegativeInfinity;
        System.Func<float> _night;

        /// <summary>
        /// Charcas y canales (pantano): un plano de agua oscuro y brillante a una altura calculada del relieve, siempre por debajo del
        /// camino, el campamento y las ruinas. Sin colision: se puede vadear.
        /// </summary>
        void BuildWater(Transform parent, WorldData data)
        {
            if (_bp.WaterFraction <= 0f) return;
            var all = new List<float>();
            for (int z = 0; z < HeightField.Nodes; z += 2)
                for (int x = 0; x < HeightField.Nodes; x += 2) all.Add(_field.H[z, x]);
            all.Sort();
            float level = all[Mathf.Clamp((int)(all.Count * _bp.WaterFraction), 0, all.Count - 1)];
            float cap = Mathf.Min(_field.HeightAt(_camp.x, _camp.y), _field.HeightAt(_ruins.x, _ruins.y)) - 0.5f;
            if (_field.Road != null)
                for (int i = 0; i < _field.Road.Count; i++) cap = Mathf.Min(cap, _field.HeightAt(_field.Road.X(i), _field.Road.Z(i)) - 0.12f);
            _waterLevel = Mathf.Min(level, cap);
            data.WaterLevel = _waterLevel;
            var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
            go.name = "Water";
            MaterialUtil.Dispose(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0f, _waterLevel, 0f);
            go.transform.localScale = new Vector3(Size / 10f, 1f, Size / 10f);
            var r = go.GetComponent<MeshRenderer>();
            // Agua de Unity (ejemplo "Production Ready" de Shader Graph): reflejo, profundidad y oleaje. Si falta, el plano oscuro de antes.
            var water = Resources.Load<Material>("Art/Water/WaterLake");
            if (water != null)
            {
                // Copia propia para ajustar el color (verde azulado, mas claro arriba y oscuro en lo hondo) sin tocar el material original
                var inst = new Material(water) { name = "WaterLake_Bosque" };
                MakeMurky(inst);
                r.sharedMaterial = inst;
                // Capa de reflejo: un plano casi transparente y muy liso que refleja el cielo y el brillo del sol (el agua del ejemplo no lo trae)
                var refl = GameObject.CreatePrimitive(PrimitiveType.Plane);
                refl.name = "WaterReflection";
                MaterialUtil.Dispose(refl.GetComponent<Collider>());
                refl.transform.SetParent(go.transform, false);
                refl.transform.localPosition = new Vector3(0f, 0.015f / Mathf.Max(0.01f, go.transform.localScale.y), 0f);
                var rr = refl.GetComponent<MeshRenderer>();
                rr.sharedMaterial = ReflectionLayerMaterial();
                rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rr.receiveShadows = false;
            }
            else r.sharedMaterial = MaterialUtil.Lit(new Color(0.05f, 0.08f, 0.06f), 0.92f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Debug.Log("[VEG] agua a y=" + _waterLevel.ToString("0.00"));
        }

        /// <summary>Agua turbia como la de un lago o rio de verdad: a poca profundidad ya no se ve el fondo, verde amarronado y con barro.</summary>
        static void MakeMurky(Material m)
        {
            if (m.HasProperty("_Color")) m.SetColor("_Color", new Color(0.50f, 0.62f, 0.48f, 0f));
            if (m.HasProperty("_DepthColor")) m.SetColor("_DepthColor", new Color(0.09f, 0.12f, 0.07f, 0f));
            if (m.HasProperty("_OpaqueDepth")) m.SetFloat("_OpaqueDepth", 0.55f);            // metros hasta que el agua tapa el fondo
            if (m.HasProperty("_RefractionStrength")) m.SetFloat("_RefractionStrength", 0.008f);
        }

        /// <summary>Material transparente (mezcla premultiplicada) muy liso: agua turbia (verde amarronada, casi opaca) con el reflejo del cielo y el brillo del sol encima.</summary>
        static Material ReflectionLayerMaterial()
        {
            var m = new Material(MaterialUtil.LitMaterialTemplate()) { name = "WaterReflection" };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.11f, 0.14f, 0.075f, 0.74f));          // barro en suspension: tapa el fondo (turbia) y deja el reflejo del cielo encima
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.9f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 1f);                 // premultiplicado: conserva el brillo especular
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", 1f);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", 10f);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
            return m;
        }

        bool Underwater(Vector2 p) => _field.HeightAt(p.x, p.y) < _waterLevel + 0.25f || (_field.River != null && _field.River.DistanceTo(p.x, p.y) < 5.5f);

        /// <summary>El rio: una cinta de agua que sigue el cauce tallado y baja con el terreno (agua del ejemplo de Unity + capa de reflejo).</summary>
        void BuildRiver(Transform parent)
        {
            var r = _field.River;
            var lake = Resources.Load<Material>("Art/Water/WaterLake");
            if (r == null || r.Count < 3 || lake == null) return;
            var mesh = new Mesh { name = "River" };
            int n = r.Count;
            var vs = new Vector3[n * 2]; var uv = new Vector2[n * 2]; var tris = new int[(n - 1) * 6];
            float run = 0f;
            for (int i = 0; i < n; i++)
            {
                int a = Mathf.Max(0, i - 1), b = Mathf.Min(n - 1, i + 1);
                Vector2 dir = new Vector2(r.X[b] - r.X[a], r.Z[b] - r.Z[a]).normalized;
                Vector2 perp = new Vector2(-dir.y, dir.x);
                float hw = RiverPath.WaterHalfWidth * (0.9f + 0.2f * Mathf.Sin(i * 0.7f));
                vs[i * 2] = new Vector3(r.X[i] - perp.x * hw, r.WaterY[i], r.Z[i] - perp.y * hw);
                vs[i * 2 + 1] = new Vector3(r.X[i] + perp.x * hw, r.WaterY[i], r.Z[i] + perp.y * hw);
                if (i > 0) run += RiverPath.StepMeters;
                uv[i * 2] = new Vector2(0f, run / 6f); uv[i * 2 + 1] = new Vector2(1f, run / 6f);
                if (i < n - 1) { int k = i * 6, v = i * 2; tris[k] = v; tris[k + 1] = v + 1; tris[k + 2] = v + 2; tris[k + 3] = v + 1; tris[k + 4] = v + 3; tris[k + 5] = v + 2; }   // caras hacia arriba (sentido horario visto desde arriba)
            }
            mesh.vertices = vs; mesh.uv = uv; mesh.triangles = tris; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("River"); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var inst = new Material(lake) { name = "WaterRiver" };
            MakeMurky(inst);
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = inst; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var refl = new GameObject("RiverReflection"); refl.transform.SetParent(go.transform, false); refl.transform.localPosition = Vector3.up * 0.015f;
            refl.AddComponent<MeshFilter>().sharedMesh = mesh;
            var rr = refl.AddComponent<MeshRenderer>(); rr.sharedMaterial = ReflectionLayerMaterial(); rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rr.receiveShadows = false;
            // Sonido del agua (real, CC0), en 3D: se oye cuando te acercas al rio. Un emisor cada ~48 m del cauce.
            var waterClip = Resources.Load<AudioClip>("Audio/Ambient/Water");
            if (waterClip != null)
                for (int i = 4; i < n; i += 12)
                {
                    var src = new GameObject("RiverSound").AddComponent<AudioSource>();
                    src.transform.SetParent(go.transform, false); src.transform.position = new Vector3(r.X[i], r.WaterY[i] + 0.5f, r.Z[i]);
                    src.clip = waterClip; src.loop = true; src.spatialBlend = 1f; src.rolloffMode = AudioRolloffMode.Linear;
                    src.minDistance = 4f; src.maxDistance = 38f; src.volume = 0.55f; src.dopplerLevel = 0f;
                    src.time = (i * 0.37f) % waterClip.length; src.Play();
                }
            Debug.Log("[VEG] rio con " + n + " puntos, agua de y=" + r.WaterY[0].ToString("0.0") + " a y=" + r.WaterY[n - 1].ToString("0.0"));
        }

        /// <summary>Muros invisibles en el borde: el jugador y el vehiculo no pueden salir del mundo.</summary>
        void BuildBounds(Transform parent)
        {
            var root = new GameObject("WorldBounds").transform;
            root.SetParent(parent, false);
            const int segments = 96;
            float h = 90f, t = 6f;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments, am = (a0 + a1) * 0.5f;
                float r = _field.BoundaryRadiusMeters(am) + t * 0.5f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * (_field.BoundaryRadiusMeters(a0) + t * 0.5f);
                Vector3 p1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * (_field.BoundaryRadiusMeters(a1) + t * 0.5f);
                Vector3 mid = (p0 + p1) * 0.5f; Vector3 dir = p1 - p0;
                var w = new GameObject("Wall").AddComponent<BoxCollider>();
                w.transform.SetParent(root, false);
                w.transform.localPosition = new Vector3(mid.x, h * 0.5f, mid.z);
                w.transform.localRotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                w.size = new Vector3(t, h, dir.magnitude * 1.15f);
            }
        }

        // ---------- Suelo ----------
        public Vector3 GroundAt(Vector2 xz) => new Vector3(xz.x, _field.HeightAt(xz.x, xz.y), xz.y);

        float Slope(Vector2 xz) => _field.SlopeDegrees(xz.x, xz.y);

        float RoadDistance(Vector2 xz) => _field.Road != null ? _field.Road.DistanceTo(xz.x, xz.y) : 99f;

        // ---------- Arboles ----------
        /// <summary>Un conjunto de variantes de arbol listo para instanciar: cada una con capas de tronco y copa.</summary>
        sealed class TreeKit
        {
            public readonly List<TreeVariant> Variants = new List<TreeVariant>();
            public readonly List<InstancedVegetation.Layer> Trunks = new List<InstancedVegetation.Layer>();
            public readonly List<InstancedVegetation.Layer[]> Crowns = new List<InstancedVegetation.Layer[]>();
            /// <summary>Modelos reales: cada variante lleva todas sus capas (tronco + hojas) y se instancian juntas.</summary>
            public readonly List<ArtKit> Art = new List<ArtKit>();
            public bool IsArt => Art.Count > 0;
        }

        const float TreeDist = 260f, LodDist = 85f, ShadowDist = 55f;

        InstancedVegetation.Layer TreeLayer(string name, Mesh mesh, Mesh lod, Material mat, float dist = TreeDist)
        {
            var l = _veg.AddLayer(name, mesh, mat, dist, true, true);
            l.LodMesh = lod; l.LodDistance = LodDist; l.ShadowDistance = ShadowDist;
            return l;
        }

        /// <summary>Agrega una familia de arboles: tronco + (opcional) copas con varios materiales.</summary>
        void AddFamily(TreeKit kit, string tag, int count, System.Func<int, float, TreeVariant> make, System.Func<int, TreeVariant> makeLod, Material trunkMat, Material[] crownMats)
        {
            for (int i = 0; i < count; i++)
            {
                var full = make(i, 1f); var lod = makeLod(i);
                kit.Variants.Add(full);
                kit.Trunks.Add(TreeLayer(tag + "_trunk_" + i, full.Trunk, lod.Trunk, trunkMat));
                var crowns = new InstancedVegetation.Layer[crownMats == null ? 0 : crownMats.Length];
                for (int k = 0; k < crowns.Length; k++) crowns[k] = TreeLayer(tag + "_crown" + k + "_" + i, full.Foliage, lod.Foliage, crownMats[k]);
                kit.Crowns.Add(crowns);
            }
        }

        Texture2D SnowDusted(Texture2D src, float amount)
        {
            var copy = new Texture2D(src.width, src.height, TextureFormat.RGBA32, true) { name = src.name + "_snow", wrapMode = src.wrapMode };
            var px = src.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                float lum = (px[i].r + px[i].g + px[i].b) / 765f;
                float k = Mathf.Clamp01(amount * (0.7f + lum));
                px[i].r = (byte)Mathf.Lerp(px[i].r, 238f, k); px[i].g = (byte)Mathf.Lerp(px[i].g, 244f, k); px[i].b = (byte)Mathf.Lerp(px[i].b, 252f, k);
            }
            copy.SetPixels32(px); copy.Apply(true);
            return copy;
        }

        /// <summary>Arma las familias de arboles con modelos reales (si estan en el proyecto). Devuelve false para usar el respaldo procedural.</summary>
        bool BuildArtTrees(TreeKit forest, TreeKit broad)
        {
            if (!ArtLibrary.Exists("pine_wenedi")) return false;
            void Fam(TreeKit kit, string tag, string asset, Color tint, int weight)
            {
                var k = ArtScatter.AddKit(_veg, tag, asset, tint, TreeDist, true, LodDist, ShadowDist, 0.6f);
                if (k == null) return;
                for (int w = 0; w < weight; w++) kit.Art.Add(k);
            }
            switch (_bp.Trees)
            {
                case TreeStyle.SnowPine:
                    {
                        string snow = ArtLibrary.Exists("pine_snow") ? "pine_snow" : "pine_wenedi";
                        Fam(forest, "snowA", snow, new Color(1f, 1.02f, 1.05f), 2); Fam(forest, "snowB", snow, new Color(0.92f, 0.96f, 1f), 2);
                    }
                    Fam(broad, "snowDead", "deadtree", new Color(0.9f, 0.95f, 1.1f), 1); Fam(broad, "snowDead2", "deadpine", new Color(0.9f, 0.95f, 1.1f), 1);
                    break;
                case TreeStyle.SwampDead:
                    Fam(forest, "mireDead", "deadtree", new Color(0.7f, 0.75f, 0.65f), 3); Fam(forest, "mireDead2", "deadpine", new Color(0.75f, 0.8f, 0.7f), 2);
                    Fam(broad, "mireBeech", "beech", new Color(0.55f, 0.72f, 0.4f), 2); Fam(broad, "mireBeech2", "beech", new Color(0.7f, 0.78f, 0.38f), 1);
                    break;
                case TreeStyle.Cactus:
                    if (!ArtLibrary.Exists("saguaro1")) return false;
                    Fam(forest, "sag1", "saguaro1", new Color(1f, 1f, 0.95f), 2); Fam(forest, "sag2", "saguaro2", Color.white, 2);
                    Fam(forest, "sag3", "saguaro3", new Color(1f, 1f, 0.9f), 2); Fam(forest, "sag4", "saguaro4", Color.white, 2);
                    Fam(broad, "desDead", "deadtree", new Color(1.1f, 0.95f, 0.8f), 2);
                    break;   // los cactus siguen siendo procedurales hasta conseguir un modelo real
                default:
                    Fam(forest, "pineA", "pine_wenedi", new Color(0.95f, 1.0f, 0.95f), 2); Fam(forest, "pineB", "pine_wenedi", new Color(0.85f, 0.95f, 0.85f), 2); Fam(forest, "pineC", "pine_wenedi", new Color(1.0f, 1.0f, 0.85f), 1);
                    Fam(broad, "beechA", "beech", new Color(0.9f, 1f, 0.85f), 3); Fam(broad, "beechB", "beech", new Color(1.0f, 1.0f, 0.7f), 1); Fam(broad, "beechC", "beech", new Color(1.25f, 0.85f, 0.55f), 1);
                    break;
            }
            return forest.IsArt;
        }

        void ScatterTrees(Transform parent)
        {
            var root = new GameObject("Forest").transform;
            root.SetParent(parent, false);
            var forest = new TreeKit();     // conjunto A: coniferas / cactus / pinos nevados / arboles muertos
            var broad = new TreeKit();      // conjunto B: latifoliados (bosque) o sauces (pantano)

            bool art = BuildArtTrees(forest, broad);
            switch (art ? TreeStyle.ForestMix + 100 : _bp.Trees)
            {
                case TreeStyle.ForestMix + 100: break;
                case TreeStyle.Cactus:
                {
                    var cactusMat = MaterialUtil.Lit(new Color(0.30f, 0.44f, 0.22f), 0.22f);
                    var deadMat = ArtMaterials.Textured("bark_dead", new Color(1f, 0.95f, 0.9f), 0.05f);
                    AddFamily(forest, "cactus", 6, (i, d) => TreeFactory.Cactus(_seed + i * 13, 3.4f + i * 0.55f, d), i => TreeFactory.Cactus(_seed + i * 13, 3.4f + i * 0.55f, 0.5f), cactusMat, null);
                    AddFamily(broad, "dead", 4, (i, d) => TreeFactory.DeadTree(_seed + 80 + i * 17, 5.2f + i * 0.9f, d), i => TreeFactory.DeadTree(_seed + 80 + i * 17, 5.2f + i * 0.9f, 0.5f), deadMat, null);
                    break;
                }
                case TreeStyle.SwampDead:
                {
                    var deadMat = ArtMaterials.Textured("bark_dead", new Color(0.8f, 0.82f, 0.75f), 0.05f);
                    AddFamily(forest, "dead", 6, (i, d) => TreeFactory.DeadTree(_seed + i * 29, 6.5f + i * 0.9f, d), i => TreeFactory.DeadTree(_seed + i * 29, 6.5f + i * 0.9f, 0.5f), deadMat, null);
                    var leaf = FoliageTextures.LeafCluster(_seed + 3);
                    var willowMats = new[] { ArtMaterials.Foliage(leaf, new Color(0.55f, 0.72f, 0.40f), "swA"), ArtMaterials.Foliage(leaf, new Color(0.70f, 0.78f, 0.38f), "swB") };
                    AddFamily(broad, "willow", 3, (i, d) => TreeFactory.Broadleaf(_seed + 500 + i * 17, 7.5f + i * 0.9f, d), i => TreeFactory.Broadleaf(_seed + 500 + i * 17, 7.5f + i * 0.9f, 0.35f),
                        ArtMaterials.Textured("bark_dead", new Color(0.7f, 0.75f, 0.7f), 0.08f), willowMats);
                    break;
                }
                case TreeStyle.SnowPine:
                {
                    var needle = new[] { SnowDusted(FoliageTextures.Conifer(_seed + 1), 0.9f), SnowDusted(FoliageTextures.Conifer(_seed + 2), 0.75f) };
                    var mats = new[] { ArtMaterials.Foliage(needle[0], new Color(0.95f, 1f, 1f), "snA"), ArtMaterials.Foliage(needle[1], new Color(0.9f, 0.98f, 1f), "snB") };
                    AddFamily(forest, "snowpine", 5, (i, d) => TreeFactory.Conifer(_seed + i * 31, 10.5f + i * 1.0f, d), i => TreeFactory.Conifer(_seed + i * 31, 10.5f + i * 1.0f, 0.35f),
                        ArtMaterials.Textured("bark_pine", new Color(0.7f, 0.72f, 0.75f), 0.08f), mats);
                    var deadMat = ArtMaterials.Textured("bark_dead", new Color(0.85f, 0.88f, 0.95f), 0.06f);
                    AddFamily(broad, "dead", 3, (i, d) => TreeFactory.DeadTree(_seed + 90 + i * 19, 6f + i, d), i => TreeFactory.DeadTree(_seed + 90 + i * 19, 6f + i, 0.5f), deadMat, null);
                    break;
                }
                default:
                {
                    var needleTex = new[] { FoliageTextures.Conifer(_seed + 1), FoliageTextures.Conifer(_seed + 2) };
                    var leafTex = new[] { FoliageTextures.LeafCluster(_seed + 3), FoliageTextures.LeafCluster(_seed + 4) };
                    var conMats = new[] { ArtMaterials.Foliage(needleTex[0], new Color(0.82f, 0.95f, 0.8f), "cA"), ArtMaterials.Foliage(needleTex[1], new Color(0.95f, 1f, 0.8f), "cB") };
                    var broadMats = new[] {
                        ArtMaterials.Foliage(leafTex[0], new Color(0.9f, 1f, 0.8f), "bG"),
                        ArtMaterials.Foliage(leafTex[1], new Color(0.95f, 1f, 0.62f), "bY"),
                        ArtMaterials.Foliage(leafTex[0], new Color(1f, 0.62f, 0.32f), "bA") };
                    AddFamily(forest, "pine", 5, (i, d) => TreeFactory.Conifer(_seed + i * 31, 9.5f + i * 0.9f, d), i => TreeFactory.Conifer(_seed + i * 31, 9.5f + i * 0.9f, 0.35f),
                        ArtMaterials.Textured("bark_pine", new Color(0.85f, 0.8f, 0.75f), 0.08f), conMats);
                    AddFamily(broad, "broad", 3, (i, d) => TreeFactory.Broadleaf(_seed + 500 + i * 17, 7.5f + i * 0.9f, d), i => TreeFactory.Broadleaf(_seed + 500 + i * 17, 7.5f + i * 0.9f, 0.35f),
                        ArtMaterials.Textured("bark_broadleaf", new Color(0.8f, 0.78f, 0.72f), 0.08f), broadMats);
                    break;
                }
            }
            Debug.Log("[VEG] estilo de arboles=" + _bp.Trees + " variantes=" + forest.Variants.Count + "+" + broad.Variants.Count);

            // Reparto: cuanta proporcion va al conjunto A y como se eligen las capas de copa.
            double shareA;
            switch (_bp.Trees)
            {
                case TreeStyle.Cactus: shareA = 0.78; break;
                case TreeStyle.SwampDead: shareA = 0.78; break;
                case TreeStyle.SnowPine: shareA = 0.9; break;
                default: shareA = 0.68; break;
            }

            var grid = new Dictionary<Vector2Int, Vector2>();
            const float cell = 3.6f;
            var colliders = new GameObject("TreeColliders").transform;
            colliders.SetParent(root, false);
            bool forestLike = _bp.Trees != TreeStyle.Cactus;

            for (int attempt = 0; attempt < 16000 && _treePositions.Count < MaxTrees; attempt++)
            {
                var p = new Vector2(Rnd(-Size * 0.495f, Size * 0.495f), Rnd(-Size * 0.495f, Size * 0.495f));
                if (Vector2.Distance(p, _camp) < 24f) continue;
                if (Vector2.Distance(p, _ruins) < 12f) continue;
                if (Underwater(p)) continue;
                float edge = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) / (Size * 0.5f);
                if (RoadDistance(p) < 4.8f) continue;
                if (edge < 0.8f && Slope(p) > (forestLike ? 26f : 14f)) continue;
                if (!forestLike && edge > 0.86f) continue;     // el desierto remata en paredes de roca, no en arboles
                float clearing = _noise.Noise(p.x * 0.03f + _seed, p.y * 0.03f);
                if (edge < 0.85f && clearing > (forestLike ? 0.84f : 0.6f)) continue;
                float minDist = !forestLike ? 9f : (edge > 0.78f ? 2.7f : 3.5f);

                var cellKey = new Vector2Int(Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.y / cell));
                bool blocked = false;
                int rad = forestLike ? 1 : 3;
                for (int dx = -rad; dx <= rad && !blocked; dx++)
                    for (int dz = -rad; dz <= rad && !blocked; dz++)
                        if (grid.TryGetValue(new Vector2Int(cellKey.x + dx, cellKey.y + dz), out var other) && Vector2.Distance(other, p) < minDist)
                            blocked = true;
                if (blocked) continue;
                grid[cellKey] = p;
                _treePositions.Add(p);

                var g = GroundAt(p);
                float scale = Rnd(0.8f, 1.3f) * (edge > 0.85f ? Rnd(1.05f, 1.35f) : 1f) * _bp.TreeScale;
                var rot = Quaternion.Euler(0f, Rnd(0f, 360f), 0f);
                var m = Matrix4x4.TRS(g - Vector3.up * 0.15f, rot, Vector3.one * scale);

                bool useA = _rng.NextDouble() < shareA;
                var kit = useA ? forest : broad;
                float trunkR;
                if (kit.IsArt)
                {
                    var ak = kit.Art[_rng.Next(kit.Art.Count)];
                    ArtScatter.Place(_veg, ak, m);
                    trunkR = ak.TrunkRadius;
                }
                else
                {
                    int vi = _rng.Next(kit.Variants.Count);
                    trunkR = kit.Variants[vi].TrunkRadius;
                    _veg.Add(kit.Trunks[vi], m);
                    var crowns = kit.Crowns[vi];
                    if (crowns.Length > 0)
                    {
                        int ci;
                        double r = _rng.NextDouble();
                        if (crowns.Length == 3) ci = r < 0.78 ? 0 : (r < 0.94 ? 1 : 2);   // verde, amarillo, otono
                        else ci = r < 0.5 ? 0 : 1;
                        _veg.Add(crowns[ci], m);
                    }
                }

                var col = new GameObject("T").AddComponent<CapsuleCollider>();
                col.transform.SetParent(colliders, false);
                col.transform.position = g + Vector3.up * 1.6f;
                col.radius = Mathf.Max(0.3f, trunkR * scale * (_bp.Trees == TreeStyle.Cactus && useA && !forest.IsArt ? 1.0f : 1.2f));
                col.height = 3.2f;
                MarkForest(p, forestLike ? 2 : 1);
            }
            Debug.Log("[VEG] arboles=" + _treePositions.Count);
        }

        float Rnd(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        /// <summary>
        /// Marca la huella de un arbol en la mascara de bosque con un nucleo REDONDO y suave. Antes era un cuadrado de valor 1:
        /// cada arbol dejaba un parche cuadrado oscuro en el suelo y en el claro del campamento se veian bandas rectangulares.
        /// </summary>
        void MarkForest(Vector2 p, int radius)
        {
            int cx = Mathf.RoundToInt((p.x + Size * 0.5f) / Size * (MapRes - 1));
            int cy = Mathf.RoundToInt((p.y + Size * 0.5f) / Size * (MapRes - 1));
            int r = radius + 2;
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    if (x < 0 || y < 0 || x >= MapRes || y >= MapRes) continue;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float w = Mathf.Clamp01(1f - (d - 0.5f) / (radius + 1.6f));
                    w = w * w * (3f - 2f * w);
                    if (w > _forestMask[y, x]) _forestMask[y, x] = w;
                }
        }

        /// <summary>Suaviza la mascara (dos pasadas de promedio 3x3) para que los bordes del bosque no tengan escalones.</summary>
        void BlurForestMask()
        {
            var tmp = new float[MapRes, MapRes];
            for (int pass = 0; pass < 2; pass++)
            {
                for (int y = 0; y < MapRes; y++)
                    for (int x = 0; x < MapRes; x++)
                    {
                        float sum = 0f; int n = 0;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int xx = x + dx, yy = y + dy;
                                if (xx < 0 || yy < 0 || xx >= MapRes || yy >= MapRes) continue;
                                sum += _forestMask[yy, xx]; n++;
                            }
                        tmp[y, x] = sum / n;
                    }
                System.Array.Copy(tmp, _forestMask, tmp.Length);
            }
        }

        // ---------- Rocas ----------
        /// <summary>Rocas con modelos reales: bloques grandes con colision, conjuntos de rocas con musgo y piedras chicas instanciadas.</summary>
        bool ArtRocks(Transform parent)
        {
            if (!ArtLibrary.Exists("bigrock")) return false;
            var root = new GameObject("Rocks").transform;
            root.SetParent(parent, false);
            Color rockTint = _bp.Trees == TreeStyle.Cactus ? new Color(1.45f, 0.95f, 0.68f) : (_bp.Trees == TreeStyle.SnowPine ? new Color(1.25f, 1.3f, 1.4f) : new Color(1f, 1f, 0.95f));
            var big = ArtLibrary.Get(_bp.Trees == TreeStyle.Cactus && ArtLibrary.Exists("desertcliff") ? "desertcliff" : "bigrock", _bp.Trees == TreeStyle.Cactus ? (Color?)null : rockTint, 0.5f);
            var sets = new[] { ArtLibrary.Get("rock_moss_set_01", rockTint, 0.5f), ArtLibrary.Get("rock_moss_set_02", rockTint, 0.5f) };
            var stones = new[] { ArtScatter.AddKit(_veg, "stoneA", "rock_07", rockTint, 70f, true, 30f, 40f, 0.5f), ArtScatter.AddKit(_veg, "stoneB", "stone_01", rockTint, 70f, true, 30f, 40f, 0.5f), ArtScatter.AddKit(_veg, "stoneC", "rock_09", rockTint, 60f, false, 25f, 0f, 0.5f) };
            int nBig = Mathf.RoundToInt(_bp.RockCount * 0.3f), nSet = Mathf.RoundToInt(_bp.RockCount * 0.12f);
            bool Spot(float margin, out Vector2 p)
            {
                for (int tries = 0; tries < 30; tries++)
                {
                    bool cluster = _rng.NextDouble() < 0.35;
                    p = cluster ? _ruins + new Vector2(Rnd(-34f, 34f), Rnd(-34f, 34f)) : new Vector2(Rnd(-Size * 0.46f, Size * 0.46f), Rnd(-Size * 0.46f, Size * 0.46f));
                    if (Vector2.Distance(p, _camp) < 16f || RoadDistance(p) < margin || Underwater(p) || Vector2.Distance(p, _ruins) < 10f) continue;
                    return true;
                }
                p = default; return false;
            }
            int placed = 0;
            for (int i = 0; i < nBig * 3 && placed < nBig; i++)
            {
                if (!Spot(4f, out var p) || big == null) continue;
                float sc = Rnd(0.7f, 1.8f);
                ArtScatter.Spawn(big, root, GroundAt(p) - Vector3.up * (0.12f * sc), Quaternion.Euler(Rnd(-4f, 4f), Rnd(0f, 360f), Rnd(-4f, 4f)), sc);
                placed++;
            }
            placed = 0;
            for (int i = 0; i < nSet * 3 && placed < nSet; i++)
            {
                var set = sets[_rng.Next(sets.Length)];
                if (!Spot(5f, out var p) || set == null) continue;
                float sc = Rnd(0.8f, 1.25f);
                ArtScatter.Spawn(set, root, GroundAt(p) - Vector3.up * 0.1f, Quaternion.Euler(0f, Rnd(0f, 360f), 0f), sc);
                placed++;
            }
            // Piedras sueltas: miles de instancias baratas que rompen la monotonia del suelo.
            int nStone = Mathf.RoundToInt(900 * Mathf.Clamp(_bp.RockCount / 120f, 0.4f, 1.6f));
            for (int i = 0; i < nStone; i++)
            {
                var k = stones[_rng.Next(stones.Length)]; if (k == null) continue;
                var p = new Vector2(Rnd(-Size * 0.47f, Size * 0.47f), Rnd(-Size * 0.47f, Size * 0.47f));
                if (Vector2.Distance(p, _camp) < 12f || RoadDistance(p) < 1.2f || Underwater(p)) continue;
                float sc = Rnd(0.8f, 2.4f);
                ArtScatter.Place(_veg, k, Matrix4x4.TRS(GroundAt(p) - Vector3.up * 0.02f, Quaternion.Euler(Rnd(-8f, 8f), Rnd(0f, 360f), Rnd(-8f, 8f)), Vector3.one * sc));
            }
            return true;
        }

        void ScatterRocks(Transform parent)
        {
            if (ArtRocks(parent)) return;
            var root = new GameObject("Rocks").transform;
            root.SetParent(parent, false);
            var rockMat = ArtMaterials.Textured(_bp.RockTexture, new Color(0.9f, 0.9f, 0.85f), 0.2f);
            var variants = new Mesh[7];
            for (int i = 0; i < variants.Length; i++)
                variants[i] = MeshKit.Rock(_seed + 70 + i, 1f, new Vector3(Rnd(0.9f, 1.5f), Rnd(0.55f, 0.95f), Rnd(0.8f, 1.3f)));
            int placed = 0;
            for (int i = 0; i < 400 + _bp.RockCount * 3 && placed < _bp.RockCount; i++)
            {
                Vector2 p;
                bool cluster = _rng.NextDouble() < 0.35;
                if (cluster) p = _ruins + new Vector2(Rnd(-30f, 30f), Rnd(-30f, 30f));
                else p = new Vector2(Rnd(-Size * 0.46f, Size * 0.46f), Rnd(-Size * 0.46f, Size * 0.46f));
                if (Vector2.Distance(p, _camp) < 16f || RoadDistance(p) < 3f || Underwater(p)) continue;
                if (Vector2.Distance(p, _ruins) < 9f) continue;
                var g = GroundAt(p);
                float s = Rnd(0.45f, 2.0f) * _bp.RockScale * (_bp.Ridge > 0.4f && _rng.NextDouble() < 0.25 ? Rnd(1.6f, 2.8f) : 1f);
                var go = new GameObject("Rock");
                go.transform.SetParent(root, false);
                go.transform.position = g + Vector3.up * (s * 0.08f);
                go.transform.rotation = Quaternion.Euler(Rnd(-6f, 6f), Rnd(0f, 360f), Rnd(-6f, 6f));
                go.transform.localScale = Vector3.one * s;
                var mesh = variants[_rng.Next(variants.Length)];
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = rockMat;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                go.isStatic = true;
                placed++;
            }
        }

        // ---------- Ruinas ----------
        void BuildRuins(Transform parent, WorldData data)
        {
            var root = new GameObject("Ruins").transform;
            root.SetParent(parent, false);
            var stone = ArtMaterials.Textured(_bp.RuinTexture, C(_bp.RuinTint), 0.10f);
            var moss = _bp.IsDefault ? ArtMaterials.Textured("ruin_blocks", new Color(0.82f, 0.88f, 0.78f), 0.08f) : ArtMaterials.Textured(_bp.RuinTexture, C(_bp.RuinTint) * 0.75f, 0.08f);
            Color artTint = _bp.Trees == TreeStyle.Cactus ? new Color(1.3f, 1.05f, 0.8f) : (_bp.Trees == TreeStyle.SnowPine ? new Color(1.15f, 1.2f, 1.3f) : (_bp.Trees == TreeStyle.SwampDead ? new Color(0.75f, 0.9f, 0.7f) : Color.white));
            RuinsBuilder.Build(root, GroundAt(_ruins), GroundAt, stone, moss, _rng, _night, artTint);
        }

        static GameObject Block(Transform parent, string name, Material mat, Vector3 pos, Vector3 scale, float yaw)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            var mesh = MeshKit.Box(scale, 4.2f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<BoxCollider>().size = scale;
            go.isStatic = true;
            return go;
        }

        // ---------- Sitios enterrados ----------
        void PlaceSites(Transform parent, WorldData data, IReadOnlyList<IItemInfo> items)
        {
            var root = new GameObject("BuriedSites").transform;
            root.SetParent(parent, false);
            var placed = new List<Vector2>();

            // Hallazgos clave con ubicacion fija (diseño de nivel).
            var picks = new List<IItemInfo>();
            foreach (var i in items) if (i.Id != "golden_torc" && i.Id != "expedition_journal" && !i.Id.StartsWith(QuestManager.RelicPrefix, System.StringComparison.Ordinal)) picks.Add(i);
            if (_bp.IsDefault)
            {
                Add(root, data, placed, _ruins + new Vector2(0f, 0.5f), "golden_torc", "forest_site_torc", 1.1f, true);
                Add(root, data, placed, _ruins + new Vector2(-3.2f, -10.5f), "expedition_journal", "forest_site_journal", 0.7f, true);
            }
            else
            {
                // Cada ecosistema tiene dos hallazgos fijos en sus ruinas (el mas valioso, en el centro).
                Add(root, data, placed, _ruins + new Vector2(0f, 0.5f), LootTable.Pick(picks, _rng).Id, _bp.SitePrefix + "ruin_a", 1.1f, true);
                Add(root, data, placed, _ruins + new Vector2(-3.2f, -10.5f), LootTable.Pick(picks, _rng).Id, _bp.SitePrefix + "ruin_b", 0.7f, true);
            }

            // SiteSeed != 0: cada partida reparte los sitios de otra forma y la mayoria de las señales es chatarra.
            // SiteSeed == 0: la disposicion fija de siempre, para no mover sitios de guardados viejos.
            bool fresh = SiteSeed != 0;
            var srng = fresh ? new System.Random(unchecked(SiteSeed * 7919 + _bp.SeedOffset)) : _rng;
            float R(float a, float b) => a + (float)srng.NextDouble() * (b - a);
            var junk = fresh ? new List<IItemInfo>(JunkItems.Specs()) : null;
            int target = fresh ? 60 : 28, maxAttempts = fresh ? 2400 : 900;

            int n = 0;
            for (int attempt = 0; attempt < maxAttempts && n < target; attempt++)
            {
                bool nearRuins = srng.NextDouble() < 0.6;
                Vector2 p = nearRuins
                    ? _ruins + new Vector2(R(-34f, 34f), R(-34f, 34f))
                    : new Vector2(R(-Size * 0.42f, Size * 0.42f), R(-Size * 0.42f, Size * 0.42f));
                if (Vector2.Distance(p, _camp) < 30f || Slope(p) > 24f || RoadDistance(p) < 2.5f || Underwater(p)) continue;
                if (nearRuins && Mathf.Abs(p.x - _ruins.x) < 9f && Mathf.Abs(p.y - _ruins.y) < 9f) continue;
                if (TooClose(placed, p, 5f) || NearTree(p, 1.6f)) continue;
                IItemInfo info; float depth; int group = 1, frags = 1;
                if (fresh && _bp.IsDefault && TryContextualRoll(srng, p, picks, junk, n, out info, out depth, out group, out frags)) { }
                else
                {
                    info = fresh ? SiteLoot.Roll(srng, picks, junk) : LootTable.Pick(picks, srng);
                    bool isJunk = SiteLoot.IsJunk(info);
                    depth = isJunk ? 0.12f + R(0f, 0.2f) : 0.3f + (int)info.Rarity * 0.12f + R(0f, 0.15f);
                }
                bool hint = fresh ? srng.NextDouble() < 0.25 : srng.NextDouble() < 0.5;   // en partidas nuevas la pista no delata el valor
                Add(root, data, placed, p, info.Id, _bp.SitePrefix + n.ToString("00"), depth, hint, group, frags);
                n++;
            }
            if (_bp.IsDefault) PlaceRelics(root, data, placed, items, srng);   // las reliquias de la mision principal solo estan en el bosque
        }

        static DiscoveryTable _discTable;

        /// <summary>
        /// Partidas nuevas del bosque: lo que hay bajo cada señal sale de la tabla de descubrimientos segun el lugar (cerca de las ruinas,
        /// tipo de sitio, epoca, profundidad), no de un sorteo generico. Determinista por (SiteSeed, sitio). Devuelve false si no hay nada plausible.
        /// </summary>
        bool TryContextualRoll(System.Random srng, Vector2 p, List<IItemInfo> picks, List<IItemInfo> junk, int index, out IItemInfo info, out float depth, out int group, out int frags)
        {
            info = null; depth = 0f; group = 1; frags = 1;
            _discTable = _discTable ?? DiscoveryTables.ForestRuins();
            float d2 = Vector2.Distance(p, _ruins);
            bool zone = d2 < 22f;
            double k = srng.NextDouble();
            SiteKind kind; Era era;
            if (d2 < 40f && srng.NextDouble() < 0.40)
            {
                // visitantes recientes: cerca de las ruinas tambien hay restos modernos (la mayoria de las señales no es antigua)
                kind = k < 0.40 ? SiteKind.Campsite : k < 0.75 ? SiteKind.Road : SiteKind.Dump; era = srng.NextDouble() < 0.6 ? Era.Modern : Era.TwentiethCentury; zone = false;
            }
            else if (d2 < 40f) { kind = k < 0.30 ? SiteKind.Village : k < 0.50 ? SiteKind.Burial : k < 0.70 ? SiteKind.Workshop : k < 0.85 ? SiteKind.Road : SiteKind.Campsite; era = zone ? Era.Ancient : (srng.NextDouble() < 0.5 ? Era.Medieval : Era.Ancient); }
            else { kind = k < 0.35 ? SiteKind.Wilderness : k < 0.60 ? SiteKind.Campsite : k < 0.80 ? SiteKind.Dump : SiteKind.Road; era = kind == SiteKind.Wilderness ? Era.Prehistoric : (srng.NextDouble() < 0.6 ? Era.Modern : Era.TwentiethCentury); }
            float dep = 0.10f + Mathf.Pow((float)srng.NextDouble(), 1.6f) * 1.1f;
            var ctx = new DiscoveryContext { TerritoryId = "forest_ruins", Kind = kind, Era = era, DepthMeters = dep, ArchaeologicalZone = zone };
            for (int retry = 0; retry < 4; retry++)
            {
                var r = DiscoveryGenerator.Roll(ctx, _discTable, SiteSeed, _bp.SitePrefix + "d" + index + (retry == 0 ? "" : ":r" + retry));
                if (r == null) return false;
                string id = r.Entry.ItemId;
                if (id.StartsWith(QuestManager.RelicPrefix, System.StringComparison.Ordinal)) continue;     // las reliquias de la mision tienen sitios propios
                IItemInfo found = null;
                foreach (var i in picks) if (i.Id == id) { found = i; break; }
                if (found == null) foreach (var j in junk) if (j.Id == id) { found = j; break; }
                if (found == null) continue;
                info = found; depth = dep; group = r.Count; frags = r.Fragments; return true;
            }
            return false;
        }

        /// <summary>
        /// Las reliquias de la mision principal: un sitio por reliquia, repartidos al azar por todo el mapa (alturas del terreno
        /// reales), lejos del campamento, del camino y entre si, en suelo llano.
        /// </summary>
        void PlaceRelics(Transform root, WorldData data, List<Vector2> placed, IReadOnlyList<IItemInfo> items, System.Random rng)
        {
            var relicPositions = new List<Vector2>();
            int index = 0;
            foreach (var info in items)
            {
                if (!info.Id.StartsWith(QuestManager.RelicPrefix, System.StringComparison.Ordinal)) continue;
                for (int attempt = 0; attempt < 1500; attempt++)
                {
                    var p = new Vector2(-Size * 0.4f + (float)rng.NextDouble() * Size * 0.8f, -Size * 0.4f + (float)rng.NextDouble() * Size * 0.8f);
                    if (Vector2.Distance(p, _camp) < 55f || Vector2.Distance(p, _ruins) < 14f) continue;
                    if (Slope(p) > 20f || RoadDistance(p) < 3f) continue;
                    if (TooClose(relicPositions, p, 55f) || TooClose(placed, p, 6f) || NearTree(p, 1.8f)) continue;
                    Add(root, data, placed, p, info.Id, "relic_site_" + index.ToString("00"), 0.6f, false);
                    relicPositions.Add(p);
                    break;
                }
                index++;
            }
        }

        bool TooClose(List<Vector2> l, Vector2 p, float d) { foreach (var q in l) if (Vector2.Distance(q, p) < d) return true; return false; }
        bool NearTree(Vector2 p, float d) { foreach (var q in _treePositions) if (Vector2.Distance(q, p) < d) return true; return false; }

        void Add(Transform root, WorldData data, List<Vector2> placed, Vector2 xz, string itemId, string siteId, float depth, bool hint, int group = 1, int frags = 1)
        {
            var go = new GameObject(siteId);
            go.transform.SetParent(root, false);
            go.transform.position = GroundAt(xz);
            var site = go.AddComponent<BuriedSite>();
            float seconds = 2.8f + depth * 3.2f;
            site.Setup(siteId, ZoneId, itemId, depth, seconds);
            site.GroupCount = frags > 1 ? 1 : group; site.FragmentCount = frags;
            if (hint) site.ShowHint();
            data.Sites.Add(site);
            placed.Add(xz);
        }

        // ---------- Iluminacion ----------
        void BuildLighting(Transform parent, WorldData data)
        {
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional && l.transform.parent == null) l.gameObject.SetActive(false);

            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(parent, false);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.9f;
            data.Sun = sun;

            var moonGo = new GameObject("Moon");
            moonGo.transform.SetParent(parent, false);
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.shadows = LightShadows.None;
            data.Moon = moon;

            var shader = Shader.Find("Skybox/Procedural");
            if (shader != null) data.Skybox = new Material(shader) { name = "ProceduralSky" };
        }

        // ---------- Mapa ----------
        Texture2D BuildMapTexture(WorldData data)
        {
            var tex = new Texture2D(MapRes, MapRes, TextureFormat.RGBA32, false);
            var px = new Color[MapRes * MapRes];
            float cell = Size / (MapRes - 1);
            for (int y = 0; y < MapRes; y++)
            {
                for (int x = 0; x < MapRes; x++)
                {
                    float wx = -Size * 0.5f + x * cell, wz = -Size * 0.5f + y * cell;
                    float h = _field.HeightAt(wx, wz);
                    float shade = Mathf.Clamp01(0.55f + (_field.HeightAt(wx - cell, wz - cell) - h) * 0.10f);
                    float hn = Mathf.InverseLerp(3f, 24f, h);
                    Color c = Color.Lerp(C(_bp.MapLow), C(_bp.MapHigh), hn);
                    c = Color.Lerp(c, C(_bp.MapVegetation), Mathf.Clamp01(_forestMask[y, x]) * 0.65f);
                    if (_field.Road != null && _field.Road.DistanceTo(wx, wz) < 2.2f) c = new Color(0.78f, 0.66f, 0.45f);
                    float dr = Mathf.Sqrt((wx - _ruins.x) * (wx - _ruins.x) + (wz - _ruins.y) * (wz - _ruins.y));
                    if (dr < 13f) c = Color.Lerp(c, new Color(0.66f, 0.38f, 0.26f), 0.7f);
                    c = c * (0.6f + shade * 0.8f);
                    c.a = 1f;
                    // Afuera de la silueta del mundo (los cerros del borde) el mapa se apaga: se ve la forma irregular del terreno jugable
                    float ev = _field.EdgeValue(wx, wz);
                    if (ev > 0.97f) c = Color.Lerp(c, new Color(0.10f, 0.10f, 0.09f), Mathf.Clamp01((ev - 0.97f) / 0.06f));
                    px[y * MapRes + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false);
            return tex;
        }
    }
}
