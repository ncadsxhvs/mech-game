using UnityEngine;
using UnityEngine.InputSystem;

namespace Mech
{
    /// <summary>Lets the pilot leave the battle and go back to the lobby with the Backspace key.</summary>
    public sealed class MechLobbyReturn : MonoBehaviour
    {
        void Update()
        {
            if (Keyboard.current == null || !Keyboard.current.backspaceKey.wasPressedThisFrame) return;
            if (MechSession.CanLoadScene(MechSession.LobbyScene)) MechSession.LoadScene(MechSession.LobbyScene);
        }
    }
}
