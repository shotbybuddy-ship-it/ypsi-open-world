using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using Debug = UnityEngine.Debug;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Big Map > 1 Download The Map. Fetches the public map of the City of Ypsilanti and
    /// Ypsilanti Charter Township into the MapDownloads folder, which is not saved in Git.
    /// Roads, sidewalks, buildings, parks and boundaries: SEMCOG. Water, bridges and woods: OpenStreetMap.
    /// Ground heights: U.S. Geological Survey (3DEP).
    /// </summary>
    public static class MapDownload
    {
        public const string Folder = "MapDownloads/";

        /// <summary>The box to download, in degrees. It reaches past the township on every side: north to MacArthur Blvd,
        /// east to the far side of Willow Run Airport, west to Carpenter Rd. The map is finished; see CLAUDE.md before changing it.</summary>
        public const double West = -83.6910, South = 42.1700, East = -83.4960, North = 42.2830;

        /// <summary>The ground height grid is bigger, so the edges of the map have ground too.</summary>
        public const double HeightWest = -83.700, HeightSouth = 42.155, HeightEast = -83.487, HeightNorth = 42.285;
        public const int HeightColumns = 3512, HeightRows = 2880, HeightTiles = 4;

        const string Semcog = "https://gis.semcog.org/server/rest/services/Hosted/";
        const string Heights = "https://elevation.nationalmap.gov/arcgis/rest/services/3DEPElevation/ImageServer/exportImage";
        static readonly string[] Overpass = { "https://overpass-api.de/api/interpreter", "https://overpass.kumi.systems/api/interpreter" };
        const int PageSize = 2000, Tries = 7;

        static readonly (string file, string layer)[] Layers =
        {
            ("bounds", "Community_Boundaries_2017/FeatureServer/56"), ("roads", "Roads_2022/FeatureServer/69"),
            ("pave", "Pavement_Condition/FeatureServer/38"), ("walks", "Sidewalks_and_Crosswalks/FeatureServer/24"),
            ("buildings", "Buildings_2024/FeatureServer/2"), ("parks", "Parks/FeatureServer/18"),
        };

        const int Seconds = 90;

        [MenuItem("Lil Ypsi/Big Map/1 Download The Map", priority = 0)]
        public static void Download()
        {
            Directory.CreateDirectory(Folder);
            var clock = Stopwatch.StartNew();
            var fewAtOnce = new SemaphoreSlim(6);
            // Every job must start inside Task.Run. One started on Unity's main thread would wait for it forever.
            Task.Run(() => Task.WhenAll(Layers.Select(l => Layer(l.file, l.layer, fewAtOnce)).Append(OpenStreetMap()).Concat(HeightJobs(fewAtOnce)))).GetAwaiter().GetResult();
            long size = new DirectoryInfo(Folder).GetFiles().Sum(f => f.Length);
            Debug.Log($"[Download] {Directory.GetFiles(Folder).Length} files, {size / 1048576f:F0} MB, {clock.Elapsed.TotalSeconds:F0} s");
        }

        public static string[] Pages(string layer) => Directory.GetFiles(Folder, layer + "_*.geojson").OrderBy(f => f, StringComparer.Ordinal).ToArray();

        static async Task Layer(string file, string layer, SemaphoreSlim fewAtOnce)
        {
            string box = $"where=1%3D1&geometry={West},{South},{East},{North}&geometryType=esriGeometryEnvelope&inSR=4326&spatialRel=esriSpatialRelIntersects";
            string url = $"{Semcog}{layer}/query?{box}";
            string answer = System.Text.Encoding.UTF8.GetString(await Get(url + "&returnCountOnly=true&f=json", _ => true));
            int count = (int)Newtonsoft.Json.Linq.JObject.Parse(answer)["count"];
            foreach (string old in Pages(file)) File.Delete(old);
            await Task.WhenAll(Enumerable.Range(0, (count + PageSize - 1) / PageSize).Select(async page =>
            {
                await fewAtOnce.WaitAsync();
                try
                {
                    byte[] data = await Get($"{url}&outFields=*&outSR=4326&f=geojson&resultOffset={page * PageSize}&resultRecordCount={PageSize}",
                        d => System.Text.Encoding.UTF8.GetString(d).Contains("FeatureCollection"));
                    File.WriteAllBytes($"{Folder}{file}_{page:00}.geojson", data);
                }
                finally { fewAtOnce.Release(); }
            }));
        }

        static async Task OpenStreetMap()
        {
            string ask = $"[out:json][timeout:60][bbox:{South - 0.012},{West - 0.015},{North + 0.012},{East + 0.015}];(" +
                         "way[\"natural\"~\"^(water|wood)$\"];relation[\"natural\"~\"^(water|wood)$\"];way[\"landuse\"=\"forest\"];relation[\"landuse\"=\"forest\"];" +
                         "way[\"highway\"~\"^(motorway|trunk|primary|secondary|tertiary|unclassified|residential|motorway_link|trunk_link|primary_link|secondary_link|tertiary_link|service)$\"][\"bridge\"];" +
                         "way[\"aeroway\"~\"^(runway|taxiway|apron)$\"];node[\"place\"=\"neighbourhood\"];way[\"place\"=\"neighbourhood\"];" +
                         ");out geom;";
            Exception last = null;
            foreach (string server in Overpass)
                try
                {
                    string text = System.Text.Encoding.UTF8.GetString(await Get(server + "?data=" + Uri.EscapeDataString(ask), _ => true));
                    if (!text.Contains("\"elements\"") || text.Contains("runtime error")) throw new Exception("incomplete answer from " + server);
                    File.WriteAllText(Folder + "osm.json", text);
                    return;
                }
                catch (Exception e) { last = e; }
            throw last;
        }

        // Plain 32-bit numbers, row by row from the north.
        static IEnumerable<Task> HeightJobs(SemaphoreSlim fewAtOnce)
        {
            for (int row = 0; row < HeightTiles; row++)
                for (int column = 0; column < HeightTiles; column++)
                {
                    int x = column, y = row, w = HeightColumns / HeightTiles, h = HeightRows / HeightTiles;
                    double wide = (HeightEast - HeightWest) / HeightTiles, tall = (HeightNorth - HeightSouth) / HeightTiles;
                    double west = HeightWest + x * wide, north = HeightNorth - y * tall;
                    string url = $"{Heights}?bbox={west},{north - tall},{west + wide},{north}&bboxSR=4326&imageSR=4326&size={w},{h}&adjustAspectRatio=false" +
                                 "&format=bsq&pixelType=F32&interpolation=RSP_BilinearInterpolation&f=image";
                    yield return One(url, $"{Folder}heights_{x}_{y}.f32", w * h * 4);
                }

            async Task One(string url, string path, int size)
            {
                await fewAtOnce.WaitAsync();
                try { File.WriteAllBytes(path, (await Get(url, d => d.Length >= size)).Take(size).ToArray()); }
                finally { fewAtOnce.Release(); }
            }
        }

        // Uses the curl program that comes with Windows.
        static async Task<byte[]> Get(string url, Func<byte[], bool> good)
        {
            string file = Path.GetTempFileName();
            try
            {
                for (int attempt = 1; attempt <= Tries; attempt++)
                {
                    var start = new ProcessStartInfo("curl.exe", $"-sSf -m {Seconds} --compressed -A map-prep/1.0 -o \"{file}\" \"{url}\"") { UseShellExecute = false, CreateNoWindow = true };
                    using (Process curl = Process.Start(start))
                    {
                        while (!curl.HasExited) await Task.Delay(50);
                        byte[] data = curl.ExitCode == 0 ? File.ReadAllBytes(file) : Array.Empty<byte>();
                        if (data.Length > 0 && good(data)) return data;
                    }
                    await Task.Delay(1500 * attempt);
                }
                throw new Exception("The map server did not answer properly: " + url);
            }
            finally { File.Delete(file); }
        }
    }
}
