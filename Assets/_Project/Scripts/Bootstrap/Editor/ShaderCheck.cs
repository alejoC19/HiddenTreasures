using UnityEditor;
using UnityEngine;

namespace HuesoOxido.Core.EditorTools
{
    /// <summary>Comprobacion en lote: carga el material de agua y muestra los mensajes del compilador del shader. -executeMethod HuesoOxido.Core.EditorTools.ShaderCheck.RunBatch</summary>
    public static class ShaderCheck
    {
        public static void RunBatch()
        {
            foreach (var path in new[] { "Assets/_Project/Resources/Art/Water/WaterLake.mat", "Assets/_Project/Resources/Art/Water/WaterStream.mat" })
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) { Debug.Log("[SHADER] sin material " + path); continue; }
                var sh = mat.shader;
                Debug.Log("[SHADER] " + path + " shader=" + (sh != null ? sh.name : "null") + " soportado=" + (sh != null && sh.isSupported) + " mensajes=" + (sh != null ? ShaderUtil.GetShaderMessageCount(sh) : -1));
                if (sh != null)
                    foreach (var m in ShaderUtil.GetShaderMessages(sh)) Debug.Log("[SHADER] " + m.severity + ": " + m.message + " (" + m.file + ":" + m.line + ")");
            }
            EditorApplication.Exit(0);
        }
    }
}
