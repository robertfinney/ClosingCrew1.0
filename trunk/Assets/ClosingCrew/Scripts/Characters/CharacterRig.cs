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

        /// <summary>Hit flash: tints every part toward red (amount 0..1). 0 restores the real colours.</summary>
        public void Flash(float amount)
        {
            amount = Mathf.Clamp01(amount);
            if (amount <= 0f && flash <= 0f) return;
            flash = amount;
            Color hit = new Color(1f, 0.25f, 0.18f);
            for (int i = 0; i < parts.Count; i++)
            {
                SpriteRenderer r = parts[i].renderer;
                if (r == null) continue;
                Color c;
                if (!baseColors.TryGetValue(r, out c)) { c = r.color; baseColors[r] = c; }
                Color f = Color.Lerp(c, hit, amount);
                f.a = c.a; // translucent parts (an enemy's aura) stay translucent while flashing
                r.color = f;
            }
        }

        public bool IsFlashing { get { return flash > 0f; } }

        /// <summary>Applies eye/skin/hair/facial hair/body. The red shirt and khakis never change.</summary>
        public virtual void ApplyAppearance(CharacterAppearance a)
        {
            if (a == null) return;
            appearance = a.Clone();
            CharacterLook.Apply(this, appearance, library);
            CharacterLook.ApplyDirection(this, appearance, library, direction);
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
