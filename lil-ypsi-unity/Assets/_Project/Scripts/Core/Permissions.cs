using System;
using UnityEngine;

namespace LilYpsi.Core
{
    /// <summary>What someone is allowed to do, lowest first. The same tiers the server will use.</summary>
    public enum Role { Player, Helper, Mod, Admin, Owner }

    /// <summary>
    /// The one place that knows whether this player is an admin. Everybody starts as a normal player.
    /// While testing: in the editor tick Lil Ypsi > Admin Mode In The Editor; in the web version add ?admin
    /// to the address, which only works on this computer (localhost), never on a real website.
    /// Later the server calls <see cref="Grant"/>. It must also check every admin action itself, because
    /// anything that runs in a browser can be changed by the person using it.
    /// </summary>
    public static class Permissions
    {
        /// <summary>The editor remembers its tick box under this name.</summary>
        public const string EditorSetting = "LilYpsi.AdminMode";

        public static Role Mine { get; private set; }
        public static bool IsAdmin => Mine >= Role.Admin;
        /// <summary>Called when the role changes.</summary>
        public static event Action Changed;

        public static void Grant(Role role)
        {
            if (role == Mine) return;
            Mine = role;
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            Changed = null;
#if UNITY_EDITOR
            bool admin = !Application.isBatchMode && UnityEditor.EditorPrefs.GetBool(EditorSetting, false);
#else
            bool admin = AsksForAdmin(Application.absoluteURL);
#endif
            Mine = admin ? Role.Owner : Role.Player;
        }

        /// <summary>True for an address on this computer with ?admin in it.</summary>
        public static bool AsksForAdmin(string address)
        {
            if (!Uri.TryCreate(address, UriKind.Absolute, out Uri uri) || uri.Scheme is not ("http" or "https")) return false;
            if (uri.Host is not ("localhost" or "127.0.0.1")) return false;
            return Array.IndexOf(uri.Query.TrimStart('?').Split('&'), "admin") >= 0;
        }
    }
}
