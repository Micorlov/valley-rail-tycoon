using UnityEngine;
using UnityEngine.UI;
using ValleyRail.Core;
namespace ValleyRail
{
    /// <summary>
    /// A bobbing arrow on the button the current tutorial step asks for, so a new player sees where to tap, not only what.
    /// It follows hints on/off and hides when the step names nothing on screen (a station on the map, say).
    /// </summary>
    public sealed partial class GameplayPresenter
    {
        const float PointerSize = 64, PointerBob = 12;
        RectTransform pointer;
        RawImage pointerImage;
        readonly Vector3[] corners = new Vector3[4];

        void BuildPointer()
        {
            var go = new GameObject("Tutorial Arrow", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(safe, false);
            pointer = go.GetComponent<RectTransform>();
            pointer.anchorMin = pointer.anchorMax = pointer.pivot = new Vector2(.5f, .5f);
            pointer.sizeDelta = new Vector2(PointerSize, PointerSize);
            pointerImage = go.GetComponent<RawImage>();
            pointerImage.texture = ArrowIcon();
            pointerImage.raycastTarget = false;
            go.SetActive(false);
        }
        /// <summary>The button the current step wants tapped, or null when it names none.</summary>
        RectTransform TutorialTarget()
        {
            if (app.TutorialText == null)
                return null;
            var w = app.Game.World;
            int step = w.tutorialStep;
            bool suggested = Tutorial.Suggested(w, out _, out _);
            if (context.gameObject.activeSelf)
                switch (step)
                {
                    case 3: return ContextButton("BUY A TRAIN");
                    case 4: return ContextButton("AUTO DESTINATION") ?? ContextButton("CHOOSE DESTINATION");
                    case 13: return ContextButton("WAGONS");
                    case 10: return readyVenue && readyVenue.gameObject.activeSelf ? readyVenue : ContextButton("BUILD LIGHT RAIL") ?? ContextButton("SKIP THIS GOAL");
                    case 15: return ContextButton("AI UPGRADE STATION");
                    case 12: case Tutorial.LastGoal: return ContextButton("DONATE TO TOWN");
                    default: return suggested ? ContextButton("SUGGESTED") ?? ContextButton("BUILD IT") : null;
                }
            switch (step)
            {
                case 1: case 7: case 8: case 9: return suggested ? autoRouteButton : null;
                case 2: return trayOpen ? trayButtons[1] : buildButton;
                case 3: return doneButton.gameObject.activeInHierarchy ? doneButton : stationsButton;
                case 4: case 13: return trainsButton;
                case 5: return w.speed < 2 ? speedButton : null;
                case 10: return trayOpen ? trayButtons[3] : buildButton;
                case 15: return stationsButton;
                default: return null;
            }
        }
        RectTransform ContextButton(string prefix)
        {
            foreach (Transform child in contextBody)
                if (child.gameObject.activeSelf && child.name.StartsWith(prefix) && child.GetComponent<Button>())
                    return (RectTransform)child;
            return null;
        }
        void RefreshPointer(bool playing)
        {
            if (app.Game.World.speed > 0)
                app.ResumeHint = false;
            var target = playing ? TutorialTarget() ?? (app.ResumeHint && app.HintsEnabled && !context.gameObject.activeSelf ? pauseButton : null) : null;
            Vector2 lo = default, hi = default;
            if (target && target.gameObject.activeInHierarchy)
            {
                Bounds(target, out lo, out hi);
                // A window row scrolled out of view: pointing at it would point at nothing.
                if (target.IsChildOf(context))
                {
                    Bounds(context, out var clo, out var chi);
                    float mid = (lo.y + hi.y) / 2;
                    if (mid < clo.y || mid > chi.y)
                        target = null;
                }
            }
            else
                target = null;
            if (pointer.gameObject.activeSelf != (bool)target)
                pointer.gameObject.SetActive(target);
            if (!target)
                return;
            float bob = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4)) * PointerBob;
            if (target.IsChildOf(context))
            {
                // Window buttons span the window: the arrow waits at their left, over the map, pointing right, so it hides none of the window's text.
                pointer.localPosition = new Vector3(lo.x - PointerSize / 2 - bob, (lo.y + hi.y) / 2, 0);
                pointer.localEulerAngles = new Vector3(0, 0, 90);
            }
            else
            {
                // Buttons in the top half get the arrow underneath, pointing up, so it never leaves the screen.
                bool below = (lo.y + hi.y) / 2 > safe.rect.center.y;
                float y = below ? lo.y - PointerSize / 2 - bob : hi.y + PointerSize / 2 + bob;
                pointer.localPosition = new Vector3((lo.x + hi.x) / 2, y, 0);
                pointer.localEulerAngles = new Vector3(0, 0, below ? 180 : 0);
            }
            pointerImage.color = new Color(1, 1, 1, hudAlpha);
        }
        void Bounds(RectTransform r, out Vector2 lo, out Vector2 hi)
        {
            r.GetWorldCorners(corners);
            lo = safe.InverseTransformPoint(corners[0]);
            hi = safe.InverseTransformPoint(corners[2]);
        }
        static Texture2D arrowIcon;
        /// <summary>A downward arrow, orange with a dark outline so it reads on grass, water and buttons alike.</summary>
        Texture2D ArrowIcon()
        {
            if (arrowIcon)
                return arrowIcon;
            const int size = 64;
            Vector2 tip = new Vector2(32, 6), left = new Vector2(8, 36), right = new Vector2(56, 36);
            Color outline = navy, fill = warning;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2(x + .5f, y + .5f);
                    float head = Mathf.Min(Edge(tip, left, p), Mathf.Min(Edge(left, right, p), Edge(right, tip, p)));
                    float shaft = Mathf.Min(9 - Mathf.Abs(p.x - 32), Mathf.Min(p.y - 30, 58 - p.y));
                    float inside = Mathf.Max(head, shaft);
                    var c = Color.Lerp(outline, fill, Mathf.Clamp01(inside + .5f));
                    c.a = Mathf.Clamp01(inside + 4.5f);
                    pixels[y * size + x] = c;
                }
            arrowIcon = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            arrowIcon.SetPixels32(pixels);
            arrowIcon.Apply();
            return arrowIcon;
        }
    }
}
