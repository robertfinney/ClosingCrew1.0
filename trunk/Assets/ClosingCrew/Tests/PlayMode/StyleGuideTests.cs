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
            Assert.AreEqual(64, VoxelPalette.TileCount);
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
    }
}
