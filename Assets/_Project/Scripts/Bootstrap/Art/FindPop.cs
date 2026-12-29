using UnityEngine;

namespace HuesoOxido.Core
{
    /// <summary>
    /// El hallazgo sale del pozo con fisica real: sale despedido hacia arriba, gira, cae, rebota contra el suelo (colision de la malla del terreno)
    /// y queda tirado mientras el personaje lo recoge; despues vuela a su mano y se achica. Usa el modelo 3D real de la pieza.
    /// </summary>
    public sealed class FindPop : MonoBehaviour
    {
        Rigidbody _rb; Transform _hand; float _t, _hold; bool _flying; Vector3 _flyFrom; Vector3 _scale0;
        AudioClip _clink1, _clink2; float _lastClink;

        /// <summary>Devuelve false si la pieza no tiene modelo (quien llama usa entonces el efecto de siempre).</summary>
        public static bool Spawn(string itemId, Vector3 groundPos, Transform hand, float holdSeconds)
        {
            if (!ItemModels.Has(itemId)) return false;
            var root = new GameObject("FindPop_" + itemId);
            root.transform.position = groundPos + Vector3.up * 0.12f;
            var model = ItemModels.Build(itemId, root.transform, out var size);
            if (model == null) { Destroy(root); return false; }
            model.transform.localPosition = new Vector3(0f, -size.y * 0.5f, 0f);       // el cuerpo rigido gira alrededor del centro de la pieza

            float radius = Mathf.Clamp(Mathf.Max(size.x, size.z) * 0.5f, 0.04f, 0.2f);
            var col = root.AddComponent<SphereCollider>(); col.radius = Mathf.Max(radius * 0.7f, size.y * 0.5f);
#if UNITY_6000_0_OR_NEWER
            col.sharedMaterial = new PhysicsMaterial("Hallazgo") { bounciness = 0.38f, dynamicFriction = 0.7f, staticFriction = 0.8f,
                                                                    bounceCombine = PhysicsMaterialCombine.Maximum, frictionCombine = PhysicsMaterialCombine.Average };
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 0.25f; rb.linearDamping = 0.05f; rb.angularDamping = 0.6f;
#else
            col.sharedMaterial = new PhysicMaterial("Hallazgo") { bounciness = 0.38f, dynamicFriction = 0.7f, staticFriction = 0.8f,
                                                                   bounceCombine = PhysicMaterialCombine.Maximum, frictionCombine = PhysicMaterialCombine.Average };
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 0.25f; rb.drag = 0.05f; rb.angularDrag = 0.6f;
#endif
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var pop = root.AddComponent<FindPop>();
            pop._rb = rb; pop._hand = hand; pop._hold = Mathf.Max(0.8f, holdSeconds); pop._scale0 = root.transform.localScale;
            pop._clink1 = Resources.Load<AudioClip>("Audio/Sfx/Clink1"); pop._clink2 = Resources.Load<AudioClip>("Audio/Sfx/Clink2");

            var side = Random.insideUnitCircle * 0.9f;
            var launch = new Vector3(side.x, Random.Range(3.4f, 4.4f), side.y);
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = launch;
#else
            rb.velocity = launch;
#endif
            rb.angularVelocity = Random.onUnitSphere * Random.Range(6f, 14f);
            return true;
        }

        void OnCollisionEnter(Collision c)
        {
            float v = c.relativeVelocity.magnitude;
            if (v < 0.8f || Time.time - _lastClink < 0.08f) return;
            _lastClink = Time.time;
            var clip = Random.value < 0.5f ? _clink1 : _clink2;
            if (clip != null) AudioSource.PlayClipAtPoint(clip, transform.position, Mathf.Clamp01(v / 6f) * 0.7f);
        }

        void Update()
        {
            _t += Time.deltaTime;
            if (!_flying && _t >= _hold) { _flying = true; _t = 0f; _flyFrom = transform.position; _rb.isKinematic = true; GetComponent<Collider>().enabled = false; }
            if (!_flying) return;
            float k = Mathf.Clamp01(_t / 0.35f);
            Vector3 to = _hand != null ? _hand.position + Vector3.up * 1.0f : _flyFrom + Vector3.up * 1.2f;
            transform.position = Vector3.Lerp(_flyFrom, to, k * k);
            transform.localScale = _scale0 * (1f - k);
            if (k >= 1f) Destroy(gameObject);
        }
    }
}
