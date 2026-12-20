#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// In the Web player, keeps a refused mouse capture from being reported as a crash. See MechWeb.jslib.
    /// </summary>
    static class MechWebPointerLock
    {
        [DllImport("__Internal")]
        static extern void MechWeb_GuardPointerLock();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install() => MechWeb_GuardPointerLock();
    }
}
#endif
