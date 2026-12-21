using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Keeps something where the main camera is, without turning with it. The rain falls around whoever is
    /// watching, wherever on the map that is.
    /// </summary>
    public sealed class MechFollowView : MonoBehaviour
    {
        [Tooltip("Where this sits relative to the camera, in world axes.")]
        public Vector3 offset;

        Camera _view;

        void LateUpdate()
        {
            if (_view == null || !_view.isActiveAndEnabled) _view = Camera.main;
            if (_view != null) transform.position = _view.transform.position + offset;
        }
    }
}
