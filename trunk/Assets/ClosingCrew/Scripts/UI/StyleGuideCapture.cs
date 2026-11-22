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
            yield return new WaitForSeconds(1.5f);
            if (gm.Director != null && !gm.Director.active.Contains(NightEvent.Mist)) gm.Director.Trigger(NightEvent.Mist);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("05_MistFadingIn");
            yield return new WaitForSeconds(5f);
            yield return Shot("06_NightMist");

            gm.SetDayElapsedForReview(GameConfig.ClosingStart + 2f);
            yield return new WaitForSeconds(4f);
            yield return Shot("07_Closing");

            gm.ForceDefeatForReview("All crew members died before closing the store.");
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("08_GameOver");

            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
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
