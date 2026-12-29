using UnityEngine;

namespace HuesoOxido.Core
{
    /// <summary>
    /// Modelo 3D real de cada hallazgo (Resources/Art/World/item_&lt;id&gt;, buscados ya hechos: ver CREDITS_ASSETS.md). Medidas reales de la pieza
    /// (algo agrandadas para que se vea en pantalla). Devuelve null si ese hallazgo todavia no tiene modelo: quien llama usa su respaldo.
    /// </summary>
    public static class ItemModels
    {
        public static bool Has(string itemId) => !string.IsNullOrEmpty(itemId) && ArtLibrary.Exists("item_" + itemId);

        /// <summary>Crea el modelo con el pie en y=0 y centrado en XZ. <paramref name="size"/> = su caja (metros).</summary>
        public static GameObject Build(string itemId, Transform parent, out Vector3 size)
        {
            size = Vector3.zero;
            if (!Has(itemId)) return null;
            var model = ArtLibrary.Get("item_" + itemId, null, 0.55f);
            if (model == null || model.Meshes == null || model.Meshes.Length == 0) return null;
            size = model.Size;
            var root = new GameObject("Item_" + itemId);
            root.transform.SetParent(parent, false);
            for (int i = 0; i < model.Materials.Length; i++)
            {
                if (model.Meshes[0][i] == null) continue;
                var g = new GameObject("Part" + i);
                g.transform.SetParent(root.transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = model.Meshes[0][i];
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = model.Materials[i];
            }
            return root;
        }
    }
}
