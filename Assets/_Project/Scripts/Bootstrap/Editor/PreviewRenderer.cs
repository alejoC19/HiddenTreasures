using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using HuesoOxido.Player;
using HuesoOxido.Survival;
using HuesoOxido.Vehicle;

namespace HuesoOxido.Core.EditorTools
{
    /// <summary>
    /// Genera imagenes del mundo REAL del juego sin entrar en Play Mode: construye el mismo mundo con el mismo codigo
    /// (WorldBuilder, campamento, personaje, vehiculo, iluminacion y post-proceso) en modo edicion y lo renderiza.
    /// NO es gameplay: no hay simulacion, movimiento ni UI interactiva. Sirve para revisar composicion, luz y entorno.
    /// Menu: Hidden Treasures/Generar vistas previas  ·  Batch: -executeMethod HuesoOxido.Core.EditorTools.PreviewRenderer.RunBatch
    /// (variable HT_PREVIEW_DIR = carpeta de salida)
    /// </summary>
    public static class PreviewRenderer
    {
        const int W = 1600, H = 900;

        static readonly Vector3[] VehicleMounts =
        {
            new Vector3(-0.85f, 0.35f, 1.35f), new Vector3(0.85f, 0.35f, 1.35f),
            new Vector3(-0.85f, 0.35f, -1.35f), new Vector3(0.85f, 0.35f, -1.35f),
        };

        sealed class Stage
        {
            public WorldData World; public UnityEngine.Camera Cam; public DayNightCycle Day;
            public GameClock Clock; public WeatherModel Weather; public GameObject Player, Vehicle; public AtmosphereFx Atmo;
            public ReflectionBaker Refl; public PlaceholderCharacterAnimator Anim; public PlaceholderCharacter Char; public Transform Det;
        }

        [MenuItem("Hidden Treasures/Generar vistas previas")]
        static void RunFromMenu()
        {
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Previews");
            Generate(dir);
            EditorUtility.RevealInFinder(dir);
        }

        public static void RunBatch()
        {
            try
            {
                string dir = Environment.GetEnvironmentVariable("HT_PREVIEW_DIR") ?? Path.Combine(Directory.GetCurrentDirectory(), "Previews");
                Generate(dir);
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("[PREVIEW] fallo: " + e);
                EditorApplication.Exit(1);
            }
        }

        static void Generate(string dir)
        {
            Directory.CreateDirectory(dir);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var st = BuildStage();
            Debug.Log("[PREVIEW] mundo construido en " + sw.ElapsedMilliseconds + " ms (Mono del Editor, sin GPU)");
            File.WriteAllBytes(Path.Combine(dir, "00_mapa.png"), st.World.MapTexture.EncodeToPNG());

            UnityEditor.ShaderUtil.allowAsyncCompilation = false;   // sin esto los shaders nuevos salen magenta (se compilan en segundo plano)
            var camp = st.World.CampPosition; var ruins = st.World.RuinsCenter;
            // El primer cuadro tras construir en modo edicion sale sin luz ambiente calculada: se descarta.
            st.Cam.transform.position = camp + Vector3.up * 3f; st.Day.ApplyNow(); DynamicGI.UpdateEnvironment();
            Capture(st.Cam, Path.Combine(dir, "_warmup.png")); File.Delete(Path.Combine(dir, "_warmup.png"));
            string only = System.Environment.GetEnvironmentVariable("HT_PREVIEW_ONLY");
            bool onlyChar = only == "char", onlyForest = only == "forest", onlyVeh = only == "vehicle", onlyHome = only == "home", onlyMap = only == "homemap" || only == "fauna" || only == "dig" || only == "phys";
            if (onlyVeh)
            {
                var vt = st.Vehicle.transform;
                Shot(st, dir, "30_camioneta_frente", 17.3f, WeatherKind.Clear, vt.TransformPoint(new Vector3(-4.8f, 1.5f, 6.2f)), vt.position + Vector3.up * 0.9f, 48f);
                Shot(st, dir, "31_camioneta_lado", 17.3f, WeatherKind.Clear, vt.TransformPoint(new Vector3(-7.5f, 1.4f, 0.3f)), vt.position + Vector3.up * 0.9f, 42f);
                Shot(st, dir, "32_camioneta_atras", 17.0f, WeatherKind.Clear, vt.TransformPoint(new Vector3(4.5f, 1.8f, -7f)), vt.position + Vector3.up * 1.0f, 48f);
                Shot(st, dir, "34_cabina_conductor", 17.3f, WeatherKind.Clear, vt.TransformPoint(new Vector3(-0.38f, 1.32f, 0.05f)), vt.TransformPoint(new Vector3(-0.38f, 1.15f, 3f)), 75f);
                Shot(st, dir, "33_camioneta_ruedas", 17.3f, WeatherKind.Clear, vt.TransformPoint(new Vector3(-3.2f, 0.7f, 2.6f)), vt.TransformPoint(new Vector3(-1f, 0.45f, 1.6f)), 50f);
            }
            if (only == "water" || only == null)
            {
                var wf = st.World.Field; float wl = st.World.WaterLevel;
                if (!float.IsNegativeInfinity(wl))
                {
                    Vector3 best = Vector3.zero; float bd = float.MaxValue;
                    for (int zz = 0; zz < HeightField.Nodes; zz += 2) for (int xx = 0; xx < HeightField.Nodes; xx += 2)
                        if (wf.H[zz, xx] < wl - 0.3f) { var q = new Vector3(xx * HeightField.Step - HeightField.Half, wl, zz * HeightField.Step - HeightField.Half); float d = (q - camp).sqrMagnitude; if (d < bd) { bd = d; best = q; } }
                    if (bd < float.MaxValue)
                    {
                        Debug.Log("[PREVIEW] lago mas cercano a " + Mathf.Sqrt(bd).ToString("0") + " m del campamento");
                        Shot(st, dir, "50_lago_cerca", 15.5f, WeatherKind.Clear, best + new Vector3(9f, 4f, 9f), best, 60f);
                        Shot(st, dir, "51_lago_aereo", 15.5f, WeatherKind.Clear, best + new Vector3(0f, 60f, -50f), best, 60f);
                    }
                }
            }
            if ((only == "water" || only == null) && st.World.Field.River != null)
            {
                var rv = st.World.Field.River; int mid = rv.Count / 2; var rp = new Vector3(rv.X[mid], rv.WaterY[mid], rv.Z[mid]);
                for (int di = 0; di < rv.Count; di += 6)
                    Debug.Log("[RIO] i=" + di + " agua=" + rv.WaterY[di].ToString("0.00") + " terreno_centro=" + st.World.HeightAt(rv.X[di], rv.Z[di]).ToString("0.00") + " x=" + rv.X[di].ToString("0") + " z=" + rv.Z[di].ToString("0"));
                Shot(st, dir, "52_rio_cerca", 15.5f, WeatherKind.Clear, rp + new Vector3(7f, 3.5f, 7f), rp, 60f);
                Shot(st, dir, "53_rio_aereo", 15.5f, WeatherKind.Clear, rp + new Vector3(0f, 90f, -60f), rp, 60f);
            }
            if (only == "sites")
            {
                var counts = new System.Collections.Generic.SortedDictionary<string, int>(); float dmin = 9f, dmax = 0f; int junkN = 0;
                foreach (var site in st.World.Sites.Sites)
                {
                    counts.TryGetValue(site.ItemId, out var c); counts[site.ItemId] = c + 1; dmin = Mathf.Min(dmin, site.DepthMeters); dmax = Mathf.Max(dmax, site.DepthMeters);
                    if (site.ItemId.StartsWith("junk_")) junkN++;
                }
                Debug.Log("[SITES] total=" + st.World.Sites.Sites.Count + " chatarra=" + junkN + " prof=" + dmin.ToString("0.00") + ".." + dmax.ToString("0.00"));
                foreach (var kv in counts) Debug.Log("[SITES] " + kv.Key + " x" + kv.Value);
                return;
            }
            if (only == "phys")
            {
                Physics.simulationMode = SimulationMode.Script; Physics.SyncTransforms();
                var fx = new GameObject("WaterFx").AddComponent<WaterFx>(); fx.Initialize(st.World, null, null, null);
                Debug.Log("[PHYS] props=" + PhysicalProp.All.Count);
                var start = new System.Collections.Generic.List<Vector3>(); foreach (var pp in PhysicalProp.All) start.Add(pp.transform.position);
                for (int i = 0; i < 250; i++) Physics.Simulate(0.02f);
                int k = 0; foreach (var pp in PhysicalProp.All) { Debug.Log("[PHYS] reposo " + pp.name + " mov=" + (pp.transform.position - start[k]).magnitude.ToString("F2") + " vel=" + RbCompat.Velocity(pp.Body).magnitude.ToString("F3")); k++; }
                // empujon: una fuerza horizontal sobre el barril
                var barrel = PhysicalProp.All.Find(x => x.name.Contains("barrel"));
                if (barrel != null) { Vector3 b0 = barrel.transform.position; barrel.Body.AddForce(barrel.transform.forward * 22f * 6f, ForceMode.Impulse); for (int i = 0; i < 100; i++) Physics.Simulate(0.02f); Debug.Log("[PHYS] empujon barril avanzo=" + (barrel.transform.position - b0).magnitude.ToString("F2") + " m"); }
                // flotar: soltar un barril en el centro del rio
                var river = st.World.Field.River;
                if (river != null && barrel != null)
                {
                    int m = river.Count / 2; Vector3 c = new Vector3(river.X[m], river.WaterY[m] + 0.8f, river.Z[m]);
                    barrel.Body.position = c; barrel.transform.position = c; barrel.Body.rotation = Quaternion.identity;
                    barrel.Body.linearVelocity = Vector3.zero; Physics.SyncTransforms();
                    float minY = 999, maxY = -999;
                    for (int i = 0; i < 300; i++) { fx.PhysicsStep(); Physics.Simulate(0.02f); if (i > 150) { float y = barrel.Body.worldCenterOfMass.y; minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y); } }
                    Debug.Log("[PHYS] rio: superficie=" + river.WaterY[m].ToString("F2") + " profundidad=" + st.World.WaterDepthAt(river.X[m], river.Z[m]).ToString("F2") + " barril y=" + minY.ToString("F2") + ".." + maxY.ToString("F2"));
                }
                Debug.Log("[PHYS] wade(0.5)=" + WaterPhysics.WadeFactor(0.5f).ToString("F2"));
            }
            if (only == "dig")
            {
                var gm = new GameObject("Marks").AddComponent<GroundMarks>(); gm.Initialize(st.World, null, null);
                Vector3 c = st.World.CampPosition + new Vector3(7f, 0f, 7f); c.y = st.World.HeightAt(c.x, c.z);
                gm.PreviewDig(c, 0.45f);
                Shot(st, dir, "70_pozo_cavando", 11f, WeatherKind.Clear, c + new Vector3(1.3f, 1.35f, 1.6f), c + Vector3.up * 0.1f, 62f);
                UnityEngine.Random.InitState(7);
                string[] ids = { "bronze_axe", "medieval_key", "roman_denarius", "flint_arrowhead", "shark_tooth", "relic_ceramic_vessel", "ammonite", "expedition_journal" };
                for (int k = 0; k < ids.Length; k++) FindPop.Spawn(ids[k], c + new Vector3(Mathf.Cos(k * 0.785f), 0.1f * k, Mathf.Sin(k * 0.785f)) * 0.6f, null, 999f);
                Physics.simulationMode = SimulationMode.Script; Physics.SyncTransforms();
                for (int i = 0; i < 220; i++) Physics.Simulate(0.02f);
                Shot(st, dir, "71_hallazgos_en_el_suelo", 11f, WeatherKind.Clear, c + new Vector3(0.9f, 1.1f, 1.2f), c + Vector3.up * 0.05f, 62f);
                Shot(st, dir, "72_pozo_lejos", 11f, WeatherKind.Clear, c + new Vector3(3.2f, 1.7f, 3.6f), c + Vector3.up * 0.2f, 55f);
            }
            if (only == "fauna")
            {
                var wl = new GameObject("Wildlife").AddComponent<WildlifeSystem>();
                wl.Initialize(st.World, st.Cam.transform, null);
                var seen = new System.Collections.Generic.HashSet<string>(); int k = 0;
                foreach (var t in wl.Animals())
                {
                    if (!seen.Add(t.name)) continue;
                    var a = t.GetComponentInChildren<Animation>();
                    if (a != null) foreach (AnimationState s2 in a) { a.Play(s2.name); s2.time = Mathf.Min(0.4f, s2.length * 0.5f); a.Sample(); Debug.Log("[FAUNA] " + t.name + " clip=" + s2.name + " largo=" + s2.length.ToString("0.0")); break; }
                    if (t.name == "pajaro" || t.name == "paloma")       // las aves vuelan a 15-25 m: para la foto se bajan a la altura de los ojos
                    {
                        var cp = st.World.CampPosition + new Vector3(8f, 0f, 8f);
                        t.position = new Vector3(cp.x, st.World.HeightAt(cp.x, cp.z) + 1.8f, cp.z);
                    }
                    var sz = t.name == "oso" || t.name == "alce" ? 5.5f : 2.2f;
                    Shot(st, dir, "60_fauna_" + t.name, 15.5f, WeatherKind.Clear, t.position + new Vector3(sz, 1.3f, sz), t.position + Vector3.up * (t.name == "pajaro" || t.name == "paloma" ? 0f : 0.7f), 50f);
                    if (++k >= 6) break;
                }
            }
            if (only == "homemap")
            {
                Physics.SyncTransforms();
                var hp0 = camp + new Vector3(-10f, 0f, 3f);
                var sb = new System.Text.StringBuilder("[HOMEMAP] z (filas, 3.6 -> -3.6) x (columnas, -1.4 -> 1.4); # = bloqueado a la altura del cuerpo, . = libre; numero = altura del piso\n");
                for (float z = 3.6f; z >= -3.61f; z -= 0.2f)
                {
                    var row = new System.Text.StringBuilder();
                    for (float x = -1.4f; x <= 1.41f; x += 0.1f)
                    {
                        var wp = hp0 + new Vector3(x, 0f, z);
                        float fy = float.NaN;
                        if (Physics.Raycast(wp + Vector3.up * 2.3f, Vector3.down, out var hit, 4f)) fy = hit.point.y - hp0.y;
                        float baseY = float.IsNaN(fy) ? 0f : Mathf.Max(0f, fy);
                        bool blocked = Physics.CheckCapsule(wp + Vector3.up * (baseY + 0.45f), wp + Vector3.up * (baseY + 1.45f), 0.22f);
                        row.Append(blocked ? '#' : (float.IsNaN(fy) ? '?' : (fy > 0.15f ? 'h' : '.')));
                    }
                    sb.Append(z.ToString("0.0").PadLeft(5)).Append(' ').Append(row).Append('\n');
                }
                Debug.Log(sb.ToString());
                var cm = ArtLibrary.Get("home_caravan");
                for (int mi = 0; mi < cm.Materials.Length; mi++)
                {
                    var me = cm.Meshes[0][mi]; if (me == null) continue;
                    var bb = me.bounds;
                    Debug.Log("[HOMEMAP] malla " + cm.Materials[mi].name.Replace("home_caravan_", "") + " centro=" + bb.center.ToString("F2") + " tam=" + bb.size.ToString("F2"));
                }
                Physics.Raycast(hp0 + new Vector3(0f, 2.3f, 0f), Vector3.down, out var h2, 4f);
                Debug.Log("[HOMEMAP] piso en el centro y=" + (h2.point.y - hp0.y).ToString("0.00") + " terreno=" + (st.World.HeightAt(hp0.x, hp0.z) - hp0.y).ToString("0.00"));
            }
            if (onlyHome)
            {
                var hv = st.World.HomeRoot.GetComponent<HomeVisual>();
                for (int stage = 0; stage < 3; stage++)
                {
                    hv.Show(stage);
                    Shot(st, dir, "40_casa_etapa" + stage + "_frente", 17.3f, WeatherKind.Clear, camp + new Vector3(-1f, 1.8f, -3.5f), camp + new Vector3(-9f, 1.2f, 3f), 58f);
                    Shot(st, dir, "41_casa_etapa" + stage + "_lado", 17.3f, WeatherKind.Clear, camp + new Vector3(-14f, 2.2f, -4f), camp + new Vector3(-9f, 1.2f, 3f), 55f);
                }
                hv.Show(0);
                var hp = camp + new Vector3(-10f, 0f, 3f);
                Shot(st, dir, "44b_casilla_interior_puerta", 17.3f, WeatherKind.Clear, st.World.HomeEntry + Vector3.up * 1.6f, st.World.HomeEntry + new Vector3(0f, 1.3f, -3f), 80f);
                Shot(st, dir, "44c_casilla_interior_mesa", 17.3f, WeatherKind.Clear, st.World.HomeEntry + new Vector3(0.3f, 1.6f, -1.2f), st.World.HomeEntry + new Vector3(-0.9f, 1.0f, -1.5f), 75f);
                Shot(st, dir, "44_casilla_interior_n", 17.3f, WeatherKind.Clear, hp + new Vector3(0f, 1.5f, -2.8f), hp + new Vector3(0f, 1.2f, 3f), 80f);
                Shot(st, dir, "45_casilla_interior_s", 17.3f, WeatherKind.Clear, hp + new Vector3(0f, 1.5f, 2.8f), hp + new Vector3(0f, 1.2f, -3f), 80f);
                Shot(st, dir, "46_casilla_lado_este", 17.3f, WeatherKind.Clear, hp + new Vector3(5f, 1.6f, 0f), hp + new Vector3(0f, 1.2f, 0f), 60f);
                Shot(st, dir, "47_casilla_lado_oeste", 17.3f, WeatherKind.Clear, hp + new Vector3(-5f, 1.6f, 0f), hp + new Vector3(0f, 1.2f, 0f), 60f);
                Shot(st, dir, "42_mesa", 17.3f, WeatherKind.Clear, camp + new Vector3(-3.6f, 1.6f, 1f), camp + new Vector3(-6.2f, 0.8f, 3f), 55f);
                Shot(st, dir, "43_casa_noche", 22.0f, WeatherKind.Clear, camp + new Vector3(-2f, 1.8f, -3f), camp + new Vector3(-8f, 1.2f, 3f), 60f);
            }
            if (!onlyChar && !onlyForest && !onlyVeh && !onlyHome && !onlyMap && only != "biome")
            {
            Shot(st, dir, "01_campamento_hora_dorada", 17.2f, WeatherKind.Clear, camp + new Vector3(12f, 2.4f, -7f), camp + new Vector3(-1f, 1.6f, 6f), 62f);
            Shot(st, dir, "02_ruinas_hora_dorada", 17.4f, WeatherKind.Clear, ruins + new Vector3(7f, 2.6f, -21f), ruins + new Vector3(0f, 2.2f, 0f), 62f);
            Shot(st, dir, "03_ruinas_interior", 17.0f, WeatherKind.Clear, ruins + new Vector3(0f, 1.7f, -12f), ruins + new Vector3(0f, 1.8f, 8f), 70f);
            Shot(st, dir, "04_bosque_camino", 16.8f, WeatherKind.Clear, camp + new Vector3(42f, 2.2f, 30f), ruins + new Vector3(-6f, 3f, -20f), 66f);
            Shot(st, dir, "05_vista_aerea", 17.5f, WeatherKind.Clear, new Vector3(-150f, 95f, -150f), new Vector3(0f, 8f, 0f), 60f);
            Shot(st, dir, "06_vehiculo", 17.3f, WeatherKind.Clear, st.Vehicle.transform.position + new Vector3(-4.5f, 1.6f, -4.5f), st.Vehicle.transform.position + Vector3.up * 0.8f, 55f);
            Shot(st, dir, "07_niebla_manana", 7.0f, WeatherKind.Fog, camp + new Vector3(12f, 2.4f, -7f), camp + new Vector3(-1f, 1.6f, 6f), 62f);
            Shot(st, dir, "08_campamento_noche", 22.0f, WeatherKind.Clear, camp + new Vector3(9f, 2.2f, -6f), camp + new Vector3(0f, 1.2f, 0f), 62f);
            Shot(st, dir, "10_props_campamento", 17.4f, WeatherKind.Clear, camp + new Vector3(3f, 1.5f, 2.5f), camp + new Vector3(0.5f, 0.5f, 7f), 60f);
            Shot(st, dir, "11_fogata_cerca", 17.6f, WeatherKind.Clear, camp + new Vector3(2.2f, 1.3f, -4.4f), camp + new Vector3(0f, 0.3f, -1.5f), 55f);
            }
            if (only == "biome")
            {
                string t = st.World.Biome.Id;
                Shot(st, dir, t + "_01_campamento", 17.2f, WeatherKind.Clear, camp + new Vector3(12f, 2.4f, -7f), camp + new Vector3(-1f, 1.6f, 6f), 62f);
                Shot(st, dir, t + "_02_ruinas", 17.4f, WeatherKind.Clear, OnGround(st, ruins.x + 6f, ruins.z - 15f, 2.6f), ruins + new Vector3(0f, 2.2f, 0f), 62f);
                Shot(st, dir, t + "_03_camino", 11.0f, WeatherKind.Clear, OnGround(st, camp.x + 30f, camp.z + 20f, 1.8f), OnGround(st, ruins.x - 6f, ruins.z - 20f, 3f), 66f);
                Shot(st, dir, t + "_04_aerea", 15.0f, WeatherKind.Clear, new Vector3(-150f, 95f, -150f), new Vector3(0f, 8f, 0f), 60f);
                Shot(st, dir, t + "_05_suelo", 16.0f, WeatherKind.Clear, OnGround(st, -20f, 30f, 1.7f), OnGround(st, 10f, 60f, 2.5f), 70f);
                Shot(st, dir, t + "_06_niebla", 8.0f, WeatherKind.Fog, camp + new Vector3(36f, 1.8f, 24f), ruins + new Vector3(-6f, 3f, -20f), 66f);
                Shot(st, dir, t + "_08_ruinas_cenital", 15.0f, WeatherKind.Clear, ruins + new Vector3(0f, 45f, -22f), ruins, 55f);
                Shot(st, dir, t + "_09_surtidor", 16.5f, WeatherKind.Clear, camp + new Vector3(8f, 1.8f, -6f), camp + new Vector3(13f, 1.2f, -2f), 55f);
                Shot(st, dir, t + "_10_campamento_cenital", 15.0f, WeatherKind.Clear, camp + new Vector3(0f, 55f, -2f), camp, 60f);
                Shot(st, dir, t + "_07_noche", 22.0f, WeatherKind.Clear, camp + new Vector3(9f, 2.2f, -6f), camp + new Vector3(0f, 1.2f, 0f), 62f);
            }
            if (onlyForest || only == null || only == "")
            {
                // Bosque denso: a ras de suelo, dentro del follaje y con niebla profunda.
                var road = camp + new Vector3(42f, 0f, 30f);
                Shot(st, dir, "14_bosque_denso_camino", 17.0f, WeatherKind.Clear, camp + new Vector3(36f, 1.8f, 24f), ruins + new Vector3(-6f, 3f, -20f), 66f);
                Shot(st, dir, "15_bosque_interior", 16.6f, WeatherKind.Clear, OnGround(st, -20f, 30f, 1.7f), OnGround(st, 10f, 60f, 2.5f), 70f);
                Shot(st, dir, "16_vista_aerea_densa", 17.5f, WeatherKind.Clear, new Vector3(-150f, 95f, -150f), new Vector3(0f, 8f, 0f), 60f);
                Shot(st, dir, "17_bosque_niebla", 8.0f, WeatherKind.Fog, camp + new Vector3(36f, 1.8f, 24f), ruins + new Vector3(-6f, 3f, -20f), 66f);
                MenuCinematic.Pose(camp + new Vector3(0f, 0f, -1.5f), st.World.HeightAt, 12f, out var mp, out var ml);
                Shot(st, dir, "20_menu_cinematico_a", 17.0f, WeatherKind.Clear, mp, ml, 52f);
                MenuCinematic.Pose(camp + new Vector3(0f, 0f, -1.5f), st.World.HeightAt, 45f, out mp, out ml);
                Shot(st, dir, "21_menu_cinematico_b", 17.6f, WeatherKind.Clear, mp, ml, 52f);
                Shot(st, dir, "18_borde_del_mapa", 17.2f, WeatherKind.Clear, OnGround(st, 110f, 0f, 1.8f), OnGround(st, 160f, 0f, 6f), 66f);
            }
            if (!onlyForest && st.Char != null)
            {
                Vector3 pp = st.Player.transform.position;
                PoseCharacter(st, false);
                Shot(st, dir, "12_personaje_detector", 17.3f, WeatherKind.Clear, pp + st.Player.transform.TransformDirection(new Vector3(-2.3f, 1.4f, 3.0f)), pp + Vector3.up * 1.2f, 50f);
                Shot(st, dir, "12b_detector_frente", 17.3f, WeatherKind.Clear, pp + st.Player.transform.TransformDirection(new Vector3(0f, 1.5f, 4.0f)), pp + Vector3.up * 1.2f, 50f);
                Shot(st, dir, "12c_detector_lado", 17.3f, WeatherKind.Clear, pp + st.Player.transform.TransformDirection(new Vector3(4.0f, 1.5f, 0f)), pp + Vector3.up * 1.2f, 50f);
                PoseCharacter(st, true);
                Shot(st, dir, "13b_excavando_lado", 17.3f, WeatherKind.Clear, pp + st.Player.transform.TransformDirection(new Vector3(4.0f, 1.4f, 0.5f)), pp + Vector3.up * 1.0f, 50f);
                Shot(st, dir, "13_personaje_excavando", 17.3f, WeatherKind.Clear, pp + st.Player.transform.TransformDirection(new Vector3(-2.8f, 1.5f, 2.2f)), pp + Vector3.up * 1.0f, 50f);
            }
            if (only != "biome") Shot(st, dir, "09_lluvia_nublado", 14.0f, WeatherKind.Rain, ruins + new Vector3(7f, 2.6f, -21f), ruins + new Vector3(0f, 2.2f, 0f), 62f);
            Debug.Log("[PREVIEW] listo en " + dir);
        }

        static Stage BuildStage()
        {
            var st = new Stage();
            var items = DefaultItems.Specs().Cast<IItemInfo>().ToList();
            var root = new GameObject("World").transform;
            st.Clock = new GameClock(17f, 1);
            st.Weather = new WeatherModel(7);
            var bp = Biomes.ById(System.Environment.GetEnvironmentVariable("HT_BIOME"));
            var wb = new WorldBuilder(1337 + bp.SeedOffset, bp);
            var ss = System.Environment.GetEnvironmentVariable("HT_SITESEED"); if (!string.IsNullOrEmpty(ss)) wb.SiteSeed = int.Parse(ss);
            st.World = wb.Build(items, root, st.Clock);

            st.Player = new GameObject("Player");
            var ch = st.Player.AddComponent<PlaceholderCharacter>(); ch.Build();
            st.Player.transform.position = st.World.PlayerSpawn;
            st.Player.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
            if (ch.IsModel)
            {
                st.Anim = st.Player.AddComponent<PlaceholderCharacterAnimator>();
                st.Anim.Initialize(ch, null, null);
                st.Char = ch;
                // Detector real (construido por el propio componente) para verlo en la mano.
                var dv = new GameObject("DetectorPreview").AddComponent<HuesoOxido.Detection.DetectorVisual>();
                typeof(HuesoOxido.Detection.DetectorVisual).GetMethod("Build", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(dv, null);
                st.Det = (Transform)typeof(HuesoOxido.Detection.DetectorVisual).GetField("_root", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(dv);
            }
            else ch.RightArm.localRotation = Quaternion.Euler(-62f, 0f, 0f);
            if (System.Enum.TryParse(System.Environment.GetEnvironmentVariable("HT_TOOL"), true, out DigTool previewTool) && previewTool != DigTool.Hands)
            { ch.HeldTool = previewTool; ch.SetDigTool(previewTool); }

            st.Vehicle = new GameObject("Vehicle");
            st.Vehicle.transform.SetPositionAndRotation(new Vector3(st.World.VehicleSpawn.x, st.World.HeightAt(st.World.VehicleSpawn.x, st.World.VehicleSpawn.z) + 0.40f, st.World.VehicleSpawn.z), Quaternion.Euler(0f, 140f, 0f));
            PlaceholderVehicle.Build(st.Vehicle.transform, VehicleMounts);

            var camGo = new GameObject("PreviewCamera");
            st.Cam = camGo.AddComponent<UnityEngine.Camera>();
            st.Cam.nearClipPlane = 0.1f; st.Cam.farClipPlane = 700f; st.Cam.allowHDR = true;
            st.Cam.clearFlags = CameraClearFlags.Skybox;
            PostProcessSetup.Apply(st.Cam);
            DayNightCycle.GradeChanged -= PostProcessSetup.Grade; DayNightCycle.GradeChanged += PostProcessSetup.Grade;

            string hide = System.Environment.GetEnvironmentVariable("HT_HIDE");   // lista separada por ; de nombres de objetos a ocultar (diagnostico)
            if (!string.IsNullOrEmpty(hide))
                foreach (var name in hide.Split(';'))
                    foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
                        if (go.scene.IsValid() && go.name == name) go.SetActive(false);
            if (System.Environment.GetEnvironmentVariable("HT_NOSHADOWS") != null && st.World.Sun != null) st.World.Sun.shadows = LightShadows.None;
            st.Day = new GameObject("DayNight").AddComponent<DayNightCycle>();
            st.Day.Initialize(st.World.Sun, st.World.Moon, st.Clock, st.Weather, st.World.Skybox, st.Cam, st.World.Biome);
            st.Refl = new GameObject("Reflections").AddComponent<ReflectionBaker>();
            st.Refl.Initialize(st.Player.transform, st.Clock, st.Weather);
            st.Atmo = new GameObject("Atmosphere").AddComponent<AtmosphereFx>();
            st.Atmo.Initialize(st.Cam.transform, st.World.Sun, st.Clock, st.Weather, st.World.HeightAt);
            return st;
        }

        static readonly System.Collections.Generic.List<GameObject> BakedClones = new System.Collections.Generic.List<GameObject>();

        /// <summary>En modo edicion no corre el Player Loop y el skinning no se actualiza: se hornea la pose actual en mallas estaticas.</summary>
        static void BakeCharacter(Stage st)
        {
            foreach (var g in BakedClones) if (g != null) UnityEngine.Object.DestroyImmediate(g);
            BakedClones.Clear();
            foreach (var smr in st.Player.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.GetComponent<MeshFilter>() != null) continue;
                var baked = new Mesh();
                smr.BakeMesh(baked, false);
                var go = new GameObject("Baked_" + smr.name);
                go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                go.transform.localScale = smr.transform.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = baked;
                var mats = smr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) { mats[i] = new Material(mats[i]); mats[i].SetFloat("_Cull", 0f); }
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                Debug.Log("[PREVIEW] baked " + smr.name + " verts=" + baked.vertexCount + " bounds=" + baked.bounds.size.ToString("0.00") + " lossy=" + smr.transform.lossyScale.ToString("0.00"));
                smr.enabled = false;
                BakedClones.Add(go);
            }
        }

        static Vector3 cam0Pos(Stage st) => st.Cam.transform.position;

        static Vector3 OnGround(Stage st, float x, float z, float height) => new Vector3(x, st.World.HeightAt(x, z) + height, z);

        static void PoseCharacter(Stage st, bool digging)
        {
            st.Anim.PreviewPose(0f, 0.4f, digging ? PlayerAction.Digging : PlayerAction.Idle);
            BakeCharacter(st);
            var t = st.Player.transform;
            Vector3 dir = Quaternion.AngleAxis(24f, t.right) * t.forward;
            st.Det.gameObject.SetActive(!digging && !st.Char.HeldTool.HasValue);
            st.Det.SetParent(null, true);
            var tp = st.Player.transform;
            Debug.Log("[PREVIEW] mano(local jugador)=" + tp.InverseTransformPoint(st.Char.RightHand.position).ToString("0.00") + " hombro=" + tp.InverseTransformPoint(st.Char.ArmRBone.position).ToString("0.00") + " izq=" + tp.InverseTransformPoint(st.Char.ArmLBone.position).ToString("0.00") + " dir(local)=" + tp.InverseTransformDirection(dir).ToString("0.00") + " pala activa=" + st.Char.Shovel.gameObject.activeSelf + " escala mano=" + st.Char.RightHand.lossyScale.ToString("0.0000") + " escala soporte=" + st.Char.Shovel.lossyScale.ToString("0.0000") + " pos soporte=" + st.Char.Shovel.position.ToString("0.00"));
            st.Det.rotation = Quaternion.LookRotation(dir, Vector3.up);
            st.Det.position = st.Char.RightHand.position - dir * 0.04f;
        }

        static void Shot(Stage st, string dir, string name, float hour, WeatherKind weather, Vector3 pos, Vector3 look, float fov)
        {
            st.Clock.Set(hour, 1);
            st.Weather.Set(weather);
            st.Day.ApplyNow();
            DynamicGI.UpdateEnvironment();
            st.Cam.transform.position = pos;
            st.Cam.transform.LookAt(look);
            st.Cam.fieldOfView = fov;
            if (st.Refl != null) st.Refl.BakeAll(cam0Pos(st));
            st.Atmo.ApplyNow();
            st.Atmo.PrewarmForPreview(40f);
            { var ff = GameObject.Find("FireFx"); if (ff != null) CampfireFx.Prewarm(ff.transform, 4f); }
            st.Atmo.ApplyNow();
            string path = Path.Combine(dir, name + ".png");
            Capture(st.Cam, path);
            Debug.Log("[PREVIEW] " + name + "  hora=" + hour + " clima=" + weather);
        }

        internal static void Capture(UnityEngine.Camera cam, string path)
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = prevTarget;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }
    }
}
