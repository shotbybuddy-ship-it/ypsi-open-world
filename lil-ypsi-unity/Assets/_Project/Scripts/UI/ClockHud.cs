using LilYpsi.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>The time in the city, such as 4:30 PM.</summary>
    public class ClockHud : MonoBehaviour
    {
        [SerializeField] Text time;

        public string Words => time.text;

        void Update()
        {
            string words = CityClock.Words;
            if (time.text != words) time.text = words;
        }
    }
}
