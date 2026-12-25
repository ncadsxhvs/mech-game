using System;

namespace Mech
{
    /// <summary>
    /// What the game was started with on the command line. A test setup starts copies of the game side by side
    /// this way, see <c>Tools/test-online-windows.ps1</c>: each in its own window and under its own pilot name.
    /// </summary>
    public static class MechCommandLine
    {
        /// <summary>The arguments read. Tests put their own in.</summary>
        public static string[] Args = Environment.GetCommandLineArgs();

        /// <summary>The value after a flag, such as the name after <c>-pilot</c>. Null when the flag is missing.</summary>
        public static string Value(string flag)
        {
            if (Args == null) return null;
            for (int i = 0; i < Args.Length - 1; i++)
                if (string.Equals(Args[i], flag, StringComparison.OrdinalIgnoreCase)) return Args[i + 1];
            return null;
        }

        public static bool Has(string flag)
        {
            if (Args == null) return false;
            foreach (string arg in Args)
                if (string.Equals(arg, flag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>
        /// The window was given a size or mode on the command line with Unity's own flags, which then win over
        /// the size kept in the settings.
        /// </summary>
        public static bool SetsTheWindow =>
            Has("-screen-width") || Has("-screen-height") || Has("-screen-fullscreen") || Has("-window-mode");
    }
}
