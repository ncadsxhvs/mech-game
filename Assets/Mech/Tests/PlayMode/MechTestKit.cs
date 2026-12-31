using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace Mech.Tests
{
    /// <summary>
    /// What nearly every fixture needs: a scene opened the way the game opens it, a wait for something to
    /// happen with a time limit, and the bots kept out of the way.
    /// </summary>
    public static class MechTestKit
    {
        /// <summary>Opens a scene from its asset path, replacing the one that is open.</summary>
        public static IEnumerator LoadScene(string path)
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync(System.IO.Path.GetFileNameWithoutExtension(path), LoadSceneMode.Single);
#endif
        }

        /// <summary>
        /// Waits until the condition holds, failing once <paramref name="timeout"/> seconds of game time have
        /// gone by without it.
        /// </summary>
        public static IEnumerator Until(Func<bool> condition, float timeout, string failure)
        {
            float deadline = Time.time + timeout;
            while (!condition())
            {
                if (Time.time > deadline) Assert.Fail(failure);
                yield return null;
            }
        }

        /// <summary>
        /// As <see cref="Until"/>, on the clock that runs on while the game is paused, for waits that cross a
        /// pause or a result screen. That clock is the one on the wall: the fixed frame length of the run does
        /// not speed it up, so keep these waits for what really needs them.
        /// </summary>
        public static IEnumerator UntilUnscaled(Func<bool> condition, float timeout, string failure)
        {
            float deadline = Time.unscaledTime + timeout;
            while (!condition())
            {
                if (Time.unscaledTime > deadline) Assert.Fail(failure);
                yield return null;
            }
        }

        /// <summary>Waits for the given number of seconds on the clock that runs on while the game is paused.</summary>
        public static IEnumerator UnscaledSeconds(float seconds)
        {
            float until = Time.unscaledTime + seconds;
            while (Time.unscaledTime < until) yield return null;
        }

        /// <summary>Stops every bot in the scene from thinking, so a test decides alone what happens.</summary>
        public static void StillTheBots()
        {
            foreach (MechBotBrain brain in UnityEngine.Object.FindObjectsByType<MechBotBrain>()) brain.enabled = false;
        }
    }
}
