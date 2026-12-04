using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ClosingCrew
{
    public struct ChecklistItem
    {
        public string label;
        public bool done;
        public string detail;
    }

    public struct FeedMessage
    {
        public string text;
        public float time;
    }

    /// <summary>
    /// Runs a Closing Crew run of five work days: Main Menu -> Team Huddle -> Work Day (Daytime 2:00, Nighttime 4:00,
    /// Closing = final two minutes) -> Victory (10s or PROCEED: the screen fades to black and the next work day's team
    /// huddle fades in at dawn, every task reset; after work day 5 back to the main menu) or Defeat (10s, the first work
    /// day begins anew). START WORK DAY (and each restart) opens with a 3, 2, 1, Go! countdown while the crew stands still.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance;

        public GameState State { get; private set; }
        public bool Paused { get; private set; }
        public DayPhase Phase { get; private set; }
        public float DayElapsed { get; private set; }
        public float TimeLeft { get { return Mathf.Max(0f, Difficulty.WorkDayLength(WorkDay) - DayElapsed); } }

        public int CurrentSales { get; private set; }
        public int SalesGoal { get { return Mathf.RoundToInt(GameConfig.SalesGoalFor(WorkDay) * Difficulty.GoalMult(Mutator)); } }
        /// <summary>Today's twist (from work day 3; <see cref="Difficulty"/>).</summary>
        public Mutator Mutator { get; private set; }
        /// <summary>Review and tests: sets today's twist.</summary>
        public void SetMutatorForReview(Mutator m) { if (!Net.IsClient) Mutator = m; }
        public int SurplusFunds { get { return Mathf.Max(0, CurrentSales - SalesGoal); } }
        public int StoreFunds { get; private set; }
        public bool TruckDelivered { get; set; }
        public string EndReason { get; private set; }
        public string EndDetails { get; private set; }
        public float StateTimer { get; private set; }

        /// <summary>The current work day, 1..<see cref="GameConfig.WorkDayCount"/>. Night events are picked from the
        /// ones that can happen on this day (<see cref="GameConfig.EventWorkDays"/>).</summary>
        public int WorkDay { get; private set; }
        public bool IsFinalWorkDay { get { return WorkDay >= GameConfig.WorkDayCount; } }

        /// <summary>The day-transition curtain: 0 clear .. 1 black. PROCEED (or the success timer) fades it up, the next
        /// day's huddle is built behind it, then it fades away while the lighting blends from closing back to day.</summary>
        public float DayCurtain { get; private set; }
        /// <summary>True from PROCEED until the next day's huddle has faded in (host / offline; a client follows the curtain).</summary>
        public bool InDayTransition { get { return dayTransition >= 0; } }

        // -1 idle; 0 fading out (the won day still behind the curtain); 1 fading in (the next day's huddle built)
        int dayTransition = -1;
        float dayTransitionTime;

        /// <summary>
        /// The start-of-day countdown: above 0 the crew is held and the clock waits (the HUD shows 3, 2, 1); from 0 down to
        /// -GoDisplaySeconds play has begun and the HUD shows "Go!"; it rests at -GoDisplaySeconds otherwise.
        /// </summary>
        public float CountdownLeft { get; private set; }
        public bool CountingDown { get { return State == GameState.Playing && CountdownLeft > 0f; } }

        public readonly List<CrewMember> Crew = new List<CrewMember>();
        /// <summary>Hired NPC crew members in this world (not players: no camera, salary, saves or loss condition).</summary>
        public readonly List<CrewMember> Staff = new List<CrewMember>();
        public readonly List<PlayerInputSource> JoinedInputs = new List<PlayerInputSource>();
        public readonly List<FeedMessage> Feed = new List<FeedMessage>();

        /// <summary>The map and Random seed the current world was built with (a LAN host sends them to clients).</summary>
        public int WorldMapIndex { get; private set; }
        public int WorldSeed { get; private set; }

        public Transform WorldRoot { get; private set; }
        public StoreLayout Layout { get; private set; }
        public EventDirector Director { get; private set; }
        public StoreStructure Store { get { return Layout != null ? Layout.store : null; } }

        Light sun;
        bool truckSpawned;
        bool closingSpawned;
        DayPhase lastPhase;
        float customerTimer;

        public static void ResetStatics() { Instance = null; }

        public static void Post(string text)
        {
            if (Instance == null) return;
            if (Net.IsHost) NetFx.Line(text); // LAN clients see the host's feed
            Instance.Feed.Add(new FeedMessage { text = text, time = Time.unscaledTime });
            if (Instance.Feed.Count > 6) Instance.Feed.RemoveAt(0);
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Time.timeScale = 1f;

            CameraRig.Create();
            Sfx.Init(gameObject);
            if (GetComponent<Music>() == null) gameObject.AddComponent<Music>(); // the score: synthwave by day, dark ambient by night
            GameSettings.Apply(); // the saved master volume
            if (GetComponent<GameHUD>() == null) gameObject.AddComponent<GameHUD>();

            sun = FindDirectionalLight();
            if (sun == null)
            {
                GameObject l = new GameObject("Sun");
                sun = l.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.shadows = LightShadows.Soft;
            }
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            StoreFunds = SaveData.LoadStoreFunds();
            WorkDay = 1;
            JoinedInputs.Add(PlayerInputSource.LocalPrimary());
            State = GameState.MainMenu;
            ApplyLighting();
        }

        void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                Time.timeScale = 1f;
            }
        }

        static Light FindDirectionalLight()
        {
            Light s = RenderSettings.sun;
            return s != null && s.type == LightType.Directional ? s : null;
        }

        // ------------------------------------------------------------------ Flow

        public void OpenMainMenu()
        {
            EndDayTransition();
            LeaveLanSession();
            ClosePauseOptions();
            Paused = false;
            Time.timeScale = 1f;
            DestroyWorld();
            HudPortraits.Clear(); // portraits of the crew just played (Tech Director: bounded cache)
            State = GameState.MainMenu;
            ApplyLighting();
        }

        /// <summary>
        /// The main menu's Character Editor: the CharacterEditor prefab (the same one as the CharacterReview scene),
        /// on one new character. EXPORT saves it as P1's crew member (its look and name, used offline and sent in LAN
        /// games); CLOSE returns to the main menu.
        /// </summary>
        public void OpenCharacterCreator() { OpenCharacterCreator(false); }

        /// <param name="fromRoster">CREATE NEW on the roster: CLOSE returns to the roster instead of the main menu.</param>
        public void OpenCharacterCreator(bool fromRoster)
        {
            State = GameState.CharacterCreator;
            editorReturnsToRoster = fromRoster;
            editorRosterIndex = -1;
            CharacterEditor e = MenuEditor;
            if (e != null)
            {
                e.gameObject.SetActive(true);
                e.BeginNew(0);
            }
            ApplyLighting();
        }

        bool editorReturnsToRoster;
        int editorRosterIndex = -1;

        /// <summary>
        /// EXPORT in the main menu's Character Editor: the character joins the roster (selected). Exporting again in the
        /// same session updates that entry rather than adding another.
        /// </summary>
        void ExportToRoster(CharacterAppearance look)
        {
            if (editorRosterIndex < 0 || editorRosterIndex >= CharacterRoster.Count) editorRosterIndex = CharacterRoster.Add(look);
            else CharacterRoster.Replace(editorRosterIndex, look);
        }

        // ------------------------------------------------------------------ character roster

        bool rosterMultiplayer;
        RosterScreen roster;

        /// <summary>The character roster screen, built on first use (null without the CharacterEditor prefab).</summary>
        public RosterScreen Roster
        {
            get
            {
                if (roster != null) return roster;
                CrewPrefabSet set = CrewPrefabSet.Load();
                if (set == null || set.characterEditor == null) return null;
                roster = RosterScreen.Create(transform, set.characterEditor);
                if (roster == null) return null;
                roster.Back += OpenMainMenu;
                roster.CreateNew += () => OpenCharacterCreator(true);
                roster.Proceed += ProceedFromRoster;
                roster.gameObject.SetActive(false);
                return roster;
            }
        }

        /// <summary>
        /// SINGLEPLAYER / MULTIPLAYER (LAN): choose a crew member from the roster first. The first crew member is
        /// selected (<paramref name="select"/> picks another, e.g. the one just made with CREATE NEW).
        /// </summary>
        public void OpenRoster(bool multiplayer) { OpenRoster(multiplayer, 0); }

        public void OpenRoster(bool multiplayer, int select)
        {
            LeaveLanSession();
            Paused = false;
            Time.timeScale = 1f;
            DestroyWorld();
            rosterMultiplayer = multiplayer;
            State = GameState.Roster;
            CharacterRoster.Select(select);
            if (Roster != null) Roster.Show(multiplayer);
            ApplyLighting();
        }

        /// <summary>
        /// PROCEED: the selected roster character becomes P1's crew member (its look and name, also sent in LAN games).
        /// Singleplayer (and local co-op) goes to the team huddle, where gamepads join and the work day is started;
        /// multiplayer opens the LAN menu, whose lobby is the same huddle.
        /// </summary>
        public void ProceedFromRoster()
        {
            CharacterAppearance chosen = CharacterRoster.Selected;
            if (chosen == null) return;
            chosen.Save(0);
            if (rosterMultiplayer) OpenMultiplayer();
            else GoToHuddle();
        }

        CharacterEditor menuEditor;

        /// <summary>The main menu's Character Editor, created from Resources/CrewPrefabSet on first use (null without it).</summary>
        public CharacterEditor MenuEditor
        {
            get
            {
                if (menuEditor != null) return menuEditor;
                CrewPrefabSet set = CrewPrefabSet.Load();
                if (set == null || set.characterEditor == null) return null;
                GameObject go = Instantiate(set.characterEditor, transform);
                go.name = "Main Menu Character Editor";
                menuEditor = go.GetComponent<CharacterEditor>();
                UiSkin.ApplyTo(go); // style-guide frames and fonts
                FitWholeLayout.AddTo(go); // the whole 1920 x 1080 layout stays on screen on wide phones
                if (menuEditor != null)
                {
                    menuEditor.exportTo = ExportToRoster; // EXPORT adds the character to the roster
                    menuEditor.Closed += () =>
                    {
                        if (State != GameState.CharacterCreator) return;
                        if (editorReturnsToRoster) OpenRoster(rosterMultiplayer, editorRosterIndex >= 0 ? editorRosterIndex : 0);
                        else OpenMainMenu();
                    };
                }
                return menuEditor;
            }
        }
        public void OpenHowToPlay() { State = GameState.HowToPlay; }

        /// <summary>The main menu's OPTIONS: master, sound effects and music volume.</summary>
        public void OpenOptions() { State = GameState.Options; ApplyLighting(); }

        /// <summary>Leaves OPTIONS for the main menu, saving the volumes.</summary>
        public void CloseOptions()
        {
            GameHUD.ControlsOpen = false;
            ControlBindings.Listening = false;
            GameSettings.Save();
            OpenMainMenu();
        }

        /// <summary>PAUSED menu: OPTIONS over the paused work day (the state stays Playing; a LAN day keeps running).</summary>
        public void OpenPauseOptions()
        {
            if (State != GameState.Playing || !Paused) return;
            GameHUD.ControlsOpen = false;
            GameHUD.PauseOptionsOpen = true;
        }

        /// <summary>Leaves the PAUSED menu's OPTIONS (back to PAUSED), saving the volumes.</summary>
        public void ClosePauseOptions()
        {
            if (!GameHUD.PauseOptionsOpen) return;
            GameHUD.ControlsOpen = false;
            GameHUD.PauseOptionsOpen = false;
            ControlBindings.Listening = false;
            GameSettings.Save();
        }

        /// <summary>GDD Procedures: the multiplayer button. Shows this PC's IP and host / browse / join by IP.</summary>
        public void OpenMultiplayer()
        {
            LeaveLanSession();
            DestroyWorld();
            State = GameState.Multiplayer;
            NetSession s = NetSession.Get();
            if (s != null) s.RefreshAddresses();
            ApplyLighting();
        }

        /// <summary>A LAN session ended (host left, join failed): back to the multiplayer screen, which shows why.</summary>
        public void ReturnToMultiplayerMenu()
        {
            RemoveRemoteInputs();
            Paused = false;
            Time.timeScale = 1f;
            DestroyWorld();
            State = GameState.Multiplayer;
            NetSession s = NetSession.Get();
            if (s != null) s.RefreshAddresses();
            ApplyLighting();
        }

        void LeaveLanSession()
        {
            if (NetSession.Instance != null) NetSession.Instance.Stop();
            RemoveRemoteInputs();
        }

        void RemoveRemoteInputs()
        {
            JoinedInputs.RemoveAll(i => i.remote);
            Net.ResetStatics();
        }

        // ------------------------------------------------------------------ LAN players

        /// <summary>Host: a LAN player joined the huddle. Returns their crew slot, or -1 if the crew is full.</summary>
        public int AddRemotePlayer(PlayerInputSource input)
        {
            if (State != GameState.Huddle || JoinedInputs.Count >= GameConfig.MaxPlayers) return -1;
            JoinedInputs.Add(input);
            AddCrew(JoinedInputs.Count - 1, true);
            RefreshLocalSlots();
            return JoinedInputs.Count - 1;
        }

        /// <summary>Host: a LAN player left. In the huddle the slots close up; during the day their crew member stays idle.</summary>
        public void RemoveRemotePlayer(PlayerInputSource input)
        {
            int slot = JoinedInputs.IndexOf(input);
            if (slot < 0) return;
            if (State != GameState.Huddle)
            {
                // Mid-day: their crew member goes down where it stands (dropping what it carried) and the slot
                // stays until the next huddle, so nobody else's slot changes during the day.
                input.ClearRemote();
                input.left = true;
                CrewMember c = CrewInSlot(slot);
                if (c != null && c.IsAlive)
                {
                    c.health.invulnerable = false;
                    c.health.TakeDamage(c.health.current + c.health.temp + 1f, null);
                }
                return;
            }
            JoinedInputs.RemoveAt(slot);
            for (int i = 0; i < Crew.Count; i++) if (Crew[i] != null) Destroy(Crew[i].gameObject);
            RefreshLocalSlots();
            SpawnCrew(true);
        }

        /// <summary>Client: the host sent the world to build (map + seed) and our crew slot. Opens the huddle.</summary>
        public void EnterClientWorld(WorldStart ws, bool firstJoin = true)
        {
            Paused = false;
            Time.timeScale = 1f;
            BuildWorld(ws.mapIndex, ws.seed);
            SetClientSlot(ws.slot);
            State = GameState.Huddle;
            if (firstJoin)
            {
                Post("Joined the LAN game as P" + (ws.slot + 1) + ". The host starts the work day.");
                Sfx.Play(SfxId.Pickup);
            }
        }

        public void SetClientSlot(int slot)
        {
            Net.LocalSlots.Clear();
            Net.LocalSlots.Add(slot);
        }

        /// <summary>Host / offline: every slot played with a device on this PC.</summary>
        void RefreshLocalSlots()
        {
            if (Net.IsClient) return;
            Net.LocalSlots.Clear();
            for (int i = 0; i < JoinedInputs.Count; i++) if (!JoinedInputs[i].remote) Net.LocalSlots.Add(i);
        }

        /// <summary>Team huddle: the lobby is the store interior and previews everyone who joined. A new run: work day 1.</summary>
        public void GoToHuddle()
        {
            EndDayTransition();
            WorkDay = 1;
            Paused = false;
            Time.timeScale = 1f;
            DropDepartedPlayers();
            staffRoster.Clear(); // a new run: nobody is on staff yet
            nextStaffId = 0;
            savedCarts.Clear();  // and the u-boat carts start with just their delivery
            Mutator = Mutator.None;
            bossesFought.Clear();
            BuildWorld();
            SpawnCrew(true);
            SpawnStaff(true);
            RestoreCarts();
            RefreshLocalSlots();
            State = GameState.Huddle;
            // BuildWorld lit the store while the state was still the menu's, so work day 1's huddle kept the darker menu
            // look while every later day (built from the won day) got the huddle's day look. Light it as the huddle now,
            // so each work day starts the same.
            snapNextLighting = true;
            ApplyLighting();
            Post("Team huddle! Gamepad players press A / Start to join.");
        }

        /// <summary>START WORK DAY: the day opens with the 3, 2, 1, Go! countdown, the crew held until "Go!".</summary>
        public void BeginWorkDay() { StartWorkDay(GameConfig.StartCountdown); }

        /// <summary>Starts the work day; with a countdown the crew is held still and the clock waits until it runs out.
        /// Without one (tests, review tools) play starts at once.</summary>
        public void StartWorkDay(float countdown = 0f)
        {
            bool hold = countdown > 0f;
            for (int i = 0; i < Crew.Count; i++) if (Crew[i] != null) Crew[i].frozen = hold;
            for (int i = 0; i < Staff.Count; i++) if (Staff[i] != null) Staff[i].frozen = hold;
            DayElapsed = 0f;
            Phase = DayPhase.Daytime;
            lastPhase = DayPhase.Daytime;
            State = GameState.Playing;
            CountdownLeft = hold ? countdown : -GameConfig.GoDisplaySeconds;
            if (hold)
            {
                Post("Get ready...");
                Sfx.Play(SfxId.CountdownTick); // "3"
            }
            else PostDayStarted();
            ApplyLighting();
        }

        void PostDayStarted()
        {
            Post("Work day " + WorkDay + " of " + GameConfig.WorkDayCount + " has started. Sales goal: $" + SalesGoal + ".");
            if (Mutator != Mutator.None) Post("TODAY: " + Difficulty.MutatorName(Mutator) + " - " + Difficulty.MutatorText(Mutator) + ".");
        }

        /// <summary>Host / offline: runs the countdown. True while it still holds the day (3, 2, 1).</summary>
        bool TickCountdown()
        {
            if (CountdownLeft <= -GameConfig.GoDisplaySeconds) return false;
            float before = CountdownLeft;
            CountdownLeft = Mathf.Max(-GameConfig.GoDisplaySeconds, CountdownLeft - Time.deltaTime);
            if (before <= 0f) return false; // "Go!" is showing; the day is already running
            if (CountdownLeft > 0f)
            {
                if (Mathf.CeilToInt(CountdownLeft) < Mathf.CeilToInt(before)) Sfx.Play(SfxId.CountdownTick); // "2", "1"
                return true;
            }
            for (int i = 0; i < Crew.Count; i++) if (Crew[i] != null) Crew[i].frozen = false;
            for (int i = 0; i < Staff.Count; i++) if (Staff[i] != null) Staff[i].frozen = false;
            Sfx.Play(SfxId.CountdownGo); // "Go!"
            PostDayStarted();
            return false;
        }

        /// <summary>Review captures and tests only (Style Guide pipeline): jumps the work-day clock.</summary>
        public void SetDayElapsedForReview(float seconds)
        {
            if (Net.IsClient) return; // the host owns the clock
            DayElapsed = Mathf.Clamp(seconds, 0f, Difficulty.WorkDayLength(WorkDay) - 0.5f);
            DayPhase jumpedTo = DayElapsed < GameConfig.DaytimeLength ? DayPhase.Daytime : (DayElapsed < Difficulty.ClosingStart(WorkDay) ? DayPhase.Nighttime : DayPhase.Closing);
            snapNextLighting = jumpedTo != Phase; // a review jump into another phase shows its lighting at once
        }

        /// <summary>Review captures and tests only: jumps to a work day (1..WorkDayCount) without playing the days before it.</summary>
        public void SetWorkDayForReview(int day)
        {
            if (Net.IsClient) return; // the host owns the day
            WorkDay = Mathf.Clamp(day, 1, GameConfig.WorkDayCount);
        }

        /// <summary>Review captures and tests only (Style Guide pipeline): shows the Game Over screen.</summary>
        public void ForceDefeatForReview(string reason) { if (!Net.IsClient) Defeat(reason); }

        /// <summary>LAN players who left during the day give up their slot before the next work day.</summary>
        void DropDepartedPlayers()
        {
            JoinedInputs.RemoveAll(i => i.left);
            RefreshLocalSlots();
        }

        void RestartWorkDay()
        {
            WorkDay = 1; // "The first work day begins anew"
            DropDepartedPlayers();
            RecordStaff();
            SaveCarts();
            Mutator = Mutator.None;
            BuildWorld();
            SpawnCrew(false);
            SpawnStaff(false);
            RestoreCarts();
            BeginWorkDay();
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void SetPaused(bool p)
        {
            if (State != GameState.Playing) p = false;
            if (!p) ClosePauseOptions();
            Paused = p;
            // In a LAN game the menu opens but the work day keeps running for everyone.
            Time.timeScale = p && !Net.IsNetworked ? 0f : 1f;
        }

        /// <summary>
        /// Builds the store. Offline it is built exactly as before. A LAN host picks the map and a Random seed and
        /// sends both to every client, which builds the same store from them (mapIndex/seed &gt;= 0 / != 0).
        /// </summary>
        void BuildWorld(int mapIndex = -1, int seed = 0)
        {
            // Coming from a won day (behind the day-transition curtain): the new day's lighting fades from the closing
            // look on screen back to day, instead of snapping.
            bool dawn = State == GameState.Victory && hasLook;
            DestroyWorld();
            WorldRoot = new GameObject("World").transform;
            ShoppingCart.ResetStatics();
            if (Net.IsHost)
            {
                seed = Random.Range(1, int.MaxValue);
                if (mapIndex < 0) mapIndex = StoreBuilder.MapIndex >= 0 ? StoreBuilder.MapIndex : Random.Range(0, StoreBuilder.MapCount());
            }
            else if (!Net.IsClient && mapIndex < 0 && StoreBuilder.MapIndex < 0 && StoreBuilder.MapCount() > 0)
                mapIndex = Random.Range(0, StoreBuilder.MapCount()); // offline: the same pick the map builder made, remembered for the next work day
            WorldSeed = seed;
            WorldMapIndex = mapIndex;
            if (Net.IsHost) NetEntities.ResendAll();   // clients get every object of the new world
            if (Net.IsClient) NetEntities.ClientReset();
            if (seed != 0) Random.InitState(seed);
            int savedMap = StoreBuilder.MapIndex;
            if (mapIndex >= 0) StoreBuilder.MapIndex = mapIndex;
            try { Layout = StoreBuilder.Build(WorldRoot); }
            finally { StoreBuilder.MapIndex = savedMap; }
            GameObject dir = Art.Empty("EventDirector", WorldRoot, Vector3.zero);
            Director = dir.AddComponent<EventDirector>();
            Director.Init(Layout);

            Vector3[] carts = { new Vector3(-12f, 0f, -24f), new Vector3(2f, 0f, -28f), new Vector3(16f, 0f, -26f) };
            // A LAN client gets the host's carts (they move), so it doesn't spawn its own.
            if (!Net.IsClient)
            {
                List<Vector3> placed = new List<Vector3>();
                for (int i = 0; i < GameConfig.CartCount && i < carts.Length; i++) { ShoppingCart.Spawn(WorldRoot, carts[i]); placed.Add(carts[i]); }
                Physics.SyncTransforms(); // the map's parked cars were just built: let the free-spot check see them
                for (int i = 0; i < GameConfig.ExtraLotCarts; i++)
                {
                    Vector3 p;
                    if (!StrayCartSpot(Layout, placed, out p)) break;
                    ShoppingCart.Spawn(WorldRoot, p);
                    placed.Add(p);
                }
            }

            CurrentSales = 0;
            repairedTasks.Clear();
            TruckDelivered = false;
            truckSpawned = false;
            closingSpawned = false;
            customerTimer = GameConfig.FirstCustomerDelay;
            DayElapsed = 0f;
            Phase = DayPhase.Daytime;
            Feed.Clear();
            if (CameraRig.Instance != null) CameraRig.Instance.Snap(Layout.huddlePoint);
            if (dawn)
            {
                ApplyDawnLighting();
                ApplyPostFxAndStreetLights(GameConfig.DawnBlendSeconds); // grade and street lights fade back to day too
            }
            else ApplyLighting();
            if (Net.IsHost && NetSession.Instance != null) NetSession.Instance.SendWorldToAll();
            ShaderWarmup.Run(WorldRoot); // build the night's shader pipelines now, not during the first horde
        }

        void DestroyWorld()
        {
            Crew.Clear();
            Staff.Clear();
            RenderSettings.fog = false;
            if (WorldRoot != null)
            {
                // Deactivate first so every registry (OnDisable) is cleaned up this frame.
                WorldRoot.gameObject.SetActive(false);
                Destroy(WorldRoot.gameObject);
            }
            WorldRoot = null;
            Layout = null;
            Director = null;
        }

        void SpawnCrew(bool frozen)
        {
            Crew.Clear();
            for (int i = 0; i < JoinedInputs.Count; i++) AddCrew(i, frozen, false);
            NotifyCrewChanged();
        }

        void AddCrew(int slot, bool frozen, bool notify = true)
        {
            if (Layout == null) return;
            PlayerInputSource input = JoinedInputs[slot];
            // A LAN player brings their own look and money from their PC.
            CrewIdentity identity = input.remote && input.remoteRequest != null ? CrewIdentity.FromJoin(slot, input.remoteRequest) : null;
            CrewMember c = CrewMember.Spawn(WorldRoot, HuddleSpot(slot), slot, input, identity);
            c.frozen = frozen;
            Crew.Add(c);
            if (notify) NotifyCrewChanged();
        }

        Vector3 HuddleSpot(int slot)
        {
            float angle = slot * Mathf.PI * 0.5f;
            return Layout.huddlePoint + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 1.5f;
        }

        /// <summary>Host: LAN clients spawn the same crew members (slots and looks).</summary>
        void NotifyCrewChanged()
        {
            if (Net.IsHost && NetSession.Instance != null) NetSession.Instance.BroadcastRoster();
        }

        /// <summary>Client: the host's crew. Spawns the crew members we don't have yet and removes ones that left.</summary>
        public void ApplyCrewRoster(List<CrewIdentity> roster)
        {
            if (WorldRoot == null || Layout == null) return;
            for (int i = Crew.Count - 1; i >= 0; i--)
            {
                CrewMember c = Crew[i];
                bool keep = c != null && roster.Exists(id => id.slot == c.slot);
                if (keep) continue;
                if (c != null) Destroy(c.gameObject);
                Crew.RemoveAt(i);
            }
            for (int i = Staff.Count - 1; i >= 0; i--)
            {
                CrewMember c = Staff[i];
                if (c != null && roster.Exists(id => id.slot == c.slot)) continue;
                if (c != null) Destroy(c.gameObject);
                Staff.RemoveAt(i);
            }
            for (int i = 0; i < roster.Count; i++)
            {
                CrewIdentity id = roster[i];
                if (Crew.Exists(c => c != null && c.slot == id.slot)) continue;
                if (id.slot >= GameConfig.StaffSlotBase)
                {
                    // A hired NPC: shown here, driven by the host's brain.
                    if (Staff.Exists(c => c != null && c.slot == id.slot)) continue;
                    CrewMember st = CrewMember.Spawn(WorldRoot, Layout.huddlePoint, id.slot, null, id);
                    st.MakeReplica();
                    Staff.Add(st);
                    continue;
                }
                // Our own crew member keeps our input source so the HUD shows the right key hints.
                PlayerInputSource input = Net.IsLocalSlot(id.slot) && JoinedInputs.Count > 0 ? JoinedInputs[0] : null;
                CrewMember c = CrewMember.Spawn(WorldRoot, HuddleSpot(id.slot), id.slot, input, id);
                c.frozen = true;
                c.MakeReplica();
                Crew.Add(c);
            }
            Crew.Sort((a, b) => a.slot.CompareTo(b.slot));
        }

        /// <summary>The crew member (player or staff) in a slot, or null.</summary>
        public CrewMember CrewInSlot(int slot)
        {
            for (int i = 0; i < Crew.Count; i++) if (Crew[i] != null && Crew[i].slot == slot) return Crew[i];
            for (int i = 0; i < Staff.Count; i++) if (Staff[i] != null && Staff[i].slot == slot) return Staff[i];
            return null;
        }

        // ------------------------------------------------------------------ Staff (hired NPC crew)

        /// <summary>A hired crew member, kept from work day to work day while they live: their look and name, order, level and gear.</summary>
        class StaffRecord
        {
            public int slot;
            public CrewIdentity identity;
            public StaffCommand command;
            public int leaderSlot = -1;
            public bool carried;
            public int level = 1, xp, weaponIndex;
            public float baseSpeed = GameConfig.CrewBaseSpeed, maxHealth = GameConfig.CrewBaseHealth;
            public readonly List<WeaponDef> weapons = new List<WeaponDef>();
            public ArmorDef armor;
            public ProductDef[] items;
            public byte[] itemVariants;
            public int[] ammo;
        }

        readonly List<StaffRecord> staffRoster = new List<StaffRecord>();
        int nextStaffId;
        System.Random staffRng;

        /// <summary>How many crew members are on staff (alive or not).</summary>
        public int StaffCount { get { return staffRoster.Count; } }
        /// <summary>What the next hire costs.</summary>
        public int HireCost { get { return GameConfig.HireCost(staffRoster.Count, WorkDay); } }

        /// <summary>
        /// The service desk's last entry: a crew member pays the hire cost from their own money (their salary) and a new
        /// NPC crew member with a random look and first name walks out from behind the desk, ready to work.
        /// </summary>
        public bool TryHire(CrewMember buyer)
        {
            if (!Net.Simulates || buyer == null || WorldRoot == null || Layout == null) return false;
            int cost = HireCost;
            if (buyer.money < cost)
            {
                Sfx.Play(SfxId.Error);
                buyer.FlashError("Hiring costs $" + cost + " (you have $" + buyer.money + ")");
                return false;
            }
            buyer.money -= cost;
            if (staffRng == null) staffRng = new System.Random(UnityEngine.Random.Range(int.MinValue, int.MaxValue));
            StaffRecord r = new StaffRecord { slot = GameConfig.StaffSlotBase + (nextStaffId++ % (255 - GameConfig.StaffSlotBase)), command = StaffCommand.Work };
            r.identity = NewStaffIdentity(r.slot, staffRng);
            staffRoster.Add(r);
            // In front of the desk, each new hire a little apart from the last (golden-angle scatter).
            float angle = staffRoster.Count * 2.39996f;
            Vector3 near = PurchaseCounter.Instance != null ? PurchaseCounter.Instance.transform.position : Layout.huddlePoint;
            Vector3 at = near + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 1.6f;
            UnityEngine.AI.NavMeshHit onMesh;
            if (UnityEngine.AI.NavMesh.SamplePosition(at, out onMesh, 2f, UnityEngine.AI.NavMesh.AllAreas)) at = onMesh.position;
            CrewMember c = SpawnStaffMember(r, at, false);
            Sfx.Play(SfxId.Cash);
            Post(buyer.DisplayName + " hired " + c.CharacterName + " for $" + cost + ". Click them to give orders.");
            NotifyCrewChanged();
            return true;
        }

        /// <summary>A random crew look with a first name only.</summary>
        static CrewIdentity NewStaffIdentity(int slot, System.Random rng)
        {
            CharacterAppearance look = CharacterAppearance.Random(rng);
            look.characterName = GameConfig.StaffFirstNames[rng.Next(GameConfig.StaffFirstNames.Length)];
            CrewDetails d = new CrewDetails
            {
                eye = rng.Next(CrewDetails.EyeNames.Length), skin = rng.Next(CrewDetails.SkinNames.Length), hairStyle = rng.Next(CrewDetails.HairStyleNames.Length),
                hairColor = rng.Next(CrewDetails.HairColorNames.Length), facialHair = rng.Next(CrewDetails.FacialHairNames.Length),
            };
            return new CrewIdentity { slot = slot, details = d, appearanceJson = JsonUtility.ToJson(look), money = 0 };
        }

        CrewMember SpawnStaffMember(StaffRecord r, Vector3 at, bool frozen)
        {
            CrewMember c = CrewMember.Spawn(WorldRoot, at, r.slot, null, r.identity);
            c.Brain = StaffBrain.Attach(c, r.command);
            c.input = PlayerInputSource.Bot(c.Brain);
            c.frozen = frozen;
            if (r.carried)
            {
                c.level = r.level;
                c.xp = r.xp;
                c.baseSpeed = r.baseSpeed;
                if (c.health != null) c.health.Init(r.maxHealth);
                if (r.weapons.Count > 0) { c.weapons.Clear(); c.weapons.AddRange(r.weapons); }
                c.weaponIndex = Mathf.Clamp(r.weaponIndex, 0, Mathf.Max(0, c.weapons.Count - 1));
                c.armor = r.armor;
                if (r.items != null) for (int s = 0; s < c.items.Length && s < r.items.Length; s++) { c.items[s] = r.items[s]; c.itemVariants[s] = r.itemVariants[s]; }
                if (r.ammo != null) System.Array.Copy(r.ammo, c.ammo, Mathf.Min(r.ammo.Length, c.ammo.Length));
                c.RefreshEquipment();
            }
            Staff.Add(c);
            return c;
        }

        /// <summary>Spawns everyone on staff around the huddle (after the players), then restores who follows whom.</summary>
        void SpawnStaff(bool frozen)
        {
            Staff.Clear();
            if (Layout == null || !Net.Simulates) return;
            for (int i = 0; i < staffRoster.Count; i++)
            {
                float angle = i * 2.39996f; // golden angle: an even scatter however many there are
                Vector3 at = Layout.huddlePoint + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (2.8f + 0.35f * Mathf.Sqrt(i));
                SpawnStaffMember(staffRoster[i], at, frozen);
            }
            for (int i = 0; i < staffRoster.Count; i++)
            {
                StaffRecord r = staffRoster[i];
                if (r.command != StaffCommand.Follow) continue;
                CrewMember s = CrewInSlot(r.slot), lead = r.leaderSlot >= 0 ? CrewInSlot(r.leaderSlot) : null;
                if (s != null && s.Brain != null) s.Brain.Command(lead != null ? StaffCommand.Follow : StaffCommand.Work, lead);
            }
            NotifyCrewChanged();
        }

        /// <summary>
        /// Copies each staff member's order, level and gear into their record before the world is rebuilt. A staff member
        /// who died is taken off the staff for good: they don't come back on a later work day (or after a restart).
        /// </summary>
        void RecordStaff()
        {
            for (int i = 0; i < Staff.Count; i++)
            {
                CrewMember c = Staff[i];
                if (c == null) continue;
                StaffRecord r = staffRoster.Find(x => x.slot == c.slot);
                if (r == null) continue;
                if (!c.IsAlive) { staffRoster.Remove(r); continue; }
                r.carried = true;
                r.command = c.Brain != null ? c.Brain.command : r.command;
                r.leaderSlot = c.Brain != null && c.Brain.leader != null ? c.Brain.leader.slot : -1;
                r.level = c.level;
                r.xp = c.xp;
                r.baseSpeed = c.baseSpeed;
                r.maxHealth = c.health != null ? c.health.max : GameConfig.CrewBaseHealth;
                r.weapons.Clear();
                r.weapons.AddRange(c.weapons);
                r.weaponIndex = c.weaponIndex;
                r.armor = c.armor;
                r.items = (ProductDef[])c.items.Clone();
                r.itemVariants = (byte[])c.itemVariants.Clone();
                r.ammo = (int[])c.ammo.Clone();
            }
        }

        /// <summary>The bosses already fought this run, so a later boss night brings new ones first.</summary>
        public readonly List<BossKind> bossesFought = new List<BossKind>();

        /// <summary>Blackout: the store's lights fail when night falls (host and LAN clients alike).</summary>
        void UpdateBlackout()
        {
            if (Layout == null || Layout.map == null) return;
            bool dark = Mutator == Mutator.Blackout && State == GameState.Playing && Phase != DayPhase.Daytime;
            if (dark == blackoutOn) return;
            blackoutOn = dark;
            if (storeLights == null || storeLightsMap != Layout.map)
            {
                storeLightsMap = Layout.map;
                storeLights = new List<Light>();
                Bounds b = Store != null ? Store.bounds : new Bounds(Vector3.zero, Vector3.zero);
                b.Expand(new Vector3(1f, 20f, 1f));
                foreach (Light l in Layout.map.GetComponentsInChildren<Light>(true))
                    if (l != null && l.type == LightType.Point && b.Contains(l.transform.position)) storeLights.Add(l);
            }
            foreach (Light l in storeLights) if (l != null) l.enabled = !dark;
        }
        bool blackoutOn;
        List<Light> storeLights;
        GameObject storeLightsMap;

        // ------------------------------------------------------------------ U-boat carts (storage between days)

        readonly List<List<StoredItem>> savedCarts = new List<List<StoredItem>>();

        /// <summary>Copies what is on each u-boat cart before the world is rebuilt.</summary>
        void SaveCarts()
        {
            savedCarts.Clear();
            foreach (UBoatCart c in UBoatCart.All) if (c != null) savedCarts.Add(new List<StoredItem>(c.items));
        }

        /// <summary>Host: puts the saved contents back on the new world's carts, then the morning delivery.</summary>
        void RestoreCarts()
        {
            if (!Net.Simulates) return;
            for (int i = 0; i < UBoatCart.All.Count; i++)
            {
                UBoatCart c = UBoatCart.All[i];
                if (c == null) continue;
                c.items.Clear();
                if (i < savedCarts.Count) foreach (StoredItem s in savedCarts[i]) c.Add(s);
                c.Deliver();
            }
        }

        /// <summary>Gives a staff member an order (the HUD menu, or a LAN player's through their input).</summary>
        public void CommandStaff(int staffSlot, StaffCommand cmd, CrewMember by)
        {
            CrewMember s = CrewInSlot(staffSlot);
            if (s == null || s.Brain == null || !s.IsAlive) return;
            s.Brain.Command(cmd, by);
            string what = cmd == StaffCommand.Follow ? "following " + (by != null ? by.TagName : "you") : cmd == StaffCommand.Attack ? "attacking"
                        : cmd == StaffCommand.Hold ? "holding this spot" : "back to work";
            Post(s.CharacterName + ": " + what + ".");
        }

        // ------------------------------------------------------------------ LAN snapshot (globals)

        /// <summary>Host: the game-wide state every LAN client shows (day clock, phase, sales, outcome).</summary>
        public void WriteNetGlobals(System.IO.BinaryWriter w)
        {
            w.Write((byte)State);
            w.Write((byte)Phase);
            w.Write(DayElapsed);
            w.Write(CurrentSales);
            w.Write(StoreFunds);
            w.Write(TruckDelivered);
            w.Write(StateTimer);
            w.Write(CountdownLeft);
            w.Write((byte)WorkDay);
            w.Write(DayCurtain);
            bool ended = State == GameState.Victory || State == GameState.Defeat;
            w.Write(ended ? EndReason ?? "" : "");
            w.Write(ended ? EndDetails ?? "" : "");

            w.Write(closingSpawned);
            w.Write(Store != null ? Store.health : GameConfig.StoreMaxHealth);
            int nEvents = Director != null ? Director.active.Count : 0;
            w.Write((byte)nEvents);
            for (int i = 0; i < nEvents; i++) w.Write((byte)Director.active[i]);
            w.Write(Director != null && Director.MistOn);
            // The checklist exactly as the host works it out (a client lacks some of the state behind it).
            GetChecklist(netScratch);
            w.Write((byte)netScratch.Count);
            for (int i = 0; i < netScratch.Count; i++)
            {
                w.Write(netScratch[i].label ?? "");
                w.Write(netScratch[i].done);
                w.Write(netScratch[i].detail ?? "");
            }
            UBoatCart.WriteAll(w); // what's on each u-boat cart (clients draw the cart panel from it)
            w.Write((byte)Mutator);
        }

        bool salaryToSave;

        /// <summary>
        /// Client: called after a whole snapshot is applied. When the host's work day was won, our player's new money
        /// (salary included) is saved on this PC, in our own save slot (P1), like an offline win would.
        /// </summary>
        public void OnSnapshotApplied()
        {
            if (!salaryToSave) return;
            salaryToSave = false;
            CrewMember mine = Net.LocalSlots.Count > 0 ? CrewInSlot(Net.LocalSlots[0]) : null;
            if (mine == null) return;
            if (mine.IsAlive) LootDrop.FeelGold(mine, 0.8f); // LEV-22: the client's end-of-day cash
            SaveData.SaveMoney(0, mine.money);
        }

        readonly List<ChecklistItem> netScratch = new List<ChecklistItem>();
        readonly List<ChecklistItem> netChecklist = new List<ChecklistItem>();
        readonly List<NightEvent> netEvents = new List<NightEvent>();

        /// <summary>Client: applies the host's game-wide state.</summary>
        public void ReadNetGlobals(System.IO.BinaryReader r)
        {
            GameState state = (GameState)r.ReadByte();
            DayPhase phase = (DayPhase)r.ReadByte();
            DayElapsed = r.ReadSingle();
            CurrentSales = r.ReadInt32();
            StoreFunds = r.ReadInt32();
            TruckDelivered = r.ReadBoolean();
            StateTimer = r.ReadSingle();
            CountdownLeft = r.ReadSingle();
            WorkDay = r.ReadByte();
            DayCurtain = r.ReadSingle();
            string reason = r.ReadString(), details = r.ReadString();
            if (state == GameState.Victory || state == GameState.Defeat) { EndReason = reason; EndDetails = details; }

            bool closing = r.ReadBoolean();
            float storeHealth = r.ReadSingle();
            netEvents.Clear();
            int nEvents = r.ReadByte();
            for (int i = 0; i < nEvents; i++) netEvents.Add((NightEvent)r.ReadByte());
            bool mist = r.ReadBoolean();
            netChecklist.Clear();
            int nItems = r.ReadByte();
            for (int i = 0; i < nItems; i++) netChecklist.Add(new ChecklistItem { label = r.ReadString(), done = r.ReadBoolean(), detail = r.ReadString() });
            UBoatCart.ReadAll(r);
            Mutator = (Mutator)r.ReadByte();

            if (WorldRoot != null)
            {
                if (closing && !closingSpawned && Layout != null)
                {
                    closingSpawned = true;
                    StoreBuilder.SpawnClosingTasks(Layout); // the same chores, in the same order, as on the host
                }
                if (Store != null) Store.SetReplicatedHealth(storeHealth);
                if (Director != null) Director.ApplyNet(netEvents, mist);
            }
            // The client's own menus (main menu, multiplayer) are never driven by the host.
            if (state != GameState.Huddle && state != GameState.Playing && state != GameState.Victory && state != GameState.Defeat) return;
            if (WorldRoot == null) return;
            bool changed = state != State || phase != Phase;
            bool phaseFade = state == State && state == GameState.Playing && phase != Phase; // dusk / closing fade like the host
            if (state == GameState.Victory && State != GameState.Victory) salaryToSave = true; // after the crew is read
            if (state != State && state != GameState.Playing) Paused = false;
            State = state;
            Phase = phase;
            lastPhase = phase;
            if (changed) ApplyLighting(phaseFade);
        }

        // ------------------------------------------------------------------ Update

        void Update()
        {
            UpdateLightingBlend();
            UpdateDayTransition();
            if (GameHUD.PauseOptionsOpen && (State != GameState.Playing || !Paused)) ClosePauseOptions(); // the day ended under it
            // The Character Editor is a uGUI canvas: it shows only on its own screen.
            if (menuEditor != null && menuEditor.gameObject.activeSelf && State != GameState.CharacterCreator)
                menuEditor.gameObject.SetActive(false);
            if (roster != null && roster.gameObject.activeSelf && State != GameState.Roster)
                roster.gameObject.SetActive(false);

            switch (State)
            {
                case GameState.Roster:
                    Keyboard rk = Keyboard.current;
                    if (rk != null && rk.escapeKey.wasPressedThisFrame) OpenMainMenu();
                    break;
                case GameState.Options:
                    Keyboard ok = Keyboard.current;
                    if (ok != null && ok.escapeKey.wasPressedThisFrame && !ControlBindings.Listening) // Esc may be the key being bound
                    {
                        if (GameHUD.ControlsOpen) GameHUD.ControlsOpen = false; // back to OPTIONS
                        else CloseOptions();
                    }
                    break;
                case GameState.CharacterCreator:
                    Keyboard ek = Keyboard.current;
                    if (ek != null && ek.escapeKey.wasPressedThisFrame)
                    {
                        if (menuEditor != null && menuEditor.gameObject.activeSelf) menuEditor.Close(); // back to the menu
                        else OpenMainMenu();
                    }
                    break;
                case GameState.MainMenu: UpdateMainMenu(); break;
                case GameState.Huddle: UpdateHuddle(); break;
                case GameState.Playing: UpdatePlaying(); break;
                case GameState.Victory:
                    if (!Net.Simulates || InDayTransition) break; // LAN client: the host decides what comes next
                    if (EndScreenSkipPressed()) StateTimer = 0f; // PROCEED (Enter / Start)
                    StateTimer -= Time.unscaledDeltaTime;
                    if (StateTimer <= 0f)
                    {
                        if (!IsFinalWorkDay) BeginDayTransition(); // on to the next work day's team huddle
                        else if (Net.IsHost) GoToHuddle(); // all five days done: a LAN crew stays together for a new run
                        else OpenMainMenu();
                    }
                    break;
                case GameState.Multiplayer:
                    Keyboard mk = Keyboard.current;
                    if (mk != null && mk.escapeKey.wasPressedThisFrame) OpenRoster(true); // like BACK
                    break;
                case GameState.Defeat:
                    if (!Net.Simulates) break;
                    if (EndScreenSkipPressed()) StateTimer = 0f; // RESTART (Enter / Start)
                    StateTimer -= Time.unscaledDeltaTime;
                    if (StateTimer <= 0f) RestartWorkDay();
                    break;
            }
        }

        /// <summary>
        /// PROCEED on the success screen / RESTART on the game over screen: moves on at once instead of waiting out the
        /// timer (success: the next work day's team huddle, or after the final day the main menu / a LAN host's huddle;
        /// game over: the first work day begins anew).
        /// The host's PC (or an offline game) decides; a LAN client's call does nothing.
        /// </summary>
        public void ProceedFromEndScreen()
        {
            if (!Net.Simulates || InDayTransition || (State != GameState.Victory && State != GameState.Defeat)) return;
            StateTimer = 0f; // the end-state update moves on this frame, the same way the timer running out does
        }

        /// <summary>Enter on the keyboard or Start on any gamepad skips the end screen (A is dodge, so it is left alone).</summary>
        static bool EndScreenSkipPressed()
        {
            Keyboard k = Keyboard.current;
            if (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)) return true;
            for (int i = 0; i < Gamepad.all.Count; i++) if (Gamepad.all[i].startButton.wasPressedThisFrame) return true;
            return false;
        }

        void UpdateMainMenu()
        {
            Keyboard k = Keyboard.current;
            if (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)) OpenRoster(false); // SINGLEPLAYER
            for (int i = 0; i < Gamepad.all.Count; i++)
                if (Gamepad.all[i].startButton.wasPressedThisFrame) { OpenRoster(false); break; }
        }

        void UpdateHuddle()
        {
            if (Net.IsClient)
            {
                // A LAN client plays one crew member and waits for the host to start; Esc leaves.
                // Pressing A / Start on a gamepad plays with it instead of keyboard + mouse; Enter switches back.
                Keyboard ck = Keyboard.current;
                if (ck != null && ck.escapeKey.wasPressedThisFrame) { OpenMainMenu(); return; }
                if (JoinedInputs.Count == 0) JoinedInputs.Add(PlayerInputSource.LocalPrimary());
                for (int i = 0; i < Gamepad.all.Count; i++)
                {
                    Gamepad pad = Gamepad.all[i];
                    if (JoinedInputs[0].gamepad == pad || !(pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)) continue;
                    JoinedInputs[0] = PlayerInputSource.ForGamepad(pad);
                    Post("You are playing with a gamepad.");
                }
                if (ck != null && (ck.enterKey.wasPressedThisFrame || ck.numpadEnterKey.wasPressedThisFrame) && !JoinedInputs[0].keyboardMouse)
                {
                    JoinedInputs[0] = PlayerInputSource.LocalPrimary();
                    Post(JoinedInputs[0].touch ? "You are playing with touch controls." : "You are playing with keyboard + mouse.");
                }
                CrewMember mine = Net.LocalSlots.Count > 0 ? CrewInSlot(Net.LocalSlots[0]) : null;
                if (mine != null) mine.input = JoinedInputs[0];
                return;
            }

            // Gamepads join as players 2-4
            for (int i = 0; i < Gamepad.all.Count; i++)
            {
                Gamepad pad = Gamepad.all[i];
                if (!(pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)) continue;
                bool known = false;
                for (int j = 0; j < JoinedInputs.Count; j++) if (JoinedInputs[j].gamepad == pad) known = true;
                if (known)
                {
                    if (pad.startButton.wasPressedThisFrame) { BeginWorkDay(); return; }
                    continue;
                }
                if (JoinedInputs.Count >= GameConfig.MaxPlayers) continue;
                JoinedInputs.Add(PlayerInputSource.ForGamepad(pad));
                AddCrew(JoinedInputs.Count - 1, true);
                RefreshLocalSlots();
                Sfx.Play(SfxId.Pickup);
                Post("P" + JoinedInputs.Count + " joined the crew (gamepad).");
            }

            Keyboard k = Keyboard.current;
            if (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)) BeginWorkDay();
            else if (k != null && k.escapeKey.wasPressedThisFrame) OpenMainMenu();
        }

        void UpdatePlaying()
        {
            for (int i = 0; i < JoinedInputs.Count; i++)
            {
                if (!JoinedInputs[i].PausePressed) continue;
                if (GameHUD.PauseOptionsOpen) // Esc / Start steps back: CONTROLS -> OPTIONS -> PAUSED
                {
                    if (ControlBindings.Listening) break; // the key may be the one being bound
                    if (GameHUD.ControlsOpen) GameHUD.ControlsOpen = false;
                    else ClosePauseOptions();
                    break;
                }
                SetPaused(!Paused);
                break;
            }
            if (Paused && !Net.IsNetworked) return;
            UpdateBlackout(); // the lights fail on LAN clients too (the phase and mutator come from the host)
            if (!Net.Simulates) return; // LAN client: the day clock, spawns and outcomes come from the host
            if (TickCountdown()) return; // 3, 2, 1: the crew is held and the clock waits

            DayElapsed += Time.deltaTime;
            Phase = DayElapsed < GameConfig.DaytimeLength ? DayPhase.Daytime : (DayElapsed < Difficulty.ClosingStart(WorkDay) ? DayPhase.Nighttime : DayPhase.Closing);

            if (Phase != lastPhase)
            {
                if (Phase == DayPhase.Nighttime)
                {
                    Post("Nighttime has fallen. Something is coming...");
                    if (Director != null) Director.StartNight();
                }
                lastPhase = Phase;
                ApplyLighting(true);
            }

            if (!truckSpawned && DayElapsed >= GameConfig.TruckArrival && Layout != null)
            {
                truckSpawned = true;
                Vector3[] pallets = Layout.palletPoints;
                int n = Mathf.Clamp(Difficulty.Pallets(Mutator), 1, pallets.Length); // Short Staffed: one pallet fewer
                if (n < pallets.Length) { pallets = new Vector3[n]; System.Array.Copy(Layout.palletPoints, pallets, n); }
                Truck.Spawn(WorldRoot, Layout.truckStart, Layout.truckStop, Layout.truckExit, pallets);
                Post("A freight truck is pulling up to the back door.");
            }

            if (!closingSpawned && Phase == DayPhase.Closing && Layout != null)
            {
                closingSpawned = true;
                StoreBuilder.SpawnClosingTasks(Layout);
                Post("CLOSING TIME! Mop the floors, clean the bathrooms, face the products.");
                Sfx.Play(SfxId.Alarm);
            }

            SpawnCustomers();

            // Loss conditions
            bool anyAlive = false;
            for (int i = 0; i < Crew.Count; i++) if (Crew[i] != null && Crew[i].IsAlive) anyAlive = true;
            if (!anyAlive) { Defeat("All crew members died before closing the store."); return; }
            if (Store != null && Store.health <= 0f) { Defeat("The grocery store was destroyed."); return; }

            RepairForCompletedTasks();

            // Win condition: close the store during the closing period
            if (closingSpawned && ChecklistComplete()) { Victory(); return; }

            if (DayElapsed >= Difficulty.WorkDayLength(WorkDay)) Defeat("The work day ended before the store was closed.");
        }

        void SpawnCustomers()
        {
            if (Layout == null || Phase == DayPhase.Closing) return;
            customerTimer -= Time.deltaTime;
            if (customerTimer > 0f) return;
            customerTimer = Random.Range(GameConfig.CustomerSpawnIntervalMin, GameConfig.CustomerSpawnIntervalMax) / Difficulty.CustomerRate(WorkDay, Mutator);
            if (Customer.All.Count >= Difficulty.MaxCustomers(WorkDay, Mutator) || Layout.customerSpawns.Count == 0) return;
            Vector3 p = Layout.customerSpawns[Random.Range(0, Layout.customerSpawns.Count)];
            Customer.Spawn(WorldRoot, p, Layout.frontDoorInside, p);
        }

        public void AddSales(int amount)
        {
            CurrentSales += Mathf.Max(0, amount);
        }

        // ------------------------------------------------------------------ Closing checklist

        public void GetChecklist(List<ChecklistItem> list)
        {
            list.Clear();
            if (!Net.Simulates) { list.AddRange(netChecklist); return; } // LAN client: the host's checklist
            int pallets = ProductPallet.Pallets.Count;
            list.Add(new ChecklistItem { label = "Break down product pallets", done = TruckDelivered && pallets == 0, detail = TruckDelivered ? pallets + " left" : "waiting for truck" });

            int filled = 0;
            for (int i = 0; i < ProductContainer.Containers.Count; i++) if (ProductContainer.Containers[i].everFilled) filled++;
            int total = ProductContainer.Containers.Count;
            list.Add(new ChecklistItem { label = "Unload products onto shelves", done = filled == total && total > 0, detail = filled + "/" + total + " full" });

            int carried = 0;
            for (int i = 0; i < Crew.Count; i++) if (Crew[i] != null) carried += Crew[i].carriedCardboard;
            for (int i = 0; i < Staff.Count; i++) if (Staff[i] != null) carried += Staff[i].carriedCardboard;
            int boxes = ProductBox.Boxes.Count;
            int cardboard = Cardboard.All.Count + carried + (Baler.Instance != null ? Baler.Instance.pending : 0);
            list.Add(new ChecklistItem { label = "Flatten & bale cardboard", done = TruckDelivered && pallets == 0 && boxes == 0 && cardboard == 0, detail = boxes + " boxes, " + cardboard + " cardboard" });

            int parked = 0;
            for (int i = 0; i < ShoppingCart.All.Count; i++) if (ShoppingCart.All[i].parked) parked++;
            int needed = Mathf.Min(GameConfig.CartsToCollect, ShoppingCart.All.Count); // 3 of the lot's 5 carts
            list.Add(new ChecklistItem { label = "Collect carts", done = parked >= needed, detail = Mathf.Min(parked, needed) + "/" + needed });

            int waiting = 0;
            for (int i = 0; i < Customer.All.Count; i++) if (Customer.All[i] != null && Customer.All[i].HasItems) waiting++;
            list.Add(new ChecklistItem { label = "Checkout customers", done = Phase == DayPhase.Closing && waiting == 0, detail = waiting + " with items" });

            AddClosingTask(list, "mop", "Mop floors");
            AddClosingTask(list, "bathroom", "Clean bathrooms");
            AddClosingTask(list, "face", "Face products");
        }

        void AddClosingTask(List<ChecklistItem> list, string kind, string label)
        {
            if (!closingSpawned)
            {
                list.Add(new ChecklistItem { label = label, done = false, detail = "at closing" });
                return;
            }
            int total = 0, done = 0;
            for (int i = 0; i < TaskZone.All.Count; i++)
            {
                TaskZone t = TaskZone.All[i];
                if (t == null || t.kind != kind) continue;
                total++;
                if (t.completed) done++;
            }
            list.Add(new ChecklistItem { label = label, done = done == total, detail = done + "/" + total });
        }

        readonly List<ChecklistItem> scratch = new List<ChecklistItem>();
        readonly List<ChecklistItem> repairScratch = new List<ChecklistItem>();
        // Checklist tasks that already repaired the store this work day (each repairs it once, even if later undone).
        readonly HashSet<string> repairedTasks = new HashSet<string>();

        /// <summary>Host / offline: each checklist task restores <see cref="GameConfig.ChecklistTaskStoreRepair"/> store
        /// health the first time it is completed in a work day (never past the store's maximum health).</summary>
        void RepairForCompletedTasks()
        {
            GetChecklist(repairScratch);
            for (int i = 0; i < repairScratch.Count; i++)
            {
                ChecklistItem item = repairScratch[i];
                if (!item.done || !repairedTasks.Add(item.label)) continue;
                float restored = Store != null ? Store.Repair(GameConfig.ChecklistTaskStoreRepair) : 0f;
                if (restored > 0f) Post(item.label + " done: the store is repaired +" + Mathf.RoundToInt(restored) + " HP.");
            }
        }

        bool ChecklistComplete()
        {
            GetChecklist(scratch);
            for (int i = 0; i < scratch.Count; i++) if (!scratch[i].done) return false;
            return true;
        }

        // ------------------------------------------------------------------ Outcomes

        void Victory()
        {
            State = GameState.Victory;
            StateTimer = GameConfig.EndScreenSeconds;
            int surplus = SurplusFunds;
            string details = "Sales $" + CurrentSales + " / goal $" + SalesGoal + "\n";
            if (CurrentSales >= SalesGoal)
            {
                StoreFunds += surplus;
                if (Store != null) Store.Repair(surplus);
                details += "Surplus $" + surplus + " repaired the store and went to store funds.\n";
            }
            else details += "Sales goal missed: the store does not heal.\n";
            for (int i = 0; i < Crew.Count; i++)
            {
                CrewMember c = Crew[i];
                if (c == null) continue;
                if (c.IsAlive)
                {
                    int pay = Difficulty.Salary(WorkDay); // hazard pay: the salary climbs with the work day
                    c.money = Mathf.Min(GameConfig.MaxMoney, c.money + pay);
                    details += c.DisplayName + " earned $" + pay + " salary (now $" + c.money + ")\n";
                    LootDrop.FeelGold(c, 0.8f); // LEV-22: end-of-day cash, gold pulse for the local player
                }
                // A LAN player's money is saved on their own PC, never into this PC's slots.
                if (c.input == null || !c.input.remote) SaveData.SaveMoney(c.slot, c.money);
            }
            SaveData.SaveStoreFunds(StoreFunds);
            if (IsFinalWorkDay)
            {
                EndReason = "STORE CLOSED. YOU SURVIVED ALL " + GameConfig.WorkDayCount + " WORK DAYS!";
                details += "The whole work week is done.";
            }
            else
            {
                EndReason = "STORE CLOSED. YOU SURVIVED WORK DAY " + WorkDay + "!";
                details += "Next: work day " + (WorkDay + 1) + " of " + GameConfig.WorkDayCount + ".";
            }
            EndDetails = details;
            Sfx.Play(SfxId.LevelUp);
        }

        /// <summary>A random free spot in the parking lot's open areas for a stray cart: clear of parked cars and
        /// props, away from the corrals (it must be pushed there) and from other carts. False if none was found.</summary>
        public static bool StrayCartSpot(StoreLayout layout, List<Vector3> others, out Vector3 spot)
        {
            spot = Vector3.zero;
            if (layout == null || layout.strayCartAreas.Count == 0) return false;
            float total = 0f;
            for (int i = 0; i < layout.strayCartAreas.Count; i++) total += layout.strayCartAreas[i].width * layout.strayCartAreas[i].height;
            for (int attempt = 0; attempt < 80; attempt++)
            {
                // Pick an area weighted by size, then a point inside it.
                float pick = Random.value * total;
                Rect a = layout.strayCartAreas[layout.strayCartAreas.Count - 1];
                for (int i = 0; i < layout.strayCartAreas.Count; i++)
                {
                    Rect r = layout.strayCartAreas[i];
                    if (pick <= r.width * r.height) { a = r; break; }
                    pick -= r.width * r.height;
                }
                Vector3 p = new Vector3(Random.Range(a.xMin, a.xMax), 0f, Random.Range(a.yMin, a.yMax));
                bool ok = true;
                for (int i = 0; i < layout.cartCorrals.Count && ok; i++) if (Art.FlatDistance(p, layout.cartCorrals[i]) < ShoppingCart.CorralRadius + 3f) ok = false;
                for (int i = 0; i < others.Count && ok; i++) if (Art.FlatDistance(p, others[i]) < 3f) ok = false;
                if (ok && Physics.CheckBox(new Vector3(p.x, 0.65f, p.z), new Vector3(0.7f, 0.45f, 0.7f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) ok = false;
                if (!ok) continue;
                spot = p;
                return true;
            }
            return false;
        }

        void Defeat(string reason)
        {
            State = GameState.Defeat;
            StateTimer = GameConfig.EndScreenSeconds;
            EndReason = "YOU LOSE";
            EndDetails = reason + (WorkDay > 1 ? "\nWork day " + WorkDay + " was lost. The first work day begins anew..." : "\nThe first work day begins anew...");
            Sfx.Play(SfxId.GameOver);
        }

        // ------------------------------------------------------------------ Work day transition

        /// <summary>Carried from a won work day into the next: each crew member's progression and gear (by slot).</summary>
        class CrewCarry
        {
            public int slot, level, xp, weaponIndex;
            public float baseSpeed, maxHealth;
            public readonly List<WeaponDef> weapons = new List<WeaponDef>();
            public ArmorDef armor;
            public ProductDef[] items;
            public byte[] itemVariants;
            public int[] ammo;
        }

        /// <summary>Host / offline: the success screen's PROCEED (or its timer) on work days 1-4. The screen fades to
        /// black, the next day's huddle is built behind it, then it fades in at dawn.</summary>
        void BeginDayTransition()
        {
            if (InDayTransition) return;
            dayTransition = 0;
            dayTransitionTime = 0f;
            DayCurtain = 0f;
            Sfx.Play(SfxId.Pickup);
        }

        void EndDayTransition()
        {
            dayTransition = -1;
            DayCurtain = 0f;
        }

        void UpdateDayTransition()
        {
            if (dayTransition < 0 || !Net.Simulates) return; // a LAN client's curtain comes from the host
            dayTransitionTime += Time.unscaledDeltaTime;
            if (dayTransition == 0)
            {
                DayCurtain = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(dayTransitionTime / GameConfig.DayFadeOutSeconds));
                if (dayTransitionTime < GameConfig.DayFadeOutSeconds) return;
                DayCurtain = 1f;
                StartNextWorkDay();
                dayTransition = 1;
                dayTransitionTime = 0f;
                return;
            }
            DayCurtain = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(dayTransitionTime / GameConfig.DayFadeInSeconds));
            if (dayTransitionTime >= GameConfig.DayFadeInSeconds) EndDayTransition();
        }

        /// <summary>
        /// Behind the black curtain: the next work day's team huddle. The world is rebuilt on the same map, so every task
        /// starts over (a new truck and pallets, empty shelves, stray carts, no customers, enemies, events or mist); the
        /// store keeps its damage (the surplus already repaired it) and each crew member keeps their level, gear and items.
        /// </summary>
        void StartNextWorkDay()
        {
            float storeHealth = Store != null ? Store.health : GameConfig.StoreMaxHealth;
            List<CrewCarry> carry = new List<CrewCarry>();
            for (int i = 0; i < Crew.Count; i++)
            {
                CrewMember c = Crew[i];
                if (c == null) continue;
                CrewCarry k = new CrewCarry { slot = c.slot, level = c.level, xp = c.xp, weaponIndex = c.weaponIndex, baseSpeed = c.baseSpeed, maxHealth = c.health != null ? c.health.max : GameConfig.CrewBaseHealth, armor = c.armor };
                k.weapons.AddRange(c.weapons);
                k.items = (ProductDef[])c.items.Clone();
                k.itemVariants = (byte[])c.itemVariants.Clone();
                k.ammo = (int[])c.ammo.Clone();
                carry.Add(k);
            }

            RecordStaff(); // staff keep their order, level and gear into the next work day
            SaveCarts();   // and the u-boat carts keep what was stored on them
            WorkDay = Mathf.Min(GameConfig.WorkDayCount, WorkDay + 1);
            Mutator = Difficulty.Roll(WorkDay, Mutator); // today's twist, shown in the huddle
            Paused = false;
            Time.timeScale = 1f;
            DropDepartedPlayers();
            BuildWorld(WorldMapIndex); // State is still Victory: the lighting fades from closing to day (dawn)
            if (Store != null) Store.SetReplicatedHealth(Mathf.Clamp(storeHealth, 1f, GameConfig.StoreMaxHealth)); // LAN clients get it in the snapshot
            SpawnCrew(true);
            for (int i = 0; i < carry.Count; i++)
            {
                CrewMember c = CrewInSlot(carry[i].slot);
                if (c == null) continue;
                CrewCarry k = carry[i];
                c.level = k.level;
                c.xp = k.xp;
                c.baseSpeed = k.baseSpeed;
                if (c.health != null) c.health.Init(k.maxHealth); // rested: full health for the new day
                if (k.weapons.Count > 0) { c.weapons.Clear(); c.weapons.AddRange(k.weapons); }
                c.weaponIndex = Mathf.Clamp(k.weaponIndex, 0, Mathf.Max(0, c.weapons.Count - 1));
                c.armor = k.armor;
                for (int s = 0; s < c.items.Length && s < k.items.Length; s++) { c.items[s] = k.items[s]; c.itemVariants[s] = k.itemVariants[s]; }
                if (k.ammo != null) System.Array.Copy(k.ammo, c.ammo, Mathf.Min(k.ammo.Length, c.ammo.Length));
                c.RefreshEquipment(); // the weapon in hand and the armor stay visibly equipped (and the armor protects)
            }
            SpawnStaff(true);
            RestoreCarts();
            RefreshLocalSlots();
            State = GameState.Huddle;
            Post("Work day " + WorkDay + " of " + GameConfig.WorkDayCount + ". Team huddle! Every task starts over.");
        }

        /// <summary>The new day's lighting fades in from what was on screen (the closing look) to the huddle's day look:
        /// sun, sky and ambient here; the grade and street lights in <see cref="ApplyPostFxAndStreetLights"/>.</summary>
        void ApplyDawnLighting()
        {
            LightingLook from = lookNow;
            LightingLook saved = lookNow;
            State = GameState.Huddle; // the target look is the huddle's day look
            LightingLook target = TargetLook();
            State = GameState.Victory;
            lookFrom = from;
            lookTo = target;
            lookBlend = 0f;
            dawnBlend = true;
            SetLook(saved);
            // The new map's street lights start lit, as the old ones were at closing, then fade off with the dawn.
            if (Layout != null && Layout.mapDayNight != null) Layout.mapDayNight.SetNight(true, 0f);
        }

        void ApplyPostFxAndStreetLights(float seconds)
        {
            if (PostFx.Instance != null) PostFx.Instance.SetMood(DayPhase.Daytime, false, seconds);
            if (Layout != null && Layout.mapDayNight != null) Layout.mapDayNight.SetNight(false, seconds);
        }

        // ------------------------------------------------------------------ Lighting

        /// <summary>
        /// Lighting mood (Style Guide Agent items m and n, matched to the HUD mockup). Daytime is warm and slightly
        /// muted. At night the sun drops to faint blue moonlight and the ambient light goes nearly black, so the store's
        /// warm ceiling lights and the street lights' sodium pools are what you see by. Closing time adds a
        /// blood-red cast.
        /// </summary>
        void ApplyLighting(bool smooth = false)
        {
            if (snapNextLighting) { smooth = false; snapNextLighting = false; }
            LightingLook target = TargetLook();
            // A phase change during play fades from what is on screen now; everything else (menus, a new day) snaps.
            lookFrom = smooth && hasLook ? lookNow : target;
            lookTo = target;
            lookBlend = smooth && hasLook ? 0f : 1f;
            dawnBlend = false;
            hasLook = true;
            SetLook(lookBlend >= 1f ? target : lookFrom);
            // Post-processing mood (LEV-16): menus and the huddle read as day; play follows the phase and the mist.
            if (PostFx.Instance != null)
            {
                bool playing = State == GameState.Playing || State == GameState.Victory || State == GameState.Defeat;
                PostFx.Instance.SetMood(playing ? Phase : DayPhase.Daytime, playing && Director != null && Director.MistOn, smooth ? GameConfig.LightingBlendSeconds : PostFx.MoodBlendSeconds);
            }
            // On a generated map the street lights come on with the night (fading up with the dusk).
            if (Layout != null && Layout.mapDayNight != null)
                Layout.mapDayNight.SetNight(State == GameState.Playing && Phase != DayPhase.Daytime, smooth ? GameConfig.LightingBlendSeconds : 0f);
        }

        /// <summary>Sky colour, ambient light and the sun: what <see cref="ApplyLighting"/> sets and fades between.</summary>
        struct LightingLook
        {
            public Color bg, ambient, sunColor;
            public float sunIntensity;
            public Quaternion sunRotation;

            public static LightingLook Lerp(LightingLook a, LightingLook b, float t)
            {
                return new LightingLook
                {
                    bg = Color.Lerp(a.bg, b.bg, t),
                    ambient = Color.Lerp(a.ambient, b.ambient, t),
                    sunColor = Color.Lerp(a.sunColor, b.sunColor, t),
                    sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t),
                    sunRotation = Quaternion.Slerp(a.sunRotation, b.sunRotation, t),
                };
            }
        }

        LightingLook lookFrom, lookTo, lookNow;
        float lookBlend = 1f;
        bool hasLook, snapNextLighting;
        bool dawnBlend; // the current fade is a won day's closing -> next day's huddle (DawnBlendSeconds)

        /// <summary>0..1 through the current lighting fade (1 when settled).</summary>
        public float LightingBlend { get { return lookBlend; } }

        LightingLook TargetLook()
        {
            LightingLook k = new LightingLook { sunRotation = sun != null ? sun.transform.rotation : Quaternion.Euler(50f, -30f, 0f) };
            if (State == GameState.MainMenu || State == GameState.CharacterCreator || State == GameState.HowToPlay || State == GameState.Multiplayer || State == GameState.Options || State == GameState.Roster || WorldRoot == null)
            {
                k.bg = Art.Black;
                k.ambient = new Color(0.3f, 0.28f, 0.27f);
                k.sunIntensity = 0.6f; k.sunColor = new Color(0.8f, 0.6f, 0.5f);
            }
            else if (State != GameState.Playing || Phase == DayPhase.Daytime)
            {
                k.bg = new Color(0.36f, 0.32f, 0.28f);
                k.ambient = new Color(0.47f, 0.44f, 0.4f); // the day car lot read like night (evaluation D6)
                k.sunIntensity = 1.4f; k.sunColor = new Color(1f, 0.86f, 0.68f); k.sunRotation = Quaternion.Euler(50f, -30f, 0f);
            }
            else if (Phase == DayPhase.Nighttime)
            {
                k.bg = new Color(0.015f, 0.02f, 0.035f);
                k.ambient = new Color(0.075f, 0.085f, 0.115f);
                k.sunIntensity = 0.14f; k.sunColor = new Color(0.45f, 0.55f, 0.85f); k.sunRotation = Quaternion.Euler(38f, -60f, 0f);
            }
            else
            {
                k.bg = new Color(0.08f, 0.015f, 0.015f);
                k.ambient = new Color(0.12f, 0.06f, 0.06f);
                k.sunIntensity = 0.2f; k.sunColor = new Color(0.75f, 0.28f, 0.22f); k.sunRotation = Quaternion.Euler(30f, -70f, 0f);
            }
            return k;
        }

        void SetLook(LightingLook k)
        {
            lookNow = k;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = k.ambient;
            if (sun != null) { sun.intensity = k.sunIntensity; sun.color = k.sunColor; sun.transform.rotation = k.sunRotation; }
            if (CameraRig.Instance != null) CameraRig.Instance.SetBackground(k.bg);
        }

        /// <summary>Advances a day -> night -> closing lighting fade (game time, so it holds while paused).</summary>
        void UpdateLightingBlend()
        {
            if (lookBlend >= 1f) return;
            lookBlend = Mathf.Min(1f, lookBlend + Time.deltaTime / (dawnBlend ? GameConfig.DawnBlendSeconds : GameConfig.LightingBlendSeconds));
            if (lookBlend >= 1f) dawnBlend = false;
            SetLook(LightingLook.Lerp(lookFrom, lookTo, Mathf.SmoothStep(0f, 1f, lookBlend)));
        }

    }
}
