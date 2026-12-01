using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using HuesoOxido.Core;

namespace HuesoOxido.UI
{
    /// <summary>Cartel del tutorial arriba al centro: paso N de M, que hacer y F1 para saltarlo. Usa el mismo marco que el resto.</summary>
    public sealed class TutorialView : MonoBehaviour
    {
        TutorialModel _model;
        System.Func<int> _detectorKey;
        GameObject _root;
        Text _title, _hint, _skip;

        public void Initialize(Transform canvas, TutorialModel model, System.Func<int> detectorKey)
        {
            _model = model; _detectorKey = detectorKey;
            var panel = UiFactory.Panel(canvas, "Tutorial", UiFactory.DarkPanel);
            _root = panel.gameObject;
            UiFactory.Place(panel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(860f, 132f));
            _title = UiFactory.Label(panel.transform, "", 26, UiFactory.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiFactory.Region(_title.rectTransform, 0.03f, 0.64f, 0.7f, 0.95f);
            _skip = UiFactory.Label(panel.transform, "F1: saltar tutorial", 16, UiFactory.Muted, TextAnchor.MiddleRight);
            UiFactory.Region(_skip.rectTransform, 0.6f, 0.68f, 0.97f, 0.95f);
            _hint = UiFactory.Label(panel.transform, "", 24, UiFactory.TextColor, TextAnchor.UpperLeft);
            UiFactory.Region(_hint.rectTransform, 0.03f, 0.08f, 0.97f, 0.66f);
            _model.Changed += Refresh;
            Refresh();
        }

        void Refresh()
        {
            _root.SetActive(_model.Active);
            if (!_model.Active) return;
            _title.text = "TUTORIAL  " + _model.Number + " / " + TutorialModel.Total;
            _hint.text = TutorialModel.Hint(_model.Current, _detectorKey());
        }

        void Update()
        {
            if (_model.Active && Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame) _model.Skip();
        }
    }
}
