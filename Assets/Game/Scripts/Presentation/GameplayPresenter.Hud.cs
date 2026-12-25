using UnityEngine;
using TMPro;
using ValleyRail.Core;
namespace ValleyRail
{
    /// <summary>
    /// The play HUD keeps to the corners so the map stays visible: money top-left, pause/speed/menu top-right and
    /// a bottom-right build button whose tray opens only on demand. Notices are toasts that fade, and the whole HUD
    /// dims while a finger moves the map.
    /// </summary>
    public sealed partial class GameplayPresenter
    {
        public const float NoticeSeconds = 4f;
        /// <summary>How long a notice stays: <see cref="NoticeSeconds"/> for a short one, longer for a tip or an event, at about 18 letters a second, up to 10 s.</summary>
        public static float NoticeLife(string notice) => Mathf.Clamp((notice?.Length ?? 0) / 18f, NoticeSeconds, 10);
        float noticeLife = NoticeSeconds;
        const float NoticeFade = .5f, GestureAlpha = .12f, FadeRate = 6f;
        const float Margin = 20, Gap = 10, MoneyWidth = 440, TopRow = 104, IconSize = 96, ToolHeight = 110, MinToastWidth = 480;
        static readonly string[] trayNames = { "TRACK", "STATION", "BULLDOZE", "LIGHT RAIL" };
        RectTransform goalTrack, goalFill;
        RectTransform watchAd, hud, controls, tools, view, guidance, pauseButton, speedButton, stationsButton, trainsButton, buildButton, autoRouteButton, activeTool, doneButton, closeTray;
        readonly RectTransform[] trayButtons = new RectTransform[4];
        TMP_Text money, stats, hint;
        CanvasGroup[] fadeGroups;
        CanvasGroup guidanceGroup;
        bool trayOpen, shownLive, shownDetails, fastOffer;
        int runSpeed = 1, shownNotice = -1, toolsLayout = -1;
        float noticeShownAt = float.NegativeInfinity, hudAlpha = 1, toastWidth;
        string shownTutorial;
        byte shownLineAlpha = 255;

        void BuildHud()
        {
            hud = Panel("HUD", safe, new Color(navy.r, navy.g, navy.b, .85f));
            Place(hud, 0, 1, 0, 1, Margin, -Margin - TopRow, Margin + MoneyWidth, -Margin);
            money = Text(hud, "$0", new Vector2(18, -8), new Vector2(MoneyWidth - 36, 43), 30, cream);
            stats = Text(hud, "", new Vector2(18, -60), new Vector2(MoneyWidth - 36, 30), 18, muted);
            // Under the money panel while money is low and a rewarded ad is loaded (see RefreshHud).
            watchAd = Named(Button(hud, "WATCH AD FOR CASH", app.WatchAdForCash, new Vector2(0, -TopRow - Gap), new Vector2(MoneyWidth, 96), true), "WATCH AD");
            watchAd.gameObject.SetActive(false);

            controls = Panel("Controls", safe, Color.clear);
            controls.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
            Place(controls, 1, 1, 1, 1, -Margin - 3 * IconSize - 2 * Gap, -Margin - IconSize, -Margin, -Margin);
            pauseButton = IconButton(controls, "PAUSE", "II", TogglePause, 0);
            speedButton = IconButton(controls, "SPEED", "1x", CycleSpeed, 1);
            IconButton(controls, "MENU", "≡", () => ShowMenu(false), 2);

            tools = Panel("Tools", safe, Color.clear);
            tools.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
            Place(tools, 0, 0, 1, 0, Margin, Margin, -Margin, Margin + ToolHeight);
            autoRouteButton = Button(tools, "AUTO ROUTE", AutoRouteFrom, Vector2.zero, new Vector2(230, ToolHeight), true);
            stationsButton = Button(tools, "STATIONS", StationList, Vector2.zero, new Vector2(200, ToolHeight));
            trainsButton = Button(tools, "TRAINS", () => app.ChooseTool(ToolMode.Trains), Vector2.zero, new Vector2(170, ToolHeight));
            buildButton = Button(tools, "BUILD", () => trayOpen = true, Vector2.zero, new Vector2(200, ToolHeight), true);
            for (int i = 0; i < trayButtons.Length; i++)
            {
                var mode = TrayMode(i);
                trayButtons[i] = Button(tools, trayNames[i], () => { trayOpen = false; app.ChooseTool(mode); }, Vector2.zero, new Vector2(180, ToolHeight));
            }
            closeTray = Named(Button(tools, "×", () => trayOpen = false, Vector2.zero, new Vector2(ToolHeight, ToolHeight)), "CLOSE TRAY");
            Label(closeTray).fontSize = 40;
            activeTool = Named(Button(tools, "● TRACK", () => trayOpen = true, Vector2.zero, new Vector2(220, ToolHeight), true), "ACTIVE TOOL");
            doneButton = Named(Button(tools, "× DONE", () => app.ChooseTool(ToolMode.Browse), Vector2.zero, new Vector2(160, ToolHeight)), "DONE");
            BuildTrackRepairButton();

            // Bottom-left: turn the map a quarter turn. The UI font has no rotate arrow, so the icon is drawn.
            view = Panel("View", safe, Color.clear);
            view.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
            Place(view, 0, 0, 0, 0, Margin, Margin, Margin + ToolHeight, Margin + ToolHeight);
            var rotate = Named(Button(view, "", () => app.Camera.RotateView(), Vector2.zero, new Vector2(ToolHeight, ToolHeight)), "ROTATE");
            var icon = new GameObject("Icon", typeof(RectTransform), typeof(UnityEngine.UI.RawImage));
            icon.transform.SetParent(rotate, false);
            Place(icon.GetComponent<RectTransform>(), 0, 0, 1, 1, 18, 18, -18, -18);
            var picture = icon.GetComponent<UnityEngine.UI.RawImage>();
            picture.texture = RotateIcon();
            picture.color = cream;
            picture.raycastTarget = false;

            // Toast: never a touch target, so a notice can't swallow a tap meant for the map.
            guidance = Panel("Guidance", safe, new Color(navy.r, navy.g, navy.b, .88f));
            // Taps only while a notice names a place (RefreshGuidance); otherwise they reach the map below.
            guidance.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
            guidance.gameObject.AddComponent<TapTarget>().tapped = ShowNoticeSpot;
            guidance.anchorMin = guidance.anchorMax = guidance.pivot = new Vector2(.5f, 1);
            hint = Text(guidance, "", new Vector2(18, -10), new Vector2(400, 30), 20, cream);
            // A thin bar along the bottom of a goal: the dim track and the share done.
            goalTrack = Panel("Goal track", guidance, new Color(1, 1, 1, .14f));
            goalFill = Panel("Goal progress", guidance, mint);
            foreach (var bar in new[] { goalTrack, goalFill })
            {
                bar.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
                bar.anchorMin = bar.anchorMax = bar.pivot = Vector2.zero;
                bar.anchoredPosition = new Vector2(18, 5);
            }
            guidance.gameObject.SetActive(false);
        }
        /// <summary>Called once the details panel exists, so it dims with the rest of the HUD.</summary>
        void BuildFade()
        {
            fadeGroups = new[] { Group(hud), Group(controls), Group(tools), Group(view), Group(context) };
            guidanceGroup = Group(guidance);
            BuildPointer();
            BuildEffects();
            BuildCompanyButton();
            RefreshTools();
        }
        static CanvasGroup Group(RectTransform r) => r.gameObject.AddComponent<CanvasGroup>();
        static RectTransform Named(RectTransform r, string name)
        {
            r.name = name;
            return r;
        }
        static TMP_Text Label(RectTransform button) => button.GetComponentInChildren<TMP_Text>();
        static ToolMode TrayMode(int index) => index == 0 ? ToolMode.Track : index == 1 ? ToolMode.Station : index == 2 ? ToolMode.Bulldoze : ToolMode.LightRail;
        static int TrayIndex(ToolMode mode) => mode == ToolMode.Track ? 0 : mode == ToolMode.Station ? 1 : mode == ToolMode.Bulldoze ? 2 : mode == ToolMode.LightRail ? 3 : -1;
        RectTransform IconButton(RectTransform parent, string name, string icon, System.Action action, int slot)
        {
            var b = Named(Button(parent, icon, action, new Vector2(slot * (IconSize + Gap), 0), new Vector2(IconSize, IconSize)), name);
            Label(b).fontSize = 34;
            return b;
        }

        void LateUpdate()
        {
            SafeArea();
            if (!hint)
                return;
            bool playing = !app.InMenu && !app.MenuOpen;
            bool gesturing = playing && app.Camera && app.Camera.Gesturing;
            if (gesturing)
                trayOpen = false;
            hudAlpha = Mathf.MoveTowards(hudAlpha, gesturing ? GestureAlpha : 1, Time.unscaledDeltaTime * FadeRate);
            foreach (var group in fadeGroups)
                group.alpha = hudAlpha;
            // A new game opens on AUTO ROUTE, so the first railway takes two taps instead of the track tools.
            if (playing && app.OfferAutoRoute && hud.gameObject.activeSelf)
            {
                app.OfferAutoRoute = false;
                AutoRouteFrom();
            }
            // CLOSE rides along as a long window scrolls, so it stays in the corner and on top of the list.
            if (contextClose && context.gameObject.activeSelf)
            {
                float scrolled = Mathf.Max(0, contextBody.anchoredPosition.y);
                contextClose.anchoredPosition = new Vector2(contextClose.anchoredPosition.x, -16 - scrolled);
                if (contextClose.GetSiblingIndex() != contextBody.childCount - 1)
                {
                    contextShade.SetAsLastSibling();
                    contextClose.SetAsLastSibling();
                }
                contextShade.anchoredPosition = new Vector2(0, -scrolled);
                if (contextShade.gameObject.activeSelf != scrolled > 1)
                    contextShade.gameObject.SetActive(scrolled > 1);
            }
            RefreshTools();
            RefreshGuidance(playing);
            RefreshPointer(playing);
            RefreshEffects(playing);
        }
        void RefreshHud()
        {
            var w = app.Game.World;
            money.text = "$" + w.money.ToString("N0");
            money.color = app.MoneyLow ? warning : cream;
            bool offerAd = app.MoneyLow && app.Ads.RewardedReady;
            if (watchAd.gameObject.activeSelf != offerAd)
                watchAd.gameObject.SetActive(offerAd);
            if (offerAd)
                Label(watchAd).text = $"WATCH AD · +${app.LowMoney:N0}";
            EconomyService.Recent(w, out int income, out int expense);
            // While a boom lasts, its place and the time left take the train count's spot.
            string tail = Booms.Active(w) ? $"<color=#{ColorUtility.ToHtmlStringRGB(gold)}>×{Booms.Multiplier} {app.Game.Cargo.Producer(w.boomProducer)?.name} {Clock(w.boomUntil - w.tick)}</color>"
                : Booms.RequestActive(w) ? $"<color=#{ColorUtility.ToHtmlStringRGB(gold)}>{app.Game.Cargo.Producer(w.requestProducer)?.name} {w.requestDone}/{w.requestUnits} {Clock(w.requestUntil - w.tick)}</color>"
                : $"{w.trains.Count} train{(w.trains.Count == 1 ? "" : "s")}";
            stats.text = $"+${income:N0}  -${expense:N0}/min  ·  {tail}";
            if (w.speed > 0)
                runSpeed = w.speed;
            bool paused = w.speed == 0;
            Label(pauseButton).text = paused ? "►" : "II";
            Highlight(pauseButton, paused);
            Label(speedButton).text = runSpeed + "x";
            RefreshStationRows();
        }
        /// <summary>Game ticks as m:ss of game time.</summary>
        static string Clock(long ticks) => $"{ticks / 1200}:{ticks % 1200 / 20:00}";
        /// <summary>The speed ► and the speed button resume at: a loaded game's own.</summary>
        public void ResumeSpeed(int speed)
        {
            if (speed > 0)
                runSpeed = speed;
        }
        static int NextSpeed(int speed) => speed == 1 ? 2 : speed == 2 ? 4 : 1;
        public void TogglePause()
        {
            int speed = app.Game.World.speed;
            if (speed > 0)
                runSpeed = speed;
            app.SetSpeed(speed == 0 ? runSpeed : 0);
        }
        void CycleSpeed()
        {
            int speed = app.Game.World.speed;
            int next = NextSpeed(speed == 0 ? runSpeed : speed);
            bool offerOpen = fastOffer && context.gameObject.activeSelf;
            if (next == 4 && app.Ads.FastLocked)
            {
                // Locked: the first press offers the ad, a second press skips 4x and goes back to 1x.
                if (!offerOpen)
                {
                    FastOffer();
                    return;
                }
                next = 1;
            }
            if (offerOpen)
                HideContext();
            runSpeed = next;
            app.SetSpeed(runSpeed);
        }
        /// <summary>Opt-in rewarded ad for 4x, with the prize stated before anything plays (AdMob rewarded-ad policy).</summary>
        void FastOffer()
        {
            Context("4x SPEED", "Watch a short ad to unlock 4x speed until you close the game.\nOr tap the speed button again to go back to 1x.");
            fastOffer = true;
            Named(Button(contextBody, "WATCH AD · UNLOCK 4x", WatchFastAd, new Vector2(22, -210), new Vector2(345, 58), true), "UNLOCK 4X");
            Named(Button(contextBody, "NOT NOW", HideContext, new Vector2(22, -280), new Vector2(345, 54)), "NOT NOW");
        }
        void WatchFastAd()
        {
            HideContext();
            void Grant()
            {
                app.Ads.FastUnlocked = true;
                runSpeed = 4;
                app.SetSpeed(4);
            }
            // The ad can expire between the offer and the tap: then 4x is free rather than a dead button.
            if (app.Ads.RewardedReady)
                app.Ads.ShowRewarded(Grant);
            else
                Grant();
        }
        /// <summary>Closes the build tray if it is open; returns whether it was.</summary>
        public bool CloseTray()
        {
            bool wasOpen = trayOpen;
            trayOpen = false;
            return wasOpen;
        }
        void ShowPlayHud(bool visible)
        {
            trayOpen = false;
            hud.gameObject.SetActive(visible);
            controls.gameObject.SetActive(visible);
            view.gameObject.SetActive(visible);
            RefreshTools();
        }
        static Texture2D rotateIcon;
        /// <summary>A white clockwise arrow (↻) on transparent pixels, drawn once and tinted by the RawImage.</summary>
        static Texture2D RotateIcon()
        {
            if (rotateIcon)
                return rotateIcon;
            const int size = 96;
            const float radius = 30, halfWidth = 5.5f;
            var centre = new Vector2(size / 2f, size / 2f - 4);
            // Arrowhead at the top of the ring, pointing right (clockwise) into the gap between 30° and 90°.
            Vector2 tip = centre + new Vector2(17, radius), upper = centre + new Vector2(-3, radius + 14), lower = centre + new Vector2(-3, radius - 14);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2(x + .5f, y + .5f);
                    var offset = p - centre;
                    float angle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
                    float ring = angle > 30 && angle < 90 ? 0 : Mathf.Clamp01(halfWidth + .5f - Mathf.Abs(offset.magnitude - radius));
                    float head = Mathf.Clamp01(Mathf.Min(Edge(tip, lower, p), Mathf.Min(Edge(lower, upper, p), Edge(upper, tip, p))) + .5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Max(ring, head)));
                }
            rotateIcon = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            rotateIcon.SetPixels32(pixels);
            rotateIcon.Apply();
            return rotateIcon;
        }
        // Signed distance from p to the line a→b; positive on the right-hand side (inside a clockwise triangle).
        static float Edge(Vector2 a, Vector2 b, Vector2 p)
        {
            var d = (b - a).normalized;
            return d.y * (p.x - a.x) - d.x * (p.y - a.y);
        }
        /// <summary>Shows exactly one bottom-right row: idle (Stations, Trains, Build), the open tray, or the active tool with Done.</summary>
        void RefreshTools()
        {
            int tool = TrayIndex(app.Mode);
            bool show = !app.InMenu && !app.MenuOpen && hud.gameObject.activeSelf && !context.gameObject.activeSelf;
            int layout = !show ? 0 : trayOpen ? 10 + tool : tool >= 0 ? 20 + tool : 1;
            if (layout == toolsLayout)
                return;
            toolsLayout = layout;
            tools.gameObject.SetActive(show);
            if (!show)
                return;
            if (trayOpen)
            {
                for (int i = 0; i < trayButtons.Length; i++)
                    Highlight(trayButtons[i], i == tool);
                ShowRow(trayButtons[0], trayButtons[1], trayButtons[2], trayButtons[3], closeTray);
            }
            else if (tool >= 0)
            {
                Label(activeTool).text = "● " + trayNames[tool];
                if (app.Mode == ToolMode.Track)
                    ShowRow(aiTrackFix, activeTool, doneButton);
                else
                    ShowRow(activeTool, doneButton);
            }
            else
                ShowRow(autoRouteButton, stationsButton, trainsButton, buildButton);
        }
        void ShowRow(params RectTransform[] row)
        {
            foreach (Transform child in tools)
                child.gameObject.SetActive(System.Array.IndexOf(row, child as RectTransform) >= 0);
            float x = 0;
            for (int i = row.Length - 1; i >= 0; i--)
            {
                var r = row[i];
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(1, 0);
                r.anchoredPosition = new Vector2(-x, 0);
                x += r.sizeDelta.x + Gap;
            }
        }
        /// <summary>Tutorial step stays up while hints are on; each new notice shows for a few seconds, then fades.</summary>
        void RefreshGuidance(bool playing)
        {
            bool fresh = app.NoticeVersion != shownNotice;
            if (fresh)
            {
                shownNotice = app.NoticeVersion;
                noticeShownAt = Time.unscaledTime;
                noticeLife = NoticeLife(app.Notice);
            }
            float age = Time.unscaledTime - noticeShownAt;
            bool live = age < noticeLife && !string.IsNullOrEmpty(app.Notice);
            string tutorial = app.TutorialText;
            bool show = playing && (tutorial != null || live);
            if (guidance.gameObject.activeSelf != show)
                guidance.gameObject.SetActive(show);
            if (!show)
                return;
            float fade = Mathf.Clamp01((noticeLife - age) / NoticeFade);
            // Under a tutorial line the box stays up, so only the notice line fades (a rich-text alpha tag).
            byte lineAlpha = tutorial != null && live ? (byte)(255 * fade) : (byte)255;
            bool details = context.gameObject.activeSelf;
            float done = tutorial != null ? Tutorial.Fraction(app.Game.World) : -1;
            if (fresh || live != shownLive || lineAlpha != shownLineAlpha || details != shownDetails || tutorial != shownTutorial || !Mathf.Approximately(toastWidth, safe.rect.width))
            {
                shownLive = live;
                shownTutorial = tutorial;
                shownLineAlpha = lineAlpha;
                shownDetails = details;
                LayoutGuidance(tutorial == null ? app.Notice : live ? $"{tutorial}\n<alpha=#{lineAlpha:X2}>{app.Notice}" : tutorial, done >= 0);
            }
            guidanceGroup.alpha = hudAlpha * (tutorial != null ? 1 : fade);
            var box = guidance.GetComponent<UnityEngine.UI.Image>();
            bool spot = live && app.NoticeSpot.HasValue;
            if (box.raycastTarget != spot)
                box.raycastTarget = spot;
            if (goalTrack.gameObject.activeSelf != done >= 0)
            {
                goalTrack.gameObject.SetActive(done >= 0);
                goalFill.gameObject.SetActive(done >= 0);
            }
            if (done >= 0)
            {
                float width = guidance.sizeDelta.x - 36;
                goalTrack.sizeDelta = new Vector2(width, 5);
                goalFill.sizeDelta = new Vector2(width * done, 5);
            }
        }
        /// <summary>Takes the camera to the place the live notice names (a boom, a tip), close enough to watch its trains.</summary>
        public void ShowNoticeSpot()
        {
            if (!app.NoticeSpot.HasValue || app.MenuOpen)
                return;
            var c = app.NoticeSpot.Value;
            app.ClickSound();
            app.Camera.focus = new Vector3(c.x, 0, c.z);
            app.Camera.zoom = Mathf.Min(app.Camera.zoom, 18);
        }
        /// <summary>When the latest notice went up (unscaled time), so the advisor waits for a quiet moment.</summary>
        public float NoticeShownAt => noticeShownAt;
        void LayoutGuidance(string text, bool bar)
        {
            toastWidth = safe.rect.width;
            float left = Margin + MoneyWidth + Gap, right = toastWidth - Margin - 3 * IconSize - 3 * Gap;
            // An open details window takes the right-hand side: the toast keeps to its left instead of running under it.
            if (shownDetails)
                right = Mathf.Min(right, toastWidth - 450 - Margin - Gap);
            bool below = right - left < MinToastWidth;
            float maxWidth = below ? Mathf.Min(720, toastWidth - 2 * Margin) : Mathf.Min(900, right - left);
            if (below && shownDetails)
                maxWidth = Mathf.Min(maxWidth, toastWidth - 450 - 2 * Margin - Gap);
            hint.text = text;
            // Hug the text so a short notice covers as little map as possible.
            float boxWidth = Mathf.Min(maxWidth, hint.GetPreferredValues(text).x + 36);
            float textWidth = boxWidth - 36;
            float textHeight = hint.GetPreferredValues(text, textWidth, 0).y;
            hint.rectTransform.sizeDelta = new Vector2(textWidth, textHeight);
            guidance.sizeDelta = new Vector2(boxWidth, textHeight + (bar ? 28 : 20));
            if (below)
            {
                guidance.anchorMin = guidance.anchorMax = guidance.pivot = new Vector2(0, 1);
                guidance.anchoredPosition = new Vector2(Margin, -Margin - TopRow - Gap);
            }
            else
            {
                guidance.anchorMin = guidance.anchorMax = guidance.pivot = new Vector2(.5f, 1);
                // Below the top-centre AdMob banner when it is showing.
                guidance.anchoredPosition = new Vector2((left + right) / 2 - toastWidth / 2, -Margin - app.Ads.BannerPixels / GetComponent<Canvas>().scaleFactor);
            }
        }
    }
    /// <summary>A tap on a panel that is not a button (the notice toast, while it names a place).</summary>
    public sealed class TapTarget : MonoBehaviour, UnityEngine.EventSystems.IPointerClickHandler
    {
        public System.Action tapped;
        public void OnPointerClick(UnityEngine.EventSystems.PointerEventData e) => tapped?.Invoke();
    }
}
