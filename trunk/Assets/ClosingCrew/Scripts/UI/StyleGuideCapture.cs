using System.Collections;
using System.IO;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Style Guide pipeline review captures. A player build launched with <c>-ccStyleCapture &lt;folder&gt;</c> walks
    /// through the game's screens and saves a screenshot of each (main menu, roster, huddle, day HUD, night with the
    /// mist, closing, Game Over), then quits. IMGUI only renders to the screen, so captures come from a real player
    /// window rather than batch mode. Add <c>-ccCaptureOnly 04,05</c> to save only some shots.
    /// </summary>
    public class StyleGuideCapture : MonoBehaviour
    {
        string folder;
        string only;

        public static void StartIfRequested()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            string dir = null, filter = null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-ccStyleCapture") dir = args[i + 1];
                if (args[i] == "-ccCaptureOnly") filter = args[i + 1];
            }
            if (string.IsNullOrEmpty(dir) || FindAnyObjectByType<StyleGuideCapture>() != null || Net.IsNetworked) return; // single-player review only
            GameObject go = new GameObject("Style Guide Capture");
            DontDestroyOnLoad(go);
            StyleGuideCapture c = go.AddComponent<StyleGuideCapture>();
            c.folder = dir;
            c.only = filter;
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            yield return new WaitForSecondsRealtime(3f);
            GameManager gm = GameManager.Instance;
            if (gm == null) { Application.Quit(); yield break; }

            yield return Shot("01_MainMenu");
            gm.OpenRoster(false);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("02_Roster");

            gm.GoToHuddle();
            yield return new WaitForSecondsRealtime(2.5f);
            yield return Shot("03_Huddle");

            gm.StartWorkDay();
            yield return new WaitForSeconds(9f);
            yield return Shot("04_DayHud");
            // Customers around the crew member, then the car lot by day.
            if (gm.Crew.Count > 0 && gm.Crew[0] != null)
            {
                Vector3 c0 = gm.Crew[0].transform.position;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 at = c0 + Quaternion.Euler(0f, 40f + i * 75f, 0f) * Vector3.forward * 3f;
                    Customer.Spawn(gm.WorldRoot, at, at + Vector3.left * 6f, at, 40 + i * 37, 11 + i * 53);
                }
                yield return new WaitForSeconds(1.5f);
                yield return Shot("04b_Customers");
                Teleport(gm.Crew[0], new Vector3(-14f, 0f, -36f));
                yield return new WaitForSeconds(1f);
                yield return Shot("04c_CarLotDay");
                Teleport(gm.Crew[0], new Vector3(0f, 0f, -4f));
            }

            gm.SetDayElapsedForReview(GameConfig.DaytimeLength - 0.5f);
            yield return new WaitForSeconds(2.5f);
            yield return Shot("05_Night");
            // Burning Vodka (2D flipbook fire) and Shock Rifle bolts in flight (green electric particles).
            if (gm.Crew.Count > 0 && gm.Crew[0] != null)
            {
                Vector3 c0 = gm.Crew[0].transform.position;
                FirePatch.Ignite(gm.WorldRoot, c0 + new Vector3(-3f, 0f, 2.5f), gm.Crew[0], false);
                yield return new WaitForSeconds(1.2f);
                for (int i = 0; i < 3; i++)
                    Projectile.Fire(gm.WorldRoot, c0 + Vector3.up + Vector3.right * 0.6f, Quaternion.Euler(0f, -25f + i * 25f, 0f) * Vector3.right, 0f, 14f, Team.Crew, gm.Crew[0]);
                yield return new WaitForSeconds(0.18f);
                yield return Shot("05c_FireAndShock");
            }
            // The store front: the Shop N Drop neon sign, parked cars and customers.
            NeonSign sign = gm.WorldRoot != null ? gm.WorldRoot.GetComponentInChildren<NeonSign>() : null;
            if (gm.Crew.Count > 0 && gm.Crew[0] != null) Teleport(gm.Crew[0], sign != null ? sign.transform.position + new Vector3(1.5f, 0f, -5.5f) : new Vector3(-2f, 0f, -28f));
            yield return new WaitForSeconds(1f);
            yield return Shot("05b_StoreFrontNight");
            // Three events at once: one banner line each (Studio Director decision).
            if (gm.Director != null)
                foreach (NightEvent e in new[] { NightEvent.ZombieOutbreak, NightEvent.PanickedMob, NightEvent.AlienInvasion })
                    if (gm.Director.active.Count < 3 && !gm.Director.active.Contains(e) && e != NightEvent.Mist) gm.Director.Trigger(e);
            yield return new WaitForSeconds(0.6f);
            yield return Shot("05d_ThreeEvents");
            // Out to the parking lot (the mist is thin indoors) for the mist shots.
            if (gm.Crew.Count > 0 && gm.Crew[0] != null) Teleport(gm.Crew[0], NearStreetLight(gm, new Vector3(6f, 0f, -30f)));
            yield return new WaitForSeconds(0.3f);
            if (gm.Director != null && !gm.Director.active.Contains(NightEvent.Mist)) gm.Director.Trigger(NightEvent.Mist);
            yield return new WaitForSeconds(1.2f);
            yield return Shot("06_MistFadingIn");
            yield return new WaitForSeconds(5f);
            yield return Shot("07_NightMist");

            gm.SetDayElapsedForReview(GameConfig.ClosingStart + 2f);
            yield return new WaitForSeconds(4f);
            yield return Shot("08_Closing");

            gm.ForceDefeatForReview("All crew members died before closing the store.");
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("09_GameOver");

            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }

        static void Teleport(CrewMember c, Vector3 p)
        {
            CharacterController cc = c.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            RaycastHit hit;
            if (Physics.Raycast(p + Vector3.up * 20f, Vector3.down, out hit, 40f, ~0, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
            c.transform.position = p;
            if (cc != null) cc.enabled = true;
        }

        /// <summary>Beside the street light nearest to p (so the shot shows its light pool in the mist).</summary>
        static Vector3 NearStreetLight(GameManager gm, Vector3 p)
        {
            if (gm.Layout == null || gm.Layout.mapDayNight == null) return p;
            StreetLight best = null;
            foreach (StreetLight sl in gm.Layout.mapDayNight.streetLights)
                if (sl != null && (best == null || Vector3.Distance(sl.transform.position, p) < Vector3.Distance(best.transform.position, p))) best = sl;
            if (best == null) return p;
            return best.transform.position + best.transform.forward * -3f + best.transform.right * 2f;
        }

        IEnumerator Shot(string name)
        {
            if (!string.IsNullOrEmpty(only) && !only.Contains(name.Substring(0, 2))) yield break;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            yield return null;
            yield return null;
        }
    }
}
