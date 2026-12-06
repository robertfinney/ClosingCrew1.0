using System;
using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The 2D cutout rig of a crew member: a bone hierarchy (Bob > Hips > Torso > Neck > Head, two arms,
    /// two legs) with one SpriteRenderer per part. Animation clips rotate the bones and move "Bob";
    /// body type only moves bone offsets, so every clip works on both body types.
    /// Sits on the "Visual" child, which also carries the Animator, SortingGroup and CharacterBillboard.
    /// </summary>
    public class CharacterRig : MonoBehaviour, ICharacterPartView
    {
        [Serializable]
        public struct NamedBone { public string name; public Transform bone; }

        [Serializable]
        public struct NamedPart { public string slot; public SpriteRenderer renderer; }

        public CharacterPartLibrary library;
        public CharacterAppearance appearance = new CharacterAppearance();
        public List<NamedBone> bones = new List<NamedBone>();
        public List<NamedPart> parts = new List<NamedPart>();

        Dictionary<string, Transform> boneMap;
        Dictionary<string, SpriteRenderer> partMap;
        readonly Dictionary<SpriteRenderer, Color> baseColors = new Dictionary<SpriteRenderer, Color>();
        float flash;
        int facing = 1;

        /// <summary>Shader property of the additive white hit flash (ClosingCrewSpriteFlash / SpriteRecolor).</summary>
        public static readonly int FlashId = Shader.PropertyToID("_Flash");
        /// <summary>Share of the 180 ms hit flash drawn white before it fades through the cream tint: about 66 ms, two
        /// frames at 30 fps (A29; was 0.4).</summary>
        public const float WhiteShare = 0.37f;
        /// <summary>How long a hit freezes the hit actor's own animation. Local and visual only: never Time.timeScale,
        /// which would desync LAN (LEV-22, improvement 11). A light hit.</summary>
        public const float HitStopTime = 0.05f;
        /// <summary>A29: a heavy hit (a quarter of the victim's health, or 2+ damage) freezes the victim longer.</summary>
        public const float HeavyHitStopTime = 0.08f;
        /// <summary>A12: the attacker's own hit-stop when its melee swing lands, and when it kills.</summary>
        public const float AttackerHitStopTime = 0.04f, KillHitStopTime = 0.07f;

        /// <summary>A29: the tint the flash fades through after the white, cream #FFE6C0. The old red (1, 0.25, 0.18)
        /// vanished on red enemies and red shirts.</summary>
        public static readonly Color HitTint = new Color(1f, 0.902f, 0.753f);
        static MaterialPropertyBlock flashBlock;
        static Material flashMaterial;
        static Shader plainSprite;

        // While flashing, plain sprite parts borrow the shared flash material; this keeps each part's own material
        // (null = not swapped) so it goes back when the flash ends. Parts whose shader already has _Flash (a
        // customer's recoloured shirt) only get the property block; any other shader just gets the cream tint.
        Material[] ownMaterials;
        bool whiteOn;
        float whiteNow;

        Animator hitStopAnimator;
        float hitStopUntil, hitStopSpeed = 1f;
        bool hitStopped;

        public float BoneUnit { get { return 1f; } }

        /// <summary>+1 faces screen-right, -1 faces screen-left (the sprite is mirrored).</summary>
        public int Facing
        {
            get { return facing; }
            set
            {
                facing = value < 0 ? -1 : 1;
                Vector3 s = transform.localScale;
                s.x = Mathf.Abs(s.x) * facing;
                transform.localScale = s;
            }
        }

        [SerializeField] CharacterDirection direction = CharacterDirection.Down;

        /// <summary>Which of the 8 screen directions the character faces. Setting it swaps the head between face,
        /// side profile and back of head and re-layers the limbs (see CharacterLook.ApplyDirection). Set Facing
        /// too so left/right directions are mirrored.</summary>
        public CharacterDirection Direction
        {
            get { return direction; }
            set
            {
                if (value == direction) return;
                direction = value;
                OnDirectionChanged();
            }
        }

        /// <summary>Re-dresses the rig for the current <see cref="Direction"/>. Crew use CharacterLook; EnemyRig
        /// overrides this with EnemyLook (enemy-pipeline clothing, heads and anatomy on the same bones).</summary>
        protected virtual void OnDirectionChanged()
        {
            CharacterLook.ApplyDirection(this, appearance, library, direction);
        }

        public HeadView View { get { return CharacterLook.ViewOf(direction); } }

        /// <summary>Fraction of the animated limb rotation kept after the Animator runs (1 = untouched). The driver
        /// sets it while walking so the side-on stride does not swing arms across the chest in front/back views.</summary>
        [NonSerialized] public float limbSwing = 1f;

        void LateUpdate()
        {
            if (limbSwing < 0.999f) DampLimbSwing(limbSwing);
            if (hitStopped && Time.time >= hitStopUntil) EndHitStop();
        }

        void OnDisable()
        {
            EndHitStop();
            Flash(0f);
        }

        /// <summary>Scales the current z rotation of every arm/leg bone by k (call after the pose is evaluated).</summary>
        public void DampLimbSwing(float k)
        {
            for (int i = 0; i < CharacterLook.SwingBones.Length; i++)
            {
                Transform b = Bone(CharacterLook.SwingBones[i]);
                if (b == null) continue;
                Vector3 e = b.localEulerAngles;
                e.z = Mathf.DeltaAngle(0f, e.z) * k;
                b.localEulerAngles = e;
            }
        }

        protected virtual void Awake()
        {
            if (library != null) ApplyAppearance(appearance);
        }

        void BuildMaps()
        {
            boneMap = new Dictionary<string, Transform>();
            for (int i = 0; i < bones.Count; i++) if (bones[i].bone != null) boneMap[bones[i].name] = bones[i].bone;
            partMap = new Dictionary<string, SpriteRenderer>();
            for (int i = 0; i < parts.Count; i++) if (parts[i].renderer != null) partMap[parts[i].slot] = parts[i].renderer;
        }

        public Transform Bone(string name)
        {
            if (boneMap == null || boneMap.Count != bones.Count) BuildMaps();
            if (name == "Visual") return transform;
            Transform t;
            return boneMap.TryGetValue(name, out t) ? t : null;
        }

        public SpriteRenderer Part(string slot)
        {
            if (partMap == null || partMap.Count != parts.Count) BuildMaps();
            SpriteRenderer r;
            return partMap.TryGetValue(slot, out r) ? r : null;
        }

        public Transform PartTransform(string slot)
        {
            SpriteRenderer r = Part(slot);
            return r != null ? r.transform : null;
        }

        public void SetPart(string slot, Sprite sprite, Color color)
        {
            SpriteRenderer r = Part(slot);
            if (r == null) return;
            r.sprite = sprite;
            r.color = color;
            baseColors[r] = color;
            r.enabled = sprite != null;
        }

        /// <summary>Hit flash (amount 1 at the hit, down to 0). For the first <see cref="WhiteShare"/> of it every part
        /// is lit pure white (an additive term, so it reads on dark floors too), then it fades through the cream tint (A29).
        /// 0 restores the real colours and materials.</summary>
        public void Flash(float amount)
        {
            amount = Mathf.Clamp01(amount);
            if (amount <= 0f && flash <= 0f) return;
            flash = amount;
            float red = Mathf.Clamp01(amount / (1f - WhiteShare));
            for (int i = 0; i < parts.Count; i++)
            {
                SpriteRenderer r = parts[i].renderer;
                if (r == null) continue;
                Color c;
                if (!baseColors.TryGetValue(r, out c)) { c = r.color; baseColors[r] = c; }
                Color f = Color.Lerp(c, HitTint, red);
                f.a = c.a * fade; // translucent parts (an enemy's aura) stay translucent while flashing
                r.color = f;
            }
            SetWhite(amount > 1f - WhiteShare ? 1f : 0f, amount > 0f);
        }

        /// <summary>The white term now (0 or 1), for tests and the review tools.</summary>
        public float WhiteFlash { get { return whiteNow; } }

        void SetWhite(float white, bool flashing)
        {
            if (flashing && !whiteOn) BeginWhite();
            if (!whiteOn || white == whiteNow) { if (!flashing) EndWhite(); return; }
            whiteNow = white;
            if (flashBlock == null) flashBlock = new MaterialPropertyBlock();
            for (int i = 0; i < parts.Count; i++)
            {
                SpriteRenderer r = parts[i].renderer;
                if (r == null || r.sharedMaterial == null || !r.sharedMaterial.HasProperty(FlashId)) continue;
                r.GetPropertyBlock(flashBlock);
                flashBlock.SetFloat(FlashId, white);
                r.SetPropertyBlock(flashBlock);
            }
            if (!flashing) EndWhite();
        }

        /// <summary>Puts the plain sprite parts on the shared flash material (only on a hit, never per frame).</summary>
        void BeginWhite()
        {
            whiteOn = true;
            whiteNow = 0f;
            if (flashMaterial == null)
            {
                Shader sh = Resources.Load<Shader>("ClosingCrewSpriteFlash");
                if (sh != null && sh.isSupported) flashMaterial = new Material(sh) { name = "Character Hit Flash", hideFlags = HideFlags.DontSave };
                plainSprite = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            }
            if (flashMaterial == null || plainSprite == null) return;
            if (ownMaterials == null || ownMaterials.Length != parts.Count) ownMaterials = new Material[parts.Count];
            for (int i = 0; i < parts.Count; i++)
            {
                SpriteRenderer r = parts[i].renderer;
                ownMaterials[i] = null;
                if (r == null) continue;
                Material m = r.sharedMaterial;
                if (m == null || m.shader != plainSprite) continue;
                ownMaterials[i] = m;
                r.sharedMaterial = flashMaterial;
            }
        }

        /// <summary>Clears the property blocks and gives every part its own material back.</summary>
        void EndWhite()
        {
            if (!whiteOn) return;
            whiteOn = false;
            whiteNow = 0f;
            for (int i = 0; i < parts.Count; i++)
            {
                SpriteRenderer r = parts[i].renderer;
                if (r == null) continue;
                if (r.HasPropertyBlock()) r.SetPropertyBlock(null);
                if (ownMaterials != null && i < ownMaterials.Length && ownMaterials[i] != null)
                {
                    if (r.sharedMaterial == flashMaterial) r.sharedMaterial = ownMaterials[i];
                    ownMaterials[i] = null;
                }
            }
        }

        /// <summary>Hit-stop: freezes this rig's animation for <paramref name="seconds"/> (local and visual only; the
        /// actor keeps moving and the simulation is untouched). A second hit while frozen just extends it.</summary>
        public void HitStop(float seconds = HitStopTime)
        {
            if (hitStopAnimator == null) hitStopAnimator = GetComponent<Animator>();
            if (hitStopAnimator == null || !isActiveAndEnabled) return;
            if (!hitStopped)
            {
                hitStopSpeed = hitStopAnimator.speed;
                hitStopAnimator.speed = 0f;
                hitStopped = true;
            }
            hitStopUntil = Mathf.Max(hitStopUntil, Time.time + seconds);
        }

        public bool IsHitStopped { get { return hitStopped; } }

        void EndHitStop()
        {
            if (!hitStopped) return;
            hitStopped = false;
            hitStopUntil = 0f;
            if (hitStopAnimator != null) hitStopAnimator.speed = hitStopSpeed;
        }

        public bool IsFlashing { get { return flash > 0f; } }

        float fade = 1f;

        /// <summary>The body's opacity now (1 = solid).</summary>
        public float Fade { get { return fade; } }

        /// <summary>
        /// A19: fades the whole body (every part's own alpha times <paramref name="alpha"/>), for a corpse that goes
        /// out instead of popping. 1 gives the parts their own colours back.
        /// </summary>
        public void SetFade(float alpha)
        {
            alpha = Mathf.Clamp01(alpha);
            if (alpha == fade) return;
            fade = alpha;
            for (int i = 0; i < parts.Count; i++)
            {
                SpriteRenderer r = parts[i].renderer;
                if (r == null) continue;
                Color c;
                if (!baseColors.TryGetValue(r, out c)) { c = r.color; baseColors[r] = c; }
                Color now = r.color;
                now.a = c.a * alpha;
                r.color = now;
            }
        }

        /// <summary>Applies eye/skin/hair/facial hair/body. The red shirt and khakis never change.</summary>
        public virtual void ApplyAppearance(CharacterAppearance a)
        {
            if (a == null) return;
            appearance = a.Clone();
            CharacterLook.Apply(this, appearance, library);
            CharacterLook.ApplyDirection(this, appearance, library, direction);
        }

        [NonSerialized] ItemDefinition armorDefinition;
        [NonSerialized] Sprite armorTorso;

        /// <summary>The armor drawn over the body parts it covers (LEV-65, <see cref="ArmorDress"/>); null for none.</summary>
        public ItemDefinition ArmorDefinition { get { return armorDefinition; } }
        /// <summary>The torso sprite the armor was put on with (front and profile views).</summary>
        public Sprite ArmorTorsoSprite { get { return armorTorso; } }

        /// <summary>
        /// Dresses the rig in an armor's head, arm and leg pieces (and hides the torso slot of armor that leaves the
        /// torso bare), after <see cref="SetGear"/> put its torso sprite on the Armor slot. Null takes it off: the crew's
        /// own hair, face, sleeves, arms and trousers come back. Safe to call every time the gear is refreshed.
        /// </summary>
        public void DressArmor(ItemDefinition armor, Sprite torso)
        {
            ItemDefinition was = armorDefinition;
            armorDefinition = armor;
            armorTorso = torso;
            if (was != null && was != armor && library != null) ApplyAppearance(appearance); // the crew's parts back, then the new armor
            else ArmorDress.Apply(this, direction);
        }

        /// <summary>Shows a gear sprite (Weapon, Armor, Item) or hides it when sprite is null.</summary>
        public void SetGear(string slot, Sprite sprite, float angle = 0f)
        {
            SetPart(slot, sprite, Color.white);
            SpriteRenderer r = Part(slot);
            if (r != null) r.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
