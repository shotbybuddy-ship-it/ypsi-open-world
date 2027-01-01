using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LilYpsi.People;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Characters > 3 Make The Fits. Turns every character from Mixamo into a FitRig: one mesh with the cloth
    /// marked for the colourways, our materials, the right height with the soles on the ground, and measured places for the
    /// hat, shades, chain and bags. Civilians go to Resources/Fits. Officers go to Resources/Officers,
    /// with their own moves and a pistol (OfficerMaker).
    /// </summary>
    public static class FitMaker
    {
        internal const string Civilians = "Assets/_Project/Resources/Fits/";
        const string Meshes = "Assets/_Project/Data/Fits/", Paints = "Assets/_Project/Materials/Fits/", Officers = OfficerMaker.Folder;
        const int Top = 1, Bottom = 2;

        public static Shader FitShader => AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Materials/Fit.shader");

        /// <summary>All points of one character, in metres, standing with the arms out and looking along z.</summary>
        class Body
        {
            public string id;
            public Animator animator;
            public Transform root;
            public readonly List<Vector3> at = new(), normals = new();
            public readonly List<Vector4> tangents = new();
            public readonly List<Vector2> uvs = new();
            public readonly List<BoneWeight> weights = new();
            public readonly List<Transform> bones = new();
            public readonly List<Matrix4x4> binds = new();
            public readonly List<int> cloth = new();
            /// <summary>Hair or eyelashes; a hat of its own; the name of its material.</summary>
            public readonly List<bool> hair = new(), ownHat = new(), lash = new();
            public readonly List<(Texture2D colour, Texture2D bumps, Texture2D holes, bool cut)> looks = new();
            public readonly List<List<int>> faces = new();
            public float[] light;
            public bool[] hidden;
            public Transform Bone(HumanBodyBones b) => animator.GetBoneTransform(b);
            public Transform Main(int v) => bones[weights[v].boneIndex0];
            /// <summary>Main bone is the head or something on it.</summary>
            public bool[] onHead;
        }

        [MenuItem("Lil Ypsi/Characters/3 Make The Fits")]
        public static void Make()
        {
            foreach (string folder in new[] { Meshes, Paints, Civilians, Officers }) Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
            RuntimeAnimatorController his = MoveMaker.Make(Frame.Male), hers = MoveMaker.Make(Frame.Female), police = MoveMaker.Make(Frame.Male, true);
            foreach (string path in MixamoImport.BodyPaths)
                One(path, path.Contains("/Police/") ? police : path.Contains("/Female/") ? hers : his, path.Contains("/Police/") ? Officers : Civilians);
            OfficerMaker.Arm();
            AssetDatabase.SaveAssets();
        }

        static void One(string path, RuntimeAnimatorController moves, string folder)
        {
            string id = Path.GetFileNameWithoutExtension(path);
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            root.name = id;
            Body body = Read(id, root, 1f);
            float tall = Tall(body), scale = Mathf.Clamp(tall, 1.75f, 1.82f) / tall;
            root.transform.localScale *= scale;
            body = Read(id, root, scale);

            var rig = root.AddComponent<FitRig>();
            (rig.animator, rig.head, rig.hips) = (body.animator, body.Bone(HumanBodyBones.Head), body.Bone(HumanBodyBones.Hips));
            rig.chest = body.Bone(HumanBodyBones.UpperChest) ?? body.Bone(HumanBodyBones.Chest);
            rig.height = Tall(body);
            foreach (SkinnedMeshRenderer old in root.GetComponentsInChildren<SkinnedMeshRenderer>()) Object.DestroyImmediate(old.gameObject);

            string found = Head(body, rig);
            MeasureLight(body);
            Mesh whole = ToMesh(body);
            found += Torso(body, rig, out Mesh chain, out Mesh[] straps);

            string file = Meshes + id + ".asset";
            AssetDatabase.DeleteAsset(file);
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<FitMeshes>(), file);
            foreach (Mesh m in straps.Append(chain).Append(whole))
            {
                MeshLodUtility.GenerateMeshLods(m, 4);
                MeshUtility.SetMeshCompression(m, ModelImporterMeshCompression.Low);
                AssetDatabase.AddObjectToAsset(m, file);
            }
            (rig.chain, rig.straps) = (chain, straps);

            rig.skin = new GameObject("Skin").AddComponent<SkinnedMeshRenderer>();
            rig.skin.transform.SetParent(root.transform, false);
            (rig.skin.sharedMesh, rig.skin.bones, rig.skin.rootBone, rig.skin.quality) = (whole, body.bones.ToArray(), rig.hips, SkinQuality.Bone4);
            // Big enough for every pose, seen from the hips.
            float unit = 1f / rig.hips.lossyScale.x;
            rig.skin.localBounds = new Bounds(Vector3.zero, Vector3.one * (2.3f * unit));
            rig.skin.sharedMaterials = body.looks.Select((l, i) => Paint($"{id} {i}", l)).ToArray();

            (body.animator.runtimeAnimatorController, body.animator.applyRootMotion, body.animator.cullingMode) = (moves, false, AnimatorCullingMode.CullUpdateTransforms);
            // The soles, when standing.
            AnimationClip idle = MixamoImport.ClipOf(path.Contains("/Female/") ? "Female" : "Male", "idle");
            PoseOf(root, idle, 0f);
            var posed = new Mesh();
            rig.skin.BakeMesh(posed, true);
            Matrix4x4 to = rig.skin.transform.localToWorldMatrix;
            rig.lift = -posed.vertices.Min(p => to.MultiplyPoint3x4(p).y);
            Object.DestroyImmediate(posed);

            // Back to how the file has it before saving.
            var fresh = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            Dictionary<string, Transform> was = fresh.GetComponentsInChildren<Transform>().Where(t => t != fresh.transform).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            foreach (Transform t in body.bones) if (was.TryGetValue(t.name, out Transform o)) (t.localPosition, t.localRotation, t.localScale) = (o.localPosition, o.localRotation, o.localScale);
            Object.DestroyImmediate(fresh);
            root.transform.localPosition = Vector3.zero;

            float lift = rig.lift;
            PrefabUtility.SaveAsPrefabAsset(root, folder + id + ".prefab");
            Object.DestroyImmediate(root);
            Debug.Log($"[Fits] {id}: {tall:F2} m x {scale:F3}, lift {lift:F3}, {found}, {body.at.Count} points, {whole.triangles.Length / 3} faces, {body.looks.Count} materials");
        }

        public static void PoseOf(GameObject who, AnimationClip clip, float time)
        {
            clip.SampleAnimation(who, time);
            who.transform.localPosition = Vector3.zero;
            who.transform.localRotation = Quaternion.identity;
        }

        // Top of the head. Under a hat of their own there is no skull to measure, so then a bit below the hat.
        static float Tall(Body b) => Enumerable.Range(0, b.at.Count).Where(i => b.onHead[i]).Max(i => b.at[i].y - (b.ownHat[i] ? 0.02f : 0f));

        // ---- Reading ----

        static Body Read(string id, GameObject root, float size)
        {
            var b = new Body { id = id, root = root.transform, animator = root.GetComponent<Animator>() };
            var number = new Dictionary<Transform, int>();
            foreach (SkinnedMeshRenderer r in root.GetComponentsInChildren<SkinnedMeshRenderer>().OrderBy(r => r.name, StringComparer.Ordinal))
            {
                Mesh m = r.sharedMesh;
                Transform[] bones = r.bones;
                int[] mine = bones.Select(t =>
                {
                    if (number.TryGetValue(t, out int n)) return n;
                    b.bones.Add(t);
                    b.binds.Add(t.worldToLocalMatrix); // our points are in metres, seen from the ground between the feet
                    return number[t] = b.bones.Count - 1;
                }).ToArray();
                Matrix4x4[] to = m.bindposes.Select((p, i) => bones[i].localToWorldMatrix * p).ToArray();
                Vector3[] at = m.vertices, normals = m.normals;
                Vector4[] tangents = m.tangents;
                Vector2[] uvs = m.uv;
                BoneWeight[] weights = m.boneWeights;
                int start = b.at.Count;
                for (int i = 0; i < at.Length; i++)
                {
                    BoneWeight w = weights[i];
                    Matrix4x4 x = default;
                    for (int k = 0; k < 16; k++) x[k] = to[w.boneIndex0][k] * w.weight0 + to[w.boneIndex1][k] * w.weight1 + to[w.boneIndex2][k] * w.weight2 + to[w.boneIndex3][k] * w.weight3;
                    b.at.Add(x.MultiplyPoint3x4(at[i]));
                    b.normals.Add(x.MultiplyVector(normals[i]).normalized);
                    Vector3 t = x.MultiplyVector(tangents[i]).normalized;
                    b.tangents.Add(new Vector4(t.x, t.y, t.z, tangents[i].w));
                    b.uvs.Add(uvs[i]);
                    (w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3) = (mine[w.boneIndex0], mine[w.boneIndex1], mine[w.boneIndex2], mine[w.boneIndex3]);
                    b.weights.Add(w);
                    b.hair.Add(false);
                    b.lash.Add(false);
                }
                // Loose parts, for the two characters that are one single mesh.
                int[] first = Parts(at, m.triangles);
                var low = new Dictionary<int, float>();
                for (int i = 0; i < at.Length; i++) low[first[i]] = Mathf.Min(low.GetValueOrDefault(first[i], 9f), b.at[start + i].y / size);
                for (int i = 0; i < at.Length; i++)
                {
                    b.cloth.Add(Cloth(id, r.name, first[i], low[first[i]]));
                    b.ownHat.Add(id == "Ch06" ? first[i] is 27559 or 286 or 517 or 1227 or 226 or 1167 : r.name == "Ch16_Cap");
                }
                for (int s = 0; s < m.subMeshCount; s++)
                {
                    string material = r.sharedMaterials[s].name;
                    var look = MixamoImport.PicturesOf(id, material);
                    int at2 = b.looks.FindIndex(l => l.colour == look.colour && l.cut == look.cut);
                    if (at2 < 0) { at2 = b.looks.Count; b.looks.Add(look); b.faces.Add(new()); }
                    foreach (int v in m.GetTriangles(s))
                    {
                        b.faces[at2].Add(start + v);
                        if (!look.cut) continue;
                        b.hair[start + v] = true;
                        b.lash[start + v] = material.ToLowerInvariant().Contains("lash") || r.name.ToLowerInvariant().Contains("lash") || id == "Ch12" && b.at[start + v].z / size > 0.098f && b.at[start + v].y / size < 1.665f;
                    }
                }
            }
            Transform head = b.Bone(HumanBodyBones.Head);
            bool[] above = b.bones.Select(t => t == head || t.IsChildOf(head)).ToArray();
            b.onHead = b.weights.Select(w => above[w.boneIndex0]).ToArray();
            b.hidden = new bool[b.at.Count];
            return b;
        }

        // For every point the first point of the loose part it belongs to. Points in the same place belong together.
        static int[] Parts(Vector3[] at, int[] faces)
        {
            int[] up = Enumerable.Range(0, at.Length).ToArray();
            int Find(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
            void Join(int a, int b) { (a, b) = (Find(a), Find(b)); if (a < b) up[b] = a; else up[a] = b; }
            var same = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < at.Length; i++)
            {
                Vector3Int key = Vector3Int.RoundToInt(at[i] * (at[0].magnitude > 20f ? 100f : 10000f));
                if (same.TryGetValue(key, out int o)) Join(i, o); else same[key] = i;
            }
            for (int i = 0; i < faces.Length; i += 3) { Join(faces[i], faces[i + 1]); Join(faces[i], faces[i + 2]); }
            return Enumerable.Range(0, at.Length).Select(Find).ToArray();
        }

        static int Cloth(string id, string part, int first, float low)
        {
            if (id == "Ch06") return first == 0 ? Top : first == 15837 ? Bottom : 0;
            if (id == "Ch12") return first == 0 ? Top : first == 6275 ? Bottom : 0;
            if (part == "Ch02_Cloth") return low > 0.95f ? Top : Bottom;
            if (part == "Ch23_Shirt") return 0; // the white shirt under the blazer stays white
            string p = part.ToLowerInvariant();
            if (new[] { "_shirt", "_hoodie", "_suit", "_sweater", "tops" }.Any(p.Contains)) return Top;
            return new[] { "_pants", "_shorts", "bottoms" }.Any(p.Contains) ? Bottom : 0;
        }

        // How light a garment is on average, so that the colourway keeps its folds but not its old colour.
        static void MeasureLight(Body b)
        {
            b.light = new float[b.at.Count];
            var readable = b.looks.Select(l =>
            {
                var t = new Texture2D(2, 2);
                t.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(l.colour)));
                return t;
            }).ToArray();
            foreach (int kind in new[] { Top, Bottom })
            {
                double sum = 0, n = 0;
                var those = new HashSet<int>();
                for (int s = 0; s < b.faces.Count; s++)
                    foreach (int v in b.faces[s])
                        if (b.cloth[v] == kind && those.Add(v))
                        {
                            Color c = readable[s].GetPixelBilinear(b.uvs[v].x, b.uvs[v].y).linear;
                            sum += c.r * 0.3 + c.g * 0.59 + c.b * 0.11;
                            n++;
                        }
                foreach (int v in those) b.light[v] = Mathf.Sqrt((float)(sum / Math.Max(n, 1)));
            }
            foreach (Texture2D t in readable) Object.DestroyImmediate(t);
        }

        static Mesh ToMesh(Body b)
        {
            var mesh = new Mesh { name = b.id };
            mesh.SetVertices(b.at);
            mesh.SetNormals(b.normals);
            mesh.SetTangents(b.tangents);
            mesh.SetUVs(0, b.uvs);
            mesh.SetColors(Enumerable.Range(0, b.at.Count).Select(i => (Color32)new Color(b.cloth[i] == Top ? 1f : 0f, b.cloth[i] == Bottom ? 1f : 0f, b.light[i], b.hidden[i] ? 0f : 1f)).ToArray());
            mesh.boneWeights = b.weights.ToArray();
            mesh.bindposes = b.binds.ToArray();
            mesh.subMeshCount = b.faces.Count;
            for (int i = 0; i < b.faces.Count; i++) mesh.SetTriangles(b.faces[i], i);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Material Paint(string name, (Texture2D colour, Texture2D bumps, Texture2D holes, bool cut) look)
        {
            string path = Paints + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) AssetDatabase.CreateAsset(m = new Material(FitShader), path);
            m.shader = FitShader;
            m.SetTexture("_BaseMap", look.colour);
            m.SetTexture("_BumpMap", look.bumps);
            m.SetTexture("_HoleMap", look.holes);
            m.SetFloat("_Smoothness", look.cut ? 0.28f : 0.2f); // matt: skin and cloth, not plastic
            m.SetFloat("_AlphaClip", look.cut ? 1f : 0f);
            if (look.cut) m.EnableKeyword("_ALPHATEST_ON"); else m.DisableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", look.cut ? 0f : 2f);
            m.renderQueue = look.cut ? (int)UnityEngine.Rendering.RenderQueue.AlphaTest : -1;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---- The head: hat and shades ----

        static FitRig.Anchor On(Transform bone, Vector3 at, Quaternion turn, Vector3 size) => new() { at = bone.InverseTransformPoint(at), turn = Quaternion.Inverse(bone.rotation) * turn, size = size / bone.lossyScale.x };

        static string Head(Body b, FitRig rig)
        {
            int[] head = Enumerable.Range(0, b.at.Count).Where(i => b.onHead[i]).ToArray();
            Vector3[] lashes = head.Where(i => b.lash[i]).Select(i => b.at[i]).ToArray();
            Vector3[] skin = head.Where(i => !b.hair[i] && !b.ownHat[i]).Select(i => b.at[i]).ToArray();
            Transform eye = b.Bone(HumanBodyBones.LeftEye);
            float eyes = lashes.Length > 0 ? lashes.Average(p => p.y) : eye != null ? eye.position.y : rig.head.position.y + 0.11f;
            float front = lashes.Length > 0 ? lashes.Max(p => p.z) : skin.Where(p => Mathf.Abs(Mathf.Abs(p.x) - 0.033f) < 0.01f && Mathf.Abs(p.y - eyes) < 0.008f).Max(p => p.z);

            // The edge of a hat: over the eyebrows in front, lower at the back.
            Quaternion tilt = Quaternion.Euler(-9f, 0f, 0f);
            Vector3 mid = new(0f, eyes + 0.035f, 0f);
            float brow = skin.Where(p => Mathf.Abs(p.y - mid.y) < 0.012f).Select(p => p.z).DefaultIfEmpty(front).Max();
            mid -= tilt * Vector3.forward * brow; // now the plane goes through the forehead
            // Under a cap of their own there is no skull. Then our hat has to reach down to where the skin begins.
            bool noSkull = head.Any(i => b.ownHat[i]);
            if (noSkull)
            {
                float yFront = skin.Where(p => p.z > brow - 0.03f).Max(p => p.y) - 0.014f, yBack = skin.Where(p => p.z < brow - 0.14f).Max(p => p.y) - 0.014f, zBack = skin.Min(p => p.z);
                yFront = Mathf.Max(Mathf.Min(yFront, eyes + 0.035f), eyes + 0.03f);
                tilt = Quaternion.Euler(-Mathf.Clamp(Mathf.Atan2(yFront - yBack, brow - 0.01f - zBack) * Mathf.Rad2Deg, 6f, 26f), 0f, 0f);
                mid = new Vector3(0f, yFront, brow) - tilt * Vector3.forward * brow;
            }
            Vector3 In(Vector3 p) => Quaternion.Inverse(tilt) * (p - mid);
                        Vector3[] skull = (noSkull ? skin.Concat(head.Where(i => b.ownHat[i] && Mathf.Abs(b.at[i].x) < 0.084f && b.at[i].z < brow).Select(i => b.at[i])) : skin).Select(In).Where(p => p.y > 0f).ToArray();
            Vector3[] hair = head.Where(i => b.hair[i] && !b.lash[i]).Select(i => In(b.at[i])).Where(p => p.y > 0f).ToArray();
            float Far(Func<Vector3, float> f)
            {
                float s = skull.Max(f);
                if (hair.Length < 50) return s;
                float[] all = hair.Select(f).OrderBy(x => x).ToArray();
                return Mathf.Clamp(all[(int)(all.Length * 0.9f)], s, s + 0.018f); // a hat presses the hair flat
            }
            float wide = Far(p => Mathf.Abs(p.x)), high = Far(p => p.y), ahead = Far(p => p.z), behind = Far(p => -p.z);
            if (noSkull) (wide, high) = (wide - 0.004f, high - 0.018f); // that was the outside of their cap
            const float Room = 0.003f;
            Vector3 size = new((wide + Room) / GearMaker.HatHead.x, (high + Room) / GearMaker.HatHead.z, ((ahead + behind) / 2f + Room) / GearMaker.HatHead.y);
            rig.hat = On(rig.head, mid + tilt * new Vector3(0f, 0f, (ahead - behind) / 2f), tilt, size);
            foreach (int i in head) b.hidden[i] = b.ownHat[i] || !b.lash[i] && In(b.at[i]).y > (b.hair[i] ? In(b.at[i]).z > 0.05f ? -0.009f : -0.002f : 0.010f);
            for (int i = 0; i < b.at.Count; i++) if (b.ownHat[i]) b.hidden[i] = true;

            // Shades: on the bridge of the nose, clear of the eyelashes, as wide as the temples.
            float bridge = skin.Where(p => Mathf.Abs(p.x) < 0.006f && Mathf.Abs(p.y - eyes - 0.004f) < 0.008f).Select(p => p.z).DefaultIfEmpty(front).Max();
            float temple = skin.Where(p => Mathf.Abs(p.y - eyes - 0.009f) < 0.012f && p.z < front - 0.035f && p.z > front - 0.085f).Select(p => Mathf.Abs(p.x)).DefaultIfEmpty(0.071f).Max();
            float fit = Mathf.Clamp((temple + 0.001f) / GearMaker.ShadesHalf, 0.9f, 1.15f);
            rig.shades = On(rig.head, new Vector3(0f, eyes + 0.002f, Mathf.Max(bridge + 0.003f, front + 0.008f)), Quaternion.identity, Vector3.one * fit);
            return $"eyes {eyes:F3} front {front:F3} bridge {bridge:F3} temple {temple:F3}, hat w {wide:F3} d {(ahead + behind) / 2f:F3} h {high:F3}{(noSkull ? " (own cap)" : "")}";
        }

        // ---- The torso: chain, straps and bags ----

        static string Torso(Body b, FitRig rig, out Mesh chain, out Mesh[] straps)
        {
            // Everything but head, hair, arms and legs, as something rays can hit.
            bool[] trunk = b.bones.Select(t => new[] { "Hips", "Spine", "Neck", "Shoulder" }.Any(t.name.Contains)).ToArray();
            bool[] solid = Enumerable.Range(0, b.at.Count).Select(i => trunk[b.weights[i].boneIndex0] && !b.hair[i]).ToArray();
            int[] points = Enumerable.Range(0, b.at.Count).Where(i => solid[i]).ToArray();
            var shape = new Mesh();
            shape.SetVertices(b.at);
            shape.SetTriangles(b.faces.SelectMany(f => Enumerable.Range(0, f.Count / 3).Where(t => solid[f[t * 3]] && solid[f[t * 3 + 1]] && solid[f[t * 3 + 2]]).SelectMany(t => new[] { f[t * 3], f[t * 3 + 1], f[t * 3 + 2] })).ToArray(), 0);
            var wall = new GameObject("Wall").AddComponent<MeshCollider>();
            wall.sharedMesh = shape;
            Physics.SyncTransforms();
            Vector3 neck = b.Bone(HumanBodyBones.Neck).position;
            float shoulder = b.Bone(HumanBodyBones.LeftUpperArm).position.y;

            // How far out the clothes are, from a point inside and looked at from outside.
            float Out(Vector3 from, Vector3 way, float otherwise) => wall.Raycast(new Ray(from + way * 0.45f, -way), out RaycastHit hit, 0.45f) ? 0.45f - hit.distance : otherwise;
            // Lies over folds and not in them.
            static float[] Smooth(float[] r, bool closed, int reach)
            {
                int n = r.Length;
                int At(int i) => closed ? (i + n) % n : Mathf.Clamp(i, 0, n - 1);
                float[] high = r.Select((_, i) => Enumerable.Range(-reach, reach * 2 + 1).Max(k => r[At(i + k)])).ToArray();
                return high.Select((_, i) => Mathf.Max(r[i], Enumerable.Range(-reach, reach * 2 + 1).Average(k => high[At(i + k)]))).ToArray();
            }
            BoneWeight Nearest(Vector3 p)
            {
                (int best, float least) = (0, float.MaxValue);
                foreach (int i in points) { float d = (b.at[i] - p).sqrMagnitude; if (d < least) (best, least) = (i, d); }
                return b.weights[best];
            }
            Mesh Skin(GearShape gear, Vector3[] path, string name, bool stiff)
            {
                Mesh m = gear.ToMesh(name);
                // A link moves as one. A strap bends with the cloth below every point of it.
                BoneWeight[] near = stiff ? path.Select(Nearest).ToArray() : null;
                m.boneWeights = !stiff ? gear.At.Select(Nearest).ToArray() : gear.At.Select(p => near[Enumerable.Range(0, path.Length).OrderBy(k => (path[k] - p).sqrMagnitude).First()]).ToArray();
                m.bindposes = b.binds.ToArray();
                return m;
            }

            // The chain: round the neck, low on the chest. Behind it goes under a hood.
            const float Half = 0.076f, Hangs = 0.15f;
            bool Hit(Vector3 from, Vector3 way, out RaycastHit hit) => wall.Raycast(new Ray(from, way), out hit, 1f);
            var loop = new List<Vector3>();
            var ups = new List<Vector3>();
            void Link(Vector3 from, Vector3 way, float nearest)
            {
                if (!Hit(from, way, out RaycastHit hit)) return;
                Vector3 p = hit.point;
                if (way.z > 0f) p.z = Mathf.Max(p.z, nearest);
                loop.Add(p);
                ups.Add((hit.normal - way * 0.6f).normalized);
            }
            float Shoulder(float s)
            {
                float[] tops = new[] { Half, 0.066f, 0.086f, 0.098f }.Select(x => Hit(new Vector3(s * x, neck.y + 0.3f, neck.z), Vector3.down, out RaycastHit hit) ? hit.point.y : 0f).ToArray();
                // A ray can fall through the opening of a hood. Then the highest spot near it. A shirt collar is no reason to climb.
                return tops.Max() - tops[0] > 0.05f ? tops.Max() : tops[0];
            }
            void Over(float s, float y) { loop.Add(new Vector3(s * Half, y, neck.z)); ups.Add(Vector3.up); }
            float right = Shoulder(1f), left = Shoulder(-1f);
            for (int i = 0; i <= 28; i++)
            {
                // A U from one side of the neck to the other, on the chest.
                float u = 1f - i / 14f, top = (u > 0f ? right : left) - 0.016f;
                Link(new Vector3(Half * Mathf.Sin(u * Mathf.PI / 2f), Mathf.Lerp(neck.y - Hangs, top, Mathf.Pow(Mathf.Abs(u), 2.6f)), 0.7f), Vector3.back, 0f);
            }
            // Under a hood the chain ends out of sight. Over its folds the links would crumple.
            bool hooded = b.id is "Ch06" or "Ch08";
            float lip = float.MaxValue;
            if (hooded)
            {
                float Lip(float s)
                {
                    // Up the chest the cloth goes back, until the edge of the hood stands out again.
                    float Z(float y) => Hit(new Vector3(s * Half, y, 0.7f), Vector3.back, out RaycastHit hit) ? hit.point.z : -1f;
                    float y = neck.y - 0.09f;
                    while (y < neck.y + 0.02f && Z(y + 0.006f) < Z(y) + 0.003f) y += 0.003f;
                    return y;
                }
                float lipRight = Lip(1f), lipLeft = Lip(-1f);
                float LipAt(Vector3 p) => p.x > 0f ? lipRight : lipLeft;
                for (int i = loop.Count - 1; i >= 0; i--) if (loop[i].y > LipAt(loop[i]) - 0.010f) { loop.RemoveAt(i); ups.RemoveAt(i); }
                lip = Mathf.Min(lipRight, lipLeft) - 0.012f;
                foreach (bool first in new[] { true, false })
                {
                    // Each end bends gently towards the neck, up to the edge of the hood and a little way in under it.
                    int End(int back) => first ? back : loop.Count - 1 - back;
                    Vector3 on = (loop[End(0)] - loop[End(3)]).normalized;
                    for (int under = 0, i = 0; under < 3 && i < 9; i++)
                    {
                        Vector3 from = loop[End(0)], p = from + new Vector3(Mathf.Lerp(on.x, -0.55f * Mathf.Sign(from.x), i / 3f), Mathf.Max(on.y, 0.8f), 0f) * 0.007f;
                        float cloth = Hit(new Vector3(p.x, p.y, 0.7f), Vector3.back, out RaycastHit hit) ? hit.point.z : p.z;
                        bool inside = p.y > LipAt(p);
                        p.z = Mathf.Max(from.z - 0.011f, inside ? Mathf.Min(from.z - 0.008f, cloth - 0.014f) : Mathf.Min(from.z, cloth));
                        if (inside) under++;
                        Vector3 way = (p - from).normalized, face = (ups[End(0)] - way * Vector3.Dot(ups[End(0)], way)).normalized;
                        loop.Insert(first ? 0 : loop.Count, p);
                        ups.Insert(first ? 0 : ups.Count, face);
                    }
                }
            }
            else Over(-1f, left);
            for (int i = 0; i <= 12 && !hooded; i++)
            {
                float u = i / 6f - 1f;
                Link(new Vector3(Half * 0.96f * Mathf.Sin(u * Mathf.PI / 2f), Mathf.Lerp(neck.y + 0.004f, (u > 0f ? right : left) - 0.008f, u * u), -0.7f), Vector3.forward, neck.z - 0.085f);
            }
            if (!hooded) Over(1f, right);
            Vector3[] line = loop.ToArray();
            for (int round = 0; round < 4; round++) line = line.Select((p, i) => hooded && (i == 0 || i == line.Length - 1) ? p : Vector3.Lerp(p, (line[(i + 1) % line.Length] + line[(i + line.Length - 1) % line.Length]) / 2f, 0.45f)).ToArray();
            // Smoothing takes the line into the cloth here and there. Out again, and the links lie on top.
            for (int i = 0; i < line.Length; i++)
            {
                Vector3 off = loop[i] - line[i];
                line[i] += ups[i] * (Mathf.Max(0f, Vector3.Dot(off, ups[i])) + 0.0035f);
            }
            float hang = line.Max(p => p.z);
            var gold = new GearShape();
            Color shine = GearShape.Paint("FFFFFF", 0.80f);
            (Vector3[] at, Vector3[] up) = Even(line, ups.ToArray(), 0.0108f, !hooded);
            // A fold of the cloth may still stand out above a link. Then the links there rise over it together. Only on the chest.
            int Beside(int i) => hooded ? Mathf.Clamp(i, 0, at.Length - 1) : (i + at.Length) % at.Length;
            float[] rise = at.Select((p, i) => up[i].z > 0.35f && p.y < lip && Hit(p + up[i] * 0.045f, -up[i], out RaycastHit fold) ? Mathf.Max(0f, 0.0485f - fold.distance) : 0f).ToArray();
            at = at.Select((p, i) => p + up[i] * Enumerable.Range(-5, 11).Max(k => rise[Beside(i + k)] * (1f - Mathf.Abs(k) / 6f))).ToArray();
            for (int i = 0; i < at.Length; i++)
            {
                Vector3 along = (at[Beside(i + 1)] - at[Beside(i - 1)]).normalized, face = Vector3.ProjectOnPlane(up[i], along).normalized;
                Vector3 side = Quaternion.AngleAxis(32f, along) * Vector3.Cross(face, along);
                gold.Tube(Enumerable.Range(0, 10).Select(k => { float w = k * Mathf.PI / 5f; return at[i] + along * (Mathf.Cos(w) * 0.0090f) + side * (Mathf.Sin(w) * 0.0062f); }).ToArray(), 0.0027f, 4, shine, true);
            }
            chain = Skin(gold, at, b.id + " chain", true);

            Color web = GearShape.Paint("17181B", 0.16f), lining = GearShape.Paint("2A2C31", 0.14f);
            void Ribbon(GearShape g, Vector3[] path, Vector3[] ups, float wide, float thick)
            {
                Vector3 At(float a, float t)
                {
                    float f = Mathf.Clamp01(t) * (path.Length - 1);
                    int i = Mathf.Min((int)f, path.Length - 2);
                    Vector3 p = Vector3.Lerp(path[i], path[i + 1], f - i), n = Vector3.Slerp(ups[i], ups[i + 1], f - i), way = (path[Mathf.Min(i + 2, path.Length - 1)] - path[Mathf.Max(i - 1, 0)]).normalized, side = Vector3.Cross(n, way).normalized;
                    n = Vector3.Cross(way, side);
                    float w = a * Mathf.PI * 2f;
                    return p + side * (Mathf.Clamp(Mathf.Cos(w) * 1.25f, -1f, 1f) * wide / 2f) + n * (Mathf.Clamp(Mathf.Sin(w) * 1.6f, -1f, 1f) * thick / 2f);
                }
                g.Sheet(16, path.Length - 1, At, (a, _) => a is > 0.08f and < 0.42f && Mathf.Abs(a - 0.25f) > 0.11f ? lining : web);
            }

            // A backpack has two straps: from the back over the shoulder, down the chest and under the arm to the back again.
            var two = new GearShape();
            var all = new List<Vector3>();
            foreach (float s in new[] { -1f, 1f })
            {
                var from = new List<Vector3>();
                var way = new List<Vector3>();
                // Beside a hood, not over it.
                Vector3 inside = new(s * (hooded ? 0.128f : 0.092f), shoulder - 0.12f, neck.z);
                for (int i = 0; i <= 26; i++)
                {
                    float a = Mathf.Lerp(158f, -28f, i / 26f) * Mathf.Deg2Rad;
                    from.Add(inside + Vector3.right * (s * (hooded ? 0f : 0.028f) * Mathf.Sin(i / 26f * Mathf.PI * 0.5f)));
                    way.Add(new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a)));
                }
                Vector3 low = new(0f, shoulder - 0.27f, neck.z);
                for (int i = 0; i <= 14; i++)
                {
                    float a = Mathf.Lerp(48f, 158f, i / 14f) * Mathf.Deg2Rad;
                    from.Add(low + Vector3.down * (0.07f * i / 14f));
                    way.Add(new Vector3(s * Mathf.Sin(a), 0f, Mathf.Cos(a)));
                }
                (Vector3[] p, Vector3[] n) = Lie(from, way, 0.0055f, 0.0185f, 2);
                Ribbon(two, p, n, 0.033f, 0.006f);
                all.AddRange(p);
            }
            Mesh pair = Skin(two, all.ToArray(), b.id + " backpack straps", false);

            // A duffel hangs on one strap: over the right shoulder and across the chest to the left side.
            var one = new GearShape();
            {
                Vector3 middle = new(0f, shoulder - 0.16f, neck.z), over = new Vector3(0.50f, 0.87f, 0f), under = new Vector3(-0.90f, -0.44f, 0f);
                var from = new List<Vector3>();
                var way = new List<Vector3>();
                for (int i = 0; i <= 48; i++)
                {
                    float a = i * Mathf.PI * 2f / 48f, c = Mathf.Cos(a);
                    from.Add(middle);
                    way.Add((Vector3.forward * Mathf.Sin(a) + (c > 0f ? over : under) * Mathf.Abs(c)).normalized);
                }
                (Vector3[] p, Vector3[] n) = Lie(from, way, 0.009f, 0.021f, 2);
                Ribbon(one, p, n, 0.048f, 0.008f);
                straps = new[] { pair, Skin(one, p, b.id + " duffel strap", false) };
            }

            (Vector3[], Vector3[]) Lie(List<Vector3> from, List<Vector3> way, float over, float half, int reach)
            {
                float[] line = from.Select((f, i) => Out(f, way[i], -1f)).ToArray();
                // Also over what is under its two edges, or the cloth comes through.
                Vector3 On(int i) => from[i] + way[i] * Mathf.Max(line[i], 0.1f);
                float[] r = Smooth(line.Select((x, i) =>
                {
                    Vector3 side = Vector3.Cross(way[i], On(Mathf.Min(i + 1, line.Length - 1)) - On(Mathf.Max(i - 1, 0))).normalized * half;
                    return Mathf.Max(x, Out(from[i] + side, way[i], -1f), Out(from[i] - side, way[i], -1f));
                }).ToArray(), false, reach);
                // Where a ray finds nothing, between its neighbours.
                for (int i = 0; i < r.Length; i++) if (r[i] < 0f) r[i] = i > 0 ? r[i - 1] : r.First(x => x > 0f);
                Vector3[] p = r.Select((x, i) => from[i] + way[i] * (x + over)).ToArray();
                for (int round = 0; round < 7; round++) p = p.Select((x, i) => i == 0 || i == p.Length - 1 ? x : Vector3.Lerp(x, (p[i - 1] + p[i + 1]) / 2f, 0.5f)).ToArray();
                // Round a shoulder that takes it into the cloth. Out again, just as far as it must.
                float[] push = Smooth(p.Select((x, i) => Mathf.Max(0f, r[i] + over * 0.6f - Vector3.Dot(x - from[i], way[i]))).ToArray(), false, 2);
                p = p.Select((x, i) => x + way[i] * push[i]).ToArray();
                return Even(p, way.ToArray(), 0.016f, false);
            }

            // The bags themselves lie against the furthest point of the back.
            float Back(float y, float halfHigh, float halfWide)
            {
                float z = 9f;
                for (int i = -3; i <= 3; i++)
                    for (int j = -4; j <= 4; j++)
                        if (wall.Raycast(new Ray(new Vector3(i / 3f * halfWide, y + j / 4f * halfHigh, -0.6f), Vector3.forward), out RaycastHit hit, 0.8f)) z = Mathf.Min(z, hit.point.z);
                return z;
            }
            float pack = shoulder - 0.19f, roll = shoulder - 0.27f, packZ = Back(pack, 0.15f, 0.09f), rollZ = Back(roll, 0.05f, 0.12f);
            rig.bags = new[]
            {
                On(rig.chest, new Vector3(0f, pack, packZ + 0.014f), Quaternion.Euler(4f, 0f, 0f), Vector3.one),
                On(rig.chest, new Vector3(0f, roll, rollZ + 0.012f), Quaternion.Euler(0f, 0f, 24f), Vector3.one),
            };
            Object.DestroyImmediate(wall.gameObject);
            Object.DestroyImmediate(shape);
            return $", chest {hang:F3}, chain {at.Length} links {chain.triangles.Length / 3} faces, back {packZ:F3}";
        }

        // The same line with points at even distances.
        static (Vector3[] at, Vector3[] up) Even(Vector3[] line, Vector3[] ups, float step, bool closed)
        {
            int n = closed ? line.Length : line.Length - 1;
            var far = new float[n + 1];
            for (int i = 0; i < n; i++) far[i + 1] = far[i] + Vector3.Distance(line[i], line[(i + 1) % line.Length]);
            int count = Mathf.Max(4, Mathf.RoundToInt(far[n] / step)), k = 0;
            var at = new List<Vector3>();
            var up = new List<Vector3>();
            for (int i = 0; i < count + (closed ? 0 : 1); i++)
            {
                float d = far[n] * i / count;
                while (k < n - 1 && far[k + 1] < d) k++;
                float t = Mathf.InverseLerp(far[k], far[k + 1], d);
                at.Add(Vector3.Lerp(line[k], line[(k + 1) % line.Length], t));
                up.Add(Vector3.Slerp(ups[k], ups[(k + 1) % line.Length], t).normalized);
            }
            return (at.ToArray(), up.ToArray());
        }
    }
}
