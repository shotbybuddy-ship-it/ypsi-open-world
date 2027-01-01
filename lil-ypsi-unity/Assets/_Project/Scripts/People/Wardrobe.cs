using System;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.Core;
using UnityEngine;

namespace LilYpsi.People
{
    /// <summary>The colours come last: they are sold and owned like everything else, but have no page of their own in the creator.</summary>
    public enum Slot { Fit, Hat, Shades, Chain, Bag, Colourway, HatColour }

    /// <summary>One thing to wear. What somebody owns is kept by id, what they wear is sent by number.</summary>
    public sealed class WearItem
    {
        public Slot Slot { get; internal set; }
        /// <summary>The place in its list. Saved and sent, so it never changes.</summary>
        public int Number { get; internal set; }
        /// <summary>Kept in the closet of every player, so it never changes either.</summary>
        public string Id { get; internal set; }
        public string Name { get; internal set; }
        /// <summary>In-game dollars, in the clothing shops.</summary>
        public int Price { get; internal set; }
        /// <summary>Everybody has it from the start: the starter set. Everything else is for sale.</summary>
        public bool Free { get; internal set; }
        /// <summary>Only for a fit: who it is for, and the character file it comes from.</summary>
        public Frame Frame { get; internal set; }
        public string File { get; internal set; }

        /// <summary>The same thing, but not free.</summary>
        public WearItem ForSale() { var copy = (WearItem)MemberwiseClone(); copy.Free = false; return copy; }
    }

    /// <summary>A colourway: one colour for the top and one for the bottoms. Skin, hair and shoes stay as they are.</summary>
    public readonly struct Colourway
    {
        public readonly string name;
        public readonly Color top, bottom;
        public Colourway(string name, Color top, Color bottom) => (this.name, this.top, this.bottom) = (name, top, bottom);
    }

    /// <summary>
    /// Everything there is to wear. A new thing goes at the END of its list, and its count goes up in LOOKS in
    /// Server/world.js. Something for sale has
    /// free: false; Closet.TryBuy does the rest. Free is only a small starter set.
    /// </summary>
    public static class Wardrobe
    {
        public static readonly IReadOnlyList<WearItem> Fits = List(Slot.Fit,
            Fit("fit.grey-sweatsuit", "Grey Sweatsuit", 120, Frame.Male, "Ch08", false),
            Fit("fit.blackout-hoodie", "Blackout Hoodie", 160, Frame.Male, "Ch06", false),
            Fit("fit.graphic-tee", "Graphic Tee", 60, Frame.Male, "Ch42"),
            Fit("fit.white-polo", "White Polo", 80, Frame.Male, "Ch01"),
            Fit("fit.button-up", "Button-Up", 90, Frame.Male, "Ch12", false),
            Fit("fit.crewneck", "Navy Crewneck", 110, Frame.Male, "Ch31", false),
            Fit("fit.blazer", "Downtown Blazer", 250, Frame.Male, "Ch23", false),
            Fit("fit.v-neck", "V-Neck & Cargos", 70, Frame.Male, "Remy"),
            Fit("fit.scrubs", "Hospital Scrubs", 75, Frame.Male, "Ch16", false),
            Fit("fit.cat-crewneck", "Cat Crewneck", 95, Frame.Female, "Ch02"),
            Fit("fit.white-tee", "White Tee & Denim", 85, Frame.Female, "Ch22"));

        public static readonly IReadOnlyList<WearItem> Hats = List(Slot.Hat, Thing("hat.none", "No Hat", 0), Thing("hat.fitted", "Fitted Cap", 35), Thing("hat.skully", "Skully", 20, false));
        public static readonly IReadOnlyList<WearItem> Shades = List(Slot.Shades, Thing("shades.none", "No Shades", 0), Thing("shades.dark", "Dark Shades", 40, false), Thing("shades.rimless", "Rimless Tinted", 90, false));
        public static readonly IReadOnlyList<WearItem> Chains = List(Slot.Chain, Thing("chain.none", "No Chain", 0), Thing("chain.gold", "Gold Cuban", 900, false), Thing("chain.silver", "Silver Cuban", 600, false));
        public static readonly IReadOnlyList<WearItem> Bags = List(Slot.Bag, Thing("bag.none", "No Bag", 0), Thing("bag.backpack", "Street Backpack", 55, false), Thing("bag.duffel", "Duffel Bag", 65, false));

        /// <summary>The first one is the fit as it was made.</summary>
        public static readonly IReadOnlyList<Colourway> Colourways = new[]
        {
            new Colourway("Original", Color.white, Color.white),
            new Colourway("Stealth Black", Hex("191A1D"), Hex("131416")),
            new Colourway("Charcoal", Hex("46494E"), Hex("2B2D31")),
            new Colourway("Navy", Hex("202C48"), Hex("181D2B")),
            new Colourway("Burgundy", Hex("561C26"), Hex("211E20")),
            new Colourway("Forest Green", Hex("28402E"), Hex("23241F")),
            new Colourway("Cream", Hex("CDC2AA"), Hex("7E725C")),
        };

        /// <summary>For caps and skullies. Worn street colours, nothing bright.</summary>
        public static readonly Color[] HatColours = { Hex("1B1C1F"), Hex("3A3D42"), Hex("8A8C8E"), Hex("D5D0C4"), Hex("232D44"), Hex("3C4A36"), Hex("5E2229"), Hex("A48C66"), Hex("A5502C"), Hex("B98A2F") };

        /// <summary>What the colourways are called, cost and are owned by, in the order of Colourways. One goes with every fit.</summary>
        public static readonly IReadOnlyList<WearItem> Dyes = List(Slot.Colourway,
            Thing("colour.original", "Original", 0), Thing("colour.stealth-black", "Stealth Black", 85, false), Thing("colour.charcoal", "Charcoal", 60, false), Thing("colour.navy", "Navy", 60, false),
            Thing("colour.burgundy", "Burgundy", 70, false), Thing("colour.forest-green", "Forest Green", 70, false), Thing("colour.cream", "Cream", 75, false));

        /// <summary>The same for HatColours. One goes with the cap and the skully.</summary>
        public static readonly IReadOnlyList<WearItem> HatDyes = List(Slot.HatColour,
            Thing("hatcolour.black", "Black", 0), Thing("hatcolour.charcoal", "Charcoal", 15, false), Thing("hatcolour.grey", "Grey", 15, false), Thing("hatcolour.bone", "Bone", 20, false), Thing("hatcolour.navy", "Navy", 15, false),
            Thing("hatcolour.olive", "Olive", 15, false), Thing("hatcolour.burgundy", "Burgundy", 20, false), Thing("hatcolour.khaki", "Khaki", 15, false), Thing("hatcolour.rust", "Rust", 25, false), Thing("hatcolour.gold", "Old Gold", 30, false));

        public static IReadOnlyList<WearItem> Of(Slot slot) => slot switch { Slot.Fit => Fits, Slot.Hat => Hats, Slot.Shades => Shades, Slot.Chain => Chains, Slot.Bag => Bags, Slot.Colourway => Dyes, _ => HatDyes };
        public static WearItem Find(string id) => Enum.GetValues(typeof(Slot)).Cast<Slot>().SelectMany(Of).FirstOrDefault(i => i.Id == id);
        /// <summary>What somebody new wears. Always free.</summary>
        public static WearItem FirstFit(Frame who) => Fits.First(f => f.Frame == who && f.Free);

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out Color c) ? c : Color.magenta;
        static WearItem Thing(string id, string name, int price, bool free = true) => new() { Id = id, Name = name, Price = price, Free = free };
        static WearItem Fit(string id, string name, int price, Frame who, string file, bool free = true) => new() { Id = id, Name = name, Price = price, Frame = who, File = file, Free = free };
        static WearItem[] List(Slot slot, params WearItem[] all)
        {
            for (int i = 0; i < all.Length; i++) (all[i].Slot, all[i].Number) = (slot, i);
            return all;
        }
    }

    /// <summary>Where the things a player bought are kept between visits.</summary>
    public interface IClosetStore
    {
        string[] Load();
        void Save(string[] ids);
    }

    public class LocalClosetStore : IClosetStore
    {
        [Serializable] class Kept { public int version = 1; public string[] owned = { }; }
        readonly string key;
        public LocalClosetStore(string key = "LilYpsi.Closet") => this.key = key;
        public string[] Load()
        {
            try { return JsonUtility.FromJson<Kept>(PlayerPrefs.GetString(key, "{}"))?.owned ?? Array.Empty<string>(); }
            catch (ArgumentException) { return Array.Empty<string>(); }
        }
        public void Save(string[] ids)
        {
            PlayerPrefs.SetString(key, JsonUtility.ToJson(new Kept { owned = ids }));
            PlayerPrefs.Save();
        }
    }

    public class MemoryClosetStore : IClosetStore
    {
        string[] saved;
        public MemoryClosetStore(params string[] owned) => saved = owned;
        public string[] Load() => saved;
        public void Save(string[] ids) => saved = ids;
    }

    /// <summary>What a player may wear: everything that is free, and what they bought.</summary>
    public class Closet
    {
        readonly IClosetStore store;
        readonly HashSet<string> owned;
        public event Action Changed;

        public Closet(IClosetStore store)
        {
            this.store = store;
            owned = new HashSet<string>(store.Load());
        }

        public bool Owns(WearItem item) => item.Free || owned.Contains(item.Id);
        public bool Owns(Slot slot, int number) => Owns(Wardrobe.Of(slot)[number]);

        /// <summary>A present, a prize, or after paying.</summary>
        public void Unlock(WearItem item)
        {
            if (Owns(item)) return;
            owned.Add(item.Id);
            store.Save(owned.OrderBy(i => i, StringComparer.Ordinal).ToArray());
            Changed?.Invoke();
        }

        /// <summary>For the stores: pays and unlocks. False when it is owned already or there is not enough cash.</summary>
        public bool TryBuy(WearItem item, Wallet wallet)
        {
            if (Owns(item) || !wallet.TryPay(item.Price)) return false;
            Unlock(item);
            return true;
        }

        /// <summary>Takes off what is not theirs.</summary>
        public CharacterProfile Allow(CharacterProfile p)
        {
            if (!Owns(Slot.Fit, p.fit)) p.fit = (Wardrobe.Fits.FirstOrDefault(f => f.Frame == (Frame)p.frame && Owns(f)) ?? Wardrobe.FirstFit((Frame)p.frame)).Number;
            if (!Owns(Slot.Hat, p.hat)) p.hat = 0;
            if (!Owns(Slot.Shades, p.shades)) p.shades = 0;
            if (!Owns(Slot.Chain, p.chain)) p.chain = 0;
            if (!Owns(Slot.Bag, p.bag)) p.bag = 0;
            if (!Owns(Slot.Colourway, p.colourway)) p.colourway = 0;
            if (!Owns(Slot.HatColour, p.hatColour)) p.hatColour = 0;
            return p;
        }
    }
}
