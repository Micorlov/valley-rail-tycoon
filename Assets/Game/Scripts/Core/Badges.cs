namespace ValleyRail.Core
{
    /// <summary>
    /// Achievements: milestones read straight from the world (and the daily bonus streak), so they need no save data and an
    /// older save shows everything it has already done. COMPANY lists them; the HUD celebrates each one as it is earned.
    /// </summary>
    public static class Badges
    {
        public static readonly string[] Names =
        {
            "First delivery", "1,000 units delivered", "10,000 units delivered", "100,000 units delivered",
            "4 trains running", "8 trains running", "A full fleet of 12", "A Small Town", "A City", "A Large City",
            "Light rail", "An upgraded station", "A highway service area", "7 days in a row",
            "10 goals met", "25 goals met", "50 goals met", "5 requests met", "25 requests met",
        };
        public static bool Earned(WorldState w, int badge, int streak)
        {
            switch (badge)
            {
                case 0: return w.delivered > 0;
                case 1: return w.delivered >= 1000;
                case 2: return w.delivered >= 10000;
                case 3: return w.delivered >= 100000;
                case 4: return Running(w) >= 4;
                case 5: return Running(w) >= 8;
                case 6: return Running(w) >= 12;
                case 7: return Biggest(w) >= CityLevel.SmallTown;
                case 8: return Biggest(w) >= CityLevel.City;
                case 9: return Biggest(w) >= CityLevel.LargeCity;
                case 10: return w.tramLines.Count > 0;
                case 11: return w.stations.Exists(s => s.level > 0);
                case 12: return w.intercityRoads.Exists(r => r.serviceOwned);
                case 13: return streak >= 7;
                case 14: return GoalsMet(w) >= 10;
                case 15: return GoalsMet(w) >= 25;
                case 16: return GoalsMet(w) >= 50;
                case 17: return w.requestsMet >= 5;
                default: return w.requestsMet >= 25;
            }
        }
        public static int Count(WorldState w, int streak)
        {
            int n = 0;
            for (int i = 0; i < Names.Length; i++)
                if (Earned(w, i, streak))
                    n++;
            return n;
        }
        static int GoalsMet(WorldState w) => w.tutorialStep >= Tutorial.FirstGoal ? w.tutorialStep - Tutorial.FirstGoal : 0;
        static int Running(WorldState w)
        {
            int n = 0;
            foreach (var t in w.trains)
                if (t.a != 0)
                    n++;
            return n;
        }
        static CityLevel Biggest(WorldState w)
        {
            var level = CityLevel.SmallVillage;
            foreach (var c in w.cities)
                if (c.level > level)
                    level = c.level;
            return level;
        }
    }
}
