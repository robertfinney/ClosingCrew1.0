using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// LEV-65: draws a worn armor over every body part its <see cref="ArmorDef.covers"/> lists. The crew rig only had
    /// a torso Armor slot; head, arm and leg armor reuse the rig's own body-part slots instead of new ones, so the
    /// pieces inherit the crew's 8-way layering (CharacterLook.OrderFor: far limbs tucked behind the body), its far-limb
    /// shading and limb scale, and the hit flash. Each covered part's sprite is swapped for the armor's piece
    /// (ItemDefinition.Piece, art gear_&lt;ID&gt;_&lt;piece&gt; drawn in the crew part's own frame):
    /// <code>
    /// Torso  Armor slot          the gear sprite (front and profile), "back" seen from behind; hidden when not covered
    /// Head   HairFront           "head", "head_side", "head_back" (the helmet replaces the hair; HairBack is hidden;
    ///                            a full-face helmet also hides the eyes and facial hair)
    /// Arms   Sleeve_L/R          "sleeve" (shoulder pieces)      UpperArm_L/R "upperarm"     Forearm_L/R "forearm"
    ///        Hand_L/R            "hand" (gloves, optional)
    /// Legs   Hips "hips"         Thigh_L/R "thigh"               Shin_L/R "shin"             Foot_L/R "boot" (optional)
    /// Pads   Sleeve_L/R          "sleeve" of a torso armor with ArmorEntry.shoulderPads (Football Gear), arms bare
    /// </code>
    /// A piece name with a side ("sleeve_L") overrides the shared one on that side (Road Warrior's single pauldron); from
    /// behind it moves to the other rig slot so it stays on the same side of the body (<see cref="PieceSide"/>).
    /// <see cref="CharacterLook.ApplyDirection"/> calls <see cref="Apply"/> after every re-dress, so the pieces follow
    /// the facing; <see cref="CharacterRig.DressArmor"/> puts the crew's own parts back when the armor comes off.
    /// </summary>
    public static class ArmorDress
    {
        public const string HeadPiece = "head", HeadSidePiece = "head_side", HeadBackPiece = "head_back", BackPiece = "back";
        public const string SleevePiece = "sleeve", UpperArmPiece = "upperarm", ForearmPiece = "forearm", HandPiece = "hand";
        public const string HipsPiece = "hips", ThighPiece = "thigh", ShinPiece = "shin", BootPiece = "boot";

        /// <summary>A rig slot dressed by a piece when the armor covers that body part.</summary>
        public struct SlotPiece
        {
            public string slot, piece;
            public ArmorCover cover;
            /// <summary>The armor must draw this piece when it covers the part (tests); optional pieces (gloves, boots)
            /// leave the crew's own part when missing.</summary>
            public bool required;
            public SlotPiece(string slot, string piece, ArmorCover cover, bool required) { this.slot = slot; this.piece = piece; this.cover = cover; this.required = required; }
        }

        static readonly string[] SleeveSlots = { "Sleeve_L", "Sleeve_R" };

        public static readonly SlotPiece[] LimbSlots =
        {
            new SlotPiece("Sleeve_L", SleevePiece, ArmorCover.Arms, true), new SlotPiece("Sleeve_R", SleevePiece, ArmorCover.Arms, true),
            new SlotPiece("UpperArm_L", UpperArmPiece, ArmorCover.Arms, true), new SlotPiece("UpperArm_R", UpperArmPiece, ArmorCover.Arms, true),
            new SlotPiece("Forearm_L", ForearmPiece, ArmorCover.Arms, true), new SlotPiece("Forearm_R", ForearmPiece, ArmorCover.Arms, true),
            new SlotPiece("Hand_L", HandPiece, ArmorCover.Arms, false), new SlotPiece("Hand_R", HandPiece, ArmorCover.Arms, false),
            new SlotPiece("Hips", HipsPiece, ArmorCover.Legs, true),
            new SlotPiece("Thigh_L", ThighPiece, ArmorCover.Legs, true), new SlotPiece("Thigh_R", ThighPiece, ArmorCover.Legs, true),
            new SlotPiece("Shin_L", ShinPiece, ArmorCover.Legs, true), new SlotPiece("Shin_R", ShinPiece, ArmorCover.Legs, true),
            new SlotPiece("Foot_L", BootPiece, ArmorCover.Legs, false), new SlotPiece("Foot_R", BootPiece, ArmorCover.Legs, false),
        };

        /// <summary>The pieces an armor covering <paramref name="covers"/> must have (generic names; a side-specific
        /// piece such as "sleeve_L" counts for its generic name).</summary>
        public static System.Collections.Generic.List<string> RequiredPieces(ArmorCover covers)
        {
            var list = new System.Collections.Generic.List<string>();
            if ((covers & ArmorCover.Head) != 0) { list.Add(HeadPiece); list.Add(HeadSidePiece); list.Add(HeadBackPiece); }
            foreach (SlotPiece s in LimbSlots)
                if (s.required && (covers & s.cover) != 0 && !list.Contains(s.piece)) list.Add(s.piece);
            return list;
        }

        /// <summary>The piece for a slot: "sleeve_L" on the left arm when the armor has it, else "sleeve".</summary>
        public static Sprite PieceFor(ItemDefinition d, string piece, string slot)
        {
            return PieceFor(d, piece, slot, HeadView.Front);
        }

        /// <summary>
        /// The piece for a slot seen in view v. A sided piece is named for the rig slot it dresses in the front and
        /// profile views. The rig keeps each limb slot on the same screen side when the crew turns its back, so the
        /// character's own sides swap rig slots there: from behind, "sleeve_L" goes on Sleeve_R. That keeps Road
        /// Warrior's single pauldron on the same shoulder in every view (Gear Revision D2).
        /// </summary>
        public static Sprite PieceFor(ItemDefinition d, string piece, string slot, HeadView v)
        {
            if (d == null) return null;
            string side = PieceSide(slot, v);
            if (side != null)
            {
                Sprite sided = d.Piece(piece + side);
                if (sided != null) return sided;
            }
            return d.Piece(piece);
        }

        /// <summary>The side suffix of the sided piece a rig slot shows in view v ("_L" / "_R"), null for an unsided slot.
        /// Back views swap it (see <see cref="PieceFor(ItemDefinition, string, string, HeadView)"/>).</summary>
        public static string PieceSide(string slot, HeadView v)
        {
            if (slot == null || !(slot.EndsWith("_L") || slot.EndsWith("_R"))) return null;
            bool left = slot.EndsWith("_L");
            if (v == HeadView.Back) left = !left;
            return left ? "_L" : "_R";
        }

        /// <summary>True when the armor has art for a generic piece on at least one side.</summary>
        public static bool HasPiece(ItemDefinition d, string piece)
        {
            return d != null && (d.Piece(piece) != null || d.Piece(piece + "_L") != null || d.Piece(piece + "_R") != null);
        }

        /// <summary>Does the catalog say this armor's helmet covers the whole face?</summary>
        public static bool HidesFace(ItemDefinition d)
        {
            ItemCatalog.ArmorEntry e = d != null ? ItemCatalog.ArmorEntryFor(d.baseId) : null;
            return e != null && e.hidesFace;
        }

        /// <summary>Does the catalog put this torso armor's shoulder pads on the Sleeve slots (Gear Revision D6)?</summary>
        public static bool PadsShoulders(ItemDefinition d)
        {
            ItemCatalog.ArmorEntry e = d != null ? ItemCatalog.ArmorEntryFor(d.baseId) : null;
            return e != null && e.shoulderPads;
        }

        /// <summary>The head piece for a view (front, profile, back), falling back to the front helmet.</summary>
        public static Sprite HeadFor(ItemDefinition d, HeadView v)
        {
            if (d == null) return null;
            Sprite s = v == HeadView.Side ? d.Piece(HeadSidePiece) : v == HeadView.Back ? d.Piece(HeadBackPiece) : null;
            return s != null ? s : d.Piece(HeadPiece);
        }

        /// <summary>
        /// Dresses the rig in its <see cref="CharacterRig.ArmorDefinition"/> for direction d. Runs right after
        /// CharacterLook.ApplyDirection has put the crew's own parts back, so it only ever swaps sprites in; parts the
        /// armor does not cover keep the crew's art. Nothing happens without an armor definition.
        /// </summary>
        public static void Apply(CharacterRig rig, CharacterDirection d)
        {
            ItemDefinition a = rig != null ? rig.ArmorDefinition : null;
            if (a == null) return;
            ArmorCover covers = a.covers;
            HeadView v = CharacterLook.ViewOf(d);
            if (rig.library != null && rig.library.Get("head_side") == null) v = HeadView.Front; // library predates head views

            // Torso: the gear sprite, its back view from behind; armor that leaves the torso bare hides the slot.
            SpriteRenderer torso = rig.Part("Armor");
            if (torso != null)
            {
                if ((covers & ArmorCover.Torso) == 0) torso.enabled = false;
                else
                {
                    Sprite back = v == HeadView.Back ? a.Piece(BackPiece) : null;
                    Sprite want = back != null ? back : rig.ArmorTorsoSprite;
                    if (want != null && torso.sprite != want) rig.SetPart("Armor", want, Color.white);
                }
            }

            if ((covers & ArmorCover.Head) != 0)
            {
                Sprite helmet = HeadFor(a, v);
                if (helmet != null)
                {
                    rig.SetPart("HairFront", helmet, Color.white);
                    rig.SetPart("HairBack", null, Color.white);
                    if (HidesFace(a))
                    {
                        rig.SetPart("FacialHair", null, Color.white);
                        rig.SetPart("Eye_L", null, Color.white);
                        rig.SetPart("Eye_R", null, Color.white);
                    }
                }
            }

            for (int i = 0; i < LimbSlots.Length; i++)
            {
                SlotPiece s = LimbSlots[i];
                if ((covers & s.cover) == 0 || rig.Part(s.slot) == null) continue;
                Sprite piece = PieceFor(a, s.piece, s.slot, v);
                if (piece == null) continue;
                float shade = CharacterLook.ShadeFor(s.slot, d);
                rig.SetPart(s.slot, piece, new Color(shade, shade, shade, 1f));
            }

            // Shoulder pads of a torso armor (Football Gear) replace the crew's sleeves, so the near pad draws over the
            // body and the far one tucks behind it like the sleeves did (D6: the sleeves were drawn over the pads).
            if ((covers & ArmorCover.Arms) == 0 && (covers & ArmorCover.Torso) != 0 && PadsShoulders(a))
                foreach (string slot in SleeveSlots)
                {
                    Sprite pad = rig.Part(slot) != null ? PieceFor(a, SleevePiece, slot, v) : null;
                    if (pad == null) continue;
                    float shade = CharacterLook.ShadeFor(slot, d);
                    rig.SetPart(slot, pad, new Color(shade, shade, shade, 1f));
                }
        }
    }
}
