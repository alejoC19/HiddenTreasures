using UnityEngine;

namespace HuesoOxido.Core
{
    /// <summary>Nombres de la API de Rigidbody que cambiaron en Unity 6 (el proyecto compila en ambos).</summary>
    public static class RbCompat
    {
        public static Vector3 Velocity(Rigidbody rb)
        {
#if UNITY_6000_0_OR_NEWER
            return rb.linearVelocity;
#else
            return rb.velocity;
#endif
        }

        public static void SetDamping(Rigidbody rb, float linear, float angular)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearDamping = linear; rb.angularDamping = angular;
#else
            rb.drag = linear; rb.angularDrag = angular;
#endif
        }
    }
}
