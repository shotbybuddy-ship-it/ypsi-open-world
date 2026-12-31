using UnityEngine;

namespace LilYpsi.Core
{
    /// <summary>What the browser says about phones and tablets.</summary>
    public static class TouchDevice
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int MostlyTouched();
        /// <summary>True on a device that is mainly used with a finger. A laptop with a touch screen is not one.</summary>
        public static bool Here => Application.isMobilePlatform || MostlyTouched() == 1;
#else
        public static bool Here => Application.isMobilePlatform;
#endif

        /// <summary>
        /// The keyboard that slides up on a phone. Off, because the game has nothing to type in. A chat box
        /// must turn it on when it opens, and off again when it closes.
        /// </summary>
        public static void AllowKeyboard(bool allow)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLInput.mobileKeyboardSupport = allow;
#endif
        }
    }
}
