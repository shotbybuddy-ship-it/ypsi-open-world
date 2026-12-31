using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace LilYpsi.Sound
{
    /// <summary>Asks the browser to let the game make sound from the first press on. See SoundUnlock.jslib.</summary>
    static class WebSound
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void LilYpsiUnlockSound();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin() => LilYpsiUnlockSound();
#endif
    }
}
