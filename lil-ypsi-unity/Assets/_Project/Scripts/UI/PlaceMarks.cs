using System.Collections.Generic;
using LilYpsi.MapData;
using LilYpsi.Town;
using LilYpsi.Wayfinding;
using UnityEngine;

namespace LilYpsi.UI
{
    /// <summary>Gas stations, diners, clothing shops and the transit center on the minimap. Low on gas, the closest station stays at the edge. The big map draws its own.</summary>
    [DefaultExecutionOrder(60)] // after the map has moved
    public class PlaceMarks : MonoBehaviour
    {
        [SerializeField] Gps gps;
        [SerializeField] Minimap minimap;
        [SerializeField] FuelManager fuel;
        [SerializeField] Player.GetInAndOut player;
        [Tooltip("Copied for each place.")]
        [SerializeField] RectTransform gas, diner, transit, clothing;

        const float LowFrom = 20f, FarSize = 0.8f;
        readonly List<(RectTransform icon, CityMap.Place place)> marks = new();

        public IEnumerable<(RectTransform icon, CityMap.Place place)> Marks => marks;

        void Start()
        {
            foreach (CityMap.Place place in gps.Map.places)
            {
                RectTransform from = place.kind switch { CityMap.PlaceKind.Gas => gas, CityMap.PlaceKind.Diner => diner, CityMap.PlaceKind.Transit => transit, CityMap.PlaceKind.Clothing => clothing, _ => null };
                if (from == null) continue;
                RectTransform icon = Instantiate(from, from.parent);
                icon.SetSiblingIndex(from.GetSiblingIndex());
                marks.Add((icon, place));
            }
        }

        void LateUpdate()
        {
            Vector2 here = Gps.Flat(player.Current.position);
            RectTransform closest = null;
            float best = float.MaxValue;
            if (!player.Walking && fuel.Tank.Level <= LowFrom)
                foreach ((RectTransform icon, CityMap.Place place) in marks)
                    if (place.kind == CityMap.PlaceKind.Gas && (place.at - here).sqrMagnitude < best) (best, closest) = ((place.at - here).sqrMagnitude, icon);
            foreach ((RectTransform icon, CityMap.Place place) in marks)
            {
                Vector2 at = minimap.On(place.at, out bool outside);
                bool show = !outside || icon == closest;
                if (icon.gameObject.activeSelf != show) icon.gameObject.SetActive(show);
                if (!show) continue;
                icon.anchoredPosition = at;
                icon.localScale = Vector3.one * (outside ? FarSize : 1f);
            }
        }
    }
}
