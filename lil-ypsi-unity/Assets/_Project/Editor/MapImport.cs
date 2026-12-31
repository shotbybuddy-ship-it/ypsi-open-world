using UnityEditor;

namespace LilYpsi.EditorTools
{
    /// <summary>Menu: Lil Ypsi > Import Whole Ypsi Map. Runs every importer.</summary>
    public static class MapImport
    {
        [MenuItem("Lil Ypsi/Import Whole Ypsi Map", priority = 0)]
        public static void Import()
        {
            GroundImporter.Import();
            RoadImporter.Import();
            WalkImporter.Import();
            BuildingImporter.Import();
            SceneryImporter.Import();
            LandmarkImporter.Import();
            DinerMaker.Import();
        }
    }
}
