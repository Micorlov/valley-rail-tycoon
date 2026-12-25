using UnityEngine;
using UnityEngine.UI;
using ValleyRail.Core;
namespace ValleyRail
{
    /// <summary>
    /// COMPANY: tapping the money panel shows how far the railway has come (earnings, fleet, towns, goals met), any boom
    /// under way, and the daily bonus streak with what tomorrow's bonus pays, so there is always a reason to come back.
    /// The figures stay live while it is open.
    /// </summary>
    public sealed partial class GameplayPresenter
    {
        bool companyOpen;

        void BuildCompanyButton()
        {
            var button = hud.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() =>
            {
                app.ClickSound();
                Company();
            });
        }
        public void Company()
        {
            if (app.MenuOpen)
                return;
            Context("COMPANY", CompanyText());
            companyOpen = true;
            // The place a boom or request is at, one tap away once its notice has gone.
            var w = app.Game.World;
            var place = app.Game.Cargo.Producer(Booms.Active(w) ? w.boomProducer : Booms.RequestActive(w) ? w.requestProducer : 0);
            if (place != null)
                Button(contextBody, $"SHOW {place.name.ToUpperInvariant()}", () =>
                {
                    HideContext();
                    app.Camera.focus = new Vector3(place.cell.x, 0, place.cell.z);
                    app.Camera.zoom = Mathf.Min(app.Camera.zoom, 18);
                }, new Vector2(22, -205), new Vector2(345, 64), true);
        }
        string CompanyText()
        {
            var w = app.Game.World;
            EconomyService.Recent(w, out int income, out int expense);
            long people = 0;
            CityState biggest = null;
            foreach (var c in w.cities)
            {
                people += c.population;
                if (biggest == null || c.population > biggest.population)
                    biggest = c;
            }
            string text = $"${w.money:N0} in the bank · +${income:N0} -${expense:N0}/min\n" +
                $"Earned ${w.totalIncome:N0} · {w.delivered:N0} units delivered\n" +
                $"{w.trains.Count} train{(w.trains.Count == 1 ? "" : "s")} · {w.stations.Count} station{(w.stations.Count == 1 ? "" : "s")} · {w.tramLines.Count} light rail line{(w.tramLines.Count == 1 ? "" : "s")}\n" +
                $"Towns: {people:N0} residents" + (biggest != null ? $" · biggest {biggest.name}, a {CityBalance.LevelNames[(int)biggest.level]} of {biggest.population:N0}" : "");
            if (w.tutorialStep >= Tutorial.FirstGoal)
                text += $"\nGoals met: {w.tutorialStep - Tutorial.FirstGoal}" + (w.requestsMet > 0 ? $" · requests met: {w.requestsMet}" : "");
            if (Booms.Active(w))
                text += $"\n<color=#{UnityEngine.ColorUtility.ToHtmlStringRGB(gold)}>Boom: deliveries to {app.Game.Cargo.Producer(w.boomProducer)?.name} pay ×{Booms.Multiplier} for {Clock(w.boomUntil - w.tick)}</color>";
            if (Booms.RequestActive(w))
                text += $"\n<color=#{UnityEngine.ColorUtility.ToHtmlStringRGB(gold)}>Request: {app.Game.Cargo.Producer(w.requestProducer)?.name} has {w.requestDone:N0} of {w.requestUnits:N0} {IndustryCatalog.CargoName((Cargo)w.requestCargo).ToLowerInvariant()}, {Clock(w.requestUntil - w.tick)} left, for ${w.requestReward:N0}</color>";
            int streak = app.BonusStreak(out int tomorrow);
            if (!w.demo)
                text += streak > 0
                    ? $"\n<color=#{UnityEngine.ColorUtility.ToHtmlStringRGB(mint)}>Daily bonus: day {streak} in a row. Come back tomorrow for +${tomorrow:N0}.</color>"
                    : "\nDaily bonus: play a day in a row to grow it, up to 7 days.";
            // Earned achievements in mint, the rest still to do.
            int best = GameBootstrap.BestStreak;
            text += $"\n\nACHIEVEMENTS {Badges.Count(w, best)}/{Badges.Names.Length}\n";
            for (int i = 0; i < Badges.Names.Length; i++)
                text += $"{(i > 0 ? " · " : "")}<color=#{UnityEngine.ColorUtility.ToHtmlStringRGB(Badges.Earned(w, i, best) ? mint : muted)}>{Badges.Names[i]}</color>";
            return text;
        }
    }
}
