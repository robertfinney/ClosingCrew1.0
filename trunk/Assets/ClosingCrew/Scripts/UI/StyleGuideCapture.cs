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
            if (string.IsNullOrEmpty(dir) || FindAnyObjectByType<StyleGuideCapture>() != null) return;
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

            gm.SetDayElapsedForReview(GameConfig.DaytimeLength - 0.5f);
            yield return new WaitForSeconds(2.5f);
            yield return Shot("05_Night");
            // Out to the parking lot (the mist is thin indoors) for the mist shots.
            if (gm.Crew.Count > 0 && gm.Crew[0] != null) Teleport(gm.Crew[0], NearStreetLight(gm, new Vector3(6f, 0f, -30f)));
            yield return new WaitForSeconds(0.3f);
            LogGround(gm);
            if (gm.Director != null && !gm.Director.active.Contains(NightEvent.Mist)) gm.Director.Trigger(NightEvent.Mist);
            yield return new WaitForSeconds(1.2f);
            yield return Shot("06_MistFadingIn");
            yield return new WaitForSeconds(5f);
            LogGround(gm);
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
            if (gm.Layout == null || gm.Layout.mapDayNight == null) { Debug.Log("[StyleCapture] no map day/night"); return p; }
            StreetLight best = null;
            foreach (StreetLight sl in gm.Layout.mapDayNight.streetLights)
                if (sl != null && (best == null || Vector3.Distance(sl.transform.position, p) < Vector3.Distance(best.transform.position, p))) best = sl;
            if (best == null) return p;
            Light l = best.lamp;
            Debug.Log("[StyleCapture] street lights " + gm.Layout.mapDayNight.streetLights.Count + ", nearest at " + best.transform.position + " lamp " +
                (l == null ? "null" : "enabled " + l.enabled + " active " + l.gameObject.activeInHierarchy + " int " + l.intensity + " range " + l.range + " mask " + l.cullingMask + " pos " + l.transform.position + " fwd " + l.transform.forward));
            return best.transform.position + best.transform.forward * -3f + best.transform.right * 2f;
        }

        static void LogGround(GameManager gm)
        {
            if (gm.Crew.Count == 0 || gm.Crew[0] == null) return;
            CrewMember c = gm.Crew[0];
            BlobShadowLink l = c.GetComponent<BlobShadowLink>();
            RaycastHit hit;
            float floor = Physics.Raycast(c.transform.position + Vector3.up * 3f, Vector3.down, out hit, 10f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : float.NaN;
            Debug.Log("[StyleCapture] crew y " + c.transform.position.y + ", floor " + floor + ", shadow " + (l != null && l.shadow != null ? l.shadow.transform.position.y.ToString() : "none")
                + ", mist " + (gm.Director != null && gm.Director.Mist != null ? "fade " + gm.Director.Mist.Fade : "none") + ", fog " + RenderSettings.fog + " " + RenderSettings.fogDensity);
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
