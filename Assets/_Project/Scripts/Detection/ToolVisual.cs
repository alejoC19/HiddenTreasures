using System.Collections.Generic;
using UnityEngine;
using HuesoOxido.Core;

namespace HuesoOxido.Detection
{
    /// <summary>
    /// Herramienta de excavar en la mano en PRIMERA persona (en tercera la lleva el personaje, ver PlaceholderCharacter.HeldTool):
    /// cuelga de la camara, baja y a la derecha, y se balancea al excavar. Usa los modelos reales de pala, pico y minipala.
    /// </summary>
    public sealed class ToolVisual : MonoBehaviour
    {
        IViewState _view;
        IDigActivity _dig;
        System.Func<DigTool?> _shown;
        Transform _anchor;
        readonly Dictionary<DigTool, GameObject> _tools = new Dictionary<DigTool, GameObject>();
        DigTool? _current;
        bool _visible;

        public void Initialize(IViewState view, Transform cameraTransform, IDigActivity dig, System.Func<DigTool?> shown)
        {
            _view = view; _dig = dig; _shown = shown;
            _anchor = new GameObject("ToolAnchor_FP").transform;
            _anchor.SetParent(cameraTransform, false);
            _anchor.localPosition = new Vector3(0.25f, -0.14f, 0.50f);
            _anchor.localRotation = Quaternion.Euler(28f, -8f, 0f);
            foreach (DigTool t in System.Enum.GetValues(typeof(DigTool)))
            {
                var spec = HandToolSpecs.For(t);
                if (spec == null) continue;
                var model = ArtLibrary.Get(spec.Asset);
                if (model == null) continue;
                var rot = Quaternion.Euler(spec.Euler);
                var child = new GameObject(t.ToString()).transform;
                child.SetParent(_anchor, false);
                child.localRotation = rot;
                child.localPosition = -(rot * spec.Grip);
                for (int i = 0; i < model.Materials.Length; i++)
                {
                    if (model.Meshes[0][i] == null) continue;
                    var g = new GameObject("part" + i); g.transform.SetParent(child, false);
                    g.AddComponent<MeshFilter>().sharedMesh = model.Meshes[0][i];
                    var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = model.Materials[i];
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                child.gameObject.SetActive(false);
                _tools[t] = child.gameObject;
            }
            _anchor.gameObject.SetActive(false);
        }

        /// <summary>Solo para vistas previas en modo edicion: si es >= 0 reemplaza a Time.time en las animaciones.</summary>
        public float PreviewTime = -1f;
        float Now => PreviewTime >= 0f ? PreviewTime : Time.time;

        void LateUpdate() { Refresh(); }

        public void Refresh()
        {
            if (_anchor == null || _view == null) return;
            bool fp = _view.FirstPersonWeight > 0.5f;
            DigTool? tool = fp ? _shown() : null;
            bool show = tool.HasValue && _tools.ContainsKey(tool.Value);
            if (show != _visible) { _visible = show; _anchor.gameObject.SetActive(show); }
            if (!show) return;
            if (tool != _current)
            {
                _current = tool;
                foreach (var kv in _tools) kv.Value.SetActive(kv.Key == tool.Value);
            }

            if (_dig != null && _dig.IsDigging)
            {
                // Golpes: sube y baja con el ritmo de la excavacion (un golpe cada ~0,55 s).
                float stroke = 0.5f + 0.5f * Mathf.Sin(Now * (2f * Mathf.PI / 0.55f));
                _anchor.localRotation = Quaternion.Euler(Mathf.Lerp(14f, 62f, stroke), -8f, 0f);
                _anchor.localPosition = new Vector3(0.25f, -0.14f + Mathf.Lerp(0.04f, -0.05f, stroke), 0.50f + Mathf.Lerp(-0.02f, 0.12f, stroke));
            }
            else
            {
                float sway = Mathf.Sin(Now * 1.3f);
                _anchor.localRotation = Quaternion.Euler(28f + sway * 1.5f, -8f + sway * 2f, 0f);
                _anchor.localPosition = new Vector3(0.25f, -0.14f + sway * 0.006f, 0.50f);
            }
        }
    }
}
