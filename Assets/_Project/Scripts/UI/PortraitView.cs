using UnityEngine;
using UnityEngine.UI;
using HuesoOxido.Core;

namespace HuesoOxido.UI
{
    /// <summary>
    /// Muestra al personaje (el mismo modelo real del juego, con su animacion de reposo) dentro de la interfaz.
    /// Un escenario aparte lejos del mundo con su camara y sus luces dibuja en una textura; la pantalla la muestra con un RawImage.
    /// </summary>
    public sealed class PortraitView : MonoBehaviour
    {
        const float StageY = 4000f;
        GameObject _stage;
        UnityEngine.Camera _cam;
        RenderTexture _rt;
        Animator _anim;
        GameObject _humanModel;
        AnimationClip _idle;
        float _t;
        public RawImage Image { get; private set; }

        public static PortraitView Create(Transform parent, int width = 480, int height = 720)
        {
            var go = UiFactory.Rect("Portrait", parent).gameObject;
            var v = go.AddComponent<PortraitView>();
            v.Image = go.AddComponent<RawImage>();
            v.Image.raycastTarget = false;
            v.Build(width, height);
            return v;
        }

        void Build(int w, int h)
        {
            _rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "PortraitRT" };
            Image.texture = _rt;

            _stage = new GameObject("PortraitStage");
            _stage.transform.position = new Vector3(0f, StageY, 0f);

            // Persona normal (Quaternius, CC0) con su animacion de reposo; si falta, el modelo anterior
            var human = Resources.Load<GameObject>("Art/Models/Human/Human");
            if (human != null)
            {
                var hm = Instantiate(human, _stage.transform);
                hm.transform.localPosition = Vector3.zero;
                hm.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
                foreach (var r in hm.GetComponentsInChildren<Renderer>()) { foreach (var m in r.sharedMaterials) if (m != null && m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f); }
                // Se escala a 1,8 m de alto y se apoya en el piso, sea cual sea la unidad del archivo
                var rs = hm.GetComponentsInChildren<Renderer>(); var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
                if (bb.size.y > 1e-4f) { float k = 1.8f / bb.size.y; hm.transform.localScale *= k; }
                bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
                hm.transform.position += new Vector3(_stage.transform.position.x - bb.center.x, _stage.transform.position.y - bb.min.y, _stage.transform.position.z - bb.center.z);
                _humanModel = hm;
                foreach (var c in Resources.LoadAll<AnimationClip>("Art/Models/Human/Human")) if (c.name.Contains("Idle")) _idle = c;
                var a = hm.GetComponentInChildren<Animator>(); if (a != null) a.enabled = false;
                if (_idle != null) _idle.SampleAnimation(hm, 0f);
            }
            var prefab = human == null ? Resources.Load<GameObject>("Art/Models/Soldier") : null;
            if (prefab != null)
            {
                var model = Instantiate(prefab, _stage.transform);
                GltfMaterials.ConvertToLit(model, 0.25f);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.Euler(0f, 158f, 0f);      // de frente, un poco girado
                _anim = model.GetComponentInChildren<Animator>();
                if (_anim != null)
                {
                    _anim.applyRootMotion = false;
                    _anim.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("Art/Animation/PlayerController");
                    _anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    _anim.Rebind(); _anim.Update(0.05f); _anim.Update(0.6f);
                }
            }

            var camGo = new GameObject("PortraitCamera");
            camGo.transform.SetParent(_stage.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0.95f, 5.4f);
            camGo.transform.localRotation = Quaternion.Euler(4f, 180f, 0f);
            _cam = camGo.AddComponent<UnityEngine.Camera>();
            _cam.targetTexture = _rt;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _cam.fieldOfView = 28f; _cam.nearClipPlane = 0.3f; _cam.farClipPlane = 14f;
            _cam.allowHDR = false; _cam.enabled = false;

            AddLight(new Vector3(-1.8f, 2.6f, 3.0f), new Color(1f, 0.93f, 0.8f), 60f);
            AddLight(new Vector3(2.2f, 1.2f, 2.4f), new Color(0.9f, 0.8f, 0.65f), 30f);
            AddLight(new Vector3(0f, 1.5f, -2.5f), new Color(1f, 0.85f, 0.6f), 25f);
            _stage.SetActive(false);
        }

        void Update()
        {
            if (_humanModel == null || _idle == null || !_stage.activeSelf) return;
            _t += Time.unscaledDeltaTime;                                 // la pantalla pausa el juego: el reposo corre con tiempo real
            _idle.SampleAnimation(_humanModel, _t % Mathf.Max(0.1f, _idle.length));
        }

        void AddLight(Vector3 local, Color c, float intensity)
        {
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(_stage.transform, false); l.transform.localPosition = local;
            l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = 14f; l.shadows = LightShadows.None;
        }

        /// <summary>Enciende o apaga el escenario (solo se dibuja con la pantalla abierta).</summary>
        public void SetActive(bool on)
        {
            if (_stage != null) _stage.SetActive(on);
            if (_cam != null) _cam.enabled = on;
            if (on && _anim != null) _anim.Update(0.4f);
            if (on && _humanModel != null && _idle != null) _idle.SampleAnimation(_humanModel, 0.3f);
        }

        /// <summary>Dibuja un cuadro ahora (para las herramientas de comprobacion en modo edicion, sin bucle de juego).</summary>
        public void RenderNow() { if (_cam != null) { bool was = _cam.enabled; _cam.enabled = true; _cam.Render(); _cam.enabled = was; } }

        void OnDestroy() { if (_stage != null) Destroy(_stage); if (_rt != null) _rt.Release(); }
    }
}
