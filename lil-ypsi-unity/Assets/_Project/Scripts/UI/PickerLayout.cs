using UnityEngine;

namespace LilYpsi.UI
{
    /// <summary>
    /// Fits the neighborhood cards in any window: three, two or one beside each other, lower cards when
    /// there is little height, and everything smaller when that is still too big.
    /// </summary>
    public class PickerLayout : MonoBehaviour
    {
        public const float Wide = 332f;
        const float Top = 142f, Edge = 14f;

        [Tooltip("Holds everything, in the middle of the screen.")]
        [SerializeField] RectTransform content;
        [SerializeField] RectTransform[] cards;
        [SerializeField] RectTransform start, credits;

        Vector2 room;

        /// <summary>How many cards are beside each other now.</summary>
        public int Columns { get; private set; }

        public struct Plan
        {
            public int columns;
            public float card, gap, scale;
            public Vector2 size;
            public bool Low => card < 90f;
            public float Words => columns == 3 ? 30f : columns == 2 ? 50f : 74f;
            public float Small => columns == 3 ? 22f : columns == 2 ? 22f : 40f;
        }

        /// <summary>The way that shows the cards biggest.</summary>
        public static Plan Best(Vector2 room, int count)
        {
            Plan best = default;
            foreach ((int columns, float card) in new[] { (3, 112f), (3, 64f), (2, 112f), (2, 64f), (1, 64f) })
            {
                var plan = new Plan { columns = columns, card = card, gap = card < 90f ? 9f : 16f };
                int rows = (count + columns - 1) / columns;
                plan.size = new Vector2(columns * (Wide + plan.gap) - plan.gap, Top + rows * (card + plan.gap) + 8f + plan.Words + 14f + plan.Small);
                plan.scale = Mathf.Min(1f, (room.x - 2f * Edge) / plan.size.x, (room.y - 2f * Edge) / plan.size.y);
                if (plan.scale > best.scale + 0.02f) best = plan;
            }
            return best;
        }

        void OnEnable() => room = Vector2.zero;

        void LateUpdate()
        {
            Vector2 now = ((RectTransform)content.parent).rect.size;
            if (now != room) Arrange(now);
        }

        void Arrange(Vector2 space)
        {
            room = space;
            Plan plan = Best(space, cards.Length);
            Columns = plan.columns;
            content.sizeDelta = plan.size;
            content.localScale = Vector3.one * plan.scale;
            float next = plan.Low ? 29f : 38f, top = plan.Low ? 3f : 20f;
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i].sizeDelta = new Vector2(Wide, plan.card);
                cards[i].anchoredPosition = new Vector2(i % plan.columns * (Wide + plan.gap), -Top - i / plan.columns * (plan.card + plan.gap));
                Move(cards[i].GetChild(0), -top);
                Move(cards[i].GetChild(1), -top - next);
            }
            Line(start, plan.Small + 14f, plan.Words);
            Line(credits, 0f, plan.Small);

            static void Move(Transform words, float y)
            {
                var r = (RectTransform)words;
                r.anchoredPosition = new Vector2(r.anchoredPosition.x, y);
            }
            static void Line(RectTransform r, float up, float high)
            {
                r.anchoredPosition = new Vector2(0f, up);
                r.sizeDelta = new Vector2(0f, high);
            }
        }
    }
}
