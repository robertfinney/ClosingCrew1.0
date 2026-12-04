using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Product pallet delivered by the freight truck. Attack it to break it down into product boxes.
    /// </summary>
    public class ProductPallet : Hittable
    {
        public static readonly List<ProductPallet> Pallets = new List<ProductPallet>();

        public const int HitsToBreak = 3;
        public int hitsRemaining = HitsToBreak;
        bool broken;
        Transform visual;
        float wobble;

        protected override void OnEnable() { base.OnEnable(); Pallets.Add(this); }
        protected override void OnDisable() { base.OnDisable(); Pallets.Remove(this); }

        public override bool Targetable { get { return !broken; } }
        public override float HitRadius { get { return 0.9f; } }

        public static ProductPallet Spawn(Transform parent, Vector3 position)
        {
            GameObject go = Art.Empty("ProductPallet", parent, position);
            ProductPallet p = go.AddComponent<ProductPallet>();
            p.team = Team.Neutral;
            p.visual = Art.Empty("Visual", go.transform, position).transform;
            Material atlas = LotPropArt.AtlasOr(Art.Cardboard);
            p.deck = LotPropArt.Part("Pallet", p.visual, Vector3.zero, LotPropModels.Pallet(false), atlas).transform;
            p.boxes = new Transform[LotPropModels.PalletBoxCount];
            for (int i = 0; i < p.boxes.Length; i++)
                p.boxes[i] = LotPropArt.Part("Box", p.visual, LotPropModels.PalletBoxSlot(i), LotPropModels.PalletBox(), atlas).transform;
            p.wrap = LotPropArt.Part("Wrap", p.visual, Vector3.zero, LotPropModels.WrapBands(0), atlas).transform;
            Material film = LotPropArt.Fx("PalletFilm", null);
            if (film != null) p.film = LotPropArt.Part("WrapFilm", p.visual, Vector3.zero, LotPropModels.WrapFilm(0), film).transform;
            p.shownStage = 0;
            return p;
        }

        // ------------------------------------------------------------------ look: damage states (LEV-69)

        Transform deck, wrap, film;
        Transform[] boxes;
        int shownStage;

        /// <summary>How beaten the pallet looks: 0 wrapped, 1 wrap torn and the top boxes shoved, 2 wrap shredded, boxes
        /// knocked off and the deck cracked. Follows hitsRemaining (host and LAN client alike).</summary>
        int DamageStage { get { return Mathf.Clamp(HitsToBreak - hitsRemaining, 0, 2); } }

        void ShowDamage(int stage)
        {
            shownStage = stage;
            if (boxes == null) return;
            if (wrap != null) LotPropArt.SetMesh(wrap, LotPropModels.WrapBands(stage));
            if (film != null)
            {
                film.gameObject.SetActive(stage < 2);
                if (stage < 2) LotPropArt.SetMesh(film, LotPropModels.WrapFilm(stage));
            }
            if (deck != null) LotPropArt.SetMesh(deck, LotPropModels.Pallet(stage >= 2));
            for (int i = 0; i < boxes.Length; i++) Place(i, LotPropModels.PalletBoxSlot(i), Quaternion.identity);
            if (stage >= 1)
            {
                // The top layer gets shoved about as the wrap tears.
                Nudge(4, new Vector3(-0.06f, 0f, -0.07f), Quaternion.Euler(0f, 14f, 0f));
                Nudge(7, new Vector3(0.05f, 0f, 0.04f), Quaternion.Euler(0f, -9f, 0f));
            }
            if (stage >= 2)
            {
                // One top box knocked off onto the lot, one hanging half off the edge, the bottom layer splayed.
                Place(4, new Vector3(-1.05f, LotPropModels.PalletBoxW * 0.5f, -0.45f), Quaternion.Euler(0f, 32f, 90f));
                Nudge(5, new Vector3(0.22f, -0.05f, -0.1f), Quaternion.Euler(0f, -12f, -16f));
                Nudge(6, new Vector3(-0.04f, 0f, 0.06f), Quaternion.Euler(0f, 18f, 0f));
                Nudge(1, new Vector3(0.05f, 0f, -0.03f), Quaternion.Euler(0f, -7f, 0f));
            }
        }

        void Nudge(int i, Vector3 offset, Quaternion rot)
        {
            Place(i, LotPropModels.PalletBoxSlot(i) + offset, rot);
        }

        void Place(int i, Vector3 at, Quaternion rot)
        {
            if (boxes[i] == null) return;
            boxes[i].localPosition = at;
            boxes[i].localRotation = rot;
        }

        /// <summary>A broken-down pallet leaves its split planks and wrap shreds on the lot for a moment.</summary>
        void OnDestroy()
        {
            if (hitsRemaining > 0 || !gameObject.scene.isLoaded) return;
            Transform parent = transform.parent;
            if (parent != null && !parent.gameObject.activeInHierarchy) return;
            PalletDebris.Spawn(parent, transform.position, transform.rotation);
        }

        public override void ReceiveHit(float damage, Team attackerTeam, CrewMember attacker)
        {
            if (attackerTeam != Team.Crew || broken) return;
            hitsRemaining--;
            wobble = 0.25f;
            Sfx.Play(SfxId.Hit, 0.6f);
            if (hitsRemaining <= 0)
            {
                broken = true;
                for (int i = 0; i < GameConfig.BoxesPerPallet; i++)
                {
                    Vector3 offset = Quaternion.Euler(0f, i * 360f / GameConfig.BoxesPerPallet + 45f, 0f) * Vector3.forward * 1.2f;
                    ProductBox.Spawn(transform.parent, transform.position + offset);
                }
                GameManager.Post("Pallet broken down into product boxes.");
                Destroy(gameObject);
            }
        }

        /// <summary>LAN client: hits left as the host sends them; a hit wobbles the pallet.</summary>
        public void ApplyNet(int hits)
        {
            if (hits < hitsRemaining) wobble = 0.25f;
            hitsRemaining = hits;
        }

        void Update()
        {
            if (visual == null) return;
            if (DamageStage != shownStage) ShowDamage(DamageStage);
            if (wobble > 0f)
            {
                wobble -= Time.deltaTime;
                visual.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 60f) * 6f * wobble * 4f, 0f, 0f);
            }
            else visual.localRotation = Quaternion.identity;
        }
    }
}
