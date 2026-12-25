using System;
namespace ValleyRail.Core
{
    /// <summary>When the daily-bonus reminder fires and what it says. ReminderService (Android only) schedules it as the app goes to the background.</summary>
    public static class Reminder
    {
        /// <summary>Local hour the reminder fires: early evening, when people pick up a game.</summary>
        public const int Hour = 18;
        /// <summary>18:00 today while today's bonus is still unpaid and that is at least an hour away (so the streak can still be kept); otherwise 18:00 tomorrow.</summary>
        public static DateTime When(DateTime now, bool paidToday)
        {
            var evening = now.Date.AddHours(Hour);
            return !paidToday && now <= evening.AddHours(-1) ? evening : evening.AddDays(1);
        }
        /// <summary>The notification text for the bonus that will be waiting: <paramref name="day"/> in a row, paying <paramref name="amount"/>.</summary>
        public static string Text(int day, int amount) => day > 1
            ? $"Your day {day} bonus of ${amount:N0} is waiting. Keep your streak going!"
            : $"Your daily bonus of ${amount:N0} is waiting.";
    }
}
