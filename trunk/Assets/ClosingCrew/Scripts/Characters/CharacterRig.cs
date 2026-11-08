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

        void Awake()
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
                r.color = Color.Lerp(c, hit, amount);
            }
        }

        public bool IsFlashing { get { return flash > 0f; } }

        /// <summary>Applies eye/skin/hair/facial hair/body. The red shirt and khakis never change.</summary>
        public void ApplyAppearance(CharacterAppearance a)
        {
            if (a == null) return;
            appearance = a.Clone();
            CharacterLook.Apply(this, appearance, library);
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
