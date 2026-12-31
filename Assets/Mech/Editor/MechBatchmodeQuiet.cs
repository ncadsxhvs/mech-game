using UnityEditor;
using UnityEngine;

namespace Mech.EditorTools
{
    /// <summary>
    /// Keeps the tutorial package that came with the project template out of batchmode runs. On every start
    /// it opens its Get Started scene and starts a tutorial a moment later; in a test run that moment can land
    /// as the tests enter play mode, and the run hangs. Marking its welcome as seen for the session stops it
    /// before it looks. The editor opened by hand is left as it was.
    /// </summary>
    [InitializeOnLoad]
    static class MechBatchmodeQuiet
    {
        /// <summary>The session key the tutorial package checks, TutorialModalWindow.k_WelcomeDialogSeen.</summary>
        const string TutorialWelcomeSeen = "TutorialFramework.WelcomeDialogSeen";

        static MechBatchmodeQuiet()
        {
            if (Application.isBatchMode) SessionState.SetBool(TutorialWelcomeSeen, true);
        }
    }
}
