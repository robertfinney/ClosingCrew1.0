using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ClosingCrew.EditorTools
{
    /// <summary>
    /// Item Generator Pipeline (Documentation/Pipelines/Items/Item Generator Pipeline.docx), batch 2.
    /// Turns the Item Generation Agent's sprites (Tools/ItemArt/generate_item_parts.py -> Art/Items/Parts) into: sprite
    /// imports (pivots from parts.json), one ItemDefinition per item (Art/Items/Definitions, from ItemCatalog and
    /// GameConfig), Resources/ItemLibrary, the item clips (Idle, Pickup, Use) with Item.controller and its Use overrides,
    /// the prefabs (Prefabs/Items/CandyBar1..Beer3 and the single-variant crafting and merchant items, Prefabs/Weapons/
    /// &lt;WeaponID&gt;, Prefabs/Armor/&lt;ArmorID&gt;) and the ItemReview scene. LEV-65: armor definitions also get their
    /// body-part pieces (gear_&lt;ID&gt;_&lt;piece&gt;), and the library the ammo boxes, projectiles, effect flipbooks and props.
    /// Fails (batch exit code 1) when any ItemDefinition.Validate() reports an error.
    /// Batch: Unity.exe -batchmode -projectPath trunk -executeMethod ClosingCrew.EditorTools.ItemPipelineBuilder.BuildAllBatch -quit
    /// </summary>
    public static class ItemPipelineBuilder
    {
        public const string ArtDir = "Assets/ClosingCrew/Art/Items";
        public const string PartsDir = ArtDir + "/Parts";
        public const string FxDir = ArtDir + "/Fx";
        public const string AnimDir = ArtDir + "/Animations";
        public const string DefinitionDir = ArtDir + "/Definitions";
        public const string LibraryPath = "Assets/Resources/" + ItemLibrary.ResourcePath + ".asset";
        public const string ControllerPath = AnimDir + "/Item.controller";
        public const string ProductPrefabDir = "Assets/Prefabs/Items";
        public const string WeaponPrefabDir = "Assets/Prefabs/Weapons";
        public const string ArmorPrefabDir = "Assets/Prefabs/Armor";
        public const string ScenePath = "Assets/ClosingCrew/Scenes/ItemReview.unity";
        public const string ShadowSprite = "item_shadow", GlowSprite = "loot_glow";
        public static readonly string[] States = { ItemVisual.IdleState, ItemVisual.PickupState, ItemVisual.UseState };
        /// <summary>Same texture filtering as the crew parts (CharacterPipelineBuilder): trilinear with mipmaps, because
        /// gameplay zoom draws the 400 PPU art many times smaller.</summary>
        public const FilterMode SpriteFilter = FilterMode.Trilinear;

        const string MotionPath = "Visual/Motion";

        [Serializable] class Manifest { public float ppu; public float artUnit; public int iconSize; public SpriteMeta[] sprites; public ItemMeta[] items; }
        [Serializable] class SpriteMeta { public string name; public string file; public string item; public string kind; public int width; public int height; public float pivotX; public float pivotY; }
        [Serializable] class ItemMeta { public string id; public string world; public string icon; public string gear; }

        [MenuItem("Closing Crew/Item Pipeline/Build All", false, 70)]
        public static void BuildAll()
        {
            Manifest m = LoadManifest();
            EnsureFolder(FxDir); EnsureFolder(AnimDir); EnsureFolder(DefinitionDir); EnsureFolder("Assets/Resources");
            EnsureFolder(ProductPrefabDir); EnsureFolder(WeaponPrefabDir); EnsureFolder(ArmorPrefabDir);
            ImportSprites(m);
            BuildFxSprites();
            List<ItemDefinition> defs = BuildDefinitions();
            List<string> errors = ValidateAll(defs);
            if (errors.Count > 0) throw new Exception("[ItemPipeline] " + errors.Count + " ItemDefinition error(s):\n" + string.Join("\n", errors.ToArray()));
            BuildLibrary(defs);
            List<string> libErrors = ValidateLibrary(AssetDatabase.LoadAssetAtPath<ItemLibrary>(LibraryPath));
            if (libErrors.Count > 0) throw new Exception("[ItemPipeline] " + libErrors.Count + " ItemLibrary sprite error(s):\n" + string.Join("\n", libErrors.ToArray()));
            Dictionary<ItemVisual.UseStyle, RuntimeAnimatorController> controllers = BuildAnimations();
            List<GameObject> prefabs = new List<GameObject>();
            foreach (ItemDefinition d in defs) prefabs.Add(BuildItemPrefab(d, controllers[ItemVisual.StyleOf(d)]));
            LinkPrefabs(defs, prefabs);
            BuildReviewScene(prefabs);
            AssetDatabase.SaveAssets();
            Debug.Log("[ItemPipeline] Built " + defs.Count + " item definitions, " + LibraryPath + ", " + prefabs.Count + " prefabs and " + ScenePath);
        }

        public static void BuildAllBatch()
        {
            try { BuildAll(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static Manifest LoadManifest()
        {
            string path = PartsDir + "/parts.json";
            if (!File.Exists(path)) throw new FileNotFoundException("Run Tools/ItemArt/generate_item_parts.py first", path);
            return JsonUtility.FromJson<Manifest>(File.ReadAllText(path));
        }

        static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        /// <summary>The prefab folder of an item kind.</summary>
        public static string PrefabDirFor(ItemKind k)
        {
            return k == ItemKind.Product ? ProductPrefabDir : k == ItemKind.Weapon ? WeaponPrefabDir : ArmorPrefabDir;
        }

        public static string PrefabPath(ItemDefinition d) { return PrefabDirFor(d.kind) + "/" + d.id + ".prefab"; }

        /// <summary>Every item ID in review order: products (8 x 3 variants, catalog order), the weapons, the armor, then
        /// the single-variant crafting and merchant items (LEV-65).</summary>
        public static List<string> AllIds()
        {
            List<string> ids = new List<string>();
            foreach (ItemCatalog.ProductEntry p in ItemCatalog.Products)
                for (int v = 1; v <= ItemCatalog.VariantsPerProduct; v++) ids.Add(p.baseId + v);
            foreach (ItemCatalog.WeaponEntry w in ItemCatalog.Weapons) ids.Add(w.id);
            foreach (ItemCatalog.ArmorEntry a in ItemCatalog.Armor) ids.Add(a.id);
            foreach (ItemCatalog.ProductEntry p in ItemCatalog.Items) ids.Add(p.baseId);
            return ids;
        }

        /// <summary>Every armor piece name an armor may draw (ArmorDress): the head views, the torso back and each limb
        /// piece, shared and per side ("sleeve", "sleeve_L", "sleeve_R").</summary>
        /// <summary>A weapon's finger layer (gear_&lt;ID&gt;_fingers, R7 / A25): drawn over the hand, on the Weapon bone's
        /// transform, so the fingers close over the grip.</summary>
        public const string FingersPiece = "fingers";

        public static List<string> PieceNames()
        {
            List<string> names = new List<string> { ArmorDress.HeadPiece, ArmorDress.HeadSidePiece, ArmorDress.HeadBackPiece, ArmorDress.BackPiece };
            foreach (ArmorDress.SlotPiece s in ArmorDress.LimbSlots)
                foreach (string n in new[] { s.piece, s.piece + "_L", s.piece + "_R" })
                    if (!names.Contains(n)) names.Add(n);
            return names;
        }

        // ---------------------------------------------------------------- 1. sprite import (pivot from parts.json)
        static void ImportSprites(Manifest m)
        {
            AssetDatabase.Refresh();
            foreach (SpriteMeta s in m.sprites)
            {
                string path = PartsDir + "/" + s.file;
                TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) throw new Exception("Missing item sprite " + path);
                Import(ti, m.ppu, new Vector2(s.pivotX, s.pivotY));
            }
        }

        static void Import(TextureImporter ti, float ppu, Vector2 pivot)
        {
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = ppu;
            ti.mipmapEnabled = true;
            ti.mipMapsPreserveCoverage = true;
            ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.filterMode = SpriteFilter;
            ti.wrapMode = TextureWrapMode.Clamp;
            TextureImporterSettings st = new TextureImporterSettings();
            ti.ReadTextureSettings(st);
            st.spriteAlignment = (int)SpriteAlignment.Custom;
            st.spritePivot = pivot;
            st.spriteMeshType = SpriteMeshType.FullRect;
            ti.SetTextureSettings(st);
            ti.SaveAndReimport();
        }

        public static Sprite PartSprite(string name) { return AssetDatabase.LoadAssetAtPath<Sprite>(PartsDir + "/" + name + ".png"); }
        public static Sprite FxSprite(string name) { return AssetDatabase.LoadAssetAtPath<Sprite>(FxDir + "/" + name + ".png"); }

        // ---------------------------------------------------------------- 2. drop shadow and loot glow sprites (drawn here)
        /// <summary>Writes Fx/item_shadow.png (a soft ellipse) and Fx/loot_glow.png (a soft ring), 1 world unit wide.</summary>
        static void BuildFxSprites()
        {
            WriteFx(ShadowSprite, 256, 128, (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v);
                float a = 1f - Mathf.SmoothStep(0.55f, 1f, r);
                return new Color(0.03f, 0.025f, 0.02f, a * 0.55f);
            });
            WriteFx(GlowSprite, 256, 256, (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v);
                float ring = Mathf.Exp(-Mathf.Pow((r - 0.72f) / 0.12f, 2f));      // the ring
                float fill = 0.35f * (1f - Mathf.SmoothStep(0f, 0.75f, r));        // a faint pool inside it
                return new Color(1f, 1f, 1f, Mathf.Clamp01(ring + fill) * (r < 1f ? 1f : 0f));
            });
            foreach (string n in new[] { ShadowSprite, GlowSprite })
            {
                string path = FxDir + "/" + n + ".png";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(path);
                Import(ti, 256f, new Vector2(0.5f, 0.5f));
            }
        }

        /// <summary>Paints a w x h texture; f gets u, v in -1..1 across the image.</summary>
        static void WriteFx(string name, int w, int h, Func<float, float, Color> f)
        {
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = f((x + 0.5f) / w * 2f - 1f, (y + 0.5f) / h * 2f - 1f);
            t.SetPixels(px);
            t.Apply();
            File.WriteAllBytes(FxDir + "/" + name + ".png", t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
        }

        // ---------------------------------------------------------------- 3. item definitions (ItemCatalog + GameConfig)
        static List<ItemDefinition> BuildDefinitions()
        {
            List<ItemDefinition> defs = new List<ItemDefinition>();
            foreach (string id in AllIds())
            {
                string path = DefinitionDir + "/" + id + ".asset";
                ItemDefinition d = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
                if (d == null)
                {
                    d = ScriptableObject.CreateInstance<ItemDefinition>();
                    AssetDatabase.CreateAsset(d, path);
                }
                Fill(d, id);
                d.name = id;
                EditorUtility.SetDirty(d);
                defs.Add(d);
            }
            return defs;
        }

        /// <summary>Writes every pipeline element of an item from ItemCatalog and the live GameConfig defs, plus its sprites.</summary>
        public static void Fill(ItemDefinition d, string id)
        {
            string baseId; int variant; ItemKind kind;
            if (!ItemCatalog.TryParse(id, out baseId, out variant, out kind)) throw new Exception("'" + id + "' is not in ItemCatalog");
            d.id = id; d.baseId = baseId; d.variant = variant; d.kind = kind;
            d.flavour = ""; d.category = ""; d.price = 0; d.heal = 0f; d.tempHp = 0f; d.tempHpDuration = 0f; d.speedBonus = 0f; d.speedBonusDuration = 0f;
            d.liquor = false; d.throwable = false; d.flammable = false;
            d.weaponType = ""; d.damage = 0f; d.range = 0f; d.arc = 0f; d.cooldown = 0f; d.projectileSpeed = 0f;
            d.damageReduction = 0f; d.covers = 0; d.howObtained = ""; d.notes = ""; d.gearAngle = 0f;
            d.pieces = new ItemDefinition.GearPiece[0];

            switch (kind)
            {
                case ItemKind.Product:
                {
                    ItemCatalog.ProductEntry e = ItemCatalog.Product(baseId);
                    ProductDef p = e.def;
                    d.flavour = e.flavours[variant - 1];
                    d.displayName = e.single ? p.name : p.name + " (" + d.flavour + ")";   // one look: no flavour
                    d.category = e.category;
                    CopyProduct(d, p);
                    d.notes = Join(e.notes, e.variantNotes[variant - 1]);
                    break;
                }
                case ItemKind.Weapon:
                {
                    ItemCatalog.WeaponEntry e = ItemCatalog.Weapon(baseId);
                    d.weaponType = e.type;
                    d.howObtained = e.howObtained;
                    d.notes = e.notes;
                    d.gearAngle = e.gearAngle;
                    // R7 (A25): the finger layer the generator drew over the grip (gear_<ID>_fingers), for the crew rig.
                    Sprite fingers = PartSprite(ItemCatalog.PieceSprite(id, FingersPiece));
                    if (fingers != null) d.pieces = new[] { new ItemDefinition.GearPiece { name = FingersPiece, sprite = fingers } };
                    if (e.def == null) // Vodka Firebomb: the thrown Vodka (WeaponStats.csv row "Vodka (thrown)")
                    {
                        ProductDef p = ItemCatalog.FirebombProduct;
                        d.displayName = p.name + " (thrown)";
                        d.damage = GameConfig.FireDamagePerSecond;
                        d.range = GameConfig.ThrowRange;
                        d.projectileSpeed = GameConfig.ThrowSpeed;
                        d.liquor = p.liquor;
                        d.throwable = p.throwable;
                        d.flammable = p.flammable;
                        d.color = ItemCatalog.Hex(p.color);
                    }
                    else
                    {
                        WeaponDef w = e.def;
                        d.displayName = w.name;
                        d.damage = w.damage;
                        d.range = w.range;
                        d.arc = w.arc;
                        d.cooldown = w.cooldown;
                        d.projectileSpeed = ItemDefinition.ProjectileSpeedOf(w);
                        d.color = ItemCatalog.Hex(w.color);
                    }
                    break;
                }
                case ItemKind.Armor:
                {
                    ItemCatalog.ArmorEntry e = ItemCatalog.ArmorEntryFor(baseId);
                    d.displayName = e.def.name;
                    d.damageReduction = e.def.reduction;
                    d.covers = e.def.covers;
                    d.color = ItemCatalog.Hex(e.def.color);
                    d.howObtained = e.howObtained;
                    d.notes = e.notes;
                    // LEV-65: the head, arm and leg art (gear_<ID>_<piece>) the generator drew for this armor.
                    List<ItemDefinition.GearPiece> pieces = new List<ItemDefinition.GearPiece>();
                    foreach (string n in PieceNames())
                    {
                        Sprite s = PartSprite(ItemCatalog.PieceSprite(id, n));
                        if (s != null) pieces.Add(new ItemDefinition.GearPiece { name = n, sprite = s });
                    }
                    d.pieces = pieces.ToArray();
                    break;
                }
            }

            d.worldSprite = PartSprite(ItemCatalog.WorldSprite(id));
            d.icon = PartSprite(ItemCatalog.IconSprite(id));
            d.gearSprite = kind == ItemKind.Product ? null : PartSprite(ItemCatalog.GearSprite(id));
        }

        static void CopyProduct(ItemDefinition d, ProductDef p)
        {
            d.price = p.price;
            d.heal = p.heal;
            d.tempHp = p.tempHealth;
            d.tempHpDuration = p.tempDuration;
            d.speedBonus = p.speedBonus;
            d.speedBonusDuration = p.speedDuration;
            d.liquor = p.liquor;
            d.throwable = p.throwable;
            d.flammable = p.flammable;
            d.color = ItemCatalog.Hex(p.color);
        }

        static string Join(string a, string b)
        {
            if (string.IsNullOrEmpty(a)) return b ?? "";
            return string.IsNullOrEmpty(b) ? a : a + "; " + b;
        }

        /// <summary>Validate() of every definition plus the sprite checks, as "ID: error" lines.</summary>
        public static List<string> ValidateAll(List<ItemDefinition> defs)
        {
            List<string> errors = new List<string>();
            foreach (ItemDefinition d in defs)
            {
                foreach (string e in d.Validate()) errors.Add(d.id + ": " + e);
                if (d.worldSprite == null) errors.Add(d.id + ": worldSprite " + ItemCatalog.WorldSprite(d.id) + " did not import");
                if (d.icon == null) errors.Add(d.id + ": icon " + ItemCatalog.IconSprite(d.id) + " did not import");
                if (d.kind != ItemKind.Product && d.gearSprite == null) errors.Add(d.id + ": gearSprite " + ItemCatalog.GearSprite(d.id) + " did not import");
                if (d.kind == ItemKind.Armor)
                    foreach (string piece in MissingPieces(d))
                        errors.Add(d.id + ": covers " + d.covers + " but " + ItemCatalog.PieceSprite(d.id, piece) + " did not import");
            }
            return errors;
        }

        /// <summary>The pieces an armor's covers need (ArmorDress.RequiredPieces) that it has no art for. The three
        /// first-pass torso armors draw only their gear sprite.</summary>
        public static List<string> MissingPieces(ItemDefinition d)
        {
            List<string> missing = new List<string>();
            foreach (string piece in ArmorDress.RequiredPieces(d.covers))
                if (!ArmorDress.HasPiece(d, piece)) missing.Add(piece);
            return missing;
        }

        /// <summary>Points each definition at its prefab (what LootDrop spawns in game) and checks the link both ways.</summary>
        static void LinkPrefabs(List<ItemDefinition> defs, List<GameObject> prefabs)
        {
            List<string> errors = new List<string>();
            for (int i = 0; i < defs.Count; i++)
            {
                ItemPickup p = prefabs[i] != null ? prefabs[i].GetComponent<ItemPickup>() : null;
                defs[i].prefab = p;
                EditorUtility.SetDirty(defs[i]);
                if (p == null) errors.Add(defs[i].id + ": prefab " + PrefabPath(defs[i]) + " has no ItemPickup");
                else if (p.definition != defs[i]) errors.Add(defs[i].id + ": prefab " + PrefabPath(defs[i]) + " holds another definition");
            }
            if (errors.Count > 0) throw new Exception("[ItemPipeline] " + errors.Count + " prefab link error(s):\n" + string.Join("\n", errors.ToArray()));
        }

        // ---------------------------------------------------------------- 4. library
        static void BuildLibrary(List<ItemDefinition> defs)
        {
            ItemLibrary lib = AssetDatabase.LoadAssetAtPath<ItemLibrary>(LibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<ItemLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }
            lib.items = defs.ToArray();
            // The customer's hand basket (LEV-27): the full and empty sprites from the item parts.
            lib.basket = PartSprite("basket");
            lib.basketEmpty = PartSprite("basket_empty");
            // LEV-65: ammo boxes by AmmoKind, projectiles by ProjectileStyle, the effect flipbooks and the props.
            int kinds = Enum.GetValues(typeof(AmmoKind)).Length;
            lib.ammoWorld = new Sprite[kinds];
            lib.ammoIcons = new Sprite[kinds];
            for (int k = 0; k < kinds; k++)
            {
                string ammo = ItemCatalog.AmmoId((AmmoKind)k);
                if (ammo == null) continue;
                lib.ammoWorld[k] = PartSprite(ItemCatalog.WorldSprite(ammo));
                lib.ammoIcons[k] = PartSprite(ItemCatalog.IconSprite(ammo));
            }
            int styles = Enum.GetValues(typeof(ProjectileStyle)).Length;
            lib.projectiles = new Sprite[styles];
            for (int s = 0; s < styles; s++)
            {
                string proj = ItemCatalog.ProjectileSprite((ProjectileStyle)s);
                if (proj != null) lib.projectiles[s] = PartSprite(proj);
            }
            lib.smoke = PartSprite(ItemCatalog.SmokeSprite);
            lib.flameFrames = Frames(ItemCatalog.FlameFramePrefix);
            lib.blastFrames = Frames(ItemCatalog.BlastFramePrefix);
            lib.uboatCart = PartSprite(ItemCatalog.UBoatCartSprite);
            lib.uboatCartEnd = PartSprite(ItemCatalog.UBoatCartEndSprite);
            lib.caravan = PartSprite(ItemCatalog.CaravanSprite);
            EditorUtility.SetDirty(lib);
            ItemLibrary.Reload();
        }

        /// <summary>A flipbook's frames: prefix0, prefix1, ... up to the first missing one.</summary>
        static Sprite[] Frames(string prefix)
        {
            List<Sprite> frames = new List<Sprite>();
            for (Sprite s; (s = PartSprite(prefix + frames.Count)) != null;) frames.Add(s);
            return frames.ToArray();
        }

        /// <summary>The LEV-65 library sprites that must import: every ammo box (world and icon), every projectile but the
        /// Shock Rifle's bolt, the smoke puff, both flipbooks and the three props, as "what: problem" lines.</summary>
        public static List<string> ValidateLibrary(ItemLibrary lib)
        {
            List<string> errors = new List<string>();
            if (lib == null) { errors.Add("ItemLibrary missing"); return errors; }
            foreach (AmmoKind k in Enum.GetValues(typeof(AmmoKind)))
            {
                if (k == AmmoKind.None) continue;
                if (At(lib.ammoWorld, (int)k) == null) errors.Add("ammo " + k + ": " + ItemCatalog.WorldSprite(ItemCatalog.AmmoId(k)) + " missing");
                if (At(lib.ammoIcons, (int)k) == null) errors.Add("ammo " + k + ": " + ItemCatalog.IconSprite(ItemCatalog.AmmoId(k)) + " missing");
            }
            foreach (ProjectileStyle s in Enum.GetValues(typeof(ProjectileStyle)))
                if (ItemCatalog.ProjectileSprite(s) != null && At(lib.projectiles, (int)s) == null) errors.Add("projectile " + s + ": " + ItemCatalog.ProjectileSprite(s) + " missing");
            if (lib.smoke == null) errors.Add(ItemCatalog.SmokeSprite + " missing");
            if (lib.flameFrames == null || lib.flameFrames.Length < 2) errors.Add(ItemCatalog.FlameFramePrefix + "* flipbook missing");
            if (lib.blastFrames == null || lib.blastFrames.Length < 2) errors.Add(ItemCatalog.BlastFramePrefix + "* flipbook missing");
            if (lib.uboatCart == null) errors.Add(ItemCatalog.UBoatCartSprite + " missing");
            if (lib.uboatCartEnd == null) errors.Add(ItemCatalog.UBoatCartEndSprite + " missing");
            if (lib.caravan == null) errors.Add(ItemCatalog.CaravanSprite + " missing");
            return errors;
        }

        static Sprite At(Sprite[] a, int i) { return a != null && i >= 0 && i < a.Length ? a[i] : null; }

        // ---------------------------------------------------------------- 5. clips + controller
        class Clip
        {
            public readonly AnimationClip clip;
            public Clip(AnimationClip c) { clip = c; }

            public Clip Curve(string path, Type type, string prop, params float[] tv)
            {
                Keyframe[] keys = new Keyframe[tv.Length / 2];
                for (int i = 0; i < keys.Length; i++) keys[i] = new Keyframe(tv[i * 2], tv[i * 2 + 1]);
                AnimationCurve curve = new AnimationCurve(keys);
                for (int i = 0; i < keys.Length; i++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                    AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                }
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, type, prop), curve);
                return this;
            }

            public Clip PosX(string path, params float[] tv) { return Curve(path, typeof(Transform), "m_LocalPosition.x", tv); }
            public Clip PosY(string path, params float[] tv) { return Curve(path, typeof(Transform), "m_LocalPosition.y", tv); }
            public Clip Rot(string path, params float[] tv) { return Curve(path, typeof(Transform), "localEulerAnglesRaw.z", tv); }
            public Clip ScaleX(string path, params float[] tv) { return Curve(path, typeof(Transform), "m_LocalScale.x", tv); }
            public Clip ScaleY(string path, params float[] tv) { return Curve(path, typeof(Transform), "m_LocalScale.y", tv); }
            /// <summary>Uniform scale of a flat ground sprite (its local x and y).</summary>
            public Clip ScaleXY(string path, params float[] tv) { ScaleX(path, tv); return ScaleY(path, tv); }

            /// <summary>A looping wave: rest + amp * sin(2 pi t / length + phase), n keys.</summary>
            public Clip Wave(string path, string prop, float length, float rest, float amp, float phase, int n = 8)
            {
                float[] tv = new float[(n + 1) * 2];
                for (int i = 0; i <= n; i++)
                {
                    tv[i * 2] = length * i / n;
                    tv[i * 2 + 1] = rest + amp * Mathf.Sin(2f * Mathf.PI * i / n + phase);
                }
                return Curve(path, typeof(Transform), prop, tv);
            }
        }

        /// <summary>Rewrites the clip's curves in place when it exists, so its GUID (and every reference to it) is kept (N4).</summary>
        static AnimationClip MakeClip(string name, bool loop, Action<Clip> build)
        {
            string path = AnimDir + "/" + name + ".anim";
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool created = clip == null;
            if (created) clip = new AnimationClip();
            foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip)) AnimationUtility.SetEditorCurve(clip, b, null);
            clip.frameRate = 30f;
            clip.name = name;
            build(new Clip(clip));
            AnimationClipSettings s = AnimationUtility.GetAnimationClipSettings(clip);
            s.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, s);
            if (created) AssetDatabase.CreateAsset(clip, path);
            else EditorUtility.SetDirty(clip);
            return clip;
        }

        /// <summary>Item.controller (Idle, Pickup, Use = eat / drink / put on) and one override per other Use style.</summary>
        static Dictionary<ItemVisual.UseStyle, RuntimeAnimatorController> BuildAnimations()
        {
            const float L = ItemVisual.RestLift;
            const string M = MotionPath;

            // Idle: a gentle bob with the shadow shrinking as the item rises, and a slow wobble about the item's base.
            AnimationClip idle = MakeClip("Idle", true, c => c
                .Wave(M, "m_LocalPosition.y", 2.4f, L + 0.04f, 0.04f, -Mathf.PI * 0.5f)
                .Wave(M, "localEulerAnglesRaw.z", 2.4f, 0f, 3.5f, 0f)
                .Wave("Shadow", "m_LocalScale.x", 2.4f, 0.93f, 0.07f, Mathf.PI * 0.5f)
                .Wave("Shadow", "m_LocalScale.y", 2.4f, 0.93f, 0.07f, Mathf.PI * 0.5f));

            // Pickup: pops up and swells, then shrinks out toward the crew; shadow and glow go with it.
            AnimationClip pickup = MakeClip("Pickup", false, c => c
                .PosY(M, 0f, L, 0.12f, L + 0.36f, 0.45f, L + 0.5f)
                .ScaleX(M, 0f, 1f, 0.1f, 1.3f, 0.2f, 1.15f, 0.45f, 0f)
                .ScaleY(M, 0f, 1f, 0.1f, 1.3f, 0.2f, 1.15f, 0.45f, 0f)
                .Rot(M, 0f, 0f, 0.45f, 0f)
                .ScaleXY("Shadow", 0f, 1f, 0.3f, 0f, 0.45f, 0f)
                .ScaleXY("Glow", 0f, 1f, 0.15f, PickupGlowSwell, 0.35f, 0f, 0.45f, 0f));

            // Use (eat / drink / put on): squash, stretch up and tip toward the mouth, settle.
            AnimationClip use = MakeClip("Use", false, c => c
                .ScaleX(M, 0f, 1f, 0.08f, 1.22f, 0.2f, 0.86f, 0.32f, 1.1f, 0.44f, 0.96f, 0.6f, 1f)
                .ScaleY(M, 0f, 1f, 0.08f, 0.78f, 0.2f, 1.18f, 0.32f, 0.92f, 0.44f, 1.03f, 0.6f, 1f)
                .PosY(M, 0f, L, 0.08f, L, 0.2f, L + 0.1f, 0.44f, L + 0.04f, 0.6f, L)
                .Rot(M, 0f, 0f, 0.2f, 0f, 0.32f, -18f, 0.44f, -14f, 0.6f, 0f));

            // Throw (Vodka Firebomb): wind-up squash, an arc with two spins, a burst on landing, then back in hand.
            AnimationClip thrown = MakeClip("Use_Throw", false, c => c
                .PosX(M, 0f, 0f, 0.1f, 0f, 0.3f, 0.5f, 0.55f, 1f, 0.6f, 1f, 0.62f, 0f, 0.95f, 0f)
                .PosY(M, 0f, L, 0.1f, L - 0.03f, 0.3f, L + 0.55f, 0.55f, L, 0.95f, L)
                .Rot(M, 0f, 0f, 0.1f, 12f, 0.3f, -340f, 0.55f, -720f, 0.6f, -720f, 0.62f, 0f, 0.95f, 0f)
                .ScaleX(M, 0f, 1f, 0.1f, 1.15f, 0.2f, 1f, 0.55f, 1f, 0.58f, 1.5f, 0.62f, 0f, 0.75f, 0f, 0.95f, 1f)
                .ScaleY(M, 0f, 1f, 0.1f, 0.85f, 0.2f, 1f, 0.55f, 1f, 0.58f, 0.6f, 0.62f, 0f, 0.75f, 0f, 0.95f, 1f));

            // Swing (melee weapons): wind back, chop through, follow-through, recover.
            AnimationClip swing = MakeClip("Use_Swing", false, c => c
                .Rot(M, 0f, 0f, 0.14f, 40f, 0.26f, -75f, 0.34f, -60f, 0.5f, 0f)
                .PosY(M, 0f, L, 0.14f, L + 0.04f, 0.26f, L - 0.03f, 0.5f, L)
                .ScaleX(M, 0f, 1f, 0.14f, 0.95f, 0.26f, 1.08f, 0.5f, 1f));

            // Fire (Shock Rifle): a sharp kick back and up, then settle.
            AnimationClip fire = MakeClip("Use_Fire", false, c => c
                .PosX(M, 0f, 0f, 0.04f, -0.12f, 0.12f, -0.06f, 0.4f, 0f)
                .Rot(M, 0f, 0f, 0.04f, 10f, 0.3f, 0f, 0.4f, 0f)
                .ScaleX(M, 0f, 1f, 0.04f, 1.08f, 0.2f, 1f, 0.4f, 1f)
                .ScaleY(M, 0f, 1f, 0.04f, 0.94f, 0.2f, 1f, 0.4f, 1f));

            // N4: the controller is updated in place (states, transitions and their sub-asset fileIDs are kept) and only
            // created when missing. Parameters, states and transitions are matched by name / target; strays are removed.
            AnimatorController ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (ac == null) ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ac.parameters = new[]
            {
                Param("Pickup", AnimatorControllerParameterType.Trigger),
                Param("Use", AnimatorControllerParameterType.Trigger),
                Param(ItemVisual.CollectedParamName, AnimatorControllerParameterType.Bool),
            };
            AnimatorStateMachine sm = ac.layers[0].stateMachine;
            AnimatorState sIdle = State(sm, ItemVisual.IdleState, idle, new Vector3(300, 0));
            AnimatorState sPickup = State(sm, ItemVisual.PickupState, pickup, new Vector3(150, 200));
            AnimatorState sUse = State(sm, ItemVisual.UseState, use, new Vector3(450, 200));
            foreach (ChildAnimatorState c in sm.states)
                if (c.state != sIdle && c.state != sPickup && c.state != sUse) sm.RemoveState(c.state);
            sm.defaultState = sIdle;
            AnimatorStateTransition toPickup = AnyState(sm, sPickup, "Pickup", 0.03f);
            AnimatorStateTransition toUse = AnyState(sm, sUse, "Use", 0.05f);
            foreach (AnimatorStateTransition t in sm.anyStateTransitions)
                if (t != toPickup && t != toUse) sm.RemoveAnyStateTransition(t);
            // A collected item stays shrunk out until ItemPickup destroys it; the review (P) pops it back.
            AnimatorStateTransition back = Transition(sPickup, sIdle);
            back.hasExitTime = true; back.exitTime = 1f; back.duration = 0f;
            back.conditions = new[] { new AnimatorCondition { mode = AnimatorConditionMode.IfNot, threshold = 0f, parameter = ItemVisual.CollectedParamName } };
            AnimatorStateTransition done = Transition(sUse, sIdle);
            done.hasExitTime = true; done.exitTime = 1f; done.duration = 0.08f;
            done.conditions = new AnimatorCondition[0];
            Transition(sIdle, null);
            EditorUtility.SetDirty(ac);

            Dictionary<ItemVisual.UseStyle, RuntimeAnimatorController> result = new Dictionary<ItemVisual.UseStyle, RuntimeAnimatorController> { { ItemVisual.UseStyle.Consume, ac } };
            Dictionary<ItemVisual.UseStyle, AnimationClip> own = new Dictionary<ItemVisual.UseStyle, AnimationClip>
            {
                { ItemVisual.UseStyle.Throw, thrown }, { ItemVisual.UseStyle.Swing, swing }, { ItemVisual.UseStyle.Fire, fire },
            };
            foreach (KeyValuePair<ItemVisual.UseStyle, AnimationClip> kv in own)
            {
                string path = AnimDir + "/Item" + kv.Key + ".overrideController";
                AnimatorOverrideController oc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
                bool created = oc == null;
                if (created) oc = new AnimatorOverrideController(ac);
                else if (oc.runtimeAnimatorController != ac) oc.runtimeAnimatorController = ac;
                oc.name = "Item" + kv.Key;
                List<KeyValuePair<AnimationClip, AnimationClip>> overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>(oc.overridesCount);
                oc.GetOverrides(overrides);
                foreach (KeyValuePair<AnimationClip, AnimationClip> o in overrides)
                    if (o.Key != use && o.Value != null) oc[o.Key] = null;
                oc[use] = kv.Value;
                if (created) AssetDatabase.CreateAsset(oc, path);
                else EditorUtility.SetDirty(oc);
                result[kv.Key] = oc;
            }
            return result;
        }

        static AnimatorControllerParameter Param(string name, AnimatorControllerParameterType type)
        {
            return new AnimatorControllerParameter { name = name, type = type };
        }

        /// <summary>The state of that name (added when missing), with its motion and graph position.</summary>
        static AnimatorState State(AnimatorStateMachine sm, string name, Motion m, Vector3 pos)
        {
            AnimatorState s = null;
            foreach (ChildAnimatorState c in sm.states)
            {
                if (c.state.name != name) continue;
                if (s == null) s = c.state;
                else sm.RemoveState(c.state);
            }
            if (s == null) s = sm.AddState(name, pos);
            ChildAnimatorState[] states = sm.states;
            for (int i = 0; i < states.Length; i++)
                if (states[i].state == s) states[i].position = pos;
            sm.states = states;
            s.motion = m;
            s.writeDefaultValues = true;
            return s;
        }

        /// <summary>The single Any State transition into s (added when missing), fired by the trigger param.</summary>
        static AnimatorStateTransition AnyState(AnimatorStateMachine sm, AnimatorState s, string param, float duration)
        {
            AnimatorStateTransition t = null;
            foreach (AnimatorStateTransition x in sm.anyStateTransitions)
            {
                if (x.destinationState != s) continue;
                if (t == null) t = x;
                else sm.RemoveAnyStateTransition(x);
            }
            if (t == null) t = sm.AddAnyStateTransition(s);
            t.conditions = new[] { new AnimatorCondition { mode = AnimatorConditionMode.If, threshold = 0f, parameter = param } };
            t.hasExitTime = false;
            t.duration = duration;
            t.canTransitionToSelf = true;
            return t;
        }

        /// <summary>Leaves from with a single transition to to (added when missing); null removes all of them.</summary>
        static AnimatorStateTransition Transition(AnimatorState from, AnimatorState to)
        {
            AnimatorStateTransition t = null;
            foreach (AnimatorStateTransition x in from.transitions)
            {
                if (to != null && t == null && x.destinationState == to) t = x;
                else from.RemoveTransition(x);
            }
            if (t == null && to != null) t = from.AddTransition(to);
            return t;
        }

        // ---------------------------------------------------------------- 6. item prefab
        /// <summary>The first child of that name (created when missing), its local transform reset. Reusing it keeps its
        /// fileID, so a rebuild with no changes writes the same prefab (N4).</summary>
        static GameObject Child(string name, Transform parent)
        {
            Transform t = null;
            foreach (Transform c in parent)
                if (c.name == name) { t = c; break; }
            GameObject go = t != null ? t.gameObject : new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go;
        }

        static T Comp<T>(GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        static readonly Quaternion Flat = Quaternion.Euler(90f, 45f, 0f);

        /// <summary>How far an item's card slides toward the camera (ItemCard.depthBias).</summary>
        public const float CardDepthBias = 0.25f;
        const float PickupGlowSwell = ItemVisual.PickupGlowSwell, ShadowHeight = ItemVisual.ShadowHeight, GlowHeight = ItemVisual.GlowHeight;

        /// <summary>Drop shadow width from the item's footprint: 0.9 of its sprite width as drawn on the ground (at
        /// <see cref="ItemVisual.LootScale"/>; R7: it was the unscaled width, so the rings sat inside the scaled loot),
        /// 0.3 .. ShadowMax (D3).</summary>
        public static float ShadowWidth(Sprite world)
        {
            float width = world != null ? world.bounds.size.x * ItemVisual.LootScale(world) : 0.5f;
            return Mathf.Clamp(width * 0.9f, 0.3f, ItemVisual.ShadowMax);
        }

        /// <summary>Loot glow ring width: a little wider than the shadow, 0.45 .. GlowMax (D3).</summary>
        public static float GlowWidth(Sprite world) { return Mathf.Clamp(ShadowWidth(world) * 1.35f, 0.45f, ItemVisual.GlowMax); }

        /// <summary>
        /// A flat ground sprite: the named node lies flat (the clips scale it about 1), its "Fx" child draws the sprite
        /// in Simple mode, scaled to size (world units). Sliced mode on these borderless FX sprites drew a dark seam
        /// across the glow (D5).
        /// </summary>
        static SpriteRenderer FlatFx(string name, Transform root, float height, Sprite s, Vector2 size, int order)
        {
            GameObject node = Child(name, root);
            node.transform.localPosition = new Vector3(0f, height, 0f);
            node.transform.localRotation = Flat;
            GameObject fx = Child("Fx", node.transform);
            SpriteRenderer r = Comp<SpriteRenderer>(fx);
            r.sprite = s;
            r.sortingOrder = order;
            r.drawMode = SpriteDrawMode.Simple;
            Vector2 b = s != null ? (Vector2)s.bounds.size : Vector2.one;
            fx.transform.localScale = new Vector3(size.x / b.x, size.y / b.y, 1f);
            return r;
        }

        /// <summary>
        /// Builds or updates an item prefab. An existing prefab is loaded and updated in place (its objects and components
        /// matched by name and type), so a rebuild keeps every fileID and a rebuild with no changes leaves the file as it
        /// was (N4). The builder still owns every value it sets; extra components or children added by hand survive.
        /// </summary>
        public static GameObject BuildItemPrefab(ItemDefinition d, RuntimeAnimatorController controller)
        {
            string path = PrefabPath(d);
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
            GameObject root = exists ? PrefabUtility.LoadPrefabContents(path) : new GameObject(d.id);
            try
            {
                FillPrefab(root, d, controller);
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(root);
                else UnityEngine.Object.DestroyImmediate(root);
            }
        }

        static void FillPrefab(GameObject root, ItemDefinition d, RuntimeAnimatorController controller)
        {
            root.name = d.id;
            ItemPickup pickup = Comp<ItemPickup>(root);
            ItemVisual visual = Comp<ItemVisual>(root);
            Animator animator = Comp<Animator>(root);
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            float shadowW = ShadowWidth(d.worldSprite), glowW = GlowWidth(d.worldSprite);
            SpriteRenderer sr = FlatFx("Shadow", root.transform, ShadowHeight, FxSprite(ShadowSprite), new Vector2(shadowW, shadowW * 0.5f), -10);
            SpriteRenderer gr = FlatFx("Glow", root.transform, GlowHeight, FxSprite(GlowSprite), new Vector2(glowW, glowW), -9);

            // The same camera-facing card as shelf stock and baskets (ItemCard: no per-frame raycasts). Built facing the
            // review camera so the scene and edit-mode captures look right before ItemCard places it.
            GameObject vis = Child("Visual", root.transform);
            Comp<ItemCard>(vis).depthBias = CardDepthBias;
            vis.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            vis.transform.localScale = new Vector3(1f, 1f / Mathf.Cos(40f * Mathf.Deg2Rad), 1f);
            GameObject motion = Child("Motion", vis.transform);
            motion.transform.localPosition = new Vector3(0f, ItemVisual.RestLift, 0f);
            GameObject spr = Child("Sprite", motion.transform);
            SpriteRenderer itemRenderer = Comp<SpriteRenderer>(spr);
            itemRenderer.sprite = d.worldSprite;

            visual.definition = d;
            visual.animator = animator;
            visual.motion = motion.transform;
            visual.sprite = itemRenderer;
            visual.shadow = sr;
            visual.glow = gr;
            visual.Apply(d);
            pickup.definition = d;
            pickup.visual = visual;

            GearMount gear = root.GetComponent<GearMount>();
            if (d.kind != ItemKind.Product) Comp<GearMount>(root).Set(d);
            else if (gear != null) UnityEngine.Object.DestroyImmediate(gear);
        }

        // ---------------------------------------------------------------- 7. human-review scene
        static Material Mat(string name, Color c)
        {
            string path = ArtDir + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit");
                m = new Material(sh != null ? sh : Shader.Find("Standard"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.color = c;
            return m;
        }

        /// <summary>
        /// The scene's root objects, matched by name so a rebuild reuses them (and their fileIDs) instead of starting from
        /// an empty scene (N4). Take() hands out an existing root or a new one; Finish() deletes the roots nobody took and
        /// puts the rest in build order.
        /// </summary>
        class SceneRoots
        {
            readonly Dictionary<string, GameObject> existing = new Dictionary<string, GameObject>();
            readonly List<GameObject> order = new List<GameObject>();

            public SceneRoots(Scene scene)
            {
                foreach (GameObject go in scene.GetRootGameObjects())
                {
                    if (existing.ContainsKey(go.name)) UnityEngine.Object.DestroyImmediate(go);
                    else existing[go.name] = go;
                }
            }

            /// <summary>The root of that name with its world transform reset, or make() renamed to it.</summary>
            public GameObject Take(string name, Func<GameObject> make)
            {
                GameObject go;
                if (existing.TryGetValue(name, out go)) existing.Remove(name);
                else go = make();
                go.name = name;
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                go.transform.localScale = Vector3.one;
                order.Add(go);
                return go;
            }

            public GameObject Take(string name) { return Take(name, () => new GameObject(name)); }

            /// <summary>An instance of prefab (an old root of that name from another source is replaced).</summary>
            public GameObject Instance(string name, GameObject prefab)
            {
                GameObject old;
                if (existing.TryGetValue(name, out old) && PrefabUtility.GetCorrespondingObjectFromSource(old) != prefab)
                {
                    existing.Remove(name);
                    UnityEngine.Object.DestroyImmediate(old);
                }
                return Take(name, () => (GameObject)PrefabUtility.InstantiatePrefab(prefab));
            }

            public void Finish()
            {
                foreach (GameObject go in existing.Values) UnityEngine.Object.DestroyImmediate(go);
                existing.Clear();
                for (int i = 0; i < order.Count; i++) order[i].transform.SetSiblingIndex(i);
            }
        }

        static void BuildReviewScene(List<GameObject> prefabs)
        {
            Scene scene = File.Exists(ScenePath)
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SceneRoots roots = new SceneRoots(scene);

            GameObject light = roots.Take("Directional Light");
            Light l = Comp<Light>(light);
            l.type = LightType.Directional;
            l.color = new Color(1f, 0.82f, 0.62f);
            l.intensity = 1.1f;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // Same ortho camera and dark lot ground as EnemyReview.
            GameObject camGo = roots.Take("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = Comp<Camera>(camGo);
            Comp<AudioListener>(camGo);
            cam.orthographic = true;
            cam.orthographicSize = 8.6f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.04f, 0.035f);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 120f;
            camGo.transform.rotation = ItemReviewDirector.ViewRotation;
            camGo.transform.position = Vector3.up * 0.3f - camGo.transform.forward * 30f;

            GameObject plane = roots.Take("Ground", () => GameObject.CreatePrimitive(PrimitiveType.Plane));
            plane.transform.localScale = new Vector3(6f, 1f, 6f);
            plane.GetComponent<MeshRenderer>().sharedMaterial = Mat("ReviewGround", new Color(0.2f, 0.17f, 0.14f));

            ItemReviewDirector director = Comp<ItemReviewDirector>(roots.Take("Item Review Director"));
            director.reviewCamera = cam;
            director.basketSprite = PartSprite(ItemCatalog.BasketSprite);
            director.items.Clear();

            // Rows (ItemReviewDirector.Layout): one per product (variants side by side), the weapons in two rows of
            // three, then the armor. Every row is at most MaxPerRow wide, so the overview shows every item uncut.
            Material strip = Mat("ReviewRow", new Color(0.13f, 0.11f, 0.09f));
            Vector3 right = Quaternion.Euler(0f, 45f, 0f) * Vector3.right;
            List<ItemDefinition> defs = prefabs.ConvertAll(p => p.GetComponent<ItemPickup>().definition);
            List<ItemReviewDirector.Row> rows = ItemReviewDirector.Layout(defs);
            for (int r = 0; r < rows.Count; r++)
            {
                List<int> row = rows[r].items;
                for (int c = 0; c < row.Count; c++)
                {
                    GameObject go = roots.Instance(prefabs[row[c]].name, prefabs[row[c]]);
                    go.transform.position = ItemReviewDirector.GridPosition(r, c);
                    director.items.Add(go.GetComponent<ItemVisual>());
                }
                GameObject s = roots.Take("Row " + r + " " + rows[r].name, () =>
                {
                    GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    UnityEngine.Object.DestroyImmediate(cube.GetComponent<Collider>());
                    return cube;
                });
                Vector3 a = ItemReviewDirector.GridPosition(r, 0), b = ItemReviewDirector.GridPosition(r, row.Count - 1);
                s.transform.position = (a + b) * 0.5f - right * 0.45f + Vector3.up * 0.005f;
                s.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
                s.transform.localScale = new Vector3((row.Count - 1) * ItemReviewDirector.ColumnPitch + 2.2f, 0.01f, 1.6f);
                s.GetComponent<MeshRenderer>().sharedMaterial = strip;
            }

            // Crew dummy (E equips the selected weapon or armor on it).
            GameObject crewPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPipelineBuilder.PrefabDir + "/Character1.prefab");
            if (crewPrefab == null) throw new Exception("Run the Character Pipeline first: Character1.prefab is missing");
            GameObject dummy = roots.Instance("Crew Dummy (Character1)", crewPrefab);
            dummy.transform.position = ItemReviewDirector.DummyPosition;
            CrewMemberInput ci = dummy.GetComponent<CrewMemberInput>();
            if (ci != null) ci.inputMode = CrewMemberInput.InputMode.None;
            director.dummy = dummy;

            // Customer holding the basket: the customers' body (Enemy1, see EnemyPrefabSet.mob) standing still.
            GameObject custPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPipelineBuilder.PrefabDir + "/Enemy1.prefab");
            if (custPrefab == null) throw new Exception("Run the Enemy Pipeline first: Enemy1.prefab is missing");
            GameObject customer = roots.Instance("Customer (Enemy1 body)", custPrefab);
            customer.transform.position = ItemReviewDirector.CustomerPosition;
            EnemyController ec = customer.GetComponent<EnemyController>();
            if (ec != null) ec.mode = EnemyController.ControlMode.Hold;
            director.customer = customer;

            // Cart: spawned at runtime (the game's cart is built from runtime materials) with two boxes.
            GameObject spot = roots.Take("Cart Spot");
            spot.transform.position = ItemReviewDirector.CartPosition;
            spot.transform.rotation = Quaternion.Euler(0f, 135f, 0f); // length across the screen, open top toward the camera
            director.cartSpot = spot.transform;

            roots.Finish();
            EditorUtility.SetDirty(director);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
    }
}
