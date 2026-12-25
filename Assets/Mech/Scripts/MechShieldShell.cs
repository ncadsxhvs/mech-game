using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Shows a shimmering shell of light round a unit for as long as it has a shield, see
    /// <see cref="Damageable.Shield"/>.
    /// </summary>
    public sealed class MechShieldShell : MonoBehaviour
    {
        [Tooltip("The unit whose shield this shows.")]
        public Damageable unit;
        [Tooltip("The shell, lit while the unit has a shield.")]
        public GameObject shell;

        void Awake()
        {
            if (unit == null) unit = GetComponentInParent<Damageable>();
            if (shell != null) shell.SetActive(false);
        }

        void Update()
        {
            if (shell == null || unit == null) return;
            bool shielded = unit.Shield > 0f;
            if (shell.activeSelf != shielded) shell.SetActive(shielded);
        }
    }
}
