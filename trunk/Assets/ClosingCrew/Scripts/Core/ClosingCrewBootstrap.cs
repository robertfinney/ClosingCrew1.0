using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Drop this on an empty GameObject in a scene (the ClosingCrew scene already has one) to run the
    /// prototype. Everything else - camera, lights, store, HUD - is created at runtime.
    /// </summary>
    public class ClosingCrewBootstrap : MonoBehaviour
    {
        /// <summary>
        /// Player builds always start full screen at the display's native resolution. A Windows player otherwise
        /// reuses the window mode it last ran with (saved in the registry per product), so one windowed run kept
        /// every later launch windowed. Launching with -screen-fullscreen 0 (or -windowed / -popupwindow) still
        /// opens a window, e.g. for two copies side by side when testing LAN play.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void StartFullScreen()
        {
            if (Application.isEditor || Application.isBatchMode) return;
            // Desktop players only. On Android this ran before the activity turned landscape, so the display read as
            // portrait (1080 x 2340) and forced that resolution into the landscape window: the roster canvas drew only
            // the left 1080 px. Phones, tablets and the browser size themselves.
            if (!IsDesktopPlayer(Application.platform)) return;
            foreach (string a in System.Environment.GetCommandLineArgs())
            {
                string arg = a.ToLowerInvariant();
                if (arg == "-screen-fullscreen" || arg == "-windowed" || arg == "-popupwindow") return; // asked for explicitly
            }
            int w = Display.main.systemWidth, h = Display.main.systemHeight;
            if (w <= 0 || h <= 0) { Screen.fullScreenMode = FullScreenMode.FullScreenWindow; return; }
            Screen.SetResolution(w, h, FullScreenMode.FullScreenWindow);
        }

        /// <summary>Windows, macOS and Linux players: the platforms that start in a window the game must size.</summary>
        public static bool IsDesktopPlayer(RuntimePlatform p)
        {
            return p == RuntimePlatform.WindowsPlayer || p == RuntimePlatform.OSXPlayer || p == RuntimePlatform.LinuxPlayer;
        }

        /// <summary>
        /// Clears static registries so the game also works with "Enter Play Mode Options"
        /// (domain reload disabled).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            GameManager.ResetStatics();
            CameraRig.ResetStatics();
            Art.ResetStatics();
            LotPropArt.ResetStatics();
            Sfx.ResetStatics();
            Music.ResetStatics();
            ShoppingCart.ResetStatics();
            Hittable.All.Clear();
            TaskZone.All.Clear();
            ProductContainer.Containers.Clear();
            ProductBox.Boxes.Clear();
            ProductPallet.Pallets.Clear();
            Cardboard.All.Clear();
            ShoppingCart.All.Clear();
            CheckoutLane.Lanes.Clear();
            Customer.All.Clear();
            Enemy.All.Clear();
            LootDrop.All.Clear();
            ThrownBottle.All.Clear();
            FirePatch.All.Clear();
            CharacterPickup.All.Clear();
            Net.ResetStatics();
            NetSession.ResetStatics();
            NetClock.ResetStatics();
            NetReplication.ResetStatics();
            NetEntities.ResetStatics();
            NetFx.ResetStatics();
            GameSettings.ResetStatics();
            CharacterRoster.ResetStatics();
            Projectile.All.Clear();
            Truck.All.Clear();
            AlienShip.All.Clear();
            Tornado.All.Clear();
            HellPortal.All.Clear();
            WormHole.All.Clear();
            RivalVan.All.Clear();
            Baler.Instance = null;
            PurchaseCounter.Instance = null;
            StoreStructure.Instance = null;
        }

        void Awake()
        {
            if (GameManager.Instance == null)
            {
                GameObject go = new GameObject("ClosingCrew GameManager");
                go.AddComponent<GameManager>();
            }
            StyleGuideCapture.StartIfRequested(); // -ccStyleCapture <folder>: review screenshots
            StyleGuidePerf.StartIfRequested(); // -ccStylePerf <file.md>: frame-rate check
        }
    }
}
