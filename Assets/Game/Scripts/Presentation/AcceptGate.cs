using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
namespace ValleyRail
{
    /// <summary>First-launch Terms / Privacy screen. The game, and with it ad consent and ads, is created only after ACCEPT.</summary>
    public static class AcceptGate
    {
        public const string Key = "termsAccepted";
        // There is no separate terms page: both links open the privacy policy, as in the sibling games.
        public const string Url = "https://micorlov.github.io/valley-rail-tycoon/privacy-policy.html";
        public static bool Accepted => PlayerPrefs.GetInt(Key, 0) == 1;

        public static GameObject Show(Action onAccept)
        {
            var root = new GameObject("Accept gate", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = .5f;
            var events = new GameObject("Accept events", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(root.transform);

            var back = Box("Background", root.transform, new Color(.035f, .09f, .13f, 1f));
            back.anchorMin = Vector2.zero;
            back.anchorMax = Vector2.one;
            back.offsetMin = back.offsetMax = Vector2.zero;

            var font = Resources.Load<TMP_FontAsset>("UIFont");
            if (!font)
                font = TMP_FontAsset.CreateFontAsset(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            Label(back, font, "READY TO PLAY?", 72, new Vector2(0, 210), new Vector2(1200, 100));
            var body = Label(back, font,
                "By tapping ACCEPT, you agree to our <link=terms><u><color=#8CD697>Terms of Service</color></u></link>" +
                " and acknowledge that our <link=privacy><u><color=#8CD697>Privacy Policy</color></u></link> applies.",
                38, new Vector2(0, 30), new Vector2(1100, 220));
            body.raycastTarget = true;
            body.gameObject.AddComponent<AcceptLinks>();

            var button = Box("ACCEPT", back, new Color(.55f, .84f, .59f));
            button.sizeDelta = new Vector2(420, 130);
            button.anchoredPosition = new Vector2(0, -210);
            Label(button, font, "ACCEPT", 52, Vector2.zero, button.sizeDelta).color = new Color(.035f, .09f, .13f);
            button.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                PlayerPrefs.SetInt(Key, 1);
                PlayerPrefs.Save();
                // Off at once: the game creates its own EventSystem in the same frame.
                root.SetActive(false);
                UnityEngine.Object.Destroy(root);
                onAccept();
            });
            return root;
        }

        static RectTransform Box(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            return (RectTransform)go.transform;
        }

        static TMP_Text Label(Transform parent, TMP_FontAsset font, string value, int size, Vector2 position, Vector2 area)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchoredPosition = position;
            rect.sizeDelta = area;
            var text = go.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(.96f, .94f, .85f);
            text.raycastTarget = false;
            text.text = value;
            return text;
        }
    }

    sealed class AcceptLinks : MonoBehaviour, IPointerClickHandler
    {
        public void OnPointerClick(PointerEventData data)
        {
            if (TMP_TextUtilities.FindIntersectingLink(GetComponent<TMP_Text>(), data.position, null) >= 0)
                Application.OpenURL(AcceptGate.Url);
        }
    }
}
