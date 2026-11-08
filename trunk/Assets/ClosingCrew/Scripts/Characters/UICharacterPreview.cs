using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ClosingCrew
{
    /// <summary>
    /// The CharacterEditor's full-body preview: the same bone hierarchy and part slots as CharacterRig,
    /// drawn with UI Images (bone offsets in canvas pixels).
    /// </summary>
    public class UICharacterPreview : MonoBehaviour, ICharacterPartView
    {
        [Serializable]
        public struct NamedBone { public string name; public RectTransform bone; }

        [Serializable]
        public struct NamedImage { public string slot; public Image image; }

        [Tooltip("Canvas pixels per world unit (the character is ~2 units tall).")]
        public float pixelsPerUnit = 260f;
        public List<NamedBone> bones = new List<NamedBone>();
        public List<NamedImage> parts = new List<NamedImage>();

        public float BoneUnit { get { return pixelsPerUnit; } }

        public Transform Bone(string name)
        {
            if (name == "Visual") return transform;
            for (int i = 0; i < bones.Count; i++) if (bones[i].name == name) return bones[i].bone;
            return null;
        }

        public Image Part(string slot)
        {
            for (int i = 0; i < parts.Count; i++) if (parts[i].slot == slot) return parts[i].image;
            return null;
        }

        public Transform PartTransform(string slot)
        {
            Image img = Part(slot);
            return img != null ? img.transform : null;
        }

        public void SetPart(string slot, Sprite sprite, Color color)
        {
            Image img = Part(slot);
            if (img == null) return;
            FitImage(img, sprite, pixelsPerUnit);
            img.color = color;
        }

        /// <summary>Sizes and pivots a UI Image so the sprite matches its world size at the given scale.</summary>
        public static void FitImage(Image img, Sprite sprite, float pxPerUnit)
        {
            img.sprite = sprite;
            img.enabled = sprite != null;
            if (sprite == null) return;
            RectTransform rt = img.rectTransform;
            Vector2 size = sprite.rect.size / sprite.pixelsPerUnit * pxPerUnit;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(sprite.pivot.x / sprite.rect.width, sprite.pivot.y / sprite.rect.height);
            rt.sizeDelta = size;
            rt.anchoredPosition3D = Vector3.zero;
        }
    }
}
