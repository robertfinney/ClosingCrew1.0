using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The rig of an item prefab (Item Generator Pipeline). Hierarchy built by Closing Crew > Item Pipeline > Build All:
    /// <code>
    /// CandyBar2      ItemPickup, ItemVisual, Animator (Item.controller or a Use override)
    ///   Shadow       soft drop shadow, flat on the ground
    ///   Glow         loot glow ring, flat on the ground (pulsed here)
    ///   Visual       CharacterBillboard: stands the sprite card up facing the ortho camera
    ///     Motion     animated: idle bob and 2D wobble, pickup pop, use squash / throw arc / swing
    ///       Sprite   SpriteRenderer, world_&lt;ID&gt; (pivot = the item's base)
    /// </code>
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
        [Range(0f, 1f)] public float glowAlpha = 0.6f;
        public float glowPulseSpeed = 2.4f;
        [Tooltip("Start the Idle loop at a random point so a row of items does not bob in step.")]
        public bool randomIdlePhase = true;

        Color glowBase = Color.white;
        float phase;

        public static UseStyle StyleOf(ItemDefinition d)
        {
            if (d == null || d.kind != ItemKind.Weapon) return UseStyle.Consume;
            if (d.IsFirebomb) return UseStyle.Throw;
            return d.weaponType == "Ranged" ? UseStyle.Fire : UseStyle.Swing;
        }

        /// <summary>Loot glow colour: the item's CSV colour pulled toward the HUD gold, so dark items (Riot Armor) still glow.</summary>
        public static Color GlowColor(ItemDefinition d)
        {
            Color c;
            if (d == null || string.IsNullOrEmpty(d.color) || !ColorUtility.TryParseHtmlString(d.color, out c)) c = UiSkin.GoldBright;
            c = Color.Lerp(c, UiSkin.GoldBright, 0.55f);
            c.a = 1f;
            return c;
        }

        void OnEnable()
        {
            phase = Random.value * Mathf.PI * 2f;
            glowBase = GlowColor(definition);
            SetGlow(lootGlow);
            if (Application.isPlaying && randomIdlePhase && animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
                animator.Play(IdleState, 0, Random.value);
        }

        /// <summary>Shows a definition's world sprite and glow colour.</summary>
        public void Apply(ItemDefinition d)
        {
            definition = d;
            if (sprite != null) sprite.sprite = d != null ? d.worldSprite : null;
            glowBase = GlowColor(d);
            SetGlow(lootGlow);
        }

        public void SetGlow(bool on)
        {
            lootGlow = on;
            if (glow == null) return;
            glow.enabled = on;
            Color c = glowBase;
            c.a = glowAlpha;
            glow.color = c;
        }

        void Update()
        {
            if (glow == null || !lootGlow) return;
            Color c = glowBase;
            c.a = glowAlpha * (0.65f + 0.35f * Mathf.Sin(Time.time * glowPulseSpeed + phase));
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
