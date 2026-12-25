using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using ValleyRail.Core;
namespace ValleyRail
{
    public enum ToolMode
    {
        Browse, Track, Station, Trains, Bulldoze, LightRail
    }
    public sealed class GameBootstrap : MonoBehaviour
    {
        public GameSession Game
        {
            get; private set;
        }
        public WorldView World
        {
            get; private set;
        }
        public GameplayPresenter UI
        {
            get; private set;
        }
        public CameraController Camera
        {
            get; private set;
        }
        public ToolMode Mode
        {
            get; private set;
        }
        public SoundEffects Sfx
        {
            get; private set;
        }
        public AdService Ads
        {
            get; private set;
        }
        public ReminderService Reminders
        {
            get; private set;
        }
        public bool InMenu
        {
            get; private set;
        }
        public bool MenuOpen; public bool SoundEnabled { get; private set; } = true; public bool MusicEnabled { get; private set; } = true; public bool HintsEnabled { get; private set; } = true; public bool RemindersEnabled { get; private set; } = true;
        /// <summary>Current guided-step line for the HUD, or null when the guide is finished or hints are switched off.</summary>
        public string TutorialText => HintsEnabled && Game != null ? Tutorial.Text(Game.World) : null;
        string notice = "Build tracks between the mine and power plant through the southern bridge site.";
        /// <summary>Latest one-line message for the HUD toast. Every assignment bumps <see cref="NoticeVersion"/>, so a repeated message shows again.</summary>
        public string Notice
        {
            get => notice;
            set { notice = value; NoticeVersion++; NoticeSpot = null; }
        }
        /// <summary>The map cell the latest notice is about, when it names one (a boom, a tip): tapping the notice shows it.</summary>
        public Cell? NoticeSpot { get; private set; }
        /// <summary>A notice about a place on the map; tapping it while it shows takes the camera there.</summary>
        public void Point(string message, Cell at)
        {
            Notice = message + " Tap here to see it.";
            NoticeSpot = at;
        }
        public int NoticeVersion { get; private set; }
        readonly SimulationClock clock = new SimulationClock(); SaveService saves; Balance balance; Cell? anchor; Cell? lastEnd; BuildPlan preview; int bridgeChoice = -1; float autosave, hud; long savedTick = -1; int savedRevision = -1, shownCityRevision = -1; bool dirty;
        Action tickAction; AudioSource audioSource; AudioClip click; static GameBootstrap active;
        // Development builds log frame and simulation timing every 30 s so Tools/soak.sh can measure the release gates on a device.
        float perfWindow; int perfFrames, perfTicks, perfGcSeen; double simTotalMs, simMaxMs; readonly System.Diagnostics.Stopwatch simWatch = new System.Diagnostics.Stopwatch();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartGame()
        {
            if (Application.isBatchMode)
                return;
            // Android's first launch: nothing is built (and no ad consent or ad starts) until the terms are accepted.
            if (Application.platform == RuntimePlatform.Android && !AcceptGate.Accepted)
            {
                AcceptGate.Show(Create);
                return;
            }
            Create();
        }
        static void Create()
        {
            if (!FindFirstObjectByType<GameBootstrap>())
                new GameObject("Game Bootstrap").AddComponent<GameBootstrap>();
        }
        void Awake()
        {
            // The scene carries its own bootstrap: it steps aside until ACCEPT, then StartGame's gate creates a fresh one.
            if (Application.platform == RuntimePlatform.Android && !AcceptGate.Accepted)
            {
                Destroy(gameObject);
                return;
            }
            if (active && active != this)
            {
                Destroy(gameObject);
                return;
            }
            active = this;
            DontDestroyOnLoad(gameObject);
            Application.targetFrameRate = DesktopControls.IsDesktop ? DesktopControls.FrameRate : 30;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            // Android emulators give no multisampled screen surface, and with 2x MSAA the pipeline then draws a black screen.
            if (Application.platform == RuntimePlatform.Android && SystemInfo.deviceModel.Contains("sdk_gphone") &&
                UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset pipeline)
                pipeline.msaaSampleCount = 1;
            var config = Resources.Load<GameBalance>("GameBalance");
            balance = config ? config.values : new Balance();
            saves = new SaveService(Application.isBatchMode ? System.IO.Path.Combine(Application.temporaryCachePath, "ValleyRailTestSaves") : Application.persistentDataPath, new JsonSnapshotCodec(), balance);
            SoundEnabled = PlayerPrefs.GetInt("sound", 1) == 1;
            MusicEnabled = PlayerPrefs.GetInt("music", 1) == 1;
            HintsEnabled = PlayerPrefs.GetInt("hints", 1) == 1;
            RemindersEnabled = PlayerPrefs.GetInt("reminders", 1) == 1;
            audioSource = gameObject.AddComponent<AudioSource>();
            click = AudioClip.Create("Soft UI click", 1600, 1, 16000, false);
            float[] data = new float[1600];
            for (int i = 0; i < data.Length; i++)
                data[i] = Mathf.Sin(i * .18f) * Mathf.Exp(-i / 220f) * .07f;
            click.SetData(data, 0);
            gameObject.AddComponent<ThemeMusic>().app = this;
            Sfx = gameObject.AddComponent<SoundEffects>();
            Sfx.app = this;
            Ads = gameObject.AddComponent<AdService>();
            Ads.app = this;
            Reminders = gameObject.AddComponent<ReminderService>();
            Reminders.app = this;
            BuildSession(WorldState.New(balance));
            Title();
        }
        public void BuildSession(WorldState state)
        {
            foreach (Transform child in transform)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            Game = new GameSession(state, balance);
            tickAction = Game.Step;
            tipsShown.Clear();
            sessionIncome = state.totalIncome;
            sessionStep = state.tutorialStep;
            shownMilestone = -1;
            badgesShown = null;
            NoticeSpot = null;
            clock.Reset();
            anchor = lastEnd = null;
            bridgeChoice = -1;
            preview = null;
            Mode = ToolMode.Browse;
            autosave = 0;
            dirty = true;
            shownCityRevision = state.cityRevision;
            var world = new GameObject("World");
            world.transform.SetParent(transform);
            World = world.AddComponent<WorldView>();
            World.Initialize(Game);
            var rig = new GameObject("Isometric Camera");
            rig.transform.SetParent(transform);
            var camera = rig.AddComponent<Camera>();
            camera.orthographic = true;
            camera.backgroundColor = new Color(.62f, .75f, .74f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 420;
            camera.tag = "MainCamera";
            rig.AddComponent<AudioListener>();
            Camera = rig.AddComponent<CameraController>();
            Camera.view = camera;
            Camera.app = this;
            Camera.focus = new Vector3(state.cameraX, 0, state.cameraZ);
            Camera.zoom = state.zoom;
            Camera.SetTurn(state.cameraTurn);
            var light = new GameObject("Sun");
            light.transform.SetParent(transform);
            var sun = light.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.color = new Color(1, .94f, .82f);
            sun.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(50, -35, 0);
            RenderSettings.ambientLight = new Color(.62f, .7f, .74f);
            var events = new GameObject("Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
            // The UI is pointer-only. Keyboard navigation would make Space re-press the last clicked button and WASD / arrows
            // move a selection, clashing with the desktop pause and pan keys.
            events.GetComponent<EventSystem>().sendNavigationEvents = false;
            events.transform.SetParent(transform);
            var ui = new GameObject("UI");
            ui.transform.SetParent(transform);
            UI = ui.AddComponent<GameplayPresenter>();
            UI.Initialize(this);
            UI.UpdateHud();
        }
        void Update()
        {
            if (Game == null)
                return;
            if (!InMenu && !MenuOpen)
            {
                simWatch.Restart();
                int ticks = clock.Advance(Time.unscaledDeltaTime, Game.World.speed, tickAction);
                simWatch.Stop();
                while (Game.Cities.Notifications.Count > 0)
                {
                    var news = Game.Cities.Notifications.Dequeue();
                    Notice = CityNews(news, out var city);
                    if (city != null && (news.kind == Notification.LevelChanged || news.kind == Notification.CityFounded))
                        Sfx.World(SoundCue.TownLevelUp, city.center);
                    // Small Town and up are milestones worth a banner; the first village steps come too often for one.
                    if (city != null && news.kind == Notification.LevelChanged && news.value >= (int)CityLevel.SmallTown)
                        UI.Celebrate(city.name.ToUpperInvariant() + " GREW!", $"Now a {CityBalance.LevelNames[news.value]} · {city.population:N0} people");
                }
                // Towns change on their own; player actions refresh through Perform, simulation changes refresh here.
                if (Game.World.cityRevision != shownCityRevision)
                {
                    shownCityRevision = Game.World.cityRevision;
                    dirty = true;
                    World.Refresh();
                }
                // Development players log VR_PERF to logcat; the editor (and its test runner) stays quiet.
                if (Debug.isDebugBuild && !Application.isEditor)
                    RecordPerf(ticks);
                World.Animate(Time.unscaledDeltaTime, Game.World.speed == 0);
                autosave += Time.unscaledDeltaTime;
                if (autosave >= 60)
                {
                    autosave = 0;
                    if (dirty || Game.World.tick != savedTick || Game.World.revision != savedRevision)
                        Save(true);
                }
            }
            hud += Time.unscaledDeltaTime;
            if (hud >= .25f)
            {
                hud = 0;
                if (!InMenu)
                {
                    int before = Game.World.tutorialStep;
                    int reward = Tutorial.Advance(Game.World, out int met);
                    // The first delivery ends the guided steps: the railway is in business, which deserves its own moment.
                    if (before > 0 && before < Tutorial.FirstGoal && Game.World.tutorialStep >= Tutorial.FirstGoal)
                    {
                        Sfx.Reward(SoundCue.GoalComplete);
                        UI.Celebrate("FIRST DELIVERY!", "Your railway is in business");
                        // This banner is the "First delivery" achievement's; it is not shown twice.
                        if (badgesShown != null)
                            badgesShown[0] = true;
                    }
                    // A goal passed by after its patience (Tutorial.Patience): say so, so the new goal is not a surprise.
                    if (reward == 0 && before >= Tutorial.FirstGoal && before < Tutorial.EndlessGoal && Game.World.tutorialStep > before)
                        Notice = $"New goal: \"{Tutorial.Name(before)}\" waited an hour and has been passed by (no reward).";
                    if (reward > 0)
                    {
                        Notice = met > 1 ? $"{met} goals complete! +${reward:N0}" : $"Goal complete! +${reward:N0}";
                        Sfx.Reward(SoundCue.GoalComplete);
                        UI.Celebrate(met > 1 ? $"{met} GOALS COMPLETE!" : "GOAL COMPLETE!", $"+${reward:N0}");
                        // After the banner, so the player sees what they won before any ad; and none while a new player is still
                        // learning the game (through the light rail goal), when an interruption is most likely to lose them.
                        int step = Game.World.tutorialStep;
                        if (step == 0 || step > Tutorial.LightRailGoal)
                            Ads.Invoke(nameof(AdService.GoalBreak), 3.5f);
                        // The last fixed goal: a moment of its own, and word that the goals carry on.
                        if (before >= Tutorial.FirstGoal && before <= Tutorial.LastGoal && step >= Tutorial.EndlessGoal)
                            UI.Celebrate($"ALL {Tutorial.LastGoal - Tutorial.FirstGoal + 1} GOALS MET!", "New goals keep coming, sized to your railway");
                    }
                    WarnLowMoney();
                    // Tests (batch mode) set their own money: the bonus would change it under them.
                    // One celebration a tick, so a goal's banner is never written over by the bonus or a boom.
                    if (!MenuOpen && !Application.isBatchMode && reward == 0 && !Milestone() && !Badge() && DailyBonus(DateTime.Today) == 0)
                    {
                        // Paused (a just-loaded game, say), nothing new starts and the welcome notice stays up.
                        if (!Boom() && Game.World.speed > 0)
                            Advise();
                    }
                }
                UI.UpdateHud();
            }
        }
        /// <summary>
        /// Once a calendar day, after the guided steps: cash that grows with each day in a row (up to day 7) and with the
        /// company's income, so coming back pays. It lives in PlayerPrefs because it belongs to the player, not to one save.
        /// A clock set back pays nothing until the saved day comes round again. Returns the cash paid.
        /// </summary>
        public int DailyBonus(DateTime today)
        {
            int step = Game.World.tutorialStep;
            if (Game.World.demo || (step > 0 && step < Tutorial.FirstGoal))
                return 0;
            int day = BonusDay(today), last = PlayerPrefs.GetInt("bonusDay", int.MinValue);
            if (day <= last)
                return 0;
            int streak = day == last + 1 ? Math.Min(PlayerPrefs.GetInt("bonusStreak", 0) + 1, 7) : 1;
            int amount = BonusAmount(streak);
            PlayerPrefs.SetInt("bonusDay", day);
            PlayerPrefs.SetInt("bonusStreak", streak);
            PlayerPrefs.SetInt("bestStreak", Math.Max(streak, PlayerPrefs.GetInt("bestStreak", 0)));
            PlayerPrefs.Save();
            EconomyService.Credit(Game.World, amount, false);
            dirty = true;
            Notice = streak < 7 ? $"Daily bonus, day {streak} in a row: +${amount:N0}. Come back tomorrow for a bigger one!" : $"Daily bonus, 7+ days in a row: +${amount:N0}. Come back tomorrow to keep it!";
            Sfx.Reward(SoundCue.CoinsBig);
            UI.Celebrate($"DAILY BONUS · DAY {streak}", $"+${amount:N0}");
            Reminders.Invoke(nameof(ReminderService.AskAfterBonus), 4);
            return amount;
        }
        /// <summary>
        /// Starts a boom (Booms) once the quiet spell has passed, after the guided first steps: a banner names the place and the
        /// HUD counts it down. Game ticks time it, so it keeps pace with 2x and 4x and stops while paused. Returns whether one began.
        /// </summary>
        bool Boom()
        {
            var w = Game.World;
            // An event at a place that is gone (an edited or migrated save) is dropped rather than shown nameless.
            if (w.requestProducer != 0 && Game.Cargo.Producer(w.requestProducer) == null)
                w.requestProducer = 0;
            if (w.boomProducer != 0 && Game.Cargo.Producer(w.boomProducer) == null)
                w.boomProducer = 0;
            string asked = w.requestProducer != 0 ? Game.Cargo.Producer(w.requestProducer)?.name : null;
            int units = w.requestUnits, done = w.requestDone, settled = Booms.Settle(w);
            if (settled != 0)
            {
                dirty = true;
                if (settled > 0)
                {
                    Notice = $"Request met: {asked} got its {units:N0} units. +${settled:N0}";
                    Sfx.Reward(SoundCue.GoalComplete);
                    UI.Celebrate("REQUEST MET!", $"+${settled:N0}");
                }
                else
                    Notice = $"{asked}'s request ran out of time ({done:N0} of {units:N0}). Another will come.";
                return true;
            }
            int step = w.tutorialStep;
            if ((step > 0 && step < Tutorial.FirstGoal) || w.speed == 0 || !Booms.Due(w))
                return false;
            // Booms and requests take turns at random, so the next event is a surprise.
            if (UnityEngine.Random.value < .5f)
            {
                EconomyService.Recent(w, out int income, out _);
                int reward = (int)Math.Min((Math.Max(8000L, 3L * income) + 999) / 1000 * 1000, 20000000);
                var asking = Booms.Request(w, Game.Balance, UnityEngine.Random.Range(0, int.MaxValue), reward);
                if (asking == null)
                    return false;
                dirty = true;
                string cargo = IndustryCatalog.CargoName((Cargo)w.requestCargo).ToLowerInvariant();
                Point($"Request: {asking.name} wants {w.requestUnits:N0} {cargo} within {Booms.RequestTicks / 1200} minutes, for ${reward:N0}. More wagons help.", asking.cell);
                Sfx.Reward(SoundCue.TownLevelUp);
                UI.Celebrate($"{asking.name.ToUpperInvariant()} ASKS FOR {w.requestUnits:N0} {cargo.ToUpperInvariant()}", $"In {Booms.RequestTicks / 1200} minutes · +${reward:N0}");
                return true;
            }
            var place = Booms.Start(w, UnityEngine.Random.Range(0, int.MaxValue));
            if (place == null)
                return false;
            dirty = true;
            Point($"Boom in {place.name}! Deliveries there pay double for {Booms.Ticks / 1200} minutes.", place.cell);
            Sfx.Reward(SoundCue.TownLevelUp);
            UI.Celebrate($"BOOM IN {place.name.ToUpperInvariant()}!", $"Deliveries there pay ×{Booms.Multiplier} for {Booms.Ticks / 1200} minutes");
            return true;
        }
        /// <summary>Lifetime earnings worth a banner: 1, 2.5 and 5 of each power of ten from $100,000.</summary>
        public static long EarningsMilestone(long earned)
        {
            long best = 0;
            for (long scale = 100000; scale <= earned && scale > 0; scale *= 10)
                foreach (long step in new[] { scale, scale * 5 / 2, scale * 5 })
                    if (step <= earned)
                        best = step;
            return best;
        }
        bool[] badgesShown;
        /// <summary>Celebrates the next achievement (Badges) earned this session; a loaded game starts from what it has. Returns whether it did.</summary>
        /// <summary>The longest daily-bonus streak so far: an achievement once earned stays earned after a missed day.</summary>
        public static int BestStreak => PlayerPrefs.GetInt("bestStreak", 0);
        bool Badge()
        {
            int streak = BestStreak;
            bool first = badgesShown == null;
            if (first)
                badgesShown = new bool[Badges.Names.Length];
            for (int i = 0; i < Badges.Names.Length; i++)
            {
                if (badgesShown[i] || !Badges.Earned(Game.World, i, streak))
                    continue;
                badgesShown[i] = true;
                if (first)
                    continue;
                Notice = $"Achievement: {Badges.Names[i]}! Tap the money panel to see them all.";
                Sfx.Reward(SoundCue.GoalComplete);
                UI.Celebrate("ACHIEVEMENT!", Badges.Names[i]);
                return true;
            }
            return false;
        }
        long shownMilestone;
        /// <summary>Celebrates the railway's lifetime earnings passing a milestone; a loaded game starts from where it stands. Returns whether it did.</summary>
        bool Milestone()
        {
            long reached = EarningsMilestone(Game.World.totalIncome);
            if (reached <= shownMilestone)
                return false;
            bool first = shownMilestone < 0;
            shownMilestone = reached;
            if (first)
                return false;
            Notice = $"Your railway has earned ${reached:N0} in all. Keep it growing!";
            Sfx.Reward(SoundCue.CoinsBig);
            UI.Celebrate($"${reached:N0} EARNED!", "Your railway's lifetime earnings");
            return true;
        }
        readonly System.Collections.Generic.HashSet<int> tipsShown = new System.Collections.Generic.HashSet<int>();
        float sinceAdvice;
        /// <summary>
        /// Every two minutes of play, with hints on and the guided first steps done, the advisor may name the most useful
        /// thing to do next (Advisor). It waits while another notice is fresh, so it never talks over one.
        /// </summary>
        void Advise()
        {
            sinceAdvice += .25f;
            int step = Game.World.tutorialStep;
            if (sinceAdvice < 120 || !HintsEnabled || (step > 0 && step < Tutorial.FirstGoal) || Time.unscaledTime - UI.NoticeShownAt < 20)
                return;
            sinceAdvice = 0;
            string tip = Advisor.Tip(Game.World, Game.Balance, tipsShown, out var place);
            if (tip != null)
                Point("Tip: " + tip, place.cell);
        }
        static int BonusDay(DateTime today) => (int)(today.Date - new DateTime(2026, 1, 1)).TotalDays;
        /// <summary>The bonus for a day <paramref name="streak"/> days in a row: $5,000 or two minutes of income, whichever is more, times the streak.</summary>
        public int BonusAmount(int streak)
        {
            EconomyService.Recent(Game.World, out int income, out _);
            return (int)Math.Min((streak * Math.Max(5000L, 2L * income) + 999) / 1000 * 1000, 10000000);
        }
        /// <summary>The day in a row today's bonus would count as, or 0 when it is already paid today.</summary>
        public static int BonusWaiting(DateTime today)
        {
            int day = BonusDay(today), last = PlayerPrefs.GetInt("bonusDay", int.MinValue);
            return day <= last ? 0 : day == last + 1 ? Math.Min(PlayerPrefs.GetInt("bonusStreak", 0) + 1, 7) : 1;
        }
        /// <summary>The streak counted today (0 when today's bonus is not paid yet) and what tomorrow's would pay at today's income.</summary>
        public int BonusStreak(out int tomorrow)
        {
            int streak = PlayerPrefs.GetInt("bonusDay", int.MinValue) == BonusDay(DateTime.Today) ? PlayerPrefs.GetInt("bonusStreak", 0) : 0;
            tomorrow = BonusAmount(Math.Min(streak + 1, 7));
            return streak;
        }
        /// <summary>True while money is below <see cref="LowMoney"/>; trains stop when it reaches $0.</summary>
        public bool MoneyLow { get; private set; }
        /// <summary>Warn with room for about three minutes of running costs, and never below $1,000.</summary>
        public int LowMoney
        {
            get
            {
                EconomyService.Recent(Game.World, out _, out int expense);
                return System.Math.Max(1000, expense * 3);
            }
        }
        void WarnLowMoney()
        {
            bool low = Game.World.trains.Count > 0 && Game.World.money < LowMoney;
            if (low && !MoneyLow)
            {
                Notice = $"Money is low (${Game.World.money:N0}). Trains stop at $0: let them deliver, or sell a train.";
                Sfx.Ui(SoundCue.Error);
            }
            MoneyLow = low;
        }
        /// <summary>The rewarded ad's prize: the same three minutes of running costs that <see cref="LowMoney"/> warns about.</summary>
        public void WatchAdForCash()
        {
            int amount = LowMoney;
            Ads.ShowRewarded(() => Perform(() =>
            {
                Game.World.money += amount;
                return Result.Good($"Thanks for watching! +${amount:N0}");
            }));
        }
        void RecordPerf(int ticks)
        {
            double ms = simWatch.Elapsed.TotalMilliseconds;
            simTotalMs += ms;
            if (ms > simMaxMs)
                simMaxMs = ms;
            perfTicks += ticks;
            perfFrames++;
            perfWindow += Time.unscaledDeltaTime;
            if (perfWindow < 30)
                return;
            int gc = GC.CollectionCount(0);
            Debug.Log($"VR_PERF fps={perfFrames / perfWindow:F1} simAvgMs={simTotalMs / perfFrames:F2} simMaxMs={simMaxMs:F2} ticks={perfTicks} speed={Game.World.speed} trains={Game.World.trains.Count} managedMB={GC.GetTotalMemory(false) / 1048576f:F1} gcInWindow={gc - perfGcSeen} totalMB={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576f:F0}");
            perfGcSeen = gc;
            perfWindow = 0;
            perfFrames = perfTicks = 0;
            simTotalMs = simMaxMs = 0;
        }
        /// <summary>"Settlers founded Ashford, a new village north-east of Oakridge." North is +z, east is +x.</summary>
        string FoundingNews(CityState town, int nearestId)
        {
            var near = Game.World.cities.Find(c => c.id == nearestId);
            if (near == null)
                return $"Settlers founded {town.name}, a new village.";
            int dx = town.center.x - near.center.x, dz = town.center.z - near.center.z;
            string ns = 2 * Math.Abs(dz) >= Math.Abs(dx) ? (dz > 0 ? "north" : "south") : "";
            string ew = 2 * Math.Abs(dx) >= Math.Abs(dz) ? (dx > 0 ? "east" : "west") : "";
            return $"Settlers founded {town.name}, a new village {ns}{(ns.Length > 0 && ew.Length > 0 ? "-" : "")}{ew} of {near.name}.";
        }
        string CityNews(Notification n, out CityState city)
        {
            foreach (var c in Game.World.cities)
                if (c.id == n.cityId)
                {
                    city = c;
                    return n.kind == Notification.LevelChanged ? $"{c.name} has become a {CityBalance.LevelNames[n.value]} ({c.population:N0} people)."
                        : n.kind == Notification.CivicBuilt && BuildingCatalog.Valid(n.value) ? $"{c.name} opened a new {BuildingCatalog.Get(n.value).name.ToLowerInvariant()}."
                        : n.kind == Notification.BeachRoad ? $"{c.name} is building a road to the beach."
                        : n.kind == Notification.BeachOpened ? $"{c.name} Beach is open: cars park by the sea and people stroll on the sand."
                        : n.kind == Notification.CityFounded ? FoundingNews(c, n.value)
                        : n.kind == Notification.ServiceOpened ? $"{Roadside.KindName(Game.Cities.RoadBetween(c.producerId, n.value)?.serviceKind ?? 0)} with a tyre shop and a garage opened on the {c.name} – {Game.World.producers.Find(p => p.id == n.value)?.name} highway."
                        : n.kind == Notification.CampOpened ? $"A {Campsites.KindName(n.value)} opened in the country outside {c.name}."
                        : n.kind == Notification.SkiRoad ? $"{c.name} is building a road to {Game.World.producers.Find(p => p.id == n.value)?.name}."
                        : n.kind == Notification.SkiOpened ? $"The road from {c.name} to {Game.World.producers.Find(p => p.id == n.value)?.name} is open: skiers drive up and park by the gondola."
                        : c.name + " is growing.";
                }
            city = null;
            return Notice;
        }
        public Result Perform(Func<Result> action)
        {
            var result = action();
            Notice = result.message;
            if (result.ok)
            {
                dirty = true;
                World.Refresh();
            }
            else
                Sfx.Ui(SoundCue.Error);
            UI.UpdateHud();
            return result;
        }
        long sessionIncome;
        int sessionStep;
        /// <summary>
        /// The pause menu's line: what this sitting has earned and how many goals it met, and what tomorrow's bonus pays, so
        /// a player about to leave sees what they did and a reason to come back.
        /// </summary>
        public string SessionSummary()
        {
            var w = Game.World;
            int goals = sessionStep >= Tutorial.FirstGoal ? Math.Max(0, w.tutorialStep - sessionStep) : Math.Max(0, w.tutorialStep - Tutorial.FirstGoal);
            string done = $"This session: +${Math.Max(0, w.totalIncome - sessionIncome):N0} earned" + (goals > 0 ? $", {goals} goal{(goals == 1 ? "" : "s")} met." : ".");
            if (w.demo)
                return done;
            int streak = BonusStreak(out int tomorrow);
            return streak > 0 ? done + $" Tomorrow's bonus: +${tomorrow:N0}." : done;
        }
        /// <summary>Set when a save loads (paused): the arrow points at ► until the game runs again.</summary>
        public bool ResumeHint;
        /// <summary>Set by NEW GAME on the title screen: the HUD opens the AUTO ROUTE window once it is on screen.</summary>
        public bool OfferAutoRoute;
        public void NewGame(bool demo)
        {
            BuildSession(WorldState.New(balance));
            InMenu = false;
            MenuOpen = false;
            Game.World.speed = 1;
            if (demo)
                Demo();
            Notice = demo ? "Three working lines. Select a station to inspect its train." : "Drag to explore. Tap towns, stations or a train.";
            if (!Application.isBatchMode)
                SceneManager.LoadScene("Game");
        }
        public void Title()
        {
            if (!InMenu && Game != null && Game.World.tracks.Count > 0)
                Save(true);
            InMenu = true;
            Game.World.speed = 0;
            UI.ShowMenu(true);
            if (!Application.isBatchMode)
                SceneManager.LoadScene("MainMenu");
        }
        public void ChooseTool(ToolMode mode)
        {
            if (MenuOpen)
                return;
            // Trams feed on train passengers, so light rail opens once the first train has delivered.
            if (mode == ToolMode.LightRail && Game.World.delivered == 0)
            {
                Notice = "LIGHT RAIL opens after your first delivery. Tap AUTO ROUTE to start a railway.";
                Sfx.Ui(SoundCue.Error);
                return;
            }
            Mode = mode;
            CancelPreview();
            World.SetBuildGrid(mode == ToolMode.Track || mode == ToolMode.Station);
            Notice = mode == ToolMode.Track ? "Drag a line, or tap its start and end. Green previews are ready to confirm." : mode == ToolMode.Station ? "Tap open ground or straight track within 3 cells of an industry or town. Choose size and platforms, then build." : mode == ToolMode.Bulldoze ? "Tap track or a station to remove it (50% refund), a town building to demolish it ($500 per level) or a tree to clear it ($50)." : "Drag to explore. Tap towns, stations or a train.";
            if (mode == ToolMode.Trains)
                UI.TrainList();
            if (mode == ToolMode.LightRail)
            {
                Notice = "Pick a stadium, beach or ski resort: the AI lays a tram line from a railway station.";
                UI.LightRailList();
            }
        }
        public void BeginTrack(Cell c)
        {
            if (MenuOpen)
                return;
            if (!anchor.HasValue)
            {
                anchor = c;
                Notice = "Track start: (" + c + "). Choose its end.";
            }
            else
                ExtendTrack(c);
        }
        public void ExtendTrack(Cell c)
        {
            if (MenuOpen || !anchor.HasValue || c.Equals(anchor.Value) || (lastEnd.HasValue && c.Equals(lastEnd.Value)))
                return;
            lastEnd = c;
            preview = Game.Build.Preview(anchor.Value, c, bridgeChoice);
            if (preview.path.Count == 0)
                preview.path.AddRange(new[] { anchor.Value, c });
            World.Preview(preview);
            UI.Preview(preview);
        }
        /// <summary>Tries the next bridge style on the line being laid; the preview, its bridge and its price follow.</summary>
        public void CycleBridge()
        {
            if (MenuOpen || preview == null || !anchor.HasValue || !lastEnd.HasValue || BridgeCatalog.RowOf(preview) == 0)
                return;
            bridgeChoice = (BridgeCatalog.StyleOf(Game.World, preview) + 1) % BridgeCatalog.Count;
            var end = lastEnd.Value;
            lastEnd = null;
            ExtendTrack(end);
        }
        /// <summary>Rebuilds the crossing on a bridge row in another style (free on an empty site) and shows its panel again.</summary>
        public void RestyleBridge(int row, int style)
        {
            if (MenuOpen)
                return;
            Perform(() => Game.Build.RestyleBridge(row, style));
            UI.Bridge(row);
        }
        public void ConfirmBuild()
        {
            if (preview == null || !preview.valid)
                return;
            var result = Perform(() => Game.Build.CommitBuild(preview));
            if (result.ok)
                CancelPreview();
        }
        public void CancelPreview()
        {
            anchor = lastEnd = null;
            bridgeChoice = -1;
            preview = null;
            if (World)
                World.Preview(null);
            if (UI)
                UI.HideContext();
        }
        /// <summary>A tap on the map. The bulldozer takes the building or tree under the finger, which on the tilted view stands in front of the ground cell the ray reaches.</summary>
        public void Tap(Cell ground, Ray ray)
        {
            ProducerState industry = null;
            if (Mode == ToolMode.Bulldoze && Game != null)
                ground = StructurePick.First(Game, ray.origin.x, ray.origin.y, ray.origin.z, ray.direction.x, ray.direction.y, ray.direction.z, ground);
            else if (Game != null)
                industry = IndustryGuide.Hit(Game.World, ray.origin.x, ray.origin.y, ray.origin.z, ray.direction.x, ray.direction.y, ray.direction.z);
            Select(ground, industry);
        }
        /// <param name="industry">The industry whose buildings the finger is on (IndustryGuide.Hit); it wins over a nearby station or town.</param>
        public void Select(Cell c, ProducerState industry = null)
        {
            if (MenuOpen)
                return;
            Notice = MapDefinition.SurfaceNames[MapDefinition.Surface(c)] + " · Map cell " + c + (MapDefinition.Raised(c) ? " · Route tracks around the hills." : "");
            if (Mode == ToolMode.Station)
            {
                UI.StationChoices(c);
                return;
            }
            if (Mode == ToolMode.LightRail)
            {
                UI.LightRailAt(c);
                return;
            }
            if (Mode == ToolMode.Bulldoze)
            {
                Perform(() => Game.Build.Bulldoze(c));
                return;
            }
            foreach (var t in Game.World.trains)
            {
                var p = RailGeometry.TrainPosition(Game, t, 0, out _);
                if (new Cell(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z)).Distance(c) <= 1)
                {
                    // A tapped train answers with its whistle.
                    Sfx.World(SoundCue.TrainDepart, c);
                    UI.Train(t);
                    return;
                }
            }
            // A tram, or light rail track and stops, before the station whose forecourt the transfer stop stands on.
            var tramLine = industry == null ? World.LightRailTramNear(c) ?? TramLines.LineAt(Game.World, c) : null;
            if (tramLine != null)
            {
                UI.TramLine(tramLine);
                return;
            }
            foreach (var s in Game.World.stations)
                if ((industry == null && s.cell.Distance(c) <= 2) || StationLayout.PlatformAt(s, c) >= 0 || StationLayout.OnStrip(s, c))
                {
                    UI.Station(s);
                    return;
                }
            if (industry != null)
            {
                UI.Producer(industry);
                return;
            }
            int bridgeRow = BridgeCatalog.SiteNear(c);
            if (bridgeRow != 0)
            {
                UI.Bridge(bridgeRow);
                return;
            }
            var service = ServiceSales.At(Game.World, c);
            if (service != null)
            {
                UI.ServiceArea(service);
                return;
            }
            var camp = Campsites.At(Game.World, c);
            if (camp != null)
            {
                UI.Campsite(camp);
                return;
            }
            var city = Game.Cities.CityAt(c);
            if (city != null)
            {
                UI.Producer(Game.Cargo.Producer(city.producerId));
                return;
            }
            foreach (var p in Game.World.producers)
                if (p.cell.Distance(c) <= 3)
                {
                    UI.Producer(p);
                    return;
                }
            // The tilted view's ray can reach the ground just past a low building: a near miss still opens it.
            service = ServiceSales.At(Game.World, c, 1);
            if (service != null)
            {
                UI.ServiceArea(service);
                return;
            }
            camp = Campsites.At(Game.World, c, 1);
            if (camp != null)
            {
                UI.Campsite(camp);
                return;
            }
            UI.HideContext();
        }
        public void SetSpeed(int speed)
        {
            if (!MenuOpen)
            {
                Game.World.speed = speed;
                dirty = true;
                UI.UpdateHud();
            }
        }
        public void Save(bool auto)
        {
            try
            {
                Game.World.cameraX = Camera.focus.x;
                Game.World.cameraZ = Camera.focus.z;
                Game.World.zoom = Camera.zoom;
                Game.World.cameraTurn = Camera.Turn;
                saves.Save(Game.World, auto);
                savedTick = Game.World.tick;
                savedRevision = Game.World.revision;
                dirty = false;
                // Autosave is silent; a toast every minute would only cover the map.
                if (!auto)
                    Notice = "Game saved.";
            }
            catch (Exception e) { Notice = "Save failed: " + e.Message; Debug.LogWarning(Notice); }
            UI.UpdateHud();
        }
        public bool HasSave(bool auto) => saves.Exists(auto);
        public void Load(bool auto, bool backup = false)
        {
            if (!saves.Exists(auto, backup))
            {
                UI.ShowMenu(InMenu, backup ? "No previous backup exists for this slot." : auto ? "No autosave yet. Start a new game." : "No manual save yet. Use Save Game first.");
                return;
            }
            try
            {
                var state = saves.Load(auto, backup);
                int saved = state.speed;
                state.speed = 0;
                BuildSession(state);
                // ► resumes at the speed the game was saved at (4x only while it needs no ad).
                UI.ResumeSpeed(saved == 4 && Ads.FastLocked ? 2 : saved);
                InMenu = false;
                UI.CloseMenu();
                if (!Application.isBatchMode)
                    SceneManager.LoadScene("Game");
                Notice = "Welcome back! Your railway is paused: tap ► to carry on.";
                ResumeHint = true;
            }
            catch (Exception e) { UI.Recovery(auto, e.Message); }
        }
        public void ToggleSound()
        {
            SoundEnabled = !SoundEnabled;
            PlayerPrefs.SetInt("sound", SoundEnabled ? 1 : 0);
            PlayerPrefs.Save();
        }
        public void ToggleMusic()
        {
            MusicEnabled = !MusicEnabled;
            PlayerPrefs.SetInt("music", MusicEnabled ? 1 : 0);
            PlayerPrefs.Save();
        }
        /// <summary>Reminders off just stops new ones: nothing is scheduled while the app is open. On asks Android for permission.</summary>
        public void ToggleReminders()
        {
            RemindersEnabled = !RemindersEnabled;
            PlayerPrefs.SetInt("reminders", RemindersEnabled ? 1 : 0);
            PlayerPrefs.Save();
            Reminders.Ask(true);
        }
        public void ToggleHints()
        {
            HintsEnabled = !HintsEnabled;
            PlayerPrefs.SetInt("hints", HintsEnabled ? 1 : 0);
            PlayerPrefs.Save();
            UI.UpdateHud();
        }
        /// <summary>Button click: like every sound but delivery income, it needs the camera zoomed in (menus always click).</summary>
        public void ClickSound()
        {
            float gain = Sfx.UiGain;
            if (SoundEnabled && gain > 0)
                audioSource.PlayOneShot(click, gain);
        }
        /// <summary>Escape / Android Back: leave the recovery screen, close the pause menu, cancel a preview, close the build tray,
        /// leave a build tool, or open the menu.</summary>
        public void Back()
        {
            if (UI.RecoveryOpen || UI.SettingsOpen)
                UI.ShowMenu(InMenu);
            else if (InMenu)
            {
                // Android convention: Back on the title screen leaves the app. Nothing is lost; the title already autosaved.
                if (Application.platform == RuntimePlatform.Android)
                    Application.Quit();
            }
            else if (MenuOpen)
                UI.CloseMenu();
            else if (preview != null)
                CancelPreview();
            else if (!UI.CloseTray())
            {
                if (Mode == ToolMode.Track || Mode == ToolMode.Station || Mode == ToolMode.Bulldoze || Mode == ToolMode.LightRail)
                    ChooseTool(ToolMode.Browse);
                else
                    UI.ShowMenu(false);
            }
        }
        void OnApplicationPause(bool paused)
        {
            if (paused && Game != null && !InMenu)
            {
                Game.World.speed = 0;
                Save(true);
                clock.Reset();
            }
        }
        void OnApplicationQuit()
        {
            if (Game != null && !InMenu)
                Save(true);
        }
        void OnDestroy()
        {
            if (active == this)
                active = null;
            if (click)
                Destroy(click);
        }
        public void Demo()
        {
            // Optional showcase uses the same validation and purchase commands as normal play.
            Game.World.money = 100000;
            Game.World.tutorialStep = 0;
            Game.World.demo = true;
            DemoLine(new Cell(8, 15), new Cell(50, 15), new Cell(10, 15), new Cell(48, 15), 1, 2, 0, Cargo.Coal);
            var goods = new System.Collections.Generic.List<Cell>();
            for (int z = 31; z <= 40; z++)
                goods.Add(new Cell(12, z));
            for (int x = 13; x <= 18; x++)
                goods.Add(new Cell(x, 40));
            Require(Game.Build.CommitBuild(Game.Build.ValidateBuild(goods)));
            int a = Require(Game.Stations.Place(new Cell(12, 32), 3)), b = Require(Game.Stations.Place(new Cell(16, 40), 4));
            int train = Require(Game.Trains.Buy(a, 1, Cargo.Goods));
            Require(Game.Trains.AssignRoute(train, a, b));
            DemoLine(new Cell(14, 46), new Cell(50, 46), new Cell(16, 46), new Cell(48, 46), 4, 5, 2, Cargo.Passengers);
            World.Refresh();
            Camera.focus = new Vector3(31, 0, 29);
            Camera.zoom = 29;
            Game.World.speed = 1;
            // The showcase is set up, not built by the player: its construction events stay silent.
            Game.Events.Clear();
        }
        void DemoLine(Cell start, Cell end, Cell first, Cell second, int p1, int p2, int model, Cargo cargo)
        {
            Require(Game.Build.CommitBuild(Game.Build.Preview(start, end)));
            int a = Require(Game.Stations.Place(first, p1)), b = Require(Game.Stations.Place(second, p2));
            int train = Require(Game.Trains.Buy(a, model, cargo));
            Require(Game.Trains.AssignRoute(train, a, b));
        }
        static int Require(Result r)
        {
            if (!r.ok)
                throw new InvalidOperationException(r.message);
            return r.id;
        }
    }
}
