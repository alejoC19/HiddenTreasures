using UnityEngine;

namespace HuesoOxido.Core
{
    /// <summary>Marca un tronco caido del mundo como fuente de madera. El id sale de su posicion (estable para la misma semilla).</summary>
    public sealed class WoodLog : MonoBehaviour
    {
        public string Id;
        public static string IdFor(Vector3 p) => "log:" + Mathf.RoundToInt(p.x) + ":" + Mathf.RoundToInt(p.z);
    }
}
