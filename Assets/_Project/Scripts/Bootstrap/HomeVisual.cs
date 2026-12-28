using System.Collections.Generic;
using UnityEngine;

namespace HuesoOxido.Core
{
    /// <summary>Muestra el modelo de la casa que corresponde a su etapa (casilla, cabaña...) y oculta los demas.</summary>
    public sealed class HomeVisual : MonoBehaviour
    {
        readonly Dictionary<int, GameObject> _stages = new Dictionary<int, GameObject>();

        public void Add(int stage, GameObject model) { _stages[stage] = model; }
        /// <summary>Raiz del modelo de esa etapa, o null si el modelo no esta (el juego sigue sin el).</summary>
        public Transform StageRoot(int stage) => _stages.TryGetValue(stage, out var g) && g != null ? g.transform : null;

        public void Show(int stage)
        {
            int best = -1;
            foreach (var k in _stages.Keys) if (k <= stage && k > best) best = k;     // si falta el modelo de una etapa, queda el anterior
            foreach (var kv in _stages) kv.Value.SetActive(kv.Key == best);
        }
    }
}
