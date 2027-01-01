using System.IO;
using LilYpsi.People;
using UnityEditor;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Characters > Make The Officers Ready. Gives the three Mixamo officers their own moves (walk, run, and
    /// standing with the pistol out) and a plain pistol in the right hand. FitMaker does this by itself for new fits.
    /// </summary>
    public static class OfficerMaker
    {
        /// <summary>Not in Git, like every file made from Mixamo.</summary>
        public const string Folder = "Assets/_Project/Resources/Officers/";
        const string Before = "Assets/_Project/Prefabs/Police", Pistol = "Assets/_Project/Data/Fits/Sidearm.asset";

        [MenuItem("Lil Ypsi/Characters/Make The Officers Ready")]
        public static void Run()
        {
            AssetDatabase.Refresh();
            if (AssetDatabase.IsValidFolder(Before) && !AssetDatabase.IsValidFolder(Folder.TrimEnd('/')))
            {
                string wrong = AssetDatabase.MoveAsset(Before, Folder.TrimEnd('/')); // where the game can load them
                if (wrong != "") throw new IOException(wrong);
            }
            RuntimeAnimatorController moves = MoveMaker.Make(Frame.Male, true);
            foreach (string id in PersonBody.Uniforms)
            {
                GameObject root = PrefabUtility.LoadPrefabContents(Folder + id + ".prefab");
                root.GetComponent<FitRig>().animator.runtimeAnimatorController = moves;
                PrefabUtility.SaveAsPrefabAsset(root, Folder + id + ".prefab");
                PrefabUtility.UnloadPrefabContents(root);
            }
            Arm();
            AssetDatabase.SaveAssets();
            Debug.Log("[Officers] Three officers are ready");
        }

        /// <summary>A pistol in every right hand, pointing where the aiming clip points.</summary>
        internal static void Arm()
        {
            AnimationClip aim = MixamoImport.ClipOf("Pistol", "pistol idle");
            Mesh pistol = MakePistol();
            var metal = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/PoliceBar.mat");
            foreach (string id in PersonBody.Uniforms)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + id + ".prefab"), posed = Object.Instantiate(prefab);
                FitMaker.PoseOf(posed, aim, 0f);
                var rig = posed.GetComponent<FitRig>();
                Transform hand = rig.animator.GetBoneTransform(HumanBodyBones.RightHand), finger = rig.animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal), lower = rig.animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                if (finger == null) finger = rig.animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
                Vector3 along = finger != null ? finger.position - hand.position : (hand.position - lower.position).normalized * 0.09f;
                Debug.Log($"[Officers] {id}: hand {hand.position}, finger {(finger != null ? finger.position : default)}, arm {lower.position}, left {rig.animator.GetBoneTransform(HumanBodyBones.LeftHand).position}");
                // The barrel goes on where the forearm points, with the grip in the palm.
                Vector3 barrel = (hand.position - lower.position).normalized;
                barrel = Vector3.Slerp(barrel, posed.transform.forward, 0.6f);
                Vector3 at = hand.position + along * 0.9f + Vector3.down * 0.02f;
                Quaternion turn = Quaternion.LookRotation(barrel, Vector3.up);
                Vector3 localAt = hand.InverseTransformPoint(at), size = Vector3.one / hand.lossyScale.x;
                Quaternion localTurn = Quaternion.Inverse(hand.rotation) * turn;
                string bone = AnimationUtility.CalculateTransformPath(hand, posed.transform);
                Object.DestroyImmediate(posed);

                GameObject root = PrefabUtility.LoadPrefabContents(Folder + id + ".prefab");
                rig = root.GetComponent<FitRig>();
                if (rig.sidearm != null) Object.DestroyImmediate(rig.sidearm);
                var gun = new GameObject("Sidearm", typeof(MeshFilter), typeof(MeshRenderer));
                gun.transform.SetParent(root.transform.Find(bone), false);
                (gun.transform.localPosition, gun.transform.localRotation, gun.transform.localScale) = (localAt, localTurn, size);
                gun.GetComponent<MeshFilter>().sharedMesh = pistol;
                gun.GetComponent<MeshRenderer>().sharedMaterial = metal;
                gun.SetActive(false);
                rig.sidearm = gun;
                PrefabUtility.SaveAsPrefabAsset(root, Folder + id + ".prefab");
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // Our own plain shape: slide, grip and trigger guard. The grip is at 0,0,0 and the barrel points along z.
        static Mesh MakePistol()
        {
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            CombineInstance Box(Vector3 at, Vector3 size, float tilt = 0f) => new() { mesh = cube, transform = Matrix4x4.TRS(at, Quaternion.Euler(tilt, 0f, 0f), size) };
            var mesh = new Mesh { name = "Sidearm" };
            mesh.CombineMeshes(new[]
            {
                Box(new Vector3(0f, 0.055f, 0.055f), new Vector3(0.026f, 0.034f, 0.185f)),
                Box(new Vector3(0f, -0.005f, -0.012f), new Vector3(0.027f, 0.105f, 0.045f), 12f),
                Box(new Vector3(0f, 0.016f, 0.045f), new Vector3(0.01f, 0.006f, 0.055f)),
            });
            mesh.RecalculateBounds();
            Directory.CreateDirectory(Path.GetDirectoryName(Pistol));
            AssetDatabase.DeleteAsset(Pistol);
            AssetDatabase.CreateAsset(mesh, Pistol);
            return mesh;
        }
    }
}
