using UnityEngine;
using UnityEngine.EventSystems;

namespace Mech
{
    /// <summary>
    /// The empty screen around the mech on the character page: dragging across it turns the mech, and the
    /// mouse wheel brings it closer or sends it back.
    /// </summary>
    public sealed class MechTurnDrag : MonoBehaviour, IDragHandler, IScrollHandler
    {
        public MechShowcase showcase;
        [Tooltip("How far the mech turns for each pixel the pointer is dragged across.")]
        public float degreesPerPixel = 0.52f;

        public void OnDrag(PointerEventData eventData)
        {
            if (showcase != null) showcase.Turn(-eventData.delta.x * degreesPerPixel);
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (showcase != null) showcase.Zoom(eventData.scrollDelta.y);
        }
    }
}
