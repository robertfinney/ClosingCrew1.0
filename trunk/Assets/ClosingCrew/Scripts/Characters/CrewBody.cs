using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The generated crew sprite body (Character Generator Pipeline) on a game <see cref="CrewMember"/>. The prototype
    /// CrewMember stays the brain: input, movement, tasks, carrying, carts, shop, combat and progression. The body is
    /// the prefab's rigged "Visual" (CharacterRig, Animator, SortingGroup, CharacterBillboard) and shadow, re-parented
    /// onto the crew member; the prefab's own CrewMemberInput, CharacterController and Health are never woken.
    /// Each frame it turns the crew member's state into animation: idle / walk at ground speed, attack, dodge,
    /// working a task (Action), pushing a cart, pickup, use item and downed, plus the 8-way face / profile /
    /// back-of-head views, hit flash, and the equipped weapon and armour sprites.
    /// </summary>
    public class CrewBody : MonoBehaviour
    {
        public CharacterRig rig;
        public Animator animator;
        public CrewMember crew;
        /// <summary>Male or female body, from the applied appearance (picks the death sound).</summary>
        public BodyType bodyType;

        Vector3 lastPosition;
        bool wasDodging;
        byte lastSwings;
        static readonly int AttackState = Animator.StringToHash("Attack");
        /// <summary>Blend into a fresh swing (the controller's Any State to Attack transition uses the same).</summary>
        const float AttackBlend = 0.05f;
        float hitFlash;

        /// <summary>The look a player slot gets: the appearance saved by the CharacterEditor if there is one, otherwise
        /// the slot's details from the old IMGUI creator (kept for older saves), mapped onto the generated crew elements.</summary>
        /// <param name="appearanceJson">A look sent over LAN: when not null it replaces this PC's saved look for the
        /// slot ("" = no CharacterEditor look, so the details are mapped instead).</param>
        public static CharacterAppearance AppearanceFor(int slot, CrewDetails d, string appearanceJson = null)
        {
            CharacterAppearance saved;
            if (appearanceJson == null)
            {
                if (CharacterAppearance.TryLoad(slot, out saved)) return saved;
            }
            else if (appearanceJson.Length > 0)
            {
                try
                {
                    saved = JsonUtility.FromJson<CharacterAppearance>(appearanceJson);
                    if (saved != null) return saved;
                }
                catch (System.Exception) { } // a malformed look falls back to the details
            }
            CharacterAppearance a = CharacterAppearance.Presets[slot % CharacterAppearance.Presets.Length].Clone();
            if (d == null) return a;
            EyeColor[] eyes = { EyeColor.Brown, EyeColor.Blue, EyeColor.Green, EyeColor.Hazel, EyeColor.Grey };
            SkinColor[] skins = { SkinColor.White, SkinColor.LightPink, SkinColor.Tan, SkinColor.LightBrown, SkinColor.DarkBrown, SkinColor.Black };
            HairStyle[] styles = { HairStyle.Bald, HairStyle.Shaved, HairStyle.Mohawk, HairStyle.LongHair, HairStyle.CornRows };
            HairColor[] hairs = { HairColor.Black, HairColor.Brown, HairColor.Blonde, HairColor.Red, HairColor.Grey, HairColor.Blue };
            FacialHairStyle[] facial = { FacialHairStyle.Shaved, FacialHairStyle.Mustache, FacialHairStyle.Goatee, FacialHairStyle.ShortBeard };
            a.eyes = eyes[Mathf.Clamp(d.eye, 0, eyes.Length - 1)];
            a.skin = skins[Mathf.Clamp(d.skin, 0, skins.Length - 1)];
            a.hairStyle = styles[Mathf.Clamp(d.hairStyle, 0, styles.Length - 1)];
            a.hairColor = hairs[Mathf.Clamp(d.hairColor, 0, hairs.Length - 1)];
            a.facialHair = a.body == BodyType.Female ? FacialHairStyle.Shaved : facial[Mathf.Clamp(d.facialHair, 0, facial.Length - 1)];
            return a;
        }

        /// <summary>Gives a crew member a generated sprite body (null when no CrewPrefabSet is available).</summary>
        public static CrewBody Attach(CrewMember crew, int slot, CrewDetails details, string appearanceJson = null)
        {
            CrewPrefabSet set = CrewPrefabSet.Load();
            if (set == null || set.characters == null || set.characters.Length == 0) return null;
            GameObject prefab = set.characters[slot % set.characters.Length];
            if (prefab == null) return null;

            // Instantiate under an inactive holder so the prefab's own CrewMemberInput / Health never wake up.
            GameObject holder = new GameObject("Crew Body Holder");
            holder.SetActive(false);
            GameObject inst = Instantiate(prefab, holder.transform);
            Transform visual = inst.transform.Find("Visual");
            Transform shadow = inst.transform.Find("Shadow");
            if (visual == null) { DestroyImmediate(holder); return null; }
            if (shadow != null) shadow.SetParent(crew.transform, false);
            visual.SetParent(crew.transform, false);
            DestroyImmediate(holder);

            CrewBody b = crew.gameObject.AddComponent<CrewBody>();
            b.crew = crew;
            b.rig = visual.GetComponent<CharacterRig>();
            b.animator = visual.GetComponent<Animator>();
            CharacterAppearance look = AppearanceFor(slot, details, appearanceJson);
            b.bodyType = look.body;
            b.rig.ApplyAppearance(look);
            b.lastPosition = crew.transform.position;
            b.lastSwings = crew.Swings;
            return b;
        }

        static readonly string[] HeadParts = { "Head", "HairBack", "HairFront" };

        /// <summary>
        /// World points along the visible top edge of the head and hair as drawn now (the sprites' transparent
        /// margin above the art is left out, using the library's measured insets). False if nothing is drawn.
        /// </summary>
        public bool GetHeadTopPoints(List<Vector3> points)
        {
            points.Clear();
            if (rig == null) return false;
            CharacterPartLibrary lib = rig.library;
            for (int i = 0; i < HeadParts.Length; i++)
            {
                SpriteRenderer r = rig.Part(HeadParts[i]);
                if (r == null || r.sprite == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                Bounds b = r.sprite.bounds; // local to the renderer
                float inset = lib != null ? lib.TopInset(r.sprite) : 0f;
                float y = b.max.y - inset * b.size.y;
                points.Add(r.transform.TransformPoint(new Vector3(b.min.x, y, 0f)));
                points.Add(r.transform.TransformPoint(new Vector3(b.center.x, y, 0f)));
                points.Add(r.transform.TransformPoint(new Vector3(b.max.x, y, 0f)));
            }
            return points.Count > 0;
        }

        void Start()
        {
            if (crew != null && crew.health != null) crew.health.Damaged += OnDamaged;
            if (crew != null) crew.Acted += OnActed;
        }

        void OnDestroy()
        {
            if (crew != null && crew.health != null) crew.health.Damaged -= OnDamaged;
            if (crew != null) crew.Acted -= OnActed;
        }

        /// <summary>White-then-cream hit flash and a hit-stop on this body: 50 ms for a light hit, 80 ms for a heavy one
        /// (R2 / A29, the same rule as the enemies: EnemyController.IsHeavyHit). LAN clients get it too: the host's
        /// health drop raises Damaged through Health.SetReplicated with the same amount.</summary>
        void OnDamaged(Health h, float amount)
        {
            hitFlash = CrewMemberInput.HitFlashTime;
            if (rig == null) return;
            rig.Flash(1f);
            rig.HitStop(EnemyController.IsHeavyHit(amount, h != null ? h.max : 10f) ? CharacterRig.HeavyHitStopTime : CharacterRig.HitStopTime);
        }

        void OnActed(CrewMember c, string action)
        {
            if (action == "Pickup") Trigger(CrewMemberInput.PickupParam);
            else if (action == "UseItem") Trigger(CrewMemberInput.UseItemParam);
        }

        WeaponDef gearWeapon;
        ArmorDef gearArmor;
        bool gearSet, showingFirebomb;

        /// <summary>The weapon shown on the Weapon bone now (the firebomb shows while a Vodka throw charges).</summary>
        public Sprite WeaponSprite { get { SpriteRenderer r = rig != null ? rig.Part("Weapon") : null; return r != null ? r.sprite : null; } }
        public Sprite ArmorSprite { get { SpriteRenderer r = rig != null ? rig.Part("Armor") : null; return r != null ? r.sprite : null; } }
        /// <summary>The sprite drawn on a body-part slot now (HairFront, Sleeve_L, Thigh_R, ...), or null when hidden.</summary>
        public Sprite PartSprite(string slot) { SpriteRenderer r = rig != null ? rig.Part(slot) : null; return r != null && r.enabled ? r.sprite : null; }

        /// <summary>
        /// Shows the equipped weapon and armour as the crew rig's gear sprites: each item's gear sprite and hold angle
        /// from the ItemLibrary (the Shock Rifle and Alien Plating have their own). Without the library, the character
        /// library's sprites by catalog ID, as before.
        /// </summary>
        public void SetGear(WeaponDef weapon, ArmorDef armor)
        {
            gearWeapon = weapon;
            gearArmor = armor;
            gearSet = true;
            ApplyGear();
        }

        // Fallback without the ItemLibrary: the character pipeline's gear sprites (no Shock Rifle; alien plating = riot armour).
        static readonly string[] FallbackWeaponIds = { "BoxCutter", "BaseballBat", "Crowbar", "FireAxe" };
        static readonly string[] FallbackWeaponSprites = { "weapon_boxcutter", "weapon_bat", "weapon_crowbar", "weapon_fireaxe" };
        static readonly float[] FallbackWeaponHolds = { -30f, -35f, -35f, -30f };

        void ApplyGear()
        {
            if (rig == null) return;
            Sprite ws = null;
            float hold = 0f;
            bool found = showingFirebomb && ItemSprites.FirebombGear(out ws, out hold);
            if (!found) found = ItemSprites.Gear(gearWeapon, out ws, out hold);
            if (!found) FallbackWeapon(gearWeapon, out ws, out hold);
            rig.SetGear("Weapon", ws, hold);
            Sprite a = ItemSprites.Gear(gearArmor);
            if (a == null && gearArmor != null && rig.library != null)
                a = rig.library.Get(ItemCatalog.IdOf(gearArmor) == "SafetyVest" ? "armor_vest" : "armor_riot");
            rig.SetGear("Armor", a);
            // LEV-65: helmets, sleeves and leg armor on the body parts ArmorDef.covers lists.
            rig.DressArmor(ItemSprites.Def(gearArmor), a);
        }

        void FallbackWeapon(WeaponDef weapon, out Sprite sprite, out float hold)
        {
            sprite = null;
            hold = -30f;
            if (weapon == null || rig.library == null) return;
            int i = System.Array.IndexOf(FallbackWeaponIds, ItemCatalog.IdOf(weapon));
            if (i < 0 && !weapon.ranged) i = 2; // other melee loot: the crowbar
            if (i < 0) return;
            sprite = rig.library.Get(FallbackWeaponSprites[i]);
            hold = FallbackWeaponHolds[i];
        }

        /// <summary>True while any of the crew member's item keys is charging a throw.</summary>
        bool ChargingThrow()
        {
            for (int i = 0; i < GameConfig.CrewItemSlots; i++) if (crew.ThrowCharge(i) > 0f) return true;
            return false;
        }

        void Trigger(int id)
        {
            if (animator == null || !animator.isActiveAndEnabled) return;
            animator.ResetTrigger(CrewMemberInput.AttackParam);
            animator.ResetTrigger(CrewMemberInput.DodgeParam);
            animator.ResetTrigger(CrewMemberInput.PickupParam);
            animator.ResetTrigger(CrewMemberInput.UseItemParam);
            animator.SetTrigger(id);
        }

        /// <summary>
        /// Starts the Attack clip from its first frame now, also over a running swing or mid-blend. A trigger waits
        /// while the Animator is blending (walk / idle, a swing's exit) and two swings in one blend merged into one,
        /// so swings could go unanimated; a direct cross-fade cannot be dropped.
        /// </summary>
        void PlayAttack()
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
            animator.ResetTrigger(CrewMemberInput.AttackParam);
            animator.ResetTrigger(CrewMemberInput.DodgeParam);
            animator.ResetTrigger(CrewMemberInput.PickupParam);
            animator.ResetTrigger(CrewMemberInput.UseItemParam);
            animator.CrossFadeInFixedTime(AttackState, AttackBlend, 0, 0f);
        }

        /// <summary>Attack clips started for swings (tests).</summary>
        public int AttacksPlayed { get; private set; }

        void LateUpdate()
        {
            if (crew == null || rig == null) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-5f);
            Vector3 delta = crew.transform.position - lastPosition;
            delta.y = 0f;
            lastPosition = crew.transform.position;
            float speed = Time.deltaTime > 0f ? delta.magnitude / dt : 0f;
            bool alive = crew.IsAlive;
            bool dodging = crew.IsDodging;

            if (crew.Swings != lastSwings)
            {
                lastSwings = crew.Swings;
                if (alive) { PlayAttack(); AttacksPlayed++; }
            }
            if (dodging && !wasDodging && alive) Trigger(CrewMemberInput.DodgeParam);
            wasDodging = dodging;

            // 8-way facing: face, side profile or back of head, mirrored for screen-left.
            Vector3 f = crew.Facing;
            Vector2 screen = new Vector2(Vector3.Dot(f, CameraRig.FlatRight), Vector3.Dot(f, CameraRig.FlatForward));
            if (screen.x > 0.05f) rig.Facing = 1;
            else if (screen.x < -0.05f) rig.Facing = -1;
            rig.Direction = CharacterLook.DirectionFromScreen(screen);

            bool working = alive && crew.TaskLabel != null && speed < 0.2f;
            bool walking = alive && !dodging && speed > 0.2f;
            if (animator != null && animator.isActiveAndEnabled)
            {
                animator.SetFloat(CrewMemberInput.SpeedParam, dodging ? 0f : speed);
                animator.SetFloat(CrewMemberInput.MoveSpeedParam, crew.baseSpeed > 0f ? Mathf.Clamp(speed / crew.baseSpeed, 0.3f, 2f) : 1f);
                animator.SetBool(CrewMemberInput.ActionParam, working);
                animator.SetBool(CrewMemberInput.PushingParam, crew.IsPushingCart);
                animator.SetBool(CrewMemberInput.DownedParam, !alive);
            }
            rig.limbSwing = walking && !crew.IsPushingCart ? CharacterLook.WalkSwingFor(rig.Direction) : 1f;

            // A charging Vodka throw shows the lit firebomb bottle in the hand.
            bool charging = alive && ChargingThrow();
            if (charging != showingFirebomb && gearSet)
            {
                showingFirebomb = charging;
                ApplyGear();
            }

            if (hitFlash > 0f) hitFlash -= Time.deltaTime;
            rig.Flash(hitFlash > 0f ? hitFlash / CrewMemberInput.HitFlashTime : 0f);
        }
    }
}
