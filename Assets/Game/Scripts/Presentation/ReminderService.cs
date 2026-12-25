using System;
#if UNITY_ANDROID
using Unity.Notifications.Android;
#endif
using UnityEngine;
using ValleyRail.Core;
namespace ValleyRail
{
    /// <summary>
    /// Android only: one local notification that the daily bonus is waiting (see <see cref="Reminder"/>), scheduled as the app goes
    /// to the background and cancelled when it comes back. Only players who have had a bonus get one, and Android 13+ asks
    /// for permission once, right after their first bonus, or when they turn Reminders on in Settings.
    /// Every other platform, editor and tests included, never touches the SDK.
    /// </summary>
    public sealed class ReminderService : MonoBehaviour
    {
        public GameBootstrap app;
        public static bool Supported => Application.platform == RuntimePlatform.Android;
        /// <summary>Only players who have been paid a bonus get reminders, so a player still in the guided steps is never told one waits.</summary>
        public static bool HadBonus => PlayerPrefs.HasKey("bonusDay");
#if UNITY_ANDROID
        const string Channel = "daily_bonus";
        bool ready;

        bool Ready()
        {
            if (!ready && AndroidNotificationCenter.Initialize())
            {
                AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel(Channel, "Daily bonus", "A reminder when your daily bonus is waiting", Importance.Default));
                ready = true;
            }
            return ready;
        }
        void Start()
        {
            if (Supported && Ready())
                AndroidNotificationCenter.CancelAllNotifications();
        }
        void OnApplicationPause(bool paused)
        {
            if (!Supported || !Ready())
                return;
            AndroidNotificationCenter.CancelAllNotifications();
            if (!paused || !app.RemindersEnabled || !HadBonus || app.Game == null ||
                AndroidNotificationCenter.UserPermissionToPost != PermissionStatus.Allowed)
                return;
            var now = DateTime.Now;
            var when = Reminder.When(now, GameBootstrap.BonusWaiting(now) == 0);
            int day = GameBootstrap.BonusWaiting(when);
            // Development builds fire after 20 seconds so a phone test can see it; the text is still the real one.
            AndroidNotificationCenter.SendNotification(new AndroidNotification("Tiny Trains", Reminder.Text(day, app.BonusAmount(day)),
                Debug.isDebugBuild ? now.AddSeconds(20) : when), Channel);
        }
        /// <summary>
        /// Asks to post notifications if it has never been asked. From Settings, when Android already said no, opens the
        /// app's notification settings instead, since Android shows its own prompt at most twice.
        /// </summary>
        public void Ask(bool fromSettings)
        {
            if (!Supported || !app.RemindersEnabled || !Ready())
                return;
            var status = AndroidNotificationCenter.UserPermissionToPost;
            if (status == PermissionStatus.NotRequested)
                new PermissionRequest();
            else if (fromSettings && status != PermissionStatus.Allowed)
                AndroidNotificationCenter.OpenNotificationSettings();
        }
#else
        public void Ask(bool fromSettings) { }
#endif
        /// <summary>Invoked a few seconds after a bonus is paid, so the celebration shows before Android's prompt.</summary>
        public void AskAfterBonus() => Ask(false);
    }
}
