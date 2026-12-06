using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The rig of an item prefab (Item Generator Pipeline). Hierarchy built by Closing Crew > Item Pipeline > Build All:
    /// <code>
    /// CandyBar2      ItemPickup, ItemVisual, Animator (Item.controller or a Use override)
    ///   Shadow       flat on the ground (scaled by the clips)
    ///     Fx         SpriteRenderer item_shadow, sized to the item's footprint
    ///   Glow         flat on the ground, above the shadow (scaled by the clips)
    ///     Fx         SpriteRenderer loot_glow ring, sized to the footprint (pulsed here)
    ///   Visual       ItemCard: stands the sprite card up facing the ortho camera (no raycasts)
    ///     Motion     animated: idle bob and 2D wobble, pickup pop, use squash / throw arc / swing
    ///       Sprite   SpriteRenderer, world_&lt;ID&gt; (pivot = the item's base)
    /// </code>
    /// LootDrop spawns this prefab in game (ItemDefinition.prefab); shelves and baskets use bare ItemCard sprites.
    /// Clips (Art/Items/Animations): Idle loops (bob + a slow wobble about the base: a flat sprite never spins edge-on),
    /// Pickup pops up then shrinks out, Use squashes and stretches (eat / drink / put on), throws in an arc with a spin
    /// (Vodka Firebomb), swings (melee) or recoils (Shock Rifle).
    /// </summary>
    [DisallowMultipleComponent]
    public class ItemVisual : MonoBehaviour
    {
        public const string IdleState = "Idle", PickupState = "Pickup", UseState = "Use";
        public static readonly int PickupParam = Animator.StringToHash("Pickup");
        public static readonly int UseParam = Animator.StringToHash("Use");
        /// <summary>Bool: while set, Pickup holds its last (shrunk-out) frame instead of returning to Idle.</summary>
        public const string CollectedParamName = "Collected";
        public static readonly int CollectedParam = Animator.StringToHash(CollectedParamName);
        /// <summary>Rest height of the Motion bone: the sprite floats just above its shadow.</summary>
        public const float RestLift = 0.06f;
        /// <summary>Length of the Pickup clip (ItemPickup destroys a collected item after it).</summary>
        public const float PickupLength = 0.45f;
        /// <summary>Widest drop shadow and loot glow ring (world units): under a long weapon the glow stays a pickup
        /// ring rather than an effect marker (D3). R7: the rings follow the loot-scaled sprite (ItemPipelineBuilder.ShadowWidth),
        /// so the caps grew with it (were 0.6 / 0.8); a product's glow is about 1.0.</summary>
        public const float ShadowMax = 0.75f, GlowMax = 1.0f;
        /// <summary>Peak glow scale of the Pickup clip (was 1.6).</summary>
        public const float PickupGlowSwell = 1.2f;
        /// <summary>Heights of the flat shadow and glow over the ground: the glow clearly above the shadow (D5).</summary>
        public const float ShadowHeight = 0.01f, GlowHeight = 0.025f;
        /// <summary>Juice pass 2 (A24): loot on the ground is drawn at least this long (world units of art, without the
        /// sprite's margin): 28 px at ortho 12 on a 1080p screen, so bottles, cans and short weapons don't blur into blobs
        /// at play zoom. Shelf stock and baskets are bare ItemCards and keep the true size. R7: 0.63 (0.62 measured 27.9 px).</summary>
        public const float LootLongSide = 0.63f;
        /// <summary>Largest loot scale-up (the smallest item, the Box Cutter, needs 1.73).</summary>
        public const float LootScaleMax = 1.75f;
        /// <summary>Transparent margin round a world sprite's art: generate_item_parts MARGIN + WORLD_PAD (19 art units; R7: the
        /// loot rim grew to 6-8 units, was 14).</summary>
        public const float WorldSpriteMargin = 0.095f;

        /// <summary>Which Use clip an item plays (its controller: Item.controller or one of its overrides).</summary>
        public enum UseStyle { Consume, Throw, Swing, Fire }

        public ItemDefinition definition;
        public Animator animator;
        public Transform motion;
        public SpriteRenderer sprite;
        public SpriteRenderer shadow;
        public SpriteRenderer glow;
        [Tooltip("Pulse the loot glow ring under the item (switch off on shelves, carts and baskets).")]
        public bool lootGlow = true;
        [Tooltip("Peak alpha of the loot glow ring (A24: 0.4, was 0.6, so the ring no longer outshouts the item).")]
        [Range(0f, 1f)] public float ringAlpha = 0.4f;   // renamed from glowAlpha so prefabs drop the old serialized 0.6
        public float glowPulseSpeed = 2.4f;
        [Tooltip("Draw the item at loot size (A24, LootScale) rather than its true shelf size.")]
        public bool lootSize = true;
        [Tooltip("Start the Idle loop at a random point so a row of items does not bob in step.")]
        public bool randomIdlePhase = true;

        Color glowBase = Color.white;
        float phase;

        /// <summary>Peak alpha of the loot glow ring (<see cref="ringAlpha"/>).</summary>
        public float glowAlpha { get { return ringAlpha; } }

        public static UseStyle StyleOf(ItemDefinition d)
        {
            if (d == null || d.kind != ItemKind.Weapon) return UseStyle.Consume;
            if (d.IsFirebomb) return UseStyle.Throw;
            WeaponDef w = d.Weapon;
            if (w != null && w.cls == WeaponClass.Thrown) return UseStyle.Throw; // throwing knives, rotten avocados (LEV-65)
            return d.weaponType == "Ranged" ? UseStyle.Fire : UseStyle.Swing;
        }

        /// <summary>Items whose CSV colour is darker than this (Wine, Riot Armor, Crowbar) are dark on the night lot:
        /// their glow is what carries them, so it is brighter and stronger (D10).</summary>
        public const float DarkLuminance = 0.22f;
        /// <summary>No loot glow is darker than this luminance.</summary>
        public const float MinGlowLuminance = 0.62f;
        /// <summary>Glow alpha multiplier for dark items.</summary>
        public const float DarkGlowBoost = 1.45f;

        public static float Luminance(Color c) { return 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b; }

        static Color CsvColor(ItemDefinition d)
        {
            Color c;
            if (d == null || string.IsNullOrEmpty(d.color) || !ColorUtility.TryParseHtmlString(d.color, out c)) c = UiSkin.GoldBright;
            return c;
        }

        /// <summary>True for an item that is hard to see on the dark lot (CSV colour below <see cref="DarkLuminance"/>).</summary>
        public static bool IsDark(ItemDefinition d) { return d != null && Luminance(CsvColor(d)) < DarkLuminance; }

        /// <summary>Loot glow colour: the item's CSV colour pulled toward the HUD gold, further for dark items, so every
        /// glow is at least <see cref="MinGlowLuminance"/> bright.</summary>
        public static Color GlowColor(ItemDefinition d)
        {
            Color gold = UiSkin.GoldBright;
            Color c = Color.Lerp(CsvColor(d), gold, 0.55f);
            float l = Luminance(c), lg = Luminance(gold);
            if (l < MinGlowLuminance && lg > l) c = Color.Lerp(c, gold, Mathf.Clamp01((MinGlowLuminance - l) / (lg - l)));
            c.a = 1f;
            return c;
        }

        /// <summary>Peak glow alpha: <see cref="glowAlpha"/>, boosted for dark items.</summary>
        public float GlowAlphaFor(ItemDefinition d) { return IsDark(d) ? Mathf.Min(1f, glowAlpha * DarkGlowBoost) : glowAlpha; }

        /// <summary>Scale of a world sprite lying as loot: up to <see cref="LootScaleMax"/> so its art is at least
        /// <see cref="LootLongSide"/> long; 1 for anything already that long.</summary>
        public static float LootScale(Sprite world)
        {
            if (world == null) return 1f;
            Vector2 size = world.bounds.size;
            float art = Mathf.Max(size.x, size.y) - 2f * WorldSpriteMargin;
            return art <= 0f ? 1f : Mathf.Clamp(LootLongSide / art, 1f, LootScaleMax);
        }

        float peakAlpha = 0.4f;

        void OnEnable()
        {
            phase = Random.value * Mathf.PI * 2f;
            glowBase = GlowColor(definition);
            peakAlpha = GlowAlphaFor(definition);
            SetGlow(lootGlow);
            ApplyLootSize();
            if (Application.isPlaying && randomIdlePhase && animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
                animator.Play(IdleState, 0, Random.value);
        }

        /// <summary>Shows a definition's world sprite and glow colour.</summary>
        public void Apply(ItemDefinition d)
        {
            definition = d;
            if (sprite != null) sprite.sprite = d != null ? d.worldSprite : null;
            glowBase = GlowColor(d);
            peakAlpha = GlowAlphaFor(d);
            SetGlow(lootGlow);
            ApplyLootSize();
        }

        /// <summary>Sizes the sprite (not the animated Motion bone, so the clips still squash and pop it): loot size
        /// while <see cref="lootSize"/> is set, else the true size.</summary>
        public void ApplyLootSize()
        {
            if (sprite != null) sprite.transform.localScale = Vector3.one * (lootSize ? LootScale(sprite.sprite) : 1f);
        }

        public void SetGlow(bool on)
        {
            lootGlow = on;
            if (glow == null) return;
            glow.enabled = on;
            Color c = glowBase;
            c.a = peakAlpha;
            glow.color = c;
        }

        void Update()
        {
            if (glow == null || !lootGlow) return;
            Color c = glowBase;
            c.a = peakAlpha * (0.65f + 0.35f * Mathf.Sin(Time.time * glowPulseSpeed + phase));
            glow.color = c;
        }

        /// <summary>Pop up, then shrink out (the crew picked it up). Unless collected, the item pops back afterwards
        /// (the review replays it).</summary>
        public void PlayPickup(bool collected = false)
        {
            if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null) animator.SetBool(CollectedParam, collected);
            Fire(PickupParam);
        }

        /// <summary>Eat / drink / put on, throw, swing or fire: the clip of <see cref="StyleOf"/>.</summary>
        public void PlayUse() { Fire(UseParam); }

        void Fire(int id)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
            animator.ResetTrigger(PickupParam);
            animator.ResetTrigger(UseParam);
            animator.SetTrigger(id);
        }

        /// <summary>True while the animator is in (or blending into) a state.</summary>
        public bool InState(string state)
        {
            if (animator == null || !animator.isActiveAndEnabled) return false;
            return animator.GetCurrentAnimatorStateInfo(0).IsName(state) || animator.GetNextAnimatorStateInfo(0).IsName(state);
        }
    }
}
