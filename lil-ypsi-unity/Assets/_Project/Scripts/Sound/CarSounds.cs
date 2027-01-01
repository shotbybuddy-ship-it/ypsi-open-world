using LilYpsi.Core;
using LilYpsi.Player;
using LilYpsi.Vehicles;
using UnityEngine;

namespace LilYpsi.Sound
{
    /// <summary>The player's car: an engine that revs through its gears, tyres on the road, a screech when it slides, and a thud for a crash.</summary>
    public class CarSounds : MonoBehaviour
    {
        // Where the gears change, in metres per second.
        static readonly float[] gears = { 0f, 7f, 13f, 20f, 34f };
        const float CrashFrom = 2.5f, CrashFull = 14f, CrashGap = 0.35f;

        CarController car;
        GetInAndOut player;
        Rigidbody body;
        AudioSource idle, rev, road, screech, hit;
        float turns = 0.2f, load, slide, on, lastSpeed, crashAt, alive = 1f;

        /// <summary>0 to 1: how hard the engine turns, and how much the tyres slide.</summary>
        public float Turns => turns;
        public float Slide => slide;
        public float EngineVolume => idle.volume + rev.volume;
        public int Crashes { get; private set; }

        public void Begin(CarController car, GetInAndOut player)
        {
            (this.car, this.player, body) = (car, player, car.GetComponent<Rigidbody>());
            idle = Make(SoundBank.Idle);
            rev = Make(SoundBank.Rev);
            road = Make(SoundBank.Road);
            screech = Make(SoundBank.Screech);
            hit = Make(null);
        }

        // Not placed in the world: the camera is always right behind the car.
        AudioSource Make(AudioClip loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            (source.playOnAwake, source.spatialBlend, source.volume, source.loop, source.clip) = (false, 0f, 0f, loop != null, loop);
            if (loop != null) source.Play();
            return source;
        }

        void Update()
        {
            if (car == null) return;
            float dt = Time.deltaTime, speed = Mathf.Abs(car.ForwardSpeed);
            bool quiet = player.Walking || Controls.Paused || CityClock.Held;
            on = Mathf.MoveTowards(on, quiet ? 0f : 1f, dt * 4f);
            float loud = Loudness.Of(Channel.Sfx) * on;

            int gear = 1;
            while (gear < gears.Length - 1 && speed > gears[gear]) gear++;
            float goal = speed < 0.4f ? 0.12f : Mathf.Lerp(gear == 1 ? 0.2f : 0.48f, 1f, Mathf.InverseLerp(gears[gear - 1], gears[gear], speed));
            turns = Mathf.MoveTowards(turns, goal, dt * (goal < turns ? 2.6f : 1.6f));
            float pull = dt > 0f ? (speed - lastSpeed) / dt : 0f;
            lastSpeed = speed;
            load = Mathf.MoveTowards(load, Mathf.Clamp01(pull / 4f), dt * 3f);

            float high = Mathf.InverseLerp(0.15f, 0.55f, turns);
            alive = Mathf.MoveTowards(alive, car.EnginePower > 0f ? 1f : 0f, dt * 7f); // coughs, and falls silent without gas
            Set(idle, (1f - high) * 0.42f * loud * alive, 0.88f + turns * 0.9f);
            Set(rev, high * (0.32f + 0.22f * load) * loud * alive, 0.62f + turns * 0.72f);
            Set(road, Mathf.InverseLerp(3f, 28f, speed) * 0.26f * loud, 0.85f + speed * 0.010f);

            Vector3 way = body.linearVelocity;
            float sideways = Mathf.Abs(Vector3.Dot(way, car.transform.right));
            float wants = car.WheelsOnGround < 2 ? 0f : Mathf.Max(Mathf.InverseLerp(1.4f, 4.5f, sideways), car.Braking && speed > 9f ? 0.45f : 0f);
            slide = Mathf.MoveTowards(slide, wants, dt * (wants > slide ? 9f : 5f));
            Set(screech, slide * 0.20f * loud, 0.92f + slide * 0.14f);
        }

        // Only when it changed: every change is a message to the browser.
        static void Set(AudioSource source, float volume, float pitch)
        {
            if (Mathf.Abs(source.volume - volume) > 0.002f || volume == 0f && source.volume != 0f) source.volume = volume;
            if (volume > 0f && Mathf.Abs(source.pitch - pitch) > 0.004f) source.pitch = pitch;
        }

        void OnCollisionEnter(Collision what)
        {
            if (car == null || Time.time < crashAt || body.isKinematic) return;
            float hard = what.impulse.magnitude / body.mass;
            if (hard < CrashFrom || what.GetContact(0).normal.y > 0.7f) return; // landing on the wheels is not a crash
            crashAt = Time.time + CrashGap;
            Crashes++;
            float strong = Mathf.InverseLerp(CrashFrom * 0.5f, CrashFull, hard);
            hit.volume = 1f;
            hit.pitch = Random.Range(0.88f, 1.08f);
            hit.PlayOneShot(SoundBank.Crash, Mathf.Lerp(0.3f, 0.95f, strong) * Loudness.Of(Channel.Sfx));
        }
    }
}
