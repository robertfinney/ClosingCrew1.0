using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// "Create Cardboard Bales": crew drop carried cardboard here, then work the baler to compress it.
    /// </summary>
    public class Baler : TaskZone
    {
        public static Baler Instance;

        public int pending;
        public int bales;
        public Transform baleStack;

        protected override void OnEnable() { base.OnEnable(); Instance = this; }
        protected override void OnDisable() { base.OnDisable(); if (Instance == this) Instance = null; }

        public override bool IsAvailable { get { return pending > 0; } }
        public override string Label { get { return pending > 0 ? "Bale cardboard (" + pending + ")" : "Cardboard Baler"; } }

        public void Deposit(int count)
        {
            pending += count;
            Sfx.Play(SfxId.Pickup, 0.6f);
        }

        protected override void OnCompleted(CrewMember crew)
        {
            pending = 0;
            AddBale();
            GameManager.Post("Cardboard bale created.");
        }

        void AddBale()
        {
            if (baleStack != null)
                Art.Box("Bale", baleStack, new Vector3(0f, 0.35f + 0.72f * (bales % 3), 0f), new Vector3(1.1f, 0.7f, 0.8f), Art.Cardboard * 0.85f, false);
            bales++;
        }

        /// <summary>LAN client: the host's cardboard waiting and bales made.</summary>
        public void ApplyNet(int waiting, int baleCount)
        {
            pending = waiting;
            while (bales < baleCount) AddBale();
        }
    }
}
