namespace LilYpsi.EditorTools
{
    /// <summary>Menu: Lil Ypsi > Rebuild All Of Crime. The three steps in their order.</summary>
    static class CrimeSetup
    {
        [UnityEditor.MenuItem("Lil Ypsi/Rebuild All Of Crime")]
        public static void Run()
        {
            CrimeMaker.Make();
            CityMapMaker.Make();
            ScreenMaker.Build();
        }
    }
}
