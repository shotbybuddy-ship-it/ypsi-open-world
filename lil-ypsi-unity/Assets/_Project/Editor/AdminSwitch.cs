using LilYpsi.Core;
using UnityEditor;

namespace LilYpsi.EditorTools
{
    /// <summary>Menu: Lil Ypsi > Admin Mode In The Editor. A tick means Play starts as an admin, with the T menu.</summary>
    static class AdminSwitch
    {
        const string Item = "Lil Ypsi/Admin Mode In The Editor";

        [MenuItem(Item, priority = 100)]
        static void Switch()
        {
            bool on = !EditorPrefs.GetBool(Permissions.EditorSetting, false);
            EditorPrefs.SetBool(Permissions.EditorSetting, on);
            if (EditorApplication.isPlaying) Permissions.Grant(on ? Role.Owner : Role.Player);
        }

        [MenuItem(Item, true)]
        static bool Tick()
        {
            Menu.SetChecked(Item, EditorPrefs.GetBool(Permissions.EditorSetting, false));
            return true;
        }
    }
}
