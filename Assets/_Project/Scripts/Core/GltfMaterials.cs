using System.Collections.Generic;
using UnityEngine;

namespace HuesoOxido.Core
{
    /// <summary>
    /// Convierte los materiales que crea glTFast (Shader Graph "glTF-pbrMetallicRoughness") a URP/Lit estandar:
    /// color, metal/rugosidad por factor, normal, emision y vidrio transparente. Es mas barato y no depende del Shader Graph.
    /// </summary>
    public static class GltfMaterials
    {
        static readonly Dictionary<int, Material> Cache = new Dictionary<int, Material>();

        static Texture Tex(Material m, string prop) => m.HasProperty(prop) ? m.GetTexture(prop) : null;
        static float Num(Material m, string prop, float def) => m.HasProperty(prop) ? m.GetFloat(prop) : def;
        static Color Col(Material m, string prop, Color def) => m.HasProperty(prop) ? m.GetColor(prop) : def;

        public static void ConvertToLit(GameObject root, float smoothnessCap = 1f, bool normalMaps = true)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var src = r.sharedMaterials;
                var dst = new Material[src.Length];
                for (int i = 0; i < src.Length; i++) dst[i] = Convert(src[i], smoothnessCap, normalMaps);
                r.sharedMaterials = dst;
            }
        }

        /// <summary>
        /// Asigna las texturas de color extraidas del modelo (tools/art/extract_glb_textures.py -> Resources/Art/ModelTex/&lt;modelo&gt;/map.txt, lineas "material=archivo").
        /// Las texturas incrustadas en los .glb llegan como 4x4 (manchas de color) con el importador, asi que se usan estas copias. Llamar despues de <see cref="ConvertToLit"/>.
        /// </summary>
        public static void ApplyExternalTextures(GameObject root, string modelName)
        {
            var map = Resources.Load<TextAsset>("Art/ModelTex/" + modelName + "/map");
            if (map == null) return;
            var byMat = new Dictionary<string, Texture2D>();
            foreach (var line in map.text.Split('\n'))
            {
                int eq = line.LastIndexOf('=');
                if (eq <= 0) continue;
                var tex = Resources.Load<Texture2D>("Art/ModelTex/" + modelName + "/" + System.IO.Path.GetFileNameWithoutExtension(line.Substring(eq + 1).Trim()));
                if (tex != null) byMat[line.Substring(0, eq).Trim()] = tex;
            }
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || m.renderQueue >= 3000 || !m.HasProperty("_BaseMap")) continue;          // el vidrio no lleva textura
                    if (!byMat.TryGetValue(m.name.Replace("_Lit", ""), out var tex)) continue;
                    m.SetTexture("_BaseMap", tex);
                    if (m.HasProperty("_BaseColor") && m.GetColor("_BaseColor").maxColorComponent < 0.2f) m.SetColor("_BaseColor", Color.white);
                }
        }

        /// <summary>Color de la pintura de la carroceria (null = el del modelo).</summary>
        public static Color? PaintOverride = new Color(0.22f, 0.38f, 0.28f);

        static Material Convert(Material m, float smoothCap, bool normalMaps)
        {
            if (m == null) return null;
            bool specGloss = m.HasProperty("diffuseFactor") || (m.shader != null && m.shader.name.Contains("SpecularGlossiness"));   // formato antiguo "especular/brillo" (alces, osos de Sketchfab)
            if (!specGloss && !m.HasProperty("baseColorFactor")) return m;            // ya es un material normal
            if (Cache.TryGetValue(m.GetInstanceID(), out var cached) && cached != null) return cached;

            string n = (m.name ?? "").ToLowerInvariant();
            bool paint = (n.Contains("paint") && !n.Contains("black")) || n == "material";
            bool glass = Num(m, "transmissionFactor", 0f) > 0.5f || (n.Contains("glass") && !n.Contains("glasssolid")) || m.renderQueue >= 3000;

            var o = new Material(MaterialUtil.LitMaterialTemplate()) { name = m.name + "_Lit" };
            Color baseCol = Col(m, specGloss ? "diffuseFactor" : "baseColorFactor", Color.white);
            var baseTex = Tex(m, specGloss ? "diffuseTexture" : "baseColorTexture");
            // Algunos exportes dejan el color base en negro aunque haya textura: multiplicaria todo a negro. Con textura y factor casi negro se usa blanco.
            if (baseTex != null && baseCol.r + baseCol.g + baseCol.b < 0.06f) baseCol = new Color(1f, 1f, 1f, baseCol.a);
            float metal = Mathf.Clamp01(Num(m, "metallicFactor", 0f));
            float smooth = specGloss ? Mathf.Clamp01(Num(m, "glossinessFactor", 0.2f)) : Mathf.Clamp01(1f - Num(m, "roughnessFactor", 1f));
            if (specGloss) metal = 0f;
            if (Tex(m, "metallicRoughnessTexture") != null) { metal = Mathf.Min(metal, 0.85f); smooth = Mathf.Max(smooth, 0.4f); }
            // Correccion por tipo de material (los exportes de autos suelen traer metal/brillo exagerados para un visor, no para un bosque).
            if (n.Contains("tire") || n.Contains("rubber") || n.Contains("plastic") || n.Contains("cuero") || n.Contains("leather") || n.Contains("carpet")
                || n.Contains("seatbelt") || n.Contains("costuras") || n.Contains("speaker") || n.Contains("interior") || n.Contains("wood") || n == "material_30")
            { metal = 0f; smooth = Mathf.Min(smooth, n.Contains("plastic") ? 0.55f : 0.42f); }
            else if (paint)
            {
                metal = Mathf.Min(metal, 0.3f); smooth = Mathf.Min(smooth, 0.6f);
                // Pintura de expedicion: verde bosque apagado y gastado; el rojo de fabrica parecia de juguete en el bosque.
                if (PaintOverride.HasValue && baseTex == null) baseCol = PaintOverride.Value;
            }
            else if (n.Contains("carbon")) { metal = 0.1f; smooth = Mathf.Min(smooth, 0.5f); }
            else if (n.Contains("chrome") || n.Contains("alum")) { metal = Mathf.Max(metal, 0.9f); smooth = Mathf.Clamp(smooth, 0.55f, 0.85f); }
            else if (n.Contains("brushed") || n.Contains("lights") || n == "base" || n == "yell") { metal = Mathf.Max(metal, 0.6f); smooth = Mathf.Min(smooth, 0.65f); }
            smooth = Mathf.Min(smooth, smoothCap);
            // Cueros, plasticos y alfombra del interior vienen casi negros (0,01): con la luz del juego se pierde todo el detalle. Se levantan a gris oscuro.
            if (baseTex == null && (n.Contains("cuero") || n.Contains("plastic") || n.Contains("rubber") || n.Contains("speaker") || n.Contains("carpet") || n == "material_30" || n == "base"))
            {
                float lum = baseCol.r * 0.3f + baseCol.g * 0.59f + baseCol.b * 0.11f;
                if (lum < 0.09f) baseCol = Color.Lerp(baseCol, new Color(0.17f, 0.15f, 0.13f, baseCol.a), 0.85f);
            }

            if (o.HasProperty("_BaseColor")) o.SetColor("_BaseColor", baseCol);
            if (o.HasProperty("_Color")) o.SetColor("_Color", baseCol);
            if (baseTex != null) { if (o.HasProperty("_BaseMap")) o.SetTexture("_BaseMap", baseTex); if (o.HasProperty("_MainTex")) o.SetTexture("_MainTex", baseTex); }
            if (o.HasProperty("_Metallic")) o.SetFloat("_Metallic", metal);
            if (o.HasProperty("_Smoothness")) o.SetFloat("_Smoothness", smooth);

            var nor = Tex(m, "normalTexture");
            if (normalMaps && nor != null && !paint && o.HasProperty("_BumpMap"))
            {
                o.SetTexture("_BumpMap", nor);
                o.EnableKeyword("_NORMALMAP");
            }

            // Emision (luces del auto, tablero): solo si hay un color propio o una textura emisiva.
            Color em = Col(m, "emissiveFactor", Color.black);
            bool emissive = Tex(m, "emissiveTexture") == null ? (em.r + em.g + em.b) > 0.05f && !(em.r > 0.95f && em.g > 0.95f && em.b > 0.95f) : false;
            if (emissive && o.HasProperty("_EmissionColor"))
            {
                o.EnableKeyword("_EMISSION");
                o.SetColor("_EmissionColor", em * 2.2f);
                o.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            if (glass)
            {
                SetTransparent(o);
                var tint = new Color(0.08f, 0.1f, 0.12f, Mathf.Clamp(baseCol.a, 0.18f, 0.35f));
                if (o.HasProperty("_BaseColor")) o.SetColor("_BaseColor", tint);
                if (o.HasProperty("_Smoothness")) o.SetFloat("_Smoothness", 0.97f);
                if (o.HasProperty("_Metallic")) o.SetFloat("_Metallic", 0f);
            }
            Cache[m.GetInstanceID()] = o;
            return o;
        }

        /// <summary>Vidrio y demas superficies transparentes de los modelos (mezcla por alfa, sin escribir profundidad).</summary>
        public static void MakeTransparent(Material m) => SetTransparent(m);

        static void SetTransparent(Material m)
        {
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", 5f);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", 10f);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
        }
    }
}
