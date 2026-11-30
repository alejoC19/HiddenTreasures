using UnityEngine;
using UnityEngine.EventSystems;

namespace HuesoOxido.UI
{
    /// <summary>Casilla de una cuadricula (mochila, baul): avisa de los clics (izquierdo o derecho) y de cuando el mouse pasa por encima.</summary>
    public sealed class SlotCell : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler
    {
        public System.Action<PointerEventData.InputButton> Clicked;
        public System.Action Entered;
        public void OnPointerClick(PointerEventData e) { Clicked?.Invoke(e.button); }
        public void OnPointerEnter(PointerEventData e) { Entered?.Invoke(); }
    }
}
