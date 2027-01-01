using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LilYpsi.People
{
    public enum Frame { Male, Female }
    /// <summary>The numbers of the things in Wardrobe, for code that means a certain one.</summary>
    public enum Hat { None, FittedCap, Skully }
    public enum Shades { None, Dark, Rimless }
    public enum Chain { None, Gold, Silver }
    public enum Bag { None, Backpack, Duffel }

    /// <summary>
    /// Who somebody is and what they wear: the choices of the Character Creator. All of it is small numbers, so it is easy
    /// to save and to send to other players. They are places in the lists of Wardrobe. Numbers that make no sense are
    /// put right by Tidy.
    /// </summary>
    [Serializable]
    public class CharacterProfile
    {
        /// <summary>Version 1 had bodies sculpted in code, with hair, tops and shoes to choose.</summary>
        public const int Version = 2, LongestName = 16, ShortestName = 2;
        public const string UsualName = "Ypsi Local";

        public int version = Version;
        public string name = UsualName;
        public int frame, fit, colourway, hat, hatColour, shades, chain, bag;

        public static readonly string[] FrameNames = { "Male", "Female" };

        /// <summary>Read from a save of an older version.</summary>
        public bool Old { get; private set; }
        public bool Female => frame == (int)Frame.Female;
        public WearItem Fit => Wardrobe.Fits[fit];

        public CharacterProfile Copy() => (CharacterProfile)MemberwiseClone();

        /// <summary>Puts every number inside its list and cleans the name.</summary>
        public CharacterProfile Tidy()
        {
            version = Version;
            name = CleanName(name);
            Inside(ref frame, FrameNames.Length);
            Inside(ref fit, Wardrobe.Fits.Count);
            Inside(ref colourway, Wardrobe.Colourways.Count);
            Inside(ref hat, Wardrobe.Hats.Count);
            Inside(ref hatColour, Wardrobe.HatColours.Length);
            Inside(ref shades, Wardrobe.Shades.Count);
            Inside(ref chain, Wardrobe.Chains.Count);
            Inside(ref bag, Wardrobe.Bags.Count);
            if (Fit.Frame != (Frame)frame) fit = Wardrobe.FirstFit((Frame)frame).Number;
            return this;

            static void Inside(ref int number, int count) { if (number < 0 || number >= count) number = 0; }
        }

        public int this[Slot slot]
        {
            get => slot switch { Slot.Fit => fit, Slot.Hat => hat, Slot.Shades => shades, Slot.Chain => chain, Slot.Bag => bag, Slot.Colourway => colourway, _ => hatColour };
            set
            {
                switch (slot)
                {
                    case Slot.Fit: fit = value; break;
                    case Slot.Hat: hat = value; break;
                    case Slot.Shades: shades = value; break;
                    case Slot.Chain: chain = value; break;
                    case Slot.Bag: bag = value; break;
                    case Slot.Colourway: colourway = value; break;
                    case Slot.HatColour: hatColour = value; break;
                }
            }
        }

        /// <summary>Puts one thing on. A cap colour needs a cap to be seen on, so the basic cap comes with it.</summary>
        public CharacterProfile PutOn(WearItem item)
        {
            this[item.Slot] = item.Number;
            if (item.Slot == Slot.HatColour && hat == 0) hat = (int)People.Hat.FittedCap;
            return this;
        }

        /// <summary>Letters, digits, spaces and a few signs. Never longer than fits over a head. The server does the same.</summary>
        public static string CleanName(string typed)
        {
            var clean = new System.Text.StringBuilder();
            foreach (char c in typed ?? "")
            {
                bool gap = c == ' ';
                if (gap && (clean.Length == 0 || clean[^1] == ' ')) continue;
                if (gap || c < 128 && char.IsLetterOrDigit(c) || "_-.'".IndexOf(c) >= 0) clean.Append(c);
                if (clean.Length == LongestName) break;
            }
            string name = clean.ToString().Trim();
            return name.Length < ShortestName ? UsualName : name;
        }

        /// <summary>A whole new look, from what may be worn. The name stays.</summary>
        public void Shuffle(Random luck, Frame who, Func<WearItem, bool> may = null)
        {
            frame = (int)who;
            fit = Pick(Wardrobe.Fits.Where(f => f.Frame == who));
            colourway = luck.Next(3) == 0 ? 0 : Pick(Wardrobe.Dyes);
            hat = luck.Next(2) == 0 ? 0 : Pick(Wardrobe.Hats);
            hatColour = Pick(Wardrobe.HatDyes);
            shades = luck.Next(3) > 0 ? 0 : Pick(Wardrobe.Shades);
            chain = luck.Next(3) > 0 ? 0 : Pick(Wardrobe.Chains);
            bag = luck.Next(3) > 0 ? 0 : Pick(Wardrobe.Bags);

            int Pick(IEnumerable<WearItem> from)
            {
                WearItem[] fine = from.Where(i => may == null || may(i)).ToArray();
                return fine.Length == 0 ? from.First().Number : fine[luck.Next(fine.Length)].Number;
            }
        }

        /// <summary>Somebody from the neighborhood. The same number always gives the same person.</summary>
        public static CharacterProfile Local(int number)
        {
            var luck = new Random(number);
            var made = new CharacterProfile();
            made.Shuffle(luck, luck.Next(5) < 2 ? Frame.Female : Frame.Male);
            return made;
        }

        public string ToJson() => JsonUtility.ToJson(this);

        /// <summary>Null when it is not a profile at all.</summary>
        public static CharacterProfile FromJson(string saved)
        {
            if (string.IsNullOrEmpty(saved)) return null;
            try
            {
                var read = JsonUtility.FromJson<CharacterProfile>(saved);
                if (read == null) return null;
                // The old numbers meant other things.
                if (read.version < Version) read = new CharacterProfile { name = read.name, frame = read.frame, Old = true };
                return read.Tidy();
            }
            catch (ArgumentException) { return null; }
        }
    }

    /// <summary>Where the look is kept between visits.</summary>
    public interface IProfileStore
    {
        /// <summary>Null for somebody who never made a character.</summary>
        CharacterProfile Load();
        void Save(CharacterProfile profile);
    }

    public class LocalProfileStore : IProfileStore
    {
        readonly string key;
        public LocalProfileStore(string key = "LilYpsi.Character") => this.key = key;
        public CharacterProfile Load() => CharacterProfile.FromJson(PlayerPrefs.GetString(key, ""));
        public void Save(CharacterProfile profile)
        {
            PlayerPrefs.SetString(key, profile.ToJson());
            PlayerPrefs.Save();
        }
    }

    /// <summary>Remembers only until the game closes. For the tests.</summary>
    public class MemoryProfileStore : IProfileStore
    {
        string saved;
        public MemoryProfileStore(CharacterProfile made = null) { if (made != null) Save(made); }
        public CharacterProfile Load() => CharacterProfile.FromJson(saved);
        public void Save(CharacterProfile profile) => saved = profile.ToJson();
    }

    /// <summary>The player's own character. Everything that shows or sends it listens to Changed.</summary>
    public static class MyCharacter
    {
        static IProfileStore store;

        /// <summary>What the player owns. Stores call Closet.TryBuy.</summary>
        public static Closet Closet { get; private set; } = new(new MemoryClosetStore());

        public static CharacterProfile Mine { get; private set; } = new();
        /// <summary>False until the player has been through the Character Creator once.</summary>
        public static bool Made { get; private set; }
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            Changed = null;
            Load(new LocalProfileStore(), new LocalClosetStore());
        }

        public static void Load(IProfileStore from, IClosetStore owned = null)
        {
            store = from;
            Closet = new Closet(owned ?? new MemoryClosetStore());
            CharacterProfile saved = from.Load();
            // Somebody from before the new characters keeps their name, and picks a fit once.
            Made = saved != null && !saved.Old;
            Mine = Closet.Allow(saved ?? new CharacterProfile());
            Changed?.Invoke();
        }

        public static void Save(CharacterProfile profile)
        {
            Mine = Closet.Allow(profile.Copy().Tidy());
            Made = true;
            store.Save(Mine);
            Changed?.Invoke();
        }
    }
}
