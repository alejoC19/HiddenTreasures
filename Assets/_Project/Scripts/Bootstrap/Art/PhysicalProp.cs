using System.Collections.Generic;
using UnityEngine;

namespace HuesoOxido.Core
{
    /// <summary>
    /// Objeto suelto del campamento (barril, cajon, balde): tiene masa y colision de verdad, el jugador y la camioneta lo empujan, se cae,
    /// rueda, suena al golpear y flota en el agua. Reemplaza a la version quieta (decoracion) de los mismos modelos.
    /// </summary>
    public sealed class PhysicalProp : MonoBehaviour
    {
        public static readonly List<PhysicalProp> All = new List<PhysicalProp>();
        public Rigidbody Body { get; private set; }
        public float Height { get; private set; }
        /// <summary>Densidad relativa al agua: menos de 1 flota (madera vacia), mas de 1 se hunde.</summary>
        public float Density = 0.6f;
        AudioClip _knock; float _lastKnock;

        public static PhysicalProp Make(GameObject prop, float mass, float density, bool round)
        {
            if (prop == null) return null;
            foreach (var c in prop.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            var rends = prop.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) return null;
            var b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds);
            // El collider va en un hijo centrado en el cuerpo, asi el origen del modelo (el pie) no cambia.
            var col = new GameObject("PhysCollider"); col.transform.SetParent(prop.transform, false);
            col.transform.position = b.center; col.transform.rotation = prop.transform.rotation;
            var mat = Mat();
            if (round) { var cc = col.AddComponent<CapsuleCollider>(); cc.direction = 1; cc.radius = Mathf.Min(b.extents.x, b.extents.z) * 0.92f; cc.height = b.size.y; cc.sharedMaterial = mat; }
            else { var bc = col.AddComponent<BoxCollider>(); bc.size = new Vector3(b.size.x * 0.96f, b.size.y, b.size.z * 0.96f); bc.sharedMaterial = mat; }
            var rb = prop.AddComponent<Rigidbody>();
            rb.mass = mass; rb.centerOfMass = prop.transform.InverseTransformPoint(b.center) + Vector3.down * b.extents.y * 0.15f;
            RbCompat.SetDamping(rb, 0.15f, 0.5f);
            rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.sleepThreshold = 0.08f;
            var p = prop.AddComponent<PhysicalProp>(); p.Body = rb; p.Height = b.size.y; p.Density = density;
            p._knock = Resources.Load<AudioClip>("Audio/Sfx/Clink2");
            All.Add(p);
            return p;
        }

#if UNITY_6000_0_OR_NEWER
        static PhysicsMaterial Mat() => new PhysicsMaterial("Prop") { bounciness = 0.12f, dynamicFriction = 0.55f, staticFriction = 0.7f };
#else
        static PhysicMaterial Mat() => new PhysicMaterial("Prop") { bounciness = 0.12f, dynamicFriction = 0.55f, staticFriction = 0.7f };
#endif

        void OnDestroy() { All.Remove(this); }

        void OnCollisionEnter(Collision c)
        {
            float v = c.relativeVelocity.magnitude;
            if (v < 1.6f || Time.time - _lastKnock < 0.15f || _knock == null) return;
            _lastKnock = Time.time;
            AudioSource.PlayClipAtPoint(_knock, transform.position, Mathf.Clamp01(v / 8f) * 0.6f);
        }
    }
}
