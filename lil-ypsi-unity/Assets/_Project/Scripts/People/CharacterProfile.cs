using System;
using UnityEngine;
using Random = System.Random;

namespace LilYpsi.People
{
    public enum Frame { Male, Female }
    public enum Hair { Bald, BuzzCut, LowFade, Waves, HighTop, Afro, Cornrows, Twists, Locs, BoxBraids, AfroPuffs, Ponytail, Bob, SilkPress, TopBun }
    public enum Hat { None, FittedCap, BackwardsCap, Beanie, Durag, BucketHat, Headband }
    public enum Top { TShirt, TankTop, LongSleeve, Hoodie, TrackJacket, VarsityJacket, Puffer }
    public enum Bottoms { Jeans, BaggyJeans, CargoPants, Joggers, Shorts, Leggings }
    public enum Shoes { LowTops, HighTops, Runners, Slides, WorkBoots }

    /// <summary>
    /// Who somebody is and what they look like: the choices of the Character Creator. All of it is small numbers, so
    /// it is easy to save and to send to other players. Numbers that make no sense are put right by Tidy.
    /// To add a style: add it at the END of its list (old numbers are saved), give it a name below and shape it in BodyBuilder.
    /// </summary>
    [Serializable]
    public class CharacterProfile
    {
        public const int Version = 1, LongestName = 16, ShortestName = 2;
        public const string UsualName = "Ypsi Local";

        public int version = Version;
        public string name = UsualName;
        public int frame, skin = 6, hair = (int)Hair.LowFade, hairColour, hat, hatColour, top = (int)Top.Hoodie, topColour = 1, bottoms, bottomsColour = 5, shoes, shoesColour = 3;

        public static readonly string[] FrameNames = { "Male", "Female" };
        public static readonly string[] HairNames = { "Bald", "Buzz Cut", "Low Fade", "360 Waves", "High Top", "Afro", "Cornrows", "Short Twists", "Long Locs", "Box Braids", "Afro Puffs", "Ponytail", "Bob", "Silk Press", "Top Bun" };
        public static readonly string[] HatNames = { "No Hat", "Fitted Cap", "Backwards Cap", "Beanie", "Durag", "Bucket Hat", "Headband" };
        public static readonly string[] TopNames = { "T-Shirt", "Tank Top", "Long Sleeve", "Hoodie", "Track Jacket", "Varsity Jacket", "Puffer Jacket" };
        public static readonly string[] BottomsNames = { "Jeans", "Baggy Jeans", "Cargo Pants", "Joggers", "Shorts", "Leggings" };
        public static readonly string[] ShoesNames = { "Low Tops", "High Tops", "Runners", "Slides", "Work Boots" };

        public static readonly Color[] Skins = Colours("3B2219", "4A2C1F", "5C3825", "6E452E", "845437", "9A6744", "B07C55", "C79670", "DDB08C", "EBC7A8");
        public static readonly Color[] HairColours = Colours("14100E", "2A1B14", "46301F", "6B4328", "8C5A2E", "B98B4C", "8E8B87", "7A2E1C", "56202C", "29456B");
        /// <summary>Worn street colours, nothing bright.</summary>
        public static readonly Color[] Clothes = Colours("1B1C1F", "3A3D42", "77797C", "D5D0C4", "232D44", "3D5573", "3C4A36", "5E2229", "6B4A30", "A48C66", "A5502C", "B98A2F", "4A3560", "1F5A4A");

        public bool Female => frame == (int)Frame.Female;

        static Color[] Colours(params string[] hex) => Array.ConvertAll(hex, h => ColorUtility.TryParseHtmlString("#" + h, out Color c) ? c : Color.magenta);

        public CharacterProfile Copy() => (CharacterProfile)MemberwiseClone();

        /// <summary>Puts every number inside its list and cleans the name.</summary>
        public CharacterProfile Tidy()
        {
            version = Version;
            name = CleanName(name);
            Fit(ref frame, FrameNames.Length);
            Fit(ref skin, Skins.Length);
            Fit(ref hair, HairNames.Length);
            Fit(ref hairColour, HairColours.Length);
            Fit(ref hat, HatNames.Length);
            Fit(ref top, TopNames.Length);
            Fit(ref bottoms, BottomsNames.Length);
            Fit(ref shoes, ShoesNames.Length);
            Fit(ref hatColour, Clothes.Length);
            Fit(ref topColour, Clothes.Length);
            Fit(ref bottomsColour, Clothes.Length);
            Fit(ref shoesColour, Clothes.Length);
            return this;

            static void Fit(ref int number, int count) { if (number < 0 || number >= count) number = 0; }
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

        /// <summary>A whole new look, that goes together. The name stays.</summary>
        public void Shuffle(Random luck, Frame who)
        {
            Hair[] his = { Hair.BuzzCut, Hair.LowFade, Hair.Waves, Hair.HighTop, Hair.Afro, Hair.Cornrows, Hair.Twists, Hair.Locs }, hers = { Hair.Afro, Hair.Cornrows, Hair.Locs, Hair.BoxBraids, Hair.AfroPuffs, Hair.Ponytail, Hair.Bob, Hair.SilkPress, Hair.TopBun };
            frame = (int)who;
            skin = luck.Next(Skins.Length);
            hair = (int)(who == Frame.Male ? his[luck.Next(his.Length)] : hers[luck.Next(hers.Length)]);
            hairColour = luck.Next(luck.Next(3) == 0 ? HairColours.Length : 3);
            hat = luck.Next(2) == 0 ? 0 : luck.Next(HatNames.Length);
            top = luck.Next(TopNames.Length);
            bottoms = luck.Next(who == Frame.Male ? (int)Bottoms.Leggings : BottomsNames.Length);
            shoes = luck.Next(ShoesNames.Length);
            topColour = luck.Next(Clothes.Length);
            bottomsColour = bottoms <= (int)Bottoms.BaggyJeans ? new[] { 0, 1, 4, 5 }[luck.Next(4)] : new[] { 0, 1, 2, 4, 6, 9 }[luck.Next(6)];
            shoesColour = new[] { 0, 2, 3, 3, 7, 8 }[luck.Next(6)];
            hatColour = luck.Next(2) == 0 ? topColour : luck.Next(Clothes.Length);
        }

        /// <summary>Somebody from the neighborhood. The same number always gives the same person.</summary>
        public static CharacterProfile Local(int number)
        {
            var luck = new Random(number);
            var made = new CharacterProfile();
            made.Shuffle(luck, luck.Next(2) == 0 ? Frame.Male : Frame.Female);
            return made;
        }

        public string ToJson() => JsonUtility.ToJson(this);

        /// <summary>Null when it is not a profile at all.</summary>
        public static CharacterProfile FromJson(string saved)
        {
            if (string.IsNullOrEmpty(saved)) return null;
            try { return JsonUtility.FromJson<CharacterProfile>(saved)?.Tidy(); }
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

        public static CharacterProfile Mine { get; private set; } = new();
        /// <summary>False until the player has been through the Character Creator once.</summary>
        public static bool Made { get; private set; }
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            Changed = null;
            Load(new LocalProfileStore());
        }

        public static void Load(IProfileStore from)
        {
            store = from;
            CharacterProfile saved = from.Load();
            Made = saved != null;
            Mine = saved ?? new CharacterProfile();
            Changed?.Invoke();
        }

        public static void Save(CharacterProfile profile)
        {
            Mine = profile.Copy().Tidy();
            Made = true;
            store.Save(Mine);
            Changed?.Invoke();
        }
    }
}
