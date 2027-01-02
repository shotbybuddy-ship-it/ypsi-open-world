using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using LilYpsi.MapData;
using LilYpsi.People;
using LilYpsi.Player;
using LilYpsi.Vehicles;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;

namespace LilYpsi.Streaming
{
    /// <summary>
    /// Keeps only the part of the map around the player in memory. It downloads small chunk files, builds
    /// them a little every frame, and throws them away again when the player is far enough away. The car
    /// and the person are held still until there is ground under them.
    /// </summary>
    [DefaultExecutionOrder(-100)] // before the car moves
    public class ChunkStreamer : MonoBehaviour
    {
        [SerializeField] GetInAndOut player;
        [SerializeField] CarController car;
        [SerializeField] WalkingPerson person;
        [SerializeField] FollowCamera followCamera;
        [SerializeField] SceneryDrawer scenery;
        [SerializeField] ChunkMaterials materials;
        [Tooltip("Covers the game while the ground around the player loads.")]
        [SerializeField] CanvasGroup cover;
        [SerializeField] Text coverText;

        [Header("How much to load")]
        [Tooltip("Metres. Chunks with any part closer than this are loaded: about 30, or a 5 x 5 square with a rim.")]
        [SerializeField] float loadDistance = 750f;
        [Tooltip("Chunks this much further away are thrown away. The gap stops them from loading and unloading over and over.")]
        [SerializeField] float keepExtra = 180f;
        [SerializeField] int downloadsAtOnce = 4;
        [Tooltip("Most chunks to finish in one frame.")]
        [SerializeField] int buildsPerFrame = 2;
        [Tooltip("Milliseconds of building per frame while playing.")]
        [SerializeField] float buildTime = 4f;
        [Tooltip("Milliseconds of building per frame while the loading screen is up.")]
        [SerializeField] float buildTimeCovered = 30f;

        const float BesideStreet = 18f; // metres from the edge of a street that still count as being on it
        const float Tries = 4, FadeTime = 0.4f, WallHeight = 400f;

        class Loaded
        {
            public Vector2Int cell;
            public MapChunk chunk;
            public ChunkBuilder builder;
            public IEnumerator steps;
            public List<SceneryDrawer.Group> trees;
            public UnityWebRequest request;
            public bool ready;
        }

        readonly Dictionary<Vector2Int, Loaded> loaded = new();
        readonly List<Vector2Int> order = new(), far = new();
        readonly Stopwatch clock = new();
        HashSet<Vector2Int> exists;
        Loaded building;
        Rigidbody body;
        Vector3 lastSpot;
        Vector2 heading;
        int failures;
        float retryAt;
        Camera lens;
        float hazeStart, hazeEnd;

        public MapManifest Manifest { get; private set; }
        /// <summary>How many chunks can be seen and driven on right now.</summary>
        public int Ready { get; private set; }
        public int InMemory => loaded.Count;
        /// <summary>True while the loading screen is up.</summary>
        public bool Covered { get; private set; } = true;
        /// <summary>Where the Drone Cam is. The map then loads around it, and the ground around the player stays too.</summary>
        public Vector3? Eye { get; set; }
        /// <summary>There is map at this spot, loaded or not.</summary>
        public bool OnMap(Vector3 spot) => exists != null && exists.Contains(MapChunk.CellAt(new Vector2(spot.x, spot.z)));
        float? settle;
        /// <summary>Goes up every time a chunk is finished, so others know there is something new.</summary>
        public int Finished { get; private set; }
        /// <summary>Everything within the radius is there.</summary>
        public bool Complete => Manifest != null && order.Count > 0 && order.TrueForAll(IsReady);
        /// <summary>The longest single building step so far, in milliseconds.</summary>
        public float LongestStep { get; private set; }
        public float LoadDistance { get => loadDistance; set => loadDistance = value; }
        /// <summary>Build as fast as possible, even if the game stutters. Used by the tests.</summary>
        public bool Hurry { get; set; }
        /// <summary>Layer of everything in a chunk. The camera stops drawing it where the haze is solid.</summary>
        public const int Layer = 8;

        void Awake()
        {
            body = car.GetComponent<Rigidbody>();
            Hold();
            cover.alpha = 1f;
            cover.gameObject.SetActive(true);
            lens = followCamera.GetComponent<Camera>();
            SetReach(loadDistance, RenderSettings.fogStartDistance, RenderSettings.fogEndDistance);
        }

        /// <summary>How far to load the map, and the haze that hides its edge, in metres.</summary>
        public void SetReach(float load, float newHazeStart, float newHazeEnd)
        {
            loadDistance = load;
            (hazeStart, hazeEnd) = (newHazeStart, newHazeEnd);
            if (Covered || hazeEnd < RenderSettings.fogEndDistance) ShowHaze(1f);
        }

        // part: 0 leaves the haze where it is, 1 puts it where it should be.
        void ShowHaze(float part)
        {
            RenderSettings.fogStartDistance = Mathf.Lerp(RenderSettings.fogStartDistance, hazeStart, part);
            RenderSettings.fogEndDistance = Mathf.Lerp(RenderSettings.fogEndDistance, hazeEnd, part);
            var distances = new float[32];
            distances[Layer] = RenderSettings.fogEndDistance + 10f;
            lens.layerCullDistances = distances;
        }

        // Looking further than before: only once the map out there is loaded.
        void ClearHaze()
        {
            float left = hazeEnd - RenderSettings.fogEndDistance;
            if (left > 0f && (Covered || Complete)) ShowHaze(Covered || left < 1f ? 1f : 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
        }

        IEnumerator Start()
        {
            while (Manifest == null)
            {
                // The time at the end stops browsers from using an old copy.
                using UnityWebRequest request = UnityWebRequest.Get(Address("manifest.json", DateTime.UtcNow.Ticks.ToString()));
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                {
                    Manifest = JsonUtility.FromJson<MapManifest>(request.downloadHandler.text);
                    exists = Manifest.Cells();
                    failures = 0;
                }
                else
                {
                    Failed("the list of chunks", request.error);
                    yield return new WaitForSecondsRealtime(2f);
                }
            }
        }

        static string Address(string file, string version)
        {
            string path = Application.streamingAssetsPath + "/Chunks/" + file;
            return path.Contains("://") ? path + "?v=" + version : new Uri(path).AbsoluteUri;
        }

        void Failed(string what, string why)
        {
            failures++;
            // A warning, not an error: it tries again by itself.
            Debug.LogWarning($"[Stream] Could not load {what}: {why}. Trying again.");
        }

        /// <summary>Moves the player, in the car, to one of the spots in the manifest.</summary>
        public void Jump(MapManifest.Spot spot)
        {
            MoveCar(spot);
            if (player.Walking) player.GetIn();
            Arrive();
        }

        /// <summary>Moves the person to one place and the car to a road nearby. Only for someone who is on foot.</summary>
        public void JumpOnFoot(MapManifest.Spot carSpot, Vector3 feet, float facing)
        {
            MoveCar(carSpot);
            person.MoveTo(feet, facing);
            person.enabled = ChunkAt(feet) != null;
            Arrive();
        }

        /// <summary>Moves the player, in the car, to any spot on the map. How high the ground is there shows once that bit has loaded.</summary>
        public void JumpTo(Vector2 at, float facing)
        {
            MapManifest.Spot near = Manifest.spots[0];
            foreach (MapManifest.Spot s in Manifest.spots) if (Away(s) < Away(near)) near = s;
            Jump(new MapManifest.Spot { name = "", x = at.x, y = near.y, z = at.y, facing = facing });
            settle = facing;
            Settle();

            float Away(MapManifest.Spot s) => (new Vector2(s.x, s.z) - at).sqrMagnitude;
        }

        // Puts the car on the ground after a jump to a place of unknown height.
        void Settle()
        {
            if (settle is not float facing) return;
            var at = new Vector2(car.StartPosition.x, car.StartPosition.z);
            if (ChunkAt(car.StartPosition) is not MapChunk here) return;
            MoveCar(new MapManifest.Spot { name = "", x = at.x, y = here.Surface(at), z = at.y, facing = facing });
            followCamera.SnapBehind();
        }

        void MoveCar(MapManifest.Spot spot)
        {
            const float carHeight = 0.62f;
            settle = null;
            car.SetStart(new Vector3(spot.x, spot.y + carHeight, spot.z), Quaternion.Euler(0f, spot.facing, 0f));
            car.ResetToStart();
            car.transform.SetPositionAndRotation(car.StartPosition, Quaternion.Euler(0f, spot.facing, 0f));
        }

        void Arrive()
        {
            followCamera.SnapBehind();
            Hold();
            Covered = !GroundAround(PlayerCell(), 1);
        }

        public bool IsReady(Vector2Int cell) => loaded.TryGetValue(cell, out Loaded l) && l.ready;

        /// <summary>The chunk that is there right now, or null.</summary>
        public MapChunk ChunkAt(Vector3 spot) => loaded.TryGetValue(MapChunk.CellAt(new Vector2(spot.x, spot.z)), out Loaded l) && l.ready ? l.chunk : null;

        /// <summary>Every chunk that is there right now.</summary>
        public IEnumerable<MapChunk> Chunks()
        {
            foreach (Loaded l in loaded.Values) if (l.ready) yield return l.chunk;
        }

        /// <summary>The street and the area at a spot, as the player should read them. Either can be empty.</summary>
        public (string street, string area) NamesAt(Vector3 spot)
        {
            var p = new Vector2(spot.x, spot.z);
            Vector2Int cell = MapChunk.CellAt(p);
            string area = "";
            if (loaded.TryGetValue(cell, out Loaded here) && here.ready)
            {
                Vector2 at = (p - here.chunk.Corner) / MapChunk.Size * MapChunk.ZoneSquares;
                int most = MapChunk.ZoneSquares - 1;
                area = Manifest.zones[here.chunk.zones[Mathf.Clamp((int)at.y, 0, most) * MapChunk.ZoneSquares + Mathf.Clamp((int)at.x, 0, most)]];
            }
            int street = 0;
            float best = BesideStreet;
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    var next = cell + new Vector2Int(x, y);
                    if (Away(next, p) > 40f || !loaded.TryGetValue(next, out Loaded l) || !l.ready) continue;
                    foreach (MapChunk.Strip s in l.chunk.roads) Look(l.chunk, s);
                    foreach (MapChunk.Strip s in l.chunk.runways) Look(l.chunk, s);
                }
            return (Manifest.streets[street], area);

            void Look(MapChunk chunk, MapChunk.Strip s)
            {
                if (s.street == 0) return;
                for (int i = 1; i < s.points.Length; i++)
                {
                    Vector2 a = s.points[i - 1], along = s.points[i] - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, along) / Mathf.Max(along.sqrMagnitude, 1e-6f)), away = Vector2.Distance(a + along * t, p) - s.width / 2f;
                    // A road that passes over or under this one does not count.
                    if (away >= best || Mathf.Abs(chunk.HeightOn(s.bridge, a + along * t) - spot.y) > 3f) continue;
                    best = away;
                    street = s.street;
                }
            }
        }

        Vector2Int PlayerCell()
        {
            Vector3 at = player.Current.position;
            return MapChunk.CellAt(new Vector2(at.x, at.z));
        }

        // Ready, or past the edge of the map where there is nothing to load.
        bool GroundAround(Vector2Int cell, int reach)
        {
            if (exists == null) return false;
            for (int y = -reach; y <= reach; y++)
                for (int x = -reach; x <= reach; x++)
                {
                    Vector2Int c = cell + new Vector2Int(x, y);
                    if (exists.Contains(c) && !IsReady(c)) return false;
                }
            return true;
        }

        void FixedUpdate()
        {
            Settle();
            Hold();
            MapChunk here = ChunkAt(body.position);
            if (here != null) car.FallLimit = Lowest(here, body.position, 0.5f);
        }

        // The car stays put while there is no ground under it.
        void Hold()
        {
            RigidbodyConstraints wanted = ChunkAt(body.position) != null ? RigidbodyConstraints.None : RigidbodyConstraints.FreezeAll;
            if (body.constraints != wanted) body.constraints = wanted;
        }

        // Just under the water here. On land, well below the ground.
        static float Lowest(MapChunk chunk, Vector3 spot, float underWater)
        {
            var p = new Vector2(spot.x, spot.z);
            return chunk.WaterAt(p, out float water) ? water - underWater : chunk.Ground(p) - 8f;
        }

        void Update()
        {
            UpdateCover();
            if (Manifest == null) return;

            Vector3 at = player.Current.position;
            if (player.Walking)
            {
                MapChunk here = ChunkAt(at);
                person.enabled = here != null;
                // The rooms of a house are far below the ground, and there is no river in there.
                if (here != null) person.WaterHeight = player.Porch != null ? -10000f : Lowest(here, at, 0.2f);
            }
            Vector2Int home = PlayerCell();
            at = Eye ?? at;
            Vector3 moved = at - lastSpot;
            lastSpot = at;
            if (moved.sqrMagnitude > 1e-4f) heading = Vector2.Lerp(heading, new Vector2(moved.x, moved.z).normalized, 0.1f);

            var spot = new Vector2(at.x, at.z);
            Choose(MapChunk.CellAt(spot), spot, spot + heading * (MapChunk.Size * 0.5f));
            if (Eye != null) KeepHome(home);
            ThrowAway(spot, home);
            Download();
            Build(Hurry ? 500f : Covered ? buildTimeCovered : buildTime);
            ClearHaze();
        }

        // Closest first, and a little ahead of where the player is going.
        void Choose(Vector2Int middle, Vector2 spot, Vector2 ahead)
        {
            int radius = Mathf.CeilToInt(loadDistance / MapChunk.Size);
            order.Clear();
            for (int y = -radius; y <= radius; y++)
                for (int x = -radius; x <= radius; x++)
                {
                    Vector2Int c = middle + new Vector2Int(x, y);
                    if (exists.Contains(c) && Away(c, spot) < loadDistance) order.Add(c);
                }
            order.Sort((a, b) => Distance(a).CompareTo(Distance(b)));

            float Distance(Vector2Int c) => c == middle ? -1f : ((c + Vector2.one * 0.5f) * MapChunk.Size - ahead).sqrMagnitude;
        }

        // The ground the player stands on, while the drone is somewhere else.
        void KeepHome(Vector2Int home)
        {
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    Vector2Int c = home + new Vector2Int(x, y);
                    if (exists.Contains(c) && !order.Contains(c)) order.Add(c);
                }
        }

        // Metres from here to the closest part of a chunk.
        static float Away(Vector2Int c, Vector2 spot)
        {
            Vector2 low = (Vector2)c * MapChunk.Size - spot, high = spot - (c + Vector2.one) * MapChunk.Size;
            return new Vector2(Mathf.Max(low.x, high.x, 0f), Mathf.Max(low.y, high.y, 0f)).magnitude;
        }

        void ThrowAway(Vector2 spot, Vector2Int home)
        {
            far.Clear();
            foreach (Vector2Int c in loaded.Keys)
                if (Away(c, spot) > loadDistance + keepExtra && (Mathf.Abs(c.x - home.x) > 1 || Mathf.Abs(c.y - home.y) > 1)) far.Add(c);
            // One or two a frame is plenty while driving. Behind the loading screen, all at once.
            for (int i = 0; i < far.Count && (Covered || i < 2); i++) Remove(loaded[far[i]]);
        }

        void Remove(Loaded l)
        {
            if (l == building) building = null;
            if (l.request != null)
            {
                l.request.Abort();
                l.request.Dispose();
            }
            if (l.trees != null) scenery.Remove(l.trees);
            l.builder?.Destroy();
            if (l.ready) Ready--;
            loaded.Remove(l.cell);
        }

        void Download()
        {
            int busy = 0;
            far.Clear();
            foreach (Loaded l in loaded.Values)
            {
                if (l.request == null) continue;
                if (!l.request.isDone) { busy++; continue; }
                if (l.request.result == UnityWebRequest.Result.Success && Unpack(l))
                {
                    failures = 0;
                    l.request.Dispose();
                    l.request = null;
                }
                else
                {
                    Failed(MapChunk.FileName(l.cell), l.request.error);
                    retryAt = Time.unscaledTime + Mathf.Min(8f, failures);
                    far.Add(l.cell);
                }
            }
            foreach (Vector2Int c in far) Remove(loaded[c]);
            if (Time.unscaledTime < retryAt) return;

            foreach (Vector2Int c in order)
            {
                if (busy >= (Hurry ? 40 : downloadsAtOnce)) return;
                if (loaded.ContainsKey(c)) continue;
                var next = new Loaded { cell = c, request = UnityWebRequest.Get(Address(MapChunk.FileName(c), Manifest.version)) };
                next.request.SendWebRequest();
                loaded[c] = next;
                busy++;
            }
        }

        bool Unpack(Loaded l)
        {
            try
            {
                l.chunk = MapChunk.Read(l.request.downloadHandler.data);
                return true;
            }
            catch (Exception e) when (e is System.IO.IOException or System.IO.InvalidDataException or ArgumentException)
            {
                return false; // a damaged file: get it again
            }
        }

        void Build(float milliseconds)
        {
            clock.Restart();
            int finished = 0;
            while ((finished < buildsPerFrame || Hurry) && clock.Elapsed.TotalMilliseconds < milliseconds)
            {
                if (building == null && !StartNext()) return;
                double before = clock.Elapsed.TotalMilliseconds;
                bool more = building.steps.MoveNext();
                LongestStep = Mathf.Max(LongestStep, (float)(clock.Elapsed.TotalMilliseconds - before));
                if (more) continue;
                building.trees = scenery.Add(building.chunk.scenery);
                building.chunk.LeaveOutWhatIsBuilt();
                building.steps = null;
                building.ready = true;
                building = null;
                Ready++;
                Finished++;
                finished++;
            }
        }

        bool StartNext()
        {
            foreach (Vector2Int c in order)
            {
                if (!loaded.TryGetValue(c, out Loaded l) || l.chunk == null || l.ready) continue;
                l.builder = new ChunkBuilder(l.chunk, materials, scenery.Catalog, transform);
                l.steps = l.builder.Steps();
                CloseEdges(l);
                building = l;
                return true;
            }
            return false;
        }

        // An invisible wall where the map ends.
        void CloseEdges(Loaded l)
        {
            foreach (Vector2Int side in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
            {
                if (exists.Contains(l.cell + side)) continue;
                var wall = l.builder.Root.AddComponent<BoxCollider>();
                Vector2 middle = l.chunk.Corner + Vector2.one * (MapChunk.Size / 2f) + (Vector2)side * (MapChunk.Size / 2f);
                wall.center = new Vector3(middle.x, 0f, middle.y);
                wall.size = new Vector3(side.x != 0 ? 1f : MapChunk.Size, WallHeight, side.y != 0 ? 1f : MapChunk.Size);
            }
        }

        void UpdateCover()
        {
            if (Covered && GroundAround(PlayerCell(), 1)) Covered = false;
            else if (!Covered && ChunkAt(player.Current.position) == null && exists.Contains(PlayerCell())) Covered = true;

            if (Covered)
            {
                cover.alpha = 1f;
                coverText.text = failures >= Tries ? "The map is not loading.\nCheck your internet connection. Still trying..." : "Loading the map...";
            }
            else cover.alpha = Mathf.MoveTowards(cover.alpha, 0f, Time.unscaledDeltaTime / FadeTime);
            bool show = cover.alpha > 0f;
            if (cover.gameObject.activeSelf != show) cover.gameObject.SetActive(show);
        }

        void OnDestroy()
        {
            foreach (Loaded l in new List<Loaded>(loaded.Values)) Remove(l);
        }
    }
}
