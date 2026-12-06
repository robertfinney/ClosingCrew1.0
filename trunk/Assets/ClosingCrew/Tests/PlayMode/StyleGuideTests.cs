using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// Style Guide pipeline (Documentation/Agents/28-30): the code-drawn UI skin, fonts, HUD portraits, event banner
    /// text and the review hooks.
    /// </summary>
    public class StyleGuideTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        const string SceneName = "ClosingCrew";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
#endif
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (GameManager.Instance != null) Object.Destroy(GameManager.Instance.gameObject);
            yield return null;
            Scene empty = SceneManager.CreateScene("StyleGuideTests_Empty_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            Scene store = SceneManager.GetSceneByName(SceneName);
            if (store.IsValid() && store.isLoaded) yield return SceneManager.UnloadSceneAsync(store);
        }

        [Test]
        public void FontsAlwaysResolve()
        {
            Assert.IsNotNull(UiSkin.TitleFont, "title font");
            Assert.IsNotNull(UiSkin.GameOverFont, "game over font");
            Assert.IsNotNull(UiSkin.BodyFont, "body font");
            Assert.IsNotNull(UiSkin.BodyBoldFont, "bold font");
        }

        [Test]
        public void StyleGuideFontFilesAreUsed()
        {
            Assert.IsTrue(UiSkin.HasStyleFonts, "font files in Art/Fonts/Resources/UiFonts");
            Assert.AreEqual("Kingthings Serifique", UiSkin.TitleFont.name);
            Assert.AreEqual("BLOODY", UiSkin.GameOverFont.name);
            Assert.AreEqual("PTSerif-Regular", UiSkin.BodyFont.name);
            Assert.AreEqual("PTSerif-Bold", UiSkin.BodyBoldFont.name);
        }

        [Test]
        public void EveryEventHasABannerTitleAndAQuotedFlavourLine()
        {
            foreach (NightEvent e in System.Enum.GetValues(typeof(NightEvent)))
            {
                Assert.IsFalse(string.IsNullOrEmpty(GameConfig.EventTitle(e)), e + " title");
                string d = GameConfig.EventDescription(e);
                Assert.IsTrue(d.StartsWith("“") && d.EndsWith("”"), e + " flavour line is in quotation marks: " + d);
            }
            Assert.AreEqual("“The fog has teeth tonight. Keep the doors closed...”", GameConfig.EventDescription(NightEvent.Mist));
        }

        [Test]
        public void ButtonSetsAreNineSlicedForAnySize()
        {
            foreach (UiButtonSet set in System.Enum.GetValues(typeof(UiButtonSet)))
            {
                Sprite s = UiSkin.FrameSprite(set);
                Assert.IsNotNull(s, set + " sprite");
                Assert.Greater(s.border.x, 0f, set + " has a 9-slice border");
            }
            foreach (UiTone t in System.Enum.GetValues(typeof(UiTone)))
                Assert.AreNotEqual(UiSkin.Rule(t), UiSkin.Body(t), t + " has distinct rule and fill");
        }

        [UnityTest]
        public IEnumerator EventBannerTextShrinksToFitFourEvents()
        {
            yield return null;
            GUIStyle style = new GUIStyle { font = UiSkin.BodyBoldFont, fontSize = 34, alignment = TextAnchor.MiddleCenter };
            Rect r = new Rect(0, 0, 340, 60);
            int one = UiSkin.FitSize("THE MIST", style, r, 34);
            int four = UiSkin.FitSize("THE MIST\nZOMBIE OUTBREAK\nEF4 TORNADO\nGROCERY WAR", style, r, 34);
            Assert.Less(four, one, "more event lines use a smaller size in the same banner");
            style.fontSize = four;
            Vector2 size = style.CalcSize(new GUIContent("THE MIST\nZOMBIE OUTBREAK\nEF4 TORNADO\nGROCERY WAR"));
            Assert.LessOrEqual(size.x, r.width + 0.5f);
            Assert.LessOrEqual(size.y, r.height + 2f);
        }

        [UnityTest]
        public IEnumerator PortraitRendersForASavedLook()
        {
            string json = JsonUtility.ToJson(CharacterAppearance.Presets[0]);
            Assert.IsNull(HudPortraits.Get(json), "queued on first request, not rendered inside OnGUI");
            Texture t = null;
            for (int i = 0; i < 10 && t == null; i++) { yield return null; t = HudPortraits.Get(json); }
            Assert.IsNotNull(t, "portrait rendered within a few frames");
            Assert.AreEqual(192, t.width);
            Assert.AreSame(t, HudPortraits.Get(json), "cached, not re-rendered");
        }

        [UnityTest]
        public IEnumerator RosterGetsStyleFrames()
        {
            GameManager.Instance.OpenRoster(false);
            yield return null;
            Assert.IsNotNull(GameManager.Instance.Roster);
            Button proceed = GameManager.Instance.Roster.transform.Find("Proceed").GetComponent<Button>();
            Assert.IsNotNull(proceed.transform.Find(UiSkin.FrameName), "PROCEED has the menu-set frame");
            foreach (Text t in GameManager.Instance.Roster.GetComponentsInChildren<Text>(true))
                Assert.IsTrue(t.font == UiSkin.BodyFont || t.font == UiSkin.BodyBoldFont, t.name + " uses PT Serif");
        }

        [UnityTest]
        public IEnumerator ReviewHooksReachNightAndGameOver()
        {
            GameManager gm = GameManager.Instance;
            gm.GoToHuddle();
            yield return null;
            gm.StartWorkDay();
            gm.SetDayElapsedForReview(GameConfig.DaytimeLength + 1f);
            yield return null;
            yield return null;
            Assert.AreEqual(DayPhase.Nighttime, gm.Phase);
            gm.ForceDefeatForReview("test");
            Assert.AreEqual(GameState.Defeat, gm.State);
        }
        // ---------------------------------------------------------------- batch 2: atmosphere

        [Test]
        public void MistFadeCurveTakesThreeSeconds()
        {
            Assert.AreEqual(0f, MistVolume.FadeAt(0f), 1e-4f);
            Assert.AreEqual(0.5f, MistVolume.FadeAt(1.5f), 1e-3f);
            Assert.Less(MistVolume.FadeAt(2.5f), 1f);
            Assert.AreEqual(1f, MistVolume.FadeAt(3f), 1e-4f);
            Assert.AreEqual(3.048f, MistVolume.RevealRadius, 1e-3f, "10 feet");
        }

        /// <summary>Juice2 round 2 R2 / D3 (LEV-98): a dead enemy's corpse holds, fades, then is removed.</summary>
        [UnityTest]
        public IEnumerator GameEnemyCorpseHoldsThenFadesBeforeItIsRemoved()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            Enemy e = Enemy.Spawn(gm.WorldRoot, gm.Crew[0].transform.position + Vector3.forward * 8f, GameConfig.Zombie, false);
            yield return null;
            Assert.IsNotNull(e.Body, "sprite body");
            Assert.AreEqual(EnemyController.ControlMode.Puppet, e.Body.mode);
            CharacterRig rig = e.Body.rig;
            e.GetComponent<Health>().TakeDamage(9999f, null);
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(1f, rig.Fade, 1e-3f, "the corpse holds for about 0.9 s");
            yield return new WaitForSeconds(0.6f);
            Assert.That(rig.Fade, Is.InRange(0.05f, 0.9f), "then fades");
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(e == null, "and is removed at about 1.5 s");
        }

        IEnumerator StartNight(GameManager gm)
        {
            gm.GoToHuddle();
            yield return null;
            gm.StartWorkDay();
            gm.SetDayElapsedForReview(GameConfig.DaytimeLength + 0.5f);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator MistFadesInAndClearsASoftCircleAroundTheLocalPlayer()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            gm.Director.Trigger(NightEvent.Mist);
            yield return null;
            MistVolume mist = gm.Director.Mist;
            Assert.IsNotNull(mist, "the mist event builds the mist volume");
            Assert.Less(mist.Fade, 0.2f, "starts hidden");
            yield return new WaitForSeconds(1.5f);
            Assert.Greater(mist.Fade, 0.25f);
            Assert.Less(mist.Fade, 0.9f, "still fading at 1.5 s");
            yield return new WaitForSeconds(1.8f);
            Assert.AreEqual(1f, mist.Fade, 1e-3f, "fully visible after 3 s");

            CrewMember c = gm.Crew[0];
            Vector3 p = c.transform.position;
            Assert.AreEqual(0f, mist.ClearFactorAt(p), 1e-3f, "clear at the player");
            Assert.AreEqual(0.5f, mist.ClearFactorAt(p + Vector3.right * MistVolume.RevealRadius), 0.05f, "edge at 10 ft");
            float inner = mist.ClearFactorAt(p + Vector3.right * (MistVolume.RevealRadius - 0.4f));
            Assert.Greater(inner, 0.02f, "soft edge, not a hard cut");
            Assert.AreEqual(1f, mist.ClearFactorAt(p + Vector3.right * 6f), 1e-3f, "full mist beyond the circle");
        }

        [UnityTest]
        public IEnumerator CrewEnemiesAndCustomersCastShadows()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            Assert.IsNotNull(gm.Crew[0].GetComponent<BlobShadowLink>(), "crew");
            Enemy e = Enemy.Spawn(gm.WorldRoot, gm.Crew[0].transform.position + Vector3.forward * 8f, GameConfig.Zombie, false);
            Customer cu = Customer.Spawn(gm.WorldRoot, gm.Crew[0].transform.position + Vector3.back * 4f, Vector3.zero, Vector3.zero);
            yield return null;
            Assert.IsNotNull(e.GetComponent<BlobShadowLink>(), "enemy");
            Assert.IsNotNull(cu.GetComponent<BlobShadowLink>(), "customer");
            BlobShadow s = e.GetComponent<BlobShadowLink>().shadow;
            Assert.AreEqual(e.transform.position.x, s.transform.position.x, 0.01f, "under the enemy");
            Object.Destroy(e.gameObject);
            yield return null;
            yield return null;
            Assert.IsTrue(s == null, "removed with its owner");
        }

        [UnityTest]
        public IEnumerator NightIsDarkAndLitByRealLights()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            Assert.AreEqual(DayPhase.Nighttime, gm.Phase);
            Assert.Less(RenderSettings.ambientLight.maxColorComponent, 0.15f, "dark ambient at night");
            int on = 0;
            foreach (Light l in gm.WorldRoot.GetComponentsInChildren<Light>()) if (l.enabled && l.type != LightType.Directional && l.intensity > 0f) on++;
            Assert.Greater(on, 10, "street and store lights are light sources at night");
            if (gm.Layout != null && gm.Layout.mapDayNight != null)
                foreach (StreetLight sl in gm.Layout.mapDayNight.streetLights) Assert.IsTrue(sl.IsOn, "street light on at night");
        }
        [Test]
        public void StyleGuideShadersLoadAndAreSupported()
        {
            foreach (string n in new[] { "ClosingCrewMist", "ClosingCrewBlobShadow", "ClosingCrewSpriteRecolor", "ClosingCrewGlow" })
            {
                Shader s = Resources.Load<Shader>(n);
                Assert.IsNotNull(s, n);
                Assert.IsTrue(s.isSupported, n + " supported");
            }
        }

        [UnityTest]
        public IEnumerator LanClientGetsTheMistFromTheHostAndLosesItWithTheWorld()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            gm.Director.ApplyNet(new System.Collections.Generic.List<NightEvent> { NightEvent.Mist }, true);
            yield return null;
            MistVolume mist = gm.Director.Mist;
            Assert.IsNotNull(mist, "client builds the mist from the host's state");
            Assert.Less(mist.Fade, 0.2f, "and fades it in too");
            gm.OpenMainMenu();
            yield return null;
            yield return null;
            Assert.IsTrue(mist == null, "destroyed with the world");
        }

        // ---------------------------------------------------------------- batch 3: world

        [UnityTest]
        public IEnumerator CustomersAreFriendlyRandomHumansThatLookTheSameOnEveryPc()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            Vector3 p = gm.Crew[0].transform.position + Vector3.back * 4f;
            Customer a = Customer.Spawn(gm.WorldRoot, p, p, p, 17, 201);
            Customer b = Customer.Spawn(gm.WorldRoot, p + Vector3.right, p, p, 17, 201);
            Customer c = Customer.Spawn(gm.WorldRoot, p + Vector3.left, p, p, 90, 3);
            yield return null;
            Assert.IsNotNull(a.Body, "a generated sprite body on the crew rig, not primitives");
            Assert.IsNotNull(a.Look);
            Assert.IsFalse(a.Look.torn, "clean clothes");
            Assert.AreEqual(EnemyWeapon.None, a.Look.weapon);
            Assert.AreEqual(EnemyHeadGear.None, a.Look.headGear);
            Assert.AreEqual(Team.Customer, a.GetComponent<Health>().team);
            Assert.AreEqual(JsonUtility.ToJson(a.Look), JsonUtility.ToJson(b.Look), "same seed, same look (LAN clients)");
            Assert.AreNotEqual(JsonUtility.ToJson(a.Look), JsonUtility.ToJson(c.Look), "different seeds vary");
            SpriteRenderer torso = a.Body.rig.Part("Torso");
            Assert.AreEqual("ClosingCrew/SpriteRecolor", torso.sharedMaterial.shader.name, "bright clean shirt");
            Assert.IsNotNull(a.GetComponent<BlobShadowLink>());

            // Directional animation like the crew: the body faces the way it walks (its own navigation).
            Customer w = Customer.Spawn(gm.WorldRoot, p, p + Vector3.left * 8f, p, 5, 6);
            yield return new WaitForSeconds(0.5f);
            Vector3 from = w.transform.position;
            yield return new WaitForSeconds(1f);
            Vector3 moved = w.transform.position - from; moved.y = 0f;
            Assume.That(moved.magnitude > 0.5f, "the customer walked");
            Assert.Greater(Vector3.Dot(w.Body.WorldFacing, moved.normalized), 0.7f, "faces the way it walks");
        }

        /// <summary>Juice2 R5: crew carry a slot-coloured patch on each sleeve (Q1), side-on armor uses profile art when
        /// the library has it (A7), and a shopper's contact shadow is as wide as the build (A44).</summary>
        [UnityTest]
        public IEnumerator CrewWearSlotPatchesAndShopperShadowsFollowTheBuild()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            CrewMember crew = gm.Crew[0];
            CharacterRig rig = crew.GetComponentInChildren<CharacterRig>();
            Assert.IsNotNull(rig);
            Assume.That(rig.library.Get("slot_patch"), Is.Not.Null, "character library rebuilt after R5");
            rig.Direction = CharacterDirection.Left;
            rig.Direction = CharacterDirection.Right;
            yield return null;
            yield return null;
            Assert.IsNotNull(rig.GetComponent<CrewSlotPatch>(), "Q1: the crew rig wears the slot patch");
            Color slot = Art.SlotColors[crew.slot % Art.SlotColors.Length];
            int shown = 0;
            foreach (SpriteRenderer r in rig.GetComponentsInChildren<SpriteRenderer>())
            {
                if (r.name != "Slot Patch" || !r.enabled) continue;
                SpriteRenderer sleeve = r.transform.parent.GetComponent<SpriteRenderer>();
                Assert.AreEqual(sleeve.sortingOrder, r.sortingOrder, "drawn with its sleeve");
                Assert.AreEqual(slot.r * sleeve.color.r, r.color.r, 0.01f, "slot colour x sleeve shade");
                Assert.AreEqual(slot.b * sleeve.color.b, r.color.b, 0.01f, "slot colour x sleeve shade");
                shown++;
            }
            Assert.GreaterOrEqual(shown, 1, "at least the near sleeve shows its patch");

            // A7: riot armor side-on is the profile art at full width.
            crew.armor = GameConfig.RiotArmor;
            crew.SendMessage("RefreshEquipmentVisuals");
            yield return null;
            yield return null;
            // CrewBody turns the rig to the crew's own facing every frame (a down diagonal here: x 0.9), so turn it
            // side-on again right before reading the side view (R5b).
            rig.Direction = CharacterDirection.Left;
            rig.Direction = CharacterDirection.Right;
            Assume.That(rig.View, Is.EqualTo(HeadView.Side), "side view");
            SpriteRenderer armor = rig.Part("Armor");
            if (CharacterLook.ProfileArmorSprite(rig) != null)
            {
                Assert.AreEqual(CharacterLook.ProfileArmorSprite(rig), armor.sprite, "profile armor art side-on");
                Assert.AreEqual(1f, armor.transform.localScale.x, 0.001f);
            }
            else Assert.AreEqual(CharacterLook.ProfileArmorX, armor.transform.localScale.x, 0.001f, "front art squeezed");

            // A44: the shadow follows the shopper's width.
            Vector3 p = crew.transform.position + Vector3.back * 4f;
            for (int seed = 0; seed < 6; seed++)
            {
                Customer c = Customer.Spawn(gm.WorldRoot, p + Vector3.right * seed, p, p, seed * 37, seed * 11);
                Assume.That(c.Body, Is.Not.Null);
                float size = c.GetComponent<BlobShadowLink>().shadow.Size;
                Assert.That(size, Is.InRange(Customer.WidthMin - 0.001f, Customer.WidthMax + 0.001f), "shadow width = build width");
            }
        }

        [UnityTest]
        public IEnumerator StoreHasARedNeonShopNDropSignInTheTitleFont()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            NeonSign sign = gm.WorldRoot.GetComponentInChildren<NeonSign>();
            Assert.IsNotNull(sign, "neon sign on the store pylon");
            yield return null;
            Assert.AreEqual("Shop N Drop", sign.Core.text);
            Assert.AreEqual(UiSkin.TitleFont, sign.Core.font, "Kingthings Serifique");
            Assert.IsNotNull(sign.GlowLight);
            Assert.Greater(sign.GlowLight.color.r, 0.8f);
            Assert.Less(sign.GlowLight.color.g, 0.3f, "red glow");
            foreach (TextMesh t in gm.WorldRoot.GetComponentsInChildren<TextMesh>()) Assert.AreNotEqual("GROCERY", t.text, "old sign gone");
        }

        [UnityTest]
        public IEnumerator PropsUseDetailedAtlasTiles()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            ProductBox box = ProductBox.Spawn(gm.WorldRoot, gm.Crew[0].transform.position + Vector3.forward * 2f);
            yield return null;
            Material m = box.GetComponentInChildren<Renderer>().sharedMaterial;
            Assert.IsNotNull(m.mainTexture, "box wears the atlas, not a flat colour");
            Rect uv = VoxelPalette.TileUV(VoxelTile.CardboardPrint);
            Assert.AreEqual(uv.width, m.mainTextureScale.x, 1e-4f);
            Assert.AreEqual(uv.xMin, m.mainTextureOffset.x, 1e-4f);
            Assert.AreEqual(72, VoxelPalette.TileCount); // 64 + Juice2 T2's row 8 (floor variants, car roofs, truck box) + R3's back-room floor tile
        }

        [Test]
        public void MapsParkTheNewCarModels()
        {
            MapPrefabSet set = MapPrefabSet.Load();
            Assert.IsNotNull(set);
            foreach (GameObject map in set.maps)
            {
                System.Collections.Generic.HashSet<string> models = new System.Collections.Generic.HashSet<string>();
                foreach (MeshFilter f in map.GetComponentsInChildren<MeshFilter>(true))
                    if (f.sharedMesh != null && f.transform.name.Contains("Car")) models.Add(f.sharedMesh.name);
                Assert.GreaterOrEqual(models.Count, 3, map.name + " parks several car models: " + string.Join(", ", models));
            }
        }
        // ---------------------------------------------------------------- batch 4: effects

        [UnityTest]
        public IEnumerator ShockRifleBoltIsGreenElectricalParticles()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            Vector3 o = gm.Crew[0].transform.position + Vector3.up;
            Projectile p = Projectile.Fire(gm.WorldRoot, o, Vector3.right, 0f, 14f, Team.Crew, null);
            yield return null;
            ParticleSystem[] systems = p.GetComponentsInChildren<ParticleSystem>();
            Assert.GreaterOrEqual(systems.Length, 2, "orb and arcs");
            foreach (ParticleSystem ps in systems) Assert.IsTrue(ps.isPlaying, ps.name + " playing");
            VfxPooled trail = null;
            foreach (VfxPooled t in Object.FindObjectsByType<VfxPooled>(FindObjectsSortMode.None)) if (t.target == p.transform) trail = t;
            Assert.IsNotNull(trail, "a spark trail follows the bolt");
            Assert.IsTrue(trail.GetComponent<ParticleSystem>().isPlaying, "sparks playing");
            Light l = p.GetComponentInChildren<Light>();
            if (Vfx.Mobile) Assert.IsNull(l, "no bolt light on the Mobile tier (Juice2 A47)");
            else Assert.IsNotNull(l, "the bolt lights its surroundings");
            if (l != null) Assert.Greater(l.color.g, l.color.r + 0.4f, "green");
            Assert.IsNull(p.transform.Find("Bolt"), "no primitive sphere");
            int before = Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Length;
            Object.Destroy(p.gameObject);
            Vfx.ShockImpact(gm.WorldRoot, o);
            yield return null;
            Assert.Greater(Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Length, before - systems.Length, "impact burst spawned");
            Assert.IsTrue(trail != null, "the trail outlives the bolt, so its sparks fade instead of popping (D3)");
            yield return new WaitForSeconds(1.2f);
            Assert.IsTrue(trail == null || !trail.gameObject.activeSelf, "and then removes itself (back to the VFX pool)");
        }

        // ---------------------------------------------------------------- LEV-21: VFX pool and enemy pre-warm (D11, improvement 12)

        static Transform ActiveChild(Transform root, string name)
        {
            foreach (Transform t in root) if (t.name == name && t.gameObject.activeSelf) return t;
            return null;
        }

        [UnityTest]
        public IEnumerator ShockBoltEffectsArePooledAndDieWithTheWorld()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            Vector3 o = gm.Crew[0].transform.position + Vector3.up;
            Projectile p1 = Projectile.Fire(gm.WorldRoot, o, Vector3.right, 0f, 1f, Team.Crew, null); // fizzles after 0.05 s
            Transform head1 = p1.transform.Find("Bolt Fx");
            Assert.IsNotNull(head1, "the bolt's orb / arcs / light");
            Transform impact = null;
            for (int i = 0; i < 120 && impact == null; i++) { yield return null; impact = ActiveChild(gm.WorldRoot, "Shock Impact"); }
            Assert.IsNotNull(impact, "the first bolt bursts");
            float t = 0f;
            while (impact != null && impact.gameObject.activeSelf && t < 3f) { t += Time.deltaTime; yield return null; }
            Assert.IsTrue(impact != null, "the burst is not destroyed");
            Assert.IsFalse(impact.gameObject.activeSelf, "it goes back to the pool once its particles finish");
            Assert.IsTrue(head1 != null && head1.parent == gm.WorldRoot && !head1.gameObject.activeSelf, "the bolt handed its head back to the pool");
            Assert.Greater(Vfx.PooledCount, 0);

            Projectile p2 = Projectile.Fire(gm.WorldRoot, o, Vector3.right, 0f, 1f, Team.Crew, null);
            Assert.AreSame(head1, p2.transform.Find("Bolt Fx"), "the second bolt reuses the pooled head");
            Assert.IsTrue(head1.gameObject.activeInHierarchy);
            foreach (ParticleSystem ps in head1.GetComponentsInChildren<ParticleSystem>()) Assert.IsTrue(ps.isPlaying, ps.name + " playing again");
            Transform impact2 = null;
            for (int i = 0; i < 120 && impact2 == null; i++) { yield return null; impact2 = ActiveChild(gm.WorldRoot, "Shock Impact"); }
            Assert.AreSame(impact, impact2, "the second bolt reuses the pooled impact burst");

            gm.OpenMainMenu();
            yield return null;
            Assert.AreEqual(0, Vfx.PooledCount, "pooled effects die with the world");
            Assert.IsTrue(impact == null && head1 == null, "nothing outlives the world");
        }

        [UnityTest]
        public IEnumerator EnemyBodiesArePrewarmedAndDieWithTheWorld()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            Assume.That(EnemyPrefabSet.Load() != null, "generated enemy prefabs");
            for (int i = 0; i < 900 && !Enemy.PrewarmFull; i++) yield return null;
            Assert.IsTrue(Enemy.PrewarmFull, "every generated prefab has spare bodies");
            int before = Enemy.PrewarmedCount;
            int hittables = Hittable.All.Count;
            Vector3 at = gm.Crew[0].transform.position + Vector3.forward * 6f;
            Enemy e = Enemy.Spawn(gm.WorldRoot, at, GameConfig.Zombie, false);
            Assert.IsNotNull(e.Body, "a generated body");
            Assert.AreEqual(before - 1, Enemy.PrewarmedCount, "the spawn took a pre-warmed body");
            Assert.AreEqual(hittables + 1, Hittable.All.Count, "spares sleep; only the spawned body registers");
            Assert.AreSame(gm.WorldRoot, e.transform.parent);
            Assert.IsTrue(e.gameObject.activeInHierarchy);
            Assert.AreEqual(at.x, e.transform.position.x, 1.5f, "spawned where asked (the agent may snap it onto the NavMesh)");
            Assert.AreEqual(at.z, e.transform.position.z, 1.5f);
            Assert.AreEqual(EnemyController.ControlMode.Puppet, e.Body.mode);
            Assert.IsTrue(e.IsAlive);

            gm.OpenMainMenu();
            yield return null;
            Assert.AreEqual(0, Enemy.PrewarmedCount, "spares die with the world");
        }

        // ---------------------------------------------------------------- LEV-9 revision (evaluation report)

        [UnityTest]
        public IEnumerator LanClientFeelsItsOwnCrewMembersHits()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            CrewMember c = gm.Crew[0];
            try
            {
                Net.SetMode(NetMode.Client);
                Net.LocalSlots.Clear();
                Net.LocalSlots.Add(c.slot);
                float before = PostFx.Instance.PulseAmount;
                Health h = c.health;
                h.SetReplicated(h.current - 2f, h.max, 0f, false);
                Assert.Greater(PostFx.Instance.PulseAmount, before, "the client's own crew member: red hit pulse (D2)");
            }
            finally { Net.ResetStatics(); }
        }

        [UnityTest]
        public IEnumerator LanClientSeesTheShockBoltBurstWhenTheHostDespawnsIt()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            Projectile p = Projectile.Fire(gm.WorldRoot, gm.Crew[0].transform.position + Vector3.up, Vector3.right, 0f, 14f, Team.Crew, null);
            yield return null;
            Net.SetMode(NetMode.Client);
            try
            {
                Object.Destroy(p.gameObject); // the host's snapshot no longer has it
                yield return null;
                bool burst = false;
                foreach (Transform t in gm.WorldRoot) if (t.name == "Shock Impact" && t.gameObject.activeSelf) burst = true;
                Assert.IsTrue(burst, "impact burst on the client (D3)");
            }
            finally { Net.ResetStatics(); }
        }

        [UnityTest]
        public IEnumerator EventBannerShowsEveryRunningEventOnItsOwnLine()
        {
            yield return null;
            GameHUD hud = GameManager.Instance.GetComponent<GameHUD>();
            var active = new System.Collections.Generic.List<NightEvent> { NightEvent.Mist, NightEvent.ZombieOutbreak, NightEvent.AlienInvasion };
            var lines = hud.BannerLines(active);
            Assert.AreEqual(3, lines.Count, "three events, three lines, no '+N MORE' (D5)");
            Assert.AreEqual(GameConfig.EventTitle(NightEvent.AlienInvasion), lines[2]);
            foreach (string l in lines) StringAssert.DoesNotContain("MORE", l);
            active.RemoveAt(0);
            Assert.AreEqual(2, hud.BannerLines(active).Count, "the cache follows the active events");
        }

        [Test]
        public void LongTextIsEllipsizedToFit()
        {
            GUIStyle style = new GUIStyle { font = UiSkin.BodyFont, fontSize = 14 };
            string s = UiSkin.Ellipsize("Stray cart [E]  4/4 boxes  12 cardboard - push to the baler", style, 14, 120f);
            StringAssert.EndsWith("…", s);
            Assert.LessOrEqual(UiSkin.Width(s, style, 14), 120.5f);
            Assert.AreEqual("Short", UiSkin.Ellipsize("Short", style, 14, 120f), "text that fits is untouched");
        }

        [UnityTest]
        public IEnumerator BurningVodkaLeavesAFlatScorchDecalNotACylinder()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            FirePatch f = FirePatch.Ignite(gm.WorldRoot, gm.Crew[0].transform.position + Vector3.forward * 4f, null, false);
            yield return null;
            Assert.IsNull(f.transform.Find("Spill"), "no 3D cylinder spill (D10)");
            Transform s = f.transform.Find("Scorch");
            Assert.IsNotNull(s, "scorch decal");
            Assert.IsNotNull(s.GetComponent<MeshRenderer>().sharedMaterial.mainTexture, "textured from the VFX sheet");
            Assert.IsNotNull(Resources.Load<Texture2D>("scorch_decal"), "scorch sheet ships in Resources");
            Assert.IsNotNull(Resources.Load<Texture2D>("shadow_hatch"), "hatched shadow sheet ships in Resources (I5)");
        }

        [UnityTest]
        public IEnumerator NeonLettersAreHdrSoTheyBloom()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            NeonSign sign = gm.WorldRoot.GetComponentInChildren<NeonSign>();
            yield return null;
            Assert.IsNotNull(sign.TubeMaterial, "additive glow tube (D15)");
            Assert.Greater(sign.TubeMaterial.GetFloat("_Intensity"), 1f, "above the bloom threshold");
        }

        [UnityTest]
        public IEnumerator NeonSignHasAFaintRedReflectionOnTheGround()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            NeonSign sign = gm.WorldRoot.GetComponentInChildren<NeonSign>();
            yield return null;
            Assert.IsNotNull(sign.Reflection, "ground reflection quad (D6, improvement 13)");
            Material m = sign.ReflectionMaterial;
            Assert.IsNotNull(m);
            Assert.AreSame(m, sign.Reflection.sharedMaterial, "one shared material");
            Assert.AreEqual(Resources.Load<Shader>("ClosingCrewGlow"), m.shader, "additive glow shader");
            Assert.AreEqual(UiSkin.Soft, m.GetTexture("_MainTex"), "soft sprite");
            Assert.Greater(m.GetColor("_Color").r, 0.8f);
            Assert.Less(m.GetColor("_Color").g, 0.3f, "red");
            Assert.Greater(m.GetFloat("_Intensity"), 0f);
            Assert.Less(m.GetFloat("_Intensity"), 1f, "faint, below the bloom threshold");
            Transform r = sign.Reflection.transform;
            Assert.Less(r.position.y, sign.transform.position.y - 2f, "lies on the ground below the sign");
            Assert.Greater(Vector3.Dot(r.forward, Vector3.down), 0.99f, "flat on the ground");
        }

        [UnityTest]
        public IEnumerator MistGivesTheDepthTextureBackWhenItEnds()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            // Nightfall opens with 1-2 random events; if one was the mist, end it first so "before" is the real setting.
            if (gm.Director.Mist != null) { Object.Destroy(gm.Director.Mist.gameObject); yield return null; }
            var data = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(CameraRig.Instance.Cam);
            var before = data.requiresDepthOption;
            gm.Director.Trigger(NightEvent.Mist);
            yield return null;
            Assert.AreEqual(UnityEngine.Rendering.Universal.CameraOverrideOption.On, data.requiresDepthOption);
            Object.Destroy(gm.Director.Mist.gameObject);
            yield return null;
            Assert.AreEqual(before, data.requiresDepthOption, "no depth prepass after the mist (D14)");
        }

        [UnityTest]
        public IEnumerator DialCountsDownTheCurrentPhase()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            Assert.AreEqual(GameConfig.ClosingStart - gm.DayElapsed, GameHUD.PhaseTimeLeft(gm), 0.05f, "night: time to closing (D13)");
        }

        [UnityTest]
        public IEnumerator LowHealthBreathesARedVignetteAndFiringFlashesTheMuzzle()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            Assert.AreEqual(0f, PostFx.Instance.Danger, 0.001f, "calm at full health");
            Health h = gm.Crew[0].health;
            h.current = h.max * 0.1f;
            yield return null;
            yield return null;
            Assert.Greater(PostFx.Instance.Danger, 0.03f, "low-health vignette (improvement 7)");
            h.current = h.max;

            Projectile.Fire(gm.WorldRoot, gm.Crew[0].transform.position + Vector3.up, Vector3.right, 0f, 14f, Team.Crew, null);
            bool flash = false;
            foreach (Transform t in gm.WorldRoot) if (t.name == "Muzzle Flash" && t.gameObject.activeSelf) flash = true;
            Assert.IsTrue(flash, "muzzle flash (improvement 6)");
        }

        [UnityTest]
        public IEnumerator WorldLoadWarmsUpTheNightsShadersWithoutTouchingGameplay()
        {
            GameManager gm = GameManager.Instance;
            gm.GoToHuddle();
            yield return null;
            yield return null;
            ShaderWarmup w = gm.WorldRoot.GetComponent<ShaderWarmup>();
            Assert.IsNotNull(w, "the world runs a warm-up when it loads");
            Assert.IsTrue(w.Running, "drawing the copies");
            Assert.Greater(w.RendererCount, 10, "enemy bodies, the flash copy, fire and shock effects");
            Assert.AreEqual(0, Enemy.All.Count, "warm-up bodies never join the enemy list");
            foreach (Hittable h in Hittable.All) Assert.IsFalse(h.name.StartsWith("Warm-up"), "nor the hit tests");
            Assert.AreEqual(0, FirePatch.All.Count, "the warm-up fire is not a real fire");
            yield return new WaitForSecondsRealtime(ShaderWarmup.HoldSeconds + 0.3f);
            Assert.IsFalse(w.Running);
            Assert.IsNull(gm.WorldRoot.Find("Shader Warm-up"), "the copies are removed");
        }

        [UnityTest]
        public IEnumerator FrameStallProbeRecordsWhereAStalledFrameSpentItsTime()
        {
            yield return null;
            FrameStallProbe.Begin();
            FrameStallProbe.Scenario = "probe test";
            try
            {
                yield return null;
                yield return null;
                System.Threading.Thread.Sleep(260); // a stall inside this frame's scripts
                yield return null;
                yield return null;
                Assert.AreEqual(1, FrameStallProbe.StallCount, "one stalled frame");
                string r = FrameStallProbe.Records[0];
                StringAssert.StartsWith("probe test, frame", r);
                Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(r, @"scripts Update\.\.LateUpdate (2[5-9]\d|[3-9]\d\d)\.\d ms"), "the time lands in scripts: " + r);
            }
            finally { FrameStallProbe.End(); }
        }

        [Test]
        public void MainMenuBackdropIsAMistyStoreAtNight()
        {
            Texture2D t = MenuBackdrop.Scene;
            Assert.AreEqual(MenuBackdrop.Width, t.width);
            Assert.AreEqual(MenuBackdrop.Height, t.height);
            Color sky = MenuBackdrop.Sample(0.5f, 0.05f);
            Assert.Less(sky.maxColorComponent, 0.06f, "dark night sky behind the title");
            Color neon = MenuBackdrop.Sample(0.83f, 0.285f);
            Assert.Greater(neon.r, neon.g + 0.3f, "the red neon pylon");
            Color lamp = MenuBackdrop.Sample(0.05f, 0.36f);
            Assert.Greater(lamp.r, 0.5f, "a sodium lamp head");
            Assert.AreEqual(TextureWrapMode.Repeat, MenuBackdrop.Mist.wrapMode, "the drifting mist tiles");
        }

        [UnityTest]
        public IEnumerator NightStoreLightsAreWarmPools()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            int warm = 0;
            foreach (Light l in gm.WorldRoot.GetComponentsInChildren<Light>())
                if (l.type == LightType.Point && l.enabled && l.color.r > 0.95f && l.color.b < 0.5f) warm++;
            Assert.Greater(warm, 4, "about 2700 K ceiling lights (D6)");
        }

        [UnityTest]
        public IEnumerator BurningVodkaIsAnimated2DFire()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            FirePatch f = FirePatch.Ignite(gm.WorldRoot, gm.Crew[0].transform.position + Vector3.forward * 4f, null, false);
            yield return new WaitForSeconds(0.5f);
            ParticleSystem flames = f.transform.Find("Flames").GetComponent<ParticleSystem>();
            Assert.IsTrue(flames.isPlaying);
            Assert.Greater(flames.particleCount, 0, "flames are burning");
            Assert.IsTrue(flames.textureSheetAnimation.enabled, "flipbook sprite animation");
            Assert.AreEqual(16, flames.textureSheetAnimation.numTilesX * flames.textureSheetAnimation.numTilesY, "16-frame fire cycle");
            foreach (Transform t in f.GetComponentsInChildren<Transform>()) Assert.AreNotEqual("Flame", t.name, "no 3D flame boxes");
        }

        [UnityTest]
        public IEnumerator SomeStreetLightsStutterAtNight()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            Assume.That(gm.Layout != null && gm.Layout.mapDayNight != null);
            int failing = 0, total = 0;
            foreach (StreetLight sl in gm.Layout.mapDayNight.streetLights) { total++; if (sl.IsFailing) failing++; }
            Assert.Greater(failing, 0, "a few failing lamps");
            Assert.Less(failing, total / 4, "but most are steady");
        }
        [Test]
        public void PostFxProfileShipsInResourcesWithTheGrade()
        {
            UnityEngine.Rendering.VolumeProfile p = Resources.Load<UnityEngine.Rendering.VolumeProfile>("ClosingCrewPostFx");
            Assert.IsNotNull(p, "profile in Resources, so URP keeps the post shaders in builds");
            Assert.IsTrue(p.Has<UnityEngine.Rendering.Universal.Bloom>(), "bloom");
            Assert.IsTrue(p.Has<UnityEngine.Rendering.Universal.Vignette>(), "vignette");
            Assert.IsTrue(p.Has<UnityEngine.Rendering.Universal.FilmGrain>(), "film grain");
            Assert.IsTrue(p.Has<UnityEngine.Rendering.Universal.ColorAdjustments>(), "colour grade");
            Assert.IsTrue(p.Has<UnityEngine.Rendering.Universal.Tonemapping>(), "tonemapping");
        }

        [UnityTest]
        public IEnumerator PostProcessingIsOnAndFollowsThePhaseAndMist()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            Assert.IsNotNull(PostFx.Instance, "global post volume");
            UnityEngine.Rendering.Universal.UniversalAdditionalCameraData data = CameraRig.Instance.Cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            Assert.IsTrue(data != null && data.renderPostProcessing, "game camera renders post-processing");
            Assert.AreEqual(DayPhase.Nighttime, PostFx.Instance.CurrentMood.phase);
            gm.Director.Trigger(NightEvent.Mist);
            yield return null;
            Assert.IsTrue(PostFx.Instance.CurrentMood.mist, "mist grade");
            float before = PostFx.Instance.PulseAmount;
            gm.Crew[0].health.TakeDamage(1f, null);
            yield return null;
            Assert.Greater(PostFx.Instance.PulseAmount, before, "hit pulse on the local crew member");
        }

        // ---------------------------------------------------------------- LEV-22 (improvements 4, 10, 11)

        [UnityTest]
        public IEnumerator HitCrewMemberFlashesWhiteThenGetsItsOwnLookBack()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            CrewMember c = gm.Crew[0];
            Assert.IsNotNull(c.Body, "sprite body");
            CharacterRig rig = c.Body.rig;
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            c.health.TakeDamage(1f, null);
            Assert.AreEqual(1f, rig.WhiteFlash, "white at the hit");
            int lit = 0;
            foreach (CharacterRig.NamedPart p in rig.parts)
            {
                if (p.renderer == null || !p.renderer.enabled) continue;
                p.renderer.GetPropertyBlock(block);
                if (block.GetFloat(CharacterRig.FlashId) > 0f) lit++;
            }
            Assert.Greater(lit, 5, "the body's parts get the additive white term (_Flash)");
            yield return new WaitForSeconds(CrewMemberInput.HitFlashTime + 0.1f);
            Assert.IsFalse(rig.IsFlashing, "the flash ends");
            foreach (CharacterRig.NamedPart p in rig.parts)
            {
                if (p.renderer == null) continue;
                p.renderer.GetPropertyBlock(block);
                Assert.AreEqual(0f, block.GetFloat(CharacterRig.FlashId), p.slot + ": _Flash back to 0");
                Assert.IsTrue(p.renderer.sharedMaterial == null || p.renderer.sharedMaterial.shader.name != "ClosingCrew/SpriteFlash", p.slot + ": its own material back");
            }
        }

        [UnityTest]
        public IEnumerator HitStopFreezesOnlyTheHitActorsAnimationBriefly()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            CrewMember c = gm.Crew[0];
            Enemy e = Enemy.Spawn(gm.WorldRoot, c.transform.position + Vector3.forward * 8f, GameConfig.Zombie, false);
            yield return null;
            Assert.IsNotNull(c.Body, "crew sprite body");
            Assert.IsNotNull(e.Body, "enemy sprite body");
            Animator crewAnim = c.Body.animator;
            Animator enemyAnim = e.Body.animator;
            float speed = crewAnim.speed;
            c.health.TakeDamage(1f, null);
            Assert.AreEqual(0f, crewAnim.speed, "the hit crew member's animation freezes");
            Assert.IsTrue(c.Body.rig.IsHitStopped);
            Assert.Greater(enemyAnim.speed, 0f, "everyone else keeps animating");
            Assert.AreEqual(1f, Time.timeScale, "never Time.timeScale (LAN)");
            yield return new WaitForSeconds(0.15f);
            Assert.AreEqual(speed, crewAnim.speed, 1e-4f, "and is restored");
            Assert.IsFalse(c.Body.rig.IsHitStopped);
            e.GetComponent<Health>().TakeDamage(1f, null);
            Assert.AreEqual(0f, enemyAnim.speed, "enemies too");
            yield return new WaitForSeconds(0.15f);
            Assert.Greater(enemyAnim.speed, 0f);
            Object.Destroy(e.gameObject);
        }

        static IEnumerator CalmPulse()
        {
            float t = 0f;
            while (PostFx.Instance.PulseAmount > 0.02f && t < 3f) { t += Time.unscaledDeltaTime; yield return null; }
        }

        [UnityTest]
        public IEnumerator LocalLootPickupPulsesGold()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            CrewMember c = gm.Crew[0];
            yield return CalmPulse();
            LootDrop l = LootDrop.Spawn(gm.WorldRoot, c.transform.position, LootKind.Weapon, GameConfig.ShockRifle, null, null);
            float before = PostFx.Instance.PulseAmount;
            typeof(CrewMember).GetMethod("PickUpLoot", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(c, new object[] { l });
            Assert.Greater(PostFx.Instance.PulseAmount, before, "gold pulse for the local player's pickup");
            Assert.AreEqual(0.15f, PostFx.Instance.PulseAmount, 0.01f, "a weak pulse");
            yield return CalmPulse();
            before = PostFx.Instance.PulseAmount;
            try
            {
                Net.SetMode(NetMode.Client);
                Net.LocalSlots.Clear();
                Net.LocalSlots.Add(c.slot + 1);
                LootDrop.FeelGold(c, 0.4f);
                Assert.AreEqual(before, PostFx.Instance.PulseAmount, 1e-4f, "no pulse for crew played on another PC");
            }
            finally { Net.ResetStatics(); }
        }

        [UnityTest]
        public IEnumerator LocalShockBoltHitPulsesGreen()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            CrewMember c = gm.Crew[0];
            Vector3 o = c.transform.position;
            Enemy e = Enemy.Spawn(gm.WorldRoot, o + Vector3.forward * 3f, GameConfig.Zombie, false);
            yield return null;
            yield return CalmPulse();
            float before = PostFx.Instance.PulseAmount;
            Projectile p = Projectile.Fire(gm.WorldRoot, e.transform.position + Vector3.back * 1.5f, Vector3.forward, 1f, 6f, Team.Crew, c);
            for (int i = 0; i < 60 && p != null; i++) yield return null;
            Assert.IsTrue(p == null, "the bolt hit");
            Assert.Greater(PostFx.Instance.PulseAmount, before, "green pulse for the local player's hit");
            Object.Destroy(e.gameObject);
        }

        // ---------------------------------------------------------------- LEV-23: revisor follow-ups

        [Test]
        public void ButtonLabelsAreWideTrackedCapitals()
        {
            Assert.AreEqual("BACK", UiSkin.ButtonLabel("Back"), "upper-cased like the HUD headings (rule a)");
            Assert.AreEqual("POST-PROCESSING: ON", UiSkin.ButtonLabel("Post-processing: on"));
            Assert.AreSame(UiSkin.ButtonLabel("Host game"), UiSkin.ButtonLabel("Host game"), "cached: no string per frame");
            Assert.That(UiSkin.ButtonTracking, Is.InRange(0.12f, 0.14f), "wide tracking");
        }

        [Test]
        public void FlavourLinesBreakIntoTwoBalancedLines()
        {
            foreach (NightEvent e in System.Enum.GetValues(typeof(NightEvent)))
            {
                string text = GameConfig.EventDescription(e);
                string[] parts = GameHUD.BalancedTwoLines(text).Split('\n');
                Assert.AreEqual(2, parts.Length, e + ": two lines");
                int longest = 0;
                foreach (string w in text.Split(' ')) longest = Mathf.Max(longest, w.Length);
                Assert.Less(Mathf.Abs(parts[0].Length - parts[1].Length), longest, e + ": lines close in length (N2)");
                Assert.Greater(parts[1].Split(' ').Length, 1, e + ": no word alone on the second line");
            }
            Assert.AreEqual("Alone", GameHUD.BalancedTwoLines("Alone"), "no space: unchanged");
        }

        [UnityTest]
        public IEnumerator SuppressedDirectorStartsANightWithNoEvents()
        {
            GameManager gm = GameManager.Instance;
            gm.GoToHuddle();
            yield return null;
            gm.Director.suppressRandomEvents = true;
            gm.StartWorkDay();
            gm.SetDayElapsedForReview(GameConfig.DaytimeLength + 0.5f);
            yield return null;
            yield return null;
            Assert.AreEqual(DayPhase.Nighttime, gm.Phase);
            gm.Director.StartNight();
            Assert.AreEqual(0, gm.Director.active.Count, "no opening events while suppressed (N3)");
            gm.SetDayElapsedForReview(125f);
            yield return null;
            yield return null;
            Assert.AreEqual(0, gm.Director.active.Count, "no escalation event while suppressed");
            gm.Director.Trigger(NightEvent.Mist);
            Assert.AreEqual(1, gm.Director.active.Count, "named events still trigger");
        }

        [UnityTest]
        public IEnumerator LanClientBoltDestroyedAfterTheDayEndsPlaysNoBurst()
        {
            GameManager gm = GameManager.Instance;
            yield return StartNight(gm);
            Projectile p = Projectile.Fire(gm.WorldRoot, gm.Crew[0].transform.position + Vector3.up, Vector3.right, 0f, 14f, Team.Crew, null);
            yield return null;
            gm.ForceDefeatForReview("test");
            Assert.AreEqual(GameState.Defeat, gm.State);
            int before = 0;
            foreach (Transform t in gm.WorldRoot) if (t.name == "Shock Impact") before++;
            Net.SetMode(NetMode.Client);
            try
            {
                Object.Destroy(p.gameObject); // the host despawned it as the day ended
                yield return null;
                int after = 0;
                foreach (Transform t in gm.WorldRoot) if (t.name == "Shock Impact") after++;
                Assert.AreEqual(before, after, "no impact burst over the end screen (N4)");
            }
            finally { Net.ResetStatics(); }
        }
    }
}
