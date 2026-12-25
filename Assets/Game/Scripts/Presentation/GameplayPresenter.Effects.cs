using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ValleyRail.Core;
namespace ValleyRail
{
    /// <summary>
    /// Feedback that makes progress feel good: a "+$" figure rises from the station where a train is paid, the money
    /// display swells as it lands, and a goal or bonus gets a banner with a burst of confetti. None of it takes a tap.
    /// </summary>
    public sealed partial class GameplayPresenter
    {
        const int Popups = 12, ConfettiPieces = 60;
        const float PopupSeconds = 1.8f, PopupRise = 70, BannerSeconds = 3.2f, PunchSeconds = .35f, Gravity = -900;
        struct Popup
        {
            public TMP_Text text; public Vector3 at; public float born;
        }
        struct Piece
        {
            public RectTransform r; public Vector2 velocity; public float spin;
        }
        readonly Popup[] popups = new Popup[Popups];
        readonly Piece[] confetti = new Piece[ConfettiPieces];
        int nextPopup;
        RectTransform effects, banner;
        /// <summary>A gold sign floating over the station a boom or request is at, so the event can be found on the map.</summary>
        TMP_Text eventMarker;
        TMP_Text bannerTitle, bannerPrize;
        CanvasGroup bannerGroup;
        float bannerAt = float.NegativeInfinity, punchAt = float.NegativeInfinity;
        /// <summary>Tests read what the last celebration said.</summary>
        public string LastCelebration { get; private set; }

        void BuildEffects()
        {
            // Over the corner controls and the goal toast (a station near the top would hide its figure), under the windows.
            effects = Panel("Effects", safe, Color.clear);
            effects.GetComponent<Image>().raycastTarget = false;
            Place(effects, 0, 0, 1, 1, 0, 0, 0, 0);
            effects.SetSiblingIndex(guidance.GetSiblingIndex() + 1);
            for (int i = 0; i < Popups; i++)
            {
                var t = Text(effects, "", Vector2.zero, new Vector2(320, 48), 30, cream);
                t.rectTransform.anchorMin = t.rectTransform.anchorMax = t.rectTransform.pivot = new Vector2(.5f, .5f);
                t.alignment = TextAlignmentOptions.Center;
                t.fontStyle = FontStyles.Bold;
                t.overflowMode = TextOverflowModes.Overflow;
                t.outlineWidth = .22f;
                t.outlineColor = new Color32(9, 23, 33, 255);
                t.gameObject.SetActive(false);
                popups[i].text = t;
            }
            eventMarker = Text(effects, "", Vector2.zero, new Vector2(360, 44), 26, gold);
            eventMarker.name = "Event marker";
            // Anchored at the centre like the figures (ScreenPoint measures from there); the sign's foot stands on the point.
            eventMarker.rectTransform.anchorMin = eventMarker.rectTransform.anchorMax = new Vector2(.5f, .5f);
            eventMarker.rectTransform.pivot = new Vector2(.5f, 0);
            eventMarker.alignment = TextAlignmentOptions.Center;
            eventMarker.fontStyle = FontStyles.Bold;
            eventMarker.overflowMode = TextOverflowModes.Overflow;
            eventMarker.outlineWidth = .22f;
            eventMarker.outlineColor = new Color32(9, 23, 33, 255);
            eventMarker.gameObject.SetActive(false);
            banner = Panel("Celebration", safe, navy);
            banner.GetComponent<Image>().raycastTarget = false;
            banner.anchorMin = banner.anchorMax = banner.pivot = new Vector2(.5f, .5f);
            banner.sizeDelta = new Vector2(640, 150);
            banner.anchoredPosition = new Vector2(0, 30);
            bannerTitle = Text(banner, "", new Vector2(0, -14), new Vector2(640, 60), 46, mint);
            bannerPrize = Text(banner, "", new Vector2(0, -78), new Vector2(640, 54), 36, cream);
            foreach (var t in new[] { bannerTitle, bannerPrize })
            {
                t.alignment = TextAlignmentOptions.Center;
                t.fontStyle = FontStyles.Bold;
                // Long town names shrink to fit rather than trail off.
                t.fontSizeMax = t.fontSize;
                t.fontSizeMin = 20;
                t.enableAutoSizing = true;
                t.rectTransform.sizeDelta = new Vector2(600, t.rectTransform.sizeDelta.y);
                t.rectTransform.anchoredPosition += new Vector2(20, 0);
            }
            bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.blocksRaycasts = false;
            banner.gameObject.SetActive(false);
            Color[] colors = { mint, warning, violet, cream, gold, new Color(.45f, .75f, 1f) };
            for (int i = 0; i < ConfettiPieces; i++)
            {
                var r = Panel("Confetti", safe, colors[i % colors.Length]);
                r.GetComponent<Image>().raycastTarget = false;
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f);
                r.sizeDelta = new Vector2(i % 3 == 0 ? 10 : 16, i % 2 == 0 ? 8 : 12);
                r.gameObject.SetActive(false);
                confetti[i].r = r;
            }
        }
        /// <summary>"+$1,234" rising from a delivery on screen; big deliveries show larger and in gold.</summary>
        public void IncomePopup(Cell cell, int amount)
        {
            if (amount <= 0 || effects == null || app.InMenu || app.MenuOpen || !app.Camera)
                return;
            punchAt = Time.unscaledTime;
            var at = new Vector3(cell.x, MapDefinition.Height(cell.x, cell.z) + 1.5f, cell.z);
            if (!ScreenPoint(at, out _))
                return;
            ref var p = ref popups[nextPopup];
            nextPopup = (nextPopup + 1) % Popups;
            var w = app.Game.World;
            // A boom's doubled pay says so, in gold.
            bool boomed = Booms.Active(w) && w.stations.Exists(s => s.cell.Equals(cell) && s.producerId == w.boomProducer);
            bool big = boomed || amount >= SoundEffects.BigDelivery;
            p.at = at;
            p.born = Time.unscaledTime;
            p.text.text = "+$" + amount.ToString("N0") + (boomed ? " ×" + Booms.Multiplier : "");
            p.text.fontSize = big ? 40 : 30;
            p.text.color = big ? gold : mint;
            p.text.gameObject.SetActive(true);
        }
        readonly System.Collections.Generic.Queue<(string title, string prize)> celebrations = new System.Collections.Generic.Queue<(string, string)>();
        /// <summary>
        /// A banner with a burst of confetti: a goal met, a daily bonus. One that arrives while another is up waits its turn,
        /// so two at once are both seen. Silent; callers play their own sound.
        /// </summary>
        public void Celebrate(string title, string prize)
        {
            if (banner == null)
                return;
            LastCelebration = title + " " + prize;
            if (Time.unscaledTime - bannerAt < BannerSeconds - .4f)
            {
                if (celebrations.Count < 3)
                    celebrations.Enqueue((title, prize));
                return;
            }
            ShowBanner(title, prize);
        }
        void ShowBanner(string title, string prize)
        {
            bannerTitle.text = title;
            bannerPrize.text = prize;
            bannerAt = Time.unscaledTime;
            banner.SetAsLastSibling();
            banner.gameObject.SetActive(true);
            for (int i = 0; i < ConfettiPieces; i++)
            {
                ref var c = ref confetti[i];
                float angle = Random.Range(20f, 160f) * Mathf.Deg2Rad, speed = Random.Range(380f, 900f);
                c.velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
                c.spin = Random.Range(-720f, 720f);
                c.r.anchoredPosition = banner.anchoredPosition + new Vector2(Random.Range(-260f, 260f), 0);
                c.r.localEulerAngles = new Vector3(0, 0, Random.Range(0, 360f));
                c.r.SetAsLastSibling();
                c.r.gameObject.SetActive(true);
            }
        }
        void RefreshEventMarker(bool playing, float now)
        {
            var w = app.Game.World;
            bool boom = Booms.Active(w), request = !boom && Booms.RequestActive(w);
            int place = boom ? w.boomProducer : request ? w.requestProducer : 0;
            StationState station = null;
            // Every frame while an event runs: a plain loop, no closure.
            for (int i = 0; place != 0 && station == null && i < w.stations.Count; i++)
                if (w.stations[i].producerId == place)
                    station = w.stations[i];
            Vector2 local = default;
            bool show = playing && station != null && app.Camera && ScreenPoint(new Vector3(station.cell.x, MapDefinition.Height(station.cell.x, station.cell.z) + 2.5f, station.cell.z), out local);
            if (show)
            {
                eventMarker.text = boom ? $"×{Booms.Multiplier} BOOM {Clock(w.boomUntil - w.tick)}" : $"REQUEST {w.requestDone}/{w.requestUnits} · {Clock(w.requestUntil - w.tick)}";
                eventMarker.rectTransform.anchoredPosition = local + new Vector2(0, 6 * Mathf.Sin(now * 3));
                eventMarker.alpha = hudAlpha;
                // Under the goal toast, the money panel or a window it would only clutter them; the money panel counts it down anyway.
                var me = ScreenRect(eventMarker.rectTransform);
                show = !Covers(guidance, me) && !Covers(hud, me) && !Covers(context, me);
            }
            if (eventMarker.gameObject.activeSelf != show)
                eventMarker.gameObject.SetActive(show);
        }
        bool Covers(RectTransform panel, Rect r) => panel.gameObject.activeInHierarchy && ScreenRect(panel).Overlaps(r);
        Rect ScreenRect(RectTransform r)
        {
            r.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
        bool ScreenPoint(Vector3 world, out Vector2 local)
        {
            local = default;
            var view = app.Camera.view;
            var screen = view.WorldToScreenPoint(world);
            if (screen.z <= 0 || screen.x < 0 || screen.y < 0 || screen.x > Screen.width || screen.y > Screen.height)
                return false;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(effects, screen, null, out local);
        }
        void RefreshEffects(bool playing)
        {
            if (effects == null)
                return;
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            for (int i = 0; i < Popups; i++)
            {
                ref var p = ref popups[i];
                if (!p.text.gameObject.activeSelf)
                    continue;
                float age = (now - p.born) / PopupSeconds;
                if (!playing || age >= 1 || !ScreenPoint(p.at, out var local))
                {
                    p.text.gameObject.SetActive(false);
                    continue;
                }
                // Out of the station with a little pop, rising and fading as it goes.
                p.text.rectTransform.anchoredPosition = local + new Vector2(0, PopupRise * Mathf.Sqrt(age));
                p.text.rectTransform.localScale = Vector3.one * (age < .12f ? Mathf.Lerp(.4f, 1.15f, age / .12f) : Mathf.Lerp(1.15f, 1, (age - .12f) * 4));
                p.text.alpha = Mathf.Clamp01((1 - age) * 3) * hudAlpha;
            }
            RefreshEventMarker(playing, now);
            float punch = Mathf.Clamp01(1 - (now - punchAt) / PunchSeconds);
            money.rectTransform.localScale = Vector3.one * (1 + .12f * punch * punch);
            float shown = now - bannerAt;
            // Banners still waiting when a menu opens are old news by the time it closes.
            if (!playing)
                celebrations.Clear();
            if (playing && shown >= BannerSeconds - .4f && celebrations.Count > 0)
            {
                var (title, prize) = celebrations.Dequeue();
                ShowBanner(title, prize);
                shown = 0;
            }
            bool showBanner = playing && shown < BannerSeconds;
            if (banner.gameObject.activeSelf != showBanner)
                banner.gameObject.SetActive(showBanner);
            if (showBanner)
            {
                // Springs in, holds, then fades.
                float spring = shown < .45f ? 1 + Mathf.Sin(shown / .45f * Mathf.PI * 1.5f) * .25f * (1 - shown / .45f) : 1;
                banner.localScale = Vector3.one * Mathf.Min(1, shown / .12f) * spring;
                bannerGroup.alpha = Mathf.Clamp01((BannerSeconds - shown) / .5f);
            }
            for (int i = 0; i < ConfettiPieces; i++)
            {
                ref var c = ref confetti[i];
                if (!c.r.gameObject.activeSelf)
                    continue;
                if (!playing || shown > BannerSeconds)
                {
                    c.r.gameObject.SetActive(false);
                    continue;
                }
                c.velocity.y += Gravity * dt;
                c.velocity.x *= 1 - dt * .8f;
                c.r.anchoredPosition += c.velocity * dt;
                c.r.localEulerAngles += new Vector3(0, 0, c.spin * dt);
            }
        }
    }
}
