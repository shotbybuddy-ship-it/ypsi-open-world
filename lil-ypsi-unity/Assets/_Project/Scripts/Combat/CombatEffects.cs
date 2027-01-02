using LilYpsi.Sound;
using UnityEngine;

namespace LilYpsi.Combat
{
    /// <summary>
    /// Muzzle flashes, bullet streaks, sparks, the red line of an officer who takes aim, and the sounds of a fight. All
    /// from small pools, so a shootout makes no garbage.
    /// </summary>
    public class CombatEffects : MonoBehaviour
    {
        [Tooltip("Adds light, brightest in the middle.")]
        [SerializeField] Material glow;

        /// <summary>Whose aim it is: the officers of the three cruisers come first, and then the crew of a red zone.</summary>
        public const int CrewAims = 3;
        const float StreakFor = 0.09f, FlashFor = 0.055f, SparkFor = 0.16f, HeardFrom = 170f;
        static readonly Color fire = new(3.2f, 1.9f, 0.7f), streak = new(1.7f, 1.25f, 0.6f), spark = new(1.5f, 1.1f, 0.6f), blow = new(0.9f, 0.9f, 0.85f);
        static readonly int colourId = Shader.PropertyToID("_Color");

        class Puff { public Transform at; public MeshRenderer looks; public Color colour; public float born = -9f, life = 1f, size; }

        readonly LineRenderer[] lines = new LineRenderer[12], aims = new LineRenderer[CrewAims + Zones.CrewState.Most];
        readonly float[] lineBorn = new float[12];
        readonly float[] aimUntil = new float[CrewAims + Zones.CrewState.Most];
        readonly Puff[] puffs = new Puff[14];
        readonly AudioSource[] voices = new AudioSource[10];
        MaterialPropertyBlock paint;
        int line, puff, voice;
        Transform eye;

        /// <summary>For the tests.</summary>
        public int Flashes { get; private set; }
        public int Streaks { get; private set; }
        public AudioClip LastSound { get; private set; }

        void Awake()
        {
            paint = new MaterialPropertyBlock();
            var square = new Mesh { name = "Glow", vertices = new Vector3[] { new(-0.5f, -0.5f), new(0.5f, -0.5f), new(-0.5f, 0.5f), new(0.5f, 0.5f) }, uv = new Vector2[] { new(0f, 0f), new(1f, 0f), new(0f, 1f), new(1f, 1f) }, triangles = new[] { 0, 2, 1, 2, 3, 1 } };
            for (int i = 0; i < lines.Length; i++) { lines[i] = Line("Streak", 0.05f); lineBorn[i] = -9f; }
            for (int i = 0; i < aims.Length; i++) aims[i] = Line("Aim", 0.035f);
            for (int i = 0; i < puffs.Length; i++)
            {
                var made = new GameObject("Flash", typeof(MeshFilter), typeof(MeshRenderer));
                made.transform.SetParent(transform, false);
                made.GetComponent<MeshFilter>().sharedMesh = square;
                var looks = made.GetComponent<MeshRenderer>();
                (looks.sharedMaterial, looks.shadowCastingMode, looks.receiveShadows, looks.enabled) = (glow, UnityEngine.Rendering.ShadowCastingMode.Off, false, false);
                puffs[i] = new Puff { at = made.transform, looks = looks };
            }
            for (int i = 0; i < voices.Length; i++)
            {
                var made = new GameObject("Voice").AddComponent<AudioSource>();
                made.transform.SetParent(transform, false);
                (made.playOnAwake, made.spatialBlend, made.rolloffMode, made.minDistance, made.maxDistance, made.dopplerLevel) = (false, 1f, AudioRolloffMode.Linear, 5f, HeardFrom, 0f);
                voices[i] = made;
            }
        }

        LineRenderer Line(string name, float wide)
        {
            var made = new GameObject(name).AddComponent<LineRenderer>();
            made.transform.SetParent(transform, false);
            (made.sharedMaterial, made.positionCount, made.widthMultiplier, made.useWorldSpace, made.enabled) = (glow, 2, wide, true, false);
            (made.shadowCastingMode, made.receiveShadows, made.textureMode) = (UnityEngine.Rendering.ShadowCastingMode.Off, false, LineTextureMode.Stretch);
            return made;
        }

        // ---- What a fight needs ----

        /// <summary>Flash, streak, bang, and a spark where it ends.</summary>
        public void Shot(Vector3 muzzle, Vector3 end, bool hitsSomething = true)
        {
            Flashes++;
            Glow(muzzle, fire, 0.55f, FlashFor);
            Streaks++;
            LineRenderer l = lines[line];
            lineBorn[line] = Time.time;
            line = (line + 1) % lines.Length;
            l.SetPosition(0, muzzle);
            l.SetPosition(1, end);
            l.enabled = true;
            if (hitsSomething) Glow(end, spark, 0.3f, SparkFor);
            Play(SoundBank.Gunshot, muzzle, 0.9f);
        }

        /// <summary>A fist that lands.</summary>
        public void Blow(Vector3 at, bool heavy)
        {
            Glow(at, blow, heavy ? 0.42f : 0.28f, 0.1f);
            Play(SoundBank.Punch, at, heavy ? 1f : 0.8f, heavy ? 0.84f : 1.06f);
        }

        /// <summary>An officer or one of a crew takes aim: a thin red line that gets brighter until the shot.</summary>
        public void TakeAim(int who, Vector3 from, Vector3 to, float part)
        {
            LineRenderer l = aims[who];
            l.SetPosition(0, from);
            l.SetPosition(1, to);
            Paint(l, new Color(1.6f, 0.1f, 0.06f) * Mathf.Lerp(0.15f, 1f, part * part));
            l.enabled = true;
            aimUntil[who] = Time.time + 0.05f;
        }

        public void Play(AudioClip clip, Vector3 at, float volume, float pitch = 1f)
        {
            LastSound = clip;
            float loud = volume * Loudness.Of(Channel.Sfx);
            if (loud <= 0f) return;
            AudioSource v = voices[voice];
            voice = (voice + 1) % voices.Length;
            v.transform.position = at;
            v.Stop();
            (v.clip, v.volume, v.pitch) = (clip, loud, pitch * Random.Range(0.96f, 1.04f));
            v.Play();
        }

        void Glow(Vector3 at, Color colour, float size, float life)
        {
            Puff p = puffs[puff];
            puff = (puff + 1) % puffs.Length;
            p.at.position = at;
            (p.colour, p.size, p.life, p.born, p.looks.enabled) = (colour, size * Random.Range(0.85f, 1.15f), life, Time.time, true);
            Face(p);
            Paint(p.looks, colour);
        }

        void Face(Puff p)
        {
            if (eye == null) { if (Camera.main == null) return; eye = Camera.main.transform; }
            p.at.rotation = eye.rotation;
        }

        void Paint(Renderer on, Color colour)
        {
            paint.SetColor(colourId, colour);
            on.SetPropertyBlock(paint);
        }

        void LateUpdate()
        {
            float now = Time.time;
            for (int i = 0; i < lines.Length; i++)
            {
                if (!lines[i].enabled) continue;
                float left = 1f - (now - lineBorn[i]) / StreakFor;
                if (left <= 0f) lines[i].enabled = false; else Paint(lines[i], streak * left);
            }
            for (int i = 0; i < aims.Length; i++) if (aims[i].enabled && now > aimUntil[i]) aims[i].enabled = false;
            foreach (Puff p in puffs)
            {
                if (!p.looks.enabled) continue;
                float part = (now - p.born) / p.life;
                if (part >= 1f) { p.looks.enabled = false; continue; }
                Face(p);
                p.at.localScale = Vector3.one * (p.size * (0.7f + 0.6f * part));
                Paint(p.looks, p.colour * (1f - part));
            }
        }
    }
}
