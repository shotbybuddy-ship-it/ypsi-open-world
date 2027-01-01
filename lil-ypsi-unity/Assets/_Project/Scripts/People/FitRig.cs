using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace LilYpsi.People
{
    /// <summary>
    /// One character from Mixamo, ready to wear: its mesh, its human bones, and where a hat, shades, a chain and a bag go on
    /// this one. FitMaker measures all of that and saves it in Resources/Fits. Everything worn hangs on a bone: hat and
    /// shades on the head, a bag on the chest. A chain and the straps lie on the clothes, and follow the same bones as
    /// the clothes below them, so they never sink in.
    /// </summary>
    public class FitRig : MonoBehaviour
    {
        /// <summary>A place on a bone.</summary>
        [Serializable]
        public struct Anchor
        {
            public Vector3 at;
            public Quaternion turn;
            public Vector3 size;
        }

        public Animator animator;
        public SkinnedMeshRenderer skin;
        public Transform head, chest, hips;
        [Tooltip("Top of the head when standing, in metres.")]
        public float height = 1.78f;
        [Tooltip("Lifts the body so that the soles are on the ground, in metres.")]
        public float lift;
        public Anchor hat, shades;
        [Tooltip("In the order of Wardrobe.Bags, without the first.")]
        public Anchor[] bags;
        public Mesh chain;
        public Mesh[] straps;
        [Tooltip("The pistol in the right hand. Only shown while it is out.")]
        public GameObject sidearm;

        /// <summary>The end of the barrel, in the metres of the pistol's own mesh. See OfficerMaker.MakePistol.</summary>
        public static readonly Vector3 MuzzleAt = new(0f, 0.058f, 0.165f);

        static readonly int topId = Shader.PropertyToID("_TopTint"), bottomId = Shader.PropertyToID("_BottomTint"), hatId = Shader.PropertyToID("_UnderHat"), studioId = Shader.PropertyToID("_Studio"), colourId = Shader.PropertyToID("_GearColour"), letterId = Shader.PropertyToID("_LetterTint");
        // A white letter does not show on a white cap.
        static readonly Color darkLetter = new(0.12f, 0.12f, 0.13f);
        const float LightCap = 0.7f;

        MaterialPropertyBlock paint;
        GameObject hatOn, shadesOn, chainOn, bagOn, strapOn;
        bool studio, bagHidden;

        public GameObject HatOn => hatOn;
        public GameObject ShadesOn => shadesOn;
        public GameObject ChainOn => chainOn;
        public GameObject BagOn => bagOn;

        /// <summary>Lit by the lamp of the Character Creator and not by the sun.</summary>
        public bool Studio { get => studio; set { studio = value; foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) Paint(r, null); } }

        /// <summary>A bag does not fit between a driver and the seat.</summary>
        public bool BagHidden
        {
            set
            {
                if (bagHidden == value) return;
                bagHidden = value;
                if (bagOn != null) bagOn.SetActive(!value);
                if (strapOn != null) strapOn.SetActive(!value);
            }
        }

        public void Dress(CharacterProfile look)
        {
            GearSet gear = GearSet.Get;
            foreach (GameObject old in new[] { hatOn, shadesOn, chainOn, bagOn, strapOn }) if (old != null) Remove(old);
            hatOn = shadesOn = chainOn = bagOn = strapOn = null;

            Colourway way = Wardrobe.Colourways[look.colourway];
            paint ??= new MaterialPropertyBlock();
            paint.Clear();
            float much = look.colourway == 0 ? 0f : 1f;
            paint.SetColor(topId, new Color(way.top.r, way.top.g, way.top.b, much));
            paint.SetColor(bottomId, new Color(way.bottom.r, way.bottom.g, way.bottom.b, much));
            paint.SetFloat(hatId, look.hat == 0 ? 0f : 1f);
            paint.SetFloat(studioId, studio ? 1f : 0f);
            skin.SetPropertyBlock(paint);

            if (look.hat > 0) hatOn = Hang("Hat", gear.hats[look.hat], head, hat, Wardrobe.HatColours[look.hatColour]);
            if (look.shades > 0) shadesOn = Hang("Shades", gear.shades[look.shades], head, shades, null);
            if (look.chain > 0) chainOn = Lay("Chain", chain, gear.chains[look.chain - 1]);
            if (look.bag > 0)
            {
                bagOn = Hang("Bag", gear.bags[look.bag], chest, bags[look.bag - 1], null);
                strapOn = Lay("Straps", straps[look.bag - 1], gear.strap);
                bagOn.SetActive(!bagHidden);
                strapOn.SetActive(!bagHidden);
            }
        }

        // On one bone.
        GameObject Hang(string what, GearSet.Piece piece, Transform bone, Anchor place, Color? colour)
        {
            var made = new GameObject(what, typeof(MeshFilter), typeof(MeshRenderer));
            made.transform.SetParent(bone, false);
            (made.transform.localPosition, made.transform.localRotation, made.transform.localScale) = (place.at, place.turn, place.size);
            made.GetComponent<MeshFilter>().sharedMesh = piece.mesh;
            var looks = made.GetComponent<MeshRenderer>();
            looks.sharedMaterials = piece.materials;
            Paint(looks, colour);
            return made;
        }

        // On the clothes.
        GameObject Lay(string what, Mesh mesh, Material material)
        {
            var made = new GameObject(what, typeof(SkinnedMeshRenderer));
            made.transform.SetParent(skin.transform.parent, false);
            var looks = made.GetComponent<SkinnedMeshRenderer>();
            (looks.sharedMesh, looks.bones, looks.rootBone, looks.sharedMaterial, looks.localBounds, looks.quality) = (mesh, skin.bones, skin.rootBone, material, skin.localBounds, SkinQuality.Bone4);
            Paint(looks, null);
            return made;
        }

        static void Remove(GameObject old)
        {
            old.SetActive(false);
            if (Application.isPlaying) Destroy(old); else DestroyImmediate(old);
        }

        void Paint(Renderer on, Color? colour)
        {
            var mine = new MaterialPropertyBlock();
            on.GetPropertyBlock(mine);
            mine.SetFloat(studioId, studio ? 1f : 0f);
            if (colour is Color c)
            {
                mine.SetColor(colourId, c);
                mine.SetColor(letterId, c.grayscale > LightCap ? darkLetter : Color.white);
            }
            on.SetPropertyBlock(mine);
        }
    }
}
