using UnityEngine;
using UnityEngine.Rendering;

namespace ClosingCrew
{
    /// <summary>
    /// The player's colour on a crew member's sleeves (Juice2 A45, the user's Q1 pick on 2026-12-06): crew all wear the
    /// same red shirt and the ground ring was removed, so each shoulder carries a small patch in the player's HUD swatch
    /// colour (<see cref="Art.SlotColors"/>). Two sprites per sleeve from the character generator: "slot_patch_rim" (bone
    /// on ink, the same for every slot, so P1's red still reads on the red shirt) and "slot_patch" (white, tinted).
    /// Added by <see cref="CharacterLook.ApplyDirection"/> through <see cref="Ensure"/>, only on a rig under a
    /// <see cref="CrewMember"/> (never customers, enemies, staff previews or the editor).
    /// The patches follow the Sleeve part: its draw order, its shading (the far arm's BackShade), its hit tint and its
    /// fade. They share the Sleeve's sortingOrder and sit a hair toward the camera, so they draw over the sleeve and
    /// still under the weapon, item and hand (the next orders up).
    /// LAN: the colour comes from <see cref="CrewMember.slot"/>, which every PC gets from the host's crew identity
    /// (NetSession), so nothing is replicated. A late slot change is picked up in LateUpdate.
    /// It also re-fits the profile armor (R5 / A7) when gear re-dressing puts the front armor sprite back.
    /// </summary>
    public class CrewSlotPatch : MonoBehaviour
    {
        /// <summary>Local z of the rim and the fill, toward the camera (the card faces the camera along -z), so they sort
        /// over the Sleeve renderer they share an order with.</summary>
        const float RimLift = -0.001f, FillLift = -0.002f;

        static readonly string[] Sides = { "_L", "_R" };

        CharacterRig rig;
        CrewMember crew;
        readonly SpriteRenderer[] rims = new SpriteRenderer[2];
        readonly SpriteRenderer[] fills = new SpriteRenderer[2];
        Color slotColor = Color.white;
        int shownSlot = int.MinValue;
        Sprite lastArmor;

        /// <summary>Gives the crew member that owns this rig its sleeve patches (once). Cheap after the first call.</summary>
        public static void Ensure(CharacterRig rig)
        {
            if (rig == null || !Application.isPlaying || rig.GetComponent<CrewSlotPatch>() != null) return;
            if (rig.library == null || rig.library.Get("slot_patch") == null) return; // library built before R5
            CrewMember c = rig.GetComponentInParent<CrewMember>();
            if (c == null) return;
            CrewSlotPatch p = rig.gameObject.AddComponent<CrewSlotPatch>();
            p.rig = rig;
            p.crew = c;
        }

        void Start()
        {
            if (rig == null) rig = GetComponent<CharacterRig>();
            if (crew == null) crew = GetComponentInParent<CrewMember>();
            if (rig == null || crew == null) { enabled = false; return; }
            Sprite rim = rig.library.Get("slot_patch_rim"), fill = rig.library.Get("slot_patch");
            for (int i = 0; i < Sides.Length; i++)
            {
                Transform sleeve = rig.PartTransform("Sleeve" + Sides[i]);
                if (sleeve == null) continue;
                rims[i] = Make("Slot Patch Rim", sleeve, rim, RimLift);
                fills[i] = Make("Slot Patch", sleeve, fill, FillLift);
            }
            LateUpdate();
        }

        static SpriteRenderer Make(string name, Transform sleeve, Sprite sprite, float lift)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(sleeve, false);
            go.transform.localPosition = new Vector3(0f, 0f, lift);
            SpriteRenderer r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            SpriteRenderer own = sleeve.GetComponent<SpriteRenderer>();
            if (own != null) r.sharedMaterial = own.sharedMaterial; // the rig's unlit sprite material
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        void LateUpdate()
        {
            if (rig == null || crew == null) return;
            if (crew.slot != shownSlot)
            {
                shownSlot = crew.slot;
                slotColor = Art.SlotColors[Mathf.Abs(shownSlot) % Art.SlotColors.Length];
            }
            for (int i = 0; i < Sides.Length; i++)
            {
                if (rims[i] == null || fills[i] == null) continue;
                SpriteRenderer sleeve = rig.Part("Sleeve" + Sides[i]);
                SpriteRenderer arm = rig.Part("UpperArm" + Sides[i]);
                // Armor that leaves the arms bare can hide the sleeve: the patch then sits on the bare upper arm.
                bool show = sleeve != null && ((sleeve.enabled && sleeve.sprite != null) || (arm != null && arm.enabled));
                if (rims[i].enabled != show) { rims[i].enabled = show; fills[i].enabled = show; }
                if (!show) continue;
                rims[i].sortingOrder = fills[i].sortingOrder = sleeve.sortingOrder;
                Color k = sleeve.color; // BackShade on the far arm, the hit tint, the corpse fade
                rims[i].color = k;
                fills[i].color = new Color(slotColor.r * k.r, slotColor.g * k.g, slotColor.b * k.b, k.a);
            }
            // Gear re-dressing (ArmorDress.Apply) puts the front armor sprite back: fit the profile art again (R5 / A7).
            SpriteRenderer armor = rig.Part("Armor");
            Sprite now = armor != null ? armor.sprite : null;
            if (now != lastArmor)
            {
                CharacterLook.FitProfileArmor(rig);
                lastArmor = armor != null ? armor.sprite : null;
            }
        }
    }
}
