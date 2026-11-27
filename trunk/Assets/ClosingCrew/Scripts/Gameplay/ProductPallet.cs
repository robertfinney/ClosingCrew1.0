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
            Art.TileBox("Pallet", p.visual, new Vector3(0f, 0.08f, 0f), new Vector3(1.4f, 0.16f, 1.4f), VoxelTile.PalletWood, Color.white);
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0) ? -0.35f : 0.35f;
                float z = (i < 2) ? -0.35f : 0.35f;
                Art.TileBox("Box", p.visual, new Vector3(x, 0.47f, z), new Vector3(0.66f, 0.62f, 0.66f), VoxelTile.CardboardPrint, Color.white);
            }
            Art.TileBox("Wrap", p.visual, new Vector3(0f, 0.95f, 0f), new Vector3(1.38f, 0.3f, 1.38f), VoxelTile.Frost, new Color(0.85f, 0.9f, 0.95f));
            return p;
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
            if (wobble > 0f)
            {
                wobble -= Time.deltaTime;
                visual.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 60f) * 6f * wobble * 4f, 0f, 0f);
            }
            else visual.localRotation = Quaternion.identity;
        }
    }
}
