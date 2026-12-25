using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
namespace ValleyRail.Tests
{
    /// <summary>The play HUD keeps the map clear: five corner controls, a build tray on demand and short-lived notices.</summary>
    public class HudTests
    {
        static GameBootstrap App()
        {
            var app = Object.FindAnyObjectByType<GameBootstrap>();
            return app ? app : new GameObject("Test Bootstrap").AddComponent<GameBootstrap>();
        }
        static Transform Safe(GameBootstrap app) => app.UI.transform.Find("Safe area");
        static bool Visible(GameBootstrap app, string path)
        {
            var target = Safe(app).Find(path);
            return target && target.gameObject.activeInHierarchy;
        }
        static void Press(GameBootstrap app, string path)
        {
            var target = Safe(app).Find(path);
            Assert.That(target, Is.Not.Null, path + " exists");
            Assert.That(target.gameObject.activeInHierarchy, Is.True, path + " is visible before it is pressed");
            target.GetComponent<Button>().onClick.Invoke();
        }
        [UnityTest]
        public IEnumerator CompactHudShowsOnlyEightControls()
        {
            var app = App();
            yield return null;
            app.NewGame(false);
            yield return null;
            var names = new List<string>();
            foreach (var button in Safe(app).GetComponentsInChildren<Button>(false))
                if (!button.transform.IsChildOf(Safe(app).Find("Context")) && !button.transform.IsChildOf(Safe(app).Find("Menu")))
                    names.Add(button.name);
            names.Sort();
            Assert.That(names, Is.EqualTo(new[] { "AUTO ROUTE", "BUILD", "HUD", "MENU", "PAUSE", "ROTATE", "SPEED", "STATIONS", "TRAINS" }), "the money panel (HUD) opens COMPANY");
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator BuildTrayOpensChoosesToolAndCollapses()
        {
            var app = App();
            yield return null;
            app.NewGame(false);
            yield return null;
            Press(app, "Tools/BUILD");
            yield return null;
            Assert.That(Visible(app, "Tools/TRACK") && Visible(app, "Tools/STATION") && Visible(app, "Tools/BULLDOZE") && Visible(app, "Tools/LIGHT RAIL"), Is.True, "tray shows the build tools");
            Assert.That(Visible(app, "Tools/TRAINS") || Visible(app, "Tools/STATIONS"), Is.False, "tray replaces the idle buttons");
            Press(app, "Tools/TRACK");
            yield return null;
            Assert.That(app.Mode, Is.EqualTo(ToolMode.Track));
            Assert.That(Visible(app, "Tools/TRACK"), Is.False, "tray collapses after a tool is chosen");
            Assert.That(Visible(app, "Tools/ACTIVE TOOL") && Visible(app, "Tools/DONE"), Is.True, "active tool chip and exit are shown");
            Press(app, "Tools/DONE");
            yield return null;
            Assert.That(app.Mode, Is.EqualTo(ToolMode.Browse));
            Assert.That(Visible(app, "Tools/STATIONS") && Visible(app, "Tools/TRAINS") && Visible(app, "Tools/BUILD"), Is.True);
            Assert.That(Visible(app, "Tools/DONE"), Is.False);
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator PauseAndSpeedButtonsControlSimulation()
        {
            var app = App();
            yield return null;
            app.NewGame(false);
            yield return null;
            Assert.That(app.Game.World.speed, Is.EqualTo(1));
            Press(app, "Controls/PAUSE");
            Assert.That(app.Game.World.speed, Is.Zero);
            Press(app, "Controls/PAUSE");
            Assert.That(app.Game.World.speed, Is.EqualTo(1), "resume restores the previous speed");
            Press(app, "Controls/SPEED");
            Assert.That(app.Game.World.speed, Is.EqualTo(2));
            Press(app, "Controls/SPEED");
            Assert.That(app.Game.World.speed, Is.EqualTo(4));
            Press(app, "Controls/SPEED");
            Assert.That(app.Game.World.speed, Is.EqualTo(1));
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator FourTimesSpeedNeedsAnAdWhileOneIsLoaded()
        {
            var app = App();
            yield return null;
            app.NewGame(false);
            yield return null;
            app.Ads.fakeRewarded = true;
            try
            {
                Press(app, "Controls/SPEED");
                Assert.That(app.Game.World.speed, Is.EqualTo(2));
                Press(app, "Controls/SPEED");
                Assert.That(app.Game.World.speed, Is.EqualTo(2), "a locked 4x offers the ad instead of switching");
                Assert.That(Visible(app, "Context"), Is.True, "the offer states the prize before any ad plays");
                Press(app, "Controls/SPEED");
                Assert.That(app.Game.World.speed, Is.EqualTo(1), "a second press skips 4x");
                Assert.That(Visible(app, "Context"), Is.False);
                Press(app, "Controls/SPEED");
                Press(app, "Controls/SPEED");
                yield return null; // the first offer's buttons are destroyed at the end of the frame
                Press(app, "Context/Scrollable details/UNLOCK 4X");
                Assert.That(app.Game.World.speed, Is.EqualTo(4), "watching the ad switches to 4x");
                Press(app, "Controls/SPEED");
                Press(app, "Controls/SPEED");
                Press(app, "Controls/SPEED");
                Assert.That(app.Game.World.speed, Is.EqualTo(4), "4x stays unlocked for the session");
            }
            finally
            {
                // The bootstrap is shared between tests.
                app.Ads.fakeRewarded = app.Ads.FastUnlocked = false;
            }
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator ToolsHideWhileDetailsPanelIsOpen()
        {
            var app = App();
            yield return null;
            app.NewGame(true);
            app.SetSpeed(0);
            yield return null;
            app.UI.Station(app.Game.World.stations[0]);
            yield return null;
            Assert.That(Visible(app, "Tools"), Is.False, "the details panel covers the bottom-right corner");
            Press(app, "Context/Scrollable details/CLOSE");
            yield return null;
            Assert.That(Visible(app, "Tools"), Is.True);
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator NoticeToastFadesAfterDelay()
        {
            var app = App();
            yield return null;
            app.NewGame(true);
            // Paused: no ticks, so no town news can replace the notice under test.
            app.SetSpeed(0);
            app.Notice = "Toast test";
            yield return null;
            Assert.That(Visible(app, "Guidance"), Is.True);
            Assert.That(Safe(app).Find("Guidance").GetComponentInChildren<TMPro.TMP_Text>().text, Does.Contain("Toast test"));
            yield return new WaitForSecondsRealtime(GameplayPresenter.NoticeSeconds + .8f);
            Assert.That(Visible(app, "Guidance"), Is.False, "the notice disappears on its own");
            Assert.That(GameplayPresenter.NoticeLife("Toast test"), Is.EqualTo(GameplayPresenter.NoticeSeconds), "a short notice keeps the usual time");
            Assert.That(GameplayPresenter.NoticeLife(new string('x', 144)), Is.EqualTo(8f).Within(.01f), "a long tip stays long enough to read");
            Assert.That(GameplayPresenter.NoticeLife(new string('x', 1000)), Is.EqualTo(10f), "but never more than ten seconds");
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator RotateButtonTurnsViewAndLabelsAndIsSaved()
        {
            var app = App();
            yield return null;
            app.NewGame(false);
            app.SetSpeed(0);
            yield return null;
            Assert.That(app.Camera.Turn, Is.Zero);
            Press(app, "View/ROTATE");
            Assert.That(app.Camera.Turn, Is.EqualTo(1));
            yield return new WaitForSecondsRealtime(.6f);
            Assert.That(app.Camera.view.transform.eulerAngles.y, Is.EqualTo(135).Within(.5f), "camera finished a quarter turn");
            var label = app.World.GetComponentInChildren<TMPro.TextMeshPro>();
            Assert.That(label.transform.eulerAngles.y, Is.EqualTo(135).Within(.5f), "world labels keep facing the camera");
            Press(app, "View/ROTATE");
            app.Save(false);
            app.Load(false);
            yield return null;
            Assert.That(app.Camera.Turn, Is.EqualTo(2), "the view direction is saved");
            Assert.That(app.Camera.view.transform.eulerAngles.y, Is.EqualTo(225).Within(.5f), "a loaded game starts facing the saved direction");
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator TitleScreenHidesPlayHud()
        {
            var app = App();
            yield return null;
            app.NewGame(false);
            yield return null;
            app.Title();
            yield return null;
            Assert.That(Visible(app, "HUD") || Visible(app, "Controls") || Visible(app, "Tools") || Visible(app, "View") || Visible(app, "Guidance"), Is.False);
            Assert.That(Visible(app, "Menu"), Is.True);
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator TutorialArrowPointsAtTheStepsButton()
        {
            var app = App();
            yield return null;
            app.NewGame(false);
            if (!app.HintsEnabled)
                app.ToggleHints();
            yield return null;
            yield return null;
            var arrow = Safe(app).Find("Tutorial Arrow");
            var route = Safe(app).Find("Tools/AUTO ROUTE").GetComponent<RectTransform>();
            Assert.That(arrow.gameObject.activeSelf, Is.True, "step 1 points at AUTO ROUTE");
            Assert.That(arrow.position.x, Is.EqualTo(route.TransformPoint(route.rect.center).x).Within(1f), $"arrow {arrow.position} route {route.position} {route.rect} parent {arrow.parent.name} scale {arrow.lossyScale} {route.lossyScale}");
            app.UI.AutoRouteFrom();
            yield return null;
            Assert.That(arrow.gameObject.activeSelf, Is.True, "inside AUTO ROUTE it points at the suggested line");
            RectTransform suggested = null;
            foreach (var b in Safe(app).Find("Context").GetComponentsInChildren<Button>())
                if (b.name.StartsWith("SUGGESTED"))
                    suggested = (RectTransform)b.transform;
            var corners = new Vector3[4];
            suggested.GetWorldCorners(corners);
            Assert.That(arrow.position.x, Is.LessThan(corners[0].x), "in a window the arrow waits beside the button, off its text");
            Assert.That(arrow.position.y, Is.InRange(corners[0].y, corners[1].y), "level with the button");
            app.UI.HideContext();
            app.Game.World.tutorialStep = 5;
            yield return null;
            var speed = Safe(app).Find("Controls/SPEED").GetComponent<RectTransform>();
            Assert.That(arrow.position.y, Is.LessThan(speed.position.y), "a top-row button gets the arrow underneath");
            app.ToggleHints();
            yield return null;
            Assert.That(arrow.gameObject.activeSelf, Is.False, "hints off hides the arrow");
            app.ToggleHints();
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator GoalCompleteCelebratesWithBannerAndConfetti()
        {
            var app = App();
            yield return null;
            app.NewGame(false);
            yield return null;
            int fanfares = app.Sfx.Played(SoundCue.GoalComplete);
            app.Camera.zoom = CameraController.MaxZoom;
            app.Game.World.tutorialStep = ValleyRail.Core.Tutorial.FirstGoal;
            app.Game.World.delivered = ValleyRail.Core.Tutorial.DeliveryGoal;
            yield return new WaitForSecondsRealtime(.4f);
            if (app.SoundEnabled)
                Assert.That(app.Sfx.Played(SoundCue.GoalComplete), Is.EqualTo(fanfares + 1), "the fanfare plays even zoomed all the way out");
            Assert.That(app.UI.LastCelebration, Does.StartWith("GOAL COMPLETE! +$"), "a met goal is celebrated");
            Assert.That(Visible(app, "Celebration"), Is.True, "the banner shows");
            int pieces = 0;
            foreach (Transform child in Safe(app))
                if (child.name == "Confetti" && child.gameObject.activeSelf)
                    pieces++;
            Assert.That(pieces, Is.GreaterThan(20), "confetti bursts");
            Assert.That(Safe(app).Find("Celebration").GetComponent<CanvasGroup>().blocksRaycasts, Is.False, "the banner never takes a tap");
            app.UI.Celebrate("SECOND", "+$1");
            Assert.That(app.UI.LastCelebration, Is.EqualTo("SECOND +$1"));
            var title = Safe(app).Find("Celebration").GetComponentInChildren<TMPro.TMP_Text>();
            Assert.That(title.text, Does.StartWith("GOAL COMPLETE"), "a second celebration waits while the first is up");
            yield return new WaitForSecondsRealtime(3.2f);
            Assert.That(Visible(app, "Celebration") && title.text == "SECOND", Is.True, "then takes its turn");
            yield return new WaitForSecondsRealtime(3.5f);
            Assert.That(Visible(app, "Celebration"), Is.False, "the banner goes by itself");
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator DeliveryShowsRisingIncomeFigure()
        {
            var app = App();
            yield return null;
            app.NewGame(false);
            yield return null;
            var focus = app.Camera.focus;
            app.UI.IncomePopup(new ValleyRail.Core.Cell(Mathf.RoundToInt(focus.x), Mathf.RoundToInt(focus.z)), 1234);
            yield return null;
            var figure = FindFigure(app, "+$1,234");
            Assert.That(figure, Is.Not.Null, "the delivery shows its pay on the map");
            float y = figure.GetComponent<RectTransform>().anchoredPosition.y;
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(figure.GetComponent<RectTransform>().anchoredPosition.y, Is.GreaterThan(y), "the figure rises");
            yield return new WaitForSecondsRealtime(1.6f);
            Assert.That(figure.gameObject.activeSelf, Is.False, "and goes");
            app.UI.IncomePopup(new ValleyRail.Core.Cell(-500, -500), 99);
            yield return null;
            Assert.That(FindFigure(app, "+$99"), Is.Null, "a delivery off screen shows nothing");
            LogAssert.NoUnexpectedReceived();
        }
        static Transform FindFigure(GameBootstrap app, string text)
        {
            foreach (Transform child in Safe(app).Find("Effects"))
                if (child.gameObject.activeSelf && child.GetComponent<TMPro.TMP_Text>().text == text)
                    return child;
            return null;
        }
        [UnityTest]
        public IEnumerator DailyBonusGrowsWithEachDayInARow()
        {
            var app = App();
            yield return null;
            app.NewGame(false);
            yield return null;
            int savedDay = PlayerPrefs.GetInt("bonusDay", int.MinValue), savedStreak = PlayerPrefs.GetInt("bonusStreak", 0), savedBest = PlayerPrefs.GetInt("bestStreak", 0);
            PlayerPrefs.DeleteKey("bestStreak");
            PlayerPrefs.DeleteKey("bonusDay");
            var day = new System.DateTime(2027, 3, 1);
            Assert.That(app.DailyBonus(day), Is.Zero, "no bonus during the guided first steps");
            app.Game.World.tutorialStep = ValleyRail.Core.Tutorial.FirstGoal;
            int money = app.Game.World.money;
            Assert.That(app.DailyBonus(day), Is.EqualTo(5000), "day 1");
            Assert.That(app.Game.World.money, Is.EqualTo(money + 5000));
            Assert.That(app.UI.LastCelebration, Is.EqualTo("DAILY BONUS · DAY 1 +$5,000"));
            Assert.That(app.DailyBonus(day.AddHours(5)), Is.Zero, "once a day");
            Assert.That(GameBootstrap.BonusWaiting(day), Is.Zero, "nothing waits once today's bonus is paid");
            Assert.That(GameBootstrap.BonusWaiting(day.AddDays(1)), Is.EqualTo(2), "tomorrow, day 2 waits");
            Assert.That(GameBootstrap.BonusWaiting(day.AddDays(3)), Is.EqualTo(1), "after a missed day, day 1 waits");
            Assert.That(app.DailyBonus(day.AddDays(1)), Is.EqualTo(10000), "day 2 in a row pays double");
            Assert.That(app.DailyBonus(day.AddDays(-3)), Is.Zero, "a clock set back pays nothing");
            Assert.That(app.DailyBonus(day.AddDays(3)), Is.EqualTo(5000), "a missed day starts again");
            for (int i = 4; i < 12; i++)
                app.DailyBonus(day.AddDays(i));
            Assert.That(PlayerPrefs.GetInt("bonusStreak"), Is.EqualTo(7), "the streak tops out at a week");
            app.DailyBonus(day.AddDays(14));
            Assert.That(PlayerPrefs.GetInt("bonusStreak"), Is.EqualTo(1), "a missed day starts the streak again");
            Assert.That(GameBootstrap.BestStreak, Is.EqualTo(7), "but the best streak (and its achievement) stays");
            PlayerPrefs.SetInt("bonusDay", savedDay);
            PlayerPrefs.SetInt("bonusStreak", savedStreak);
            PlayerPrefs.SetInt("bestStreak", savedBest);
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator BonusRemindersToggleIsRememberedAndAndroidOnly()
        {
            var app = App();
            yield return null;
            bool was = app.RemindersEnabled;
            app.ToggleReminders();
            Assert.That(app.RemindersEnabled, Is.EqualTo(!was));
            Assert.That(PlayerPrefs.GetInt("reminders", 1) == 1, Is.EqualTo(!was), "the choice is saved like SOUND and MUSIC");
            app.UI.ShowSettings();
            yield return null;
            bool shown = false;
            foreach (var b in Safe(app).GetComponentsInChildren<Button>())
                shown |= b.name.StartsWith("BONUS REMINDERS");
            Assert.That(shown, Is.EqualTo(ReminderService.Supported), "the toggle only shows where notifications exist (Android)");
            app.ToggleReminders();
            Assert.That(app.RemindersEnabled, Is.EqualTo(was));
            app.UI.ShowMenu(app.InMenu);
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator MoneyPanelOpensTheCompanyOverview()
        {
            var app = App();
            yield return null;
            app.NewGame(false);
            yield return null;
            Press(app, "HUD");
            yield return null;
            Assert.That(Visible(app, "Context"), Is.True, "tapping the money opens a window");
            var text = Safe(app).Find("Context").GetComponentsInChildren<TMPro.TMP_Text>();
            Assert.That(System.Array.Exists(text, t => t.text == "COMPANY"), Is.True, "titled COMPANY");
            Assert.That(System.Array.Exists(text, t => t.text.Contains("in the bank") && t.text.Contains("Towns:") && t.text.Contains("Daily bonus") && t.text.Contains("ACHIEVEMENTS 0/" + ValleyRail.Core.Badges.Names.Length)), Is.True, "with the money, the towns, the daily bonus and the achievements");
            app.Game.World.money += 12345;
            app.UI.UpdateHud();
            Assert.That(System.Array.Exists(Safe(app).Find("Context").GetComponentsInChildren<TMPro.TMP_Text>(), t => t.text.StartsWith("$" + app.Game.World.money.ToString("N0"))), Is.True, "and stays live");
            app.UI.HideContext();
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator ANoticeAboutAPlaceTakesTheCameraThere()
        {
            var app = App();
            yield return null;
            app.NewGame(false);
            yield return null;
            var toast = Safe(app).Find("Guidance");
            var box = toast.GetComponent<Image>();
            yield return null;
            Assert.That(box.raycastTarget, Is.False, "an ordinary notice lets taps through to the map");
            var place = app.Game.World.producers.Find(p => p.name == "Sunvale");
            app.Point("Boom in Sunvale!", place.cell);
            yield return null;
            Assert.That(app.Notice, Does.EndWith("Tap here to see it."));
            Assert.That(box.raycastTarget, Is.True, "a notice about a place takes a tap");
            toast.GetComponent<TapTarget>().OnPointerClick(null);
            Assert.That(app.Camera.focus.x, Is.EqualTo(place.cell.x).Within(.01f));
            Assert.That(app.Camera.focus.z, Is.EqualTo(place.cell.z).Within(.01f), "the camera goes to the place");
            app.Notice = "Something else.";
            yield return null;
            Assert.That(box.raycastTarget, Is.False, "the next notice clears the place");
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator ALoadedGamePointsAtResumeUntilItRuns()
        {
            var app = App();
            yield return null;
            app.NewGame(false);
            if (!app.HintsEnabled)
                app.ToggleHints();
            app.Game.World.tutorialStep = ValleyRail.Core.Tutorial.FirstGoal + 6;
            app.SetSpeed(0);
            app.ResumeHint = true;
            // Two frames: the new HUD's first frame comes before its canvas has laid out.
            yield return null;
            yield return null;
            var arrow = Safe(app).Find("Tutorial Arrow");
            var pause = Safe(app).Find("Controls/PAUSE").GetComponent<RectTransform>();
            Assert.That(arrow.gameObject.activeSelf, Is.True, "a paused, just-loaded game points at the play button");
            Assert.That(arrow.position.x, Is.EqualTo(pause.TransformPoint(pause.rect.center).x).Within(1f), "the arrow is on ►");
            app.SetSpeed(1);
            yield return null;
            yield return null;
            Assert.That(app.ResumeHint, Is.False, "running the game ends the hint");
            Assert.That(arrow.gameObject.activeSelf, Is.False);
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator TheFirstDeliveryIsCelebrated()
        {
            var app = App();
            yield return null;
            app.NewGame(false);
            yield return null;
            app.Game.World.tutorialStep = ValleyRail.Core.Tutorial.GuidedSteps;
            app.Game.World.delivered = 1;
            yield return new WaitForSecondsRealtime(.4f);
            Assert.That(app.Game.World.tutorialStep, Is.EqualTo(ValleyRail.Core.Tutorial.FirstGoal));
            Assert.That(app.UI.LastCelebration, Does.StartWith("FIRST DELIVERY!"), "the railway's first pay gets its own banner");
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator HowToPlayOpensFromTheMenuAndBackReturns()
        {
            var app = App();
            yield return null;
            app.NewGame(false);
            yield return null;
            app.UI.ShowMenu(false);
            yield return null;
            Assert.That(System.Array.Exists(Safe(app).Find("Menu").GetComponentsInChildren<TMPro.TMP_Text>(), t => t.text.StartsWith("This session: +$")), Is.True, "the pause menu sums up the session");
            var help = System.Array.Find(Safe(app).Find("Menu").GetComponentsInChildren<Button>(), b => b.name == "HOW TO PLAY");
            Assert.That(help, Is.Not.Null, "the menu offers HOW TO PLAY");
            help.onClick.Invoke();
            yield return null;
            var text = Safe(app).Find("Menu").GetComponentsInChildren<TMPro.TMP_Text>();
            Assert.That(System.Array.Exists(text, t => t.text.Contains("AUTO ROUTE builds a whole railway")), Is.True, "it explains the game");
            app.Back();
            yield return null;
            Assert.That(System.Array.Exists(Safe(app).Find("Menu").GetComponentsInChildren<Button>(), b => b.name == "RESUME"), Is.True, "Back returns to the menu");
            app.UI.CloseMenu();
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator ABoomIsMarkedOverItsStation()
        {
            var app = App();
            yield return null;
            app.NewGame(false);
            yield return null;
            var game = app.Game;
            Assert.That(game.Build.CommitBuild(game.Build.Preview(new ValleyRail.Core.Cell(8, 15), new ValleyRail.Core.Cell(50, 15))).ok);
            int a = game.Stations.Place(new ValleyRail.Core.Cell(10, 15), 1).id, b = game.Stations.Place(new ValleyRail.Core.Cell(48, 15), 2).id;
            int train = game.Trains.Buy(a, 0, ValleyRail.Core.Cargo.Coal).id;
            Assert.That(game.Trains.AssignRoute(train, a, b).ok);
            app.World.Refresh();
            Assert.That(ValleyRail.Core.Booms.Start(game.World, 0), Is.Not.Null);
            app.Camera.focus = new Vector3(48, 0, 15);
            app.Camera.zoom = 14;
            yield return null;
            yield return null;
            var marker = Safe(app).Find("Effects/Event marker");
            Assert.That(marker.gameObject.activeSelf, Is.True, "the boom's station carries a marker");
            Assert.That(marker.GetComponent<TMPro.TMP_Text>().text, Does.StartWith("×2 BOOM 3:00").Or.StartWith("×2 BOOM 2:5"));
            var station = game.World.stations.Find(st => st.id == b);
            var spot = app.Camera.view.WorldToScreenPoint(new Vector3(station.cell.x, ValleyRail.Core.MapDefinition.Height(station.cell.x, station.cell.z) + 2.5f, station.cell.z));
            Assert.That(marker.position.x, Is.EqualTo(spot.x).Within(2f), "over the station, not elsewhere on screen");
            Assert.That(marker.position.y, Is.EqualTo(spot.y).Within(12f));
            game.World.boomUntil = game.World.tick;
            yield return null;
            Assert.That(marker.gameObject.activeSelf, Is.False, "and loses it when the boom ends");
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator MeetingTheLastFixedGoalIsCelebratedAndGoalsCarryOn()
        {
            var app = App();
            yield return null;
            app.NewGame(false);
            yield return null;
            app.Game.World.tutorialStep = ValleyRail.Core.Tutorial.LastGoal;
            app.Game.World.cities[0].fund = 1000;
            yield return new WaitForSecondsRealtime(.4f);
            Assert.That(app.Game.World.tutorialStep, Is.EqualTo(ValleyRail.Core.Tutorial.EndlessGoal));
            Assert.That(app.UI.LastCelebration, Does.StartWith("ALL 11 GOALS MET!"), "the last fixed goal gets its own banner after the goal's");
            Assert.That(app.TutorialText, Does.StartWith("GOAL 12 · $"), "and the next goal is already up");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
