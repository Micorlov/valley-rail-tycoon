using System;
using System.Collections.Generic;
namespace ValleyRail.Core
{
    /// <summary>
    /// Guided first-delivery steps, then goals that pay a cash reward and teach the next system: passengers, a supply chain,
    /// its goods, light rail, saving $500,000, a station upgrade and a gift to a town. After that, endless goals keep a target on screen:
    /// earnings, residents, deliveries and savings in turn, each sized from the company's current income.
    /// The step index lives in WorldState so it survives saves; 0 means disabled (the demo).
    /// Every condition is checked against world state, so the guide fast-forwards through anything the player already did.
    /// </summary>
    public static class Tutorial
    {
        public const int GuidedSteps = 5, FirstGoal = 6, BankStep = 14, LastGoal = 16, EndlessGoal = LastGoal + 1, LightRailGoal = 10, DeliveryGoal = 150, FleetGoal = 4, FreightGoal = 2000, BankGoal = 500000;
        /// <summary>The endless goals, in the order they come round.</summary>
        public enum Endless { Earn, Residents, Deliver, Bank }
        static readonly string[] Texts =
        {
            null,
            "1/5  Tap AUTO ROUTE: pick Pinecrest Mine, then a power station. (By hand: BUILD → TRACK.)",
            "2/5  BUILD → STATION: tap straight track beside an industry at each end of your line. (Or use AUTO ROUTE.)",
            "3/5  Tap × DONE, then tap the station at the mine and buy a train.",
            "4/5  Choose the train's destination, or tap AUTO DESTINATION.",
            "5/5  Tap the speed button for 2x or 4x. Freight pays when it unloads at its destination.",
            "GOAL 1/11 · ${0:N0}  Delivered! Deliver {1} units in total ({2} so far). While the mine fills the next load, AUTO ROUTE can start another line.",
            "GOAL 2/11 · ${0:N0}  Carry passengers: AUTO ROUTE → Willowbrook → Oakridge. Pays on the first arrival; towns grow when trains serve them.",
            "GOAL 3/11 · ${0:N0}  Start a supply chain: AUTO ROUTE → Pinewood Forest → Westwood Sawmill. Each load of wood becomes goods.",
            "GOAL 4/11 · ${0:N0}  Finish the chain: AUTO ROUTE → Westwood Sawmill → a town, and deliver its goods. Goods pay well over long lines.",
            "GOAL 5/11 · ${0:N0}  LIGHT RAIL is open: BUILD → LIGHT RAIL and pick a stadium, beach or ski resort near a town station.",
            "GOAL 6/11 · ${0:N0}  Grow the company: run 4 trains at once. Each needs its own line; AUTO ROUTE builds one.",
            "GOAL 7/11 · ${0:N0}  Grow a town into a Small Town. Passenger and goods trains make towns grow; tap a town and DONATE TO TOWN to speed it up.",
            "GOAL 8/11 · ${0:N0}  Deliver 2,000 units in total ({2:N0} so far). Longer trains carry more: tap a train, then WAGONS.",
            "GOAL 9/11 · ${0:N0}  Save up $500,000. At $1,000,000 you can buy a highway service area: tap one to see what it pays.",
            "GOAL 10/11 · ${0:N0}  Upgrade a station: STATIONS → pick a busy one → AI UPGRADE STATION. Bigger stations load faster and grow towns.",
            "GOAL 11/11 · ${0:N0}  Give a town a gift: tap a town, then DONATE TO TOWN. Its fund puts up new buildings every minute.",
        };
        /// <summary>Cash paid when each goal is met, by step.</summary>
        static readonly int[] Rewards = { 0, 0, 0, 0, 0, 0, 8000, 8000, 6000, 8000, 10000, 20000, 30000, 50000, 100000, 40000, 30000 };
        public static int Reward(int step) => step >= 0 && step < Rewards.Length ? Rewards[step] : 0;
        public static string Text(WorldState w)
        {
            int s = w.tutorialStep;
            if (s <= 0)
                return null;
            if (s < EndlessGoal)
                return s < FirstGoal ? Texts[s] : string.Format(Texts[s], Reward(s), DeliveryGoal, w.delivered);
            if (w.goalTarget == 0)
            {
                Begin(w);
                s = w.tutorialStep;
            }
            long now = Progress(w, Kind(s)), gain = w.goalTarget - w.goalFrom, done = now - w.goalFrom;
            string head = $"GOAL {s - FirstGoal + 1} · ${w.goalReward:N0}  ";
            switch (Kind(s))
            {
                case Endless.Earn: return head + $"Earn ${gain:N0} from deliveries (${done:N0} so far). Long goods runs pay most.";
                case Endless.Residents: return head + $"Grow your towns to {w.goalTarget:N0} residents ({now:N0} now). Passenger and goods trains make towns grow.";
                case Endless.Deliver: return head + $"Deliver {gain:N0} more units ({done:N0} so far). More wagons or a new line will help.";
                default: return head + $"Save up: bank ${w.goalTarget:N0} (${now:N0} now).";
            }
        }
        /// <summary>How far the current goal has come, 0 to 1, or -1 when it has no measure (a line to build, a button to tap).</summary>
        public static float Fraction(WorldState w)
        {
            int s = w.tutorialStep;
            double f;
            switch (s)
            {
                case 6: f = (double)w.delivered / DeliveryGoal; break;
                case 11: f = (double)w.trains.FindAll(t => t.a != 0).Count / FleetGoal; break;
                case 12:
                    int people = 0;
                    foreach (var c in w.cities)
                        people = Math.Max(people, c.population);
                    f = (double)people / SmallTownPeople;
                    break;
                case 13: f = (double)w.delivered / FreightGoal; break;
                case BankStep: f = (double)w.money / BankGoal; break;
                default:
                    if (s < EndlessGoal || w.goalTarget <= w.goalFrom)
                        return -1;
                    f = (double)(Progress(w, Kind(s)) - w.goalFrom) / (w.goalTarget - w.goalFrom);
                    break;
            }
            return (float)Math.Max(0, Math.Min(1, f));
        }
        /// <summary>Residents a town needs to be a Small Town, from the default town balance (the progress bar's measure for goal 7).</summary>
        static readonly int SmallTownPeople = new CityBalance().levelThresholds[(int)CityLevel.SmallTown - 1];
        /// <summary>True while the current goal asks the player to save money rather than spend it.</summary>
        public static bool Saving(WorldState w) => w.tutorialStep == BankStep || (w.tutorialStep >= EndlessGoal && Kind(w.tutorialStep) == Endless.Bank);
        /// <summary>Which endless goal a step is: they take turns.</summary>
        public static Endless Kind(int step) => (Endless)((step - EndlessGoal) % 4);
        /// <summary>
        /// Starts the endless goal at the current step, sized from how the company earns now so each one is roughly ten
        /// minutes away at any size, with a reward of about three minutes' income. A town goal is skipped while no train
        /// serves a town, since nothing else makes towns grow.
        /// </summary>
        static void Begin(WorldState w)
        {
            if (Kind(w.tutorialStep) == Endless.Residents && !ServesTowns(w))
                w.tutorialStep++;
            EconomyService.Recent(w, out int income, out _);
            long perMinute = Math.Max(income, 1000), now = Progress(w, Kind(w.tutorialStep)), gain;
            switch (Kind(w.tutorialStep))
            {
                case Endless.Earn: gain = Math.Max(25000, 10 * perMinute); break;
                case Endless.Residents: gain = Math.Max(500, now / 10); break;
                // Units a minute, from what a unit has paid on average so far.
                case Endless.Deliver: gain = Math.Max(500, 10 * perMinute * Math.Max(1, w.delivered) / Math.Max(1, w.totalIncome)); break;
                default: gain = Math.Max(50000, 12 * perMinute); break;
            }
            w.goalFrom = now;
            // Money is an int, so a savings target never asks for more than the cap Credit stops at.
            w.goalTarget = Kind(w.tutorialStep) == Endless.Bank ? Math.Min(now + Nice(gain), int.MaxValue) : now + Nice(gain);
            w.goalReward = (int)Math.Min(Nice(Math.Max(10000, 3 * perMinute)), 50000000);
        }
        /// <summary>Rounds up to two significant figures: 123,456 becomes 130,000.</summary>
        static long Nice(long x)
        {
            long unit = 1;
            while (x >= unit * 100)
                unit *= 10;
            return (x + unit - 1) / unit * unit;
        }
        static bool ServesTowns(WorldState w)
        {
            foreach (var t in w.trains)
                if (t.a != 0 && (t.cargo == Cargo.Passengers || t.cargo == Cargo.Goods))
                    return true;
            return w.tramLines.Count > 0;
        }
        public static long Progress(WorldState w, Endless kind)
        {
            switch (kind)
            {
                case Endless.Earn: return w.totalIncome;
                case Endless.Deliver: return w.delivered;
                case Endless.Residents:
                    long people = 0;
                    foreach (var c in w.cities)
                        people += c.population;
                    return people;
                default: return w.money;
            }
        }
        /// <summary>
        /// The line the current step asks for, as two place names, so AUTO ROUTE can offer it in one tap. False when the step
        /// names no line (or the goal is not about building one).
        /// </summary>
        public static bool Suggested(WorldState w, out string from, out string to)
        {
            from = to = null;
            switch (w.tutorialStep)
            {
                case 1: case 2: case 3: case 4: from = "Pinecrest Mine"; to = "Westvale Power"; break;
                // Once a train runs for the goal, the line is bought: nothing more to suggest while it makes its first delivery.
                case 7: if (!Running(w.trains, Cargo.Passengers)) { from = "Willowbrook"; to = "Oakridge"; } break;
                case 8: if (!Running(w.trains, Cargo.Wood) && !Running(w.trains, Cargo.Oil) && !Running(w.trains, Cargo.IronOre)) { from = "Pinewood Forest"; to = "Westwood Sawmill"; } break;
                case 9: if (!Running(w.trains, Cargo.Goods) && !Running(w.trains, Cargo.Steel)) { from = "Westwood Sawmill"; to = "Willowbrook"; } break;
                // Light rail has its own button; every later goal grows the company, so the next good line is offered.
                case 0: case LightRailGoal: break;
                default: Next(w, out from, out to); break;
            }
            return from != null;
        }
        /// <summary>
        /// Good lines to build once the guided ones are done, in the order a growing company profits from them: short supply
        /// chains first, then the far towns. Each is a place and its nearest customer.
        /// </summary>
        static readonly string[,] NextLines =
        {
            { "Willowbrook", "Oakridge" }, { "Pinewood Forest", "Westwood Sawmill" }, { "Westwood Sawmill", "Willowbrook" },
            { "Valley Works", "Willowbrook" }, { "Highland Iron Mine", "Oakridge Steel Mill" }, { "Eastbank Oil Wells", "Riverside Refinery" },
            { "Riverside Refinery", "Oakridge" }, { "Sunvale", "Oakridge" }, { "Northwood Forest", "Lakeside Sawmill" },
            { "Lakeside Sawmill", "Lakewood" }, { "Lakewood", "Willowbrook" }, { "Sunvale Oil Wells", "Desert Refinery" },
            { "Desert Refinery", "Sunvale" }, { "Alpine Iron Mine", "Northern Steel Mill" }, { "Frostford", "Northcrest Ski Resort" },
        };
        /// <summary>The first of <see cref="NextLines"/> whose start no train serves yet, on this map, while there is room for another train.</summary>
        static void Next(WorldState w, out string from, out string to)
        {
            from = to = null;
            if (w.trains.Count >= 12 || w.stations.Count + 2 > StationService.MaxStations)
                return;
            // The arrow asks for this every frame: plain loops, no allocation.
            for (int i = 0; i < NextLines.GetLength(0); i++)
            {
                var start = Named(w, NextLines[i, 0]);
                if (start == null || Named(w, NextLines[i, 1]) == null || Served(w, start))
                    continue;
                from = NextLines[i, 0];
                to = NextLines[i, 1];
                return;
            }
        }
        static ProducerState Named(WorldState w, string name)
        {
            foreach (var p in w.producers)
                if (p.name == name)
                    return p;
            return null;
        }
        /// <summary>True when a running train carries <paramref name="p"/>'s output away from one of its stations.</summary>
        public static bool Served(WorldState w, ProducerState p)
        {
            var output = IndustryCatalog.Output(p.kind);
            foreach (var t in w.trains)
                if (t.a != 0 && t.cargo == output)
                    foreach (var s in w.stations)
                        if (s.producerId == p.id && (s.id == t.a || s.id == t.b))
                            return true;
            return false;
        }
        /// <summary>
        /// Game ticks a goal that asks for one particular thing (a line, light rail, four trains, a Small Town, an upgrade, a
        /// gift) waits before it is passed by without its reward, so a goal the player does not take up never holds back
        /// every goal after it. Goals that fill by themselves (deliveries, savings) always wait.
        /// </summary>
        public const int Patience = 60 * 1200;
        static bool Optional(int step) => step > FirstGoal && step <= LastGoal && step != 13 && step != BankStep;
        /// <summary>A goal's short name, for the notice when it is passed by.</summary>
        public static string Name(int step)
        {
            switch (step)
            {
                case 7: return "Carry passengers";
                case 8: return "Start a supply chain";
                case 9: return "Finish the chain";
                case LightRailGoal: return "Light rail";
                case 11: return "Run 4 trains";
                case 12: return "A Small Town";
                case 15: return "Upgrade a station";
                case LastGoal: return "Give a town a gift";
                default: return "The last goal";
            }
        }
        /// <summary>Moves past every step already done, paying each goal's reward; returns the cash paid.</summary>
        public static int Advance(WorldState w) => Advance(w, out _);
        /// <param name="met">How many goals paid out, for "2 GOALS COMPLETE!".</param>
        public static int Advance(WorldState w, out int met)
        {
            int paid = 0;
            met = 0;
            // Saves that finished the nine goals before endless goals existed (and the demo, once it is well under way) pick them up.
            if (w.tutorialStep == 0 && !w.demo && w.delivered >= FreightGoal)
                w.tutorialStep = EndlessGoal;
            // A fixed goal's clock (goalFrom holds the tick it began; 0 in saves from before) and its patience.
            if (w.tutorialStep >= FirstGoal && w.tutorialStep < EndlessGoal)
            {
                if (w.goalFrom <= 0 || w.goalFrom > w.tick)
                    w.goalFrom = w.tick;
                else if (Optional(w.tutorialStep) && w.tick - w.goalFrom >= Patience && !Complete(w, w.tutorialStep))
                {
                    w.tutorialStep++;
                    w.goalFrom = w.tick;
                }
            }
            while (w.tutorialStep > 0 && Complete(w, w.tutorialStep))
            {
                int reward = w.tutorialStep >= EndlessGoal ? w.goalReward : Reward(w.tutorialStep);
                if (reward > 0)
                {
                    EconomyService.Credit(w, reward, false);
                    met++;
                }
                paid += reward;
                w.tutorialStep++;
                w.goalTarget = 0;
                if (w.tutorialStep < EndlessGoal)
                    w.goalFrom = w.tick;
            }
            return paid;
        }
        static bool Complete(WorldState w, int step)
        {
            switch (step)
            {
                case 1: return w.tracks.Count > 0;
                case 2: return w.stations.Count >= 2;
                case 3: return w.trains.Count >= 1;
                case 4: return Running(w.trains, null);
                case 5: return w.delivered > 0;
                case 6: return w.delivered >= DeliveryGoal;
                // Line goals pay on that cargo's first delivery, not on the purchase.
                case 7: return Earning(w, Cargo.Passengers);
                case 8: return Earning(w, Cargo.Wood) || Earning(w, Cargo.Oil) || Earning(w, Cargo.IronOre);
                case 9: return Earning(w, Cargo.Goods) || Earning(w, Cargo.Steel);
                case LightRailGoal: return w.tramLines.Count > 0;
                case 11: return w.trains.FindAll(t => t.a != 0).Count >= FleetGoal;
                case 12: return w.cities.Exists(c => c.level >= CityLevel.SmallTown);
                case 13: return w.delivered >= FreightGoal;
                case BankStep: return w.money >= BankGoal;
                case 15: return w.stations.Exists(st => st.level > 0 || StationLayout.Platforms(st) > 1);
                case LastGoal: return w.cities.Exists(c => c.fund > 0);
                default:
                    if (w.goalTarget == 0)
                        Begin(w);
                    // Towns grow only while trains serve them: with none left, the town goal is passed by rather than held forever.
                    else if (step == w.tutorialStep && Kind(step) == Endless.Residents && !ServesTowns(w))
                    {
                        w.tutorialStep++;
                        w.goalTarget = 0;
                        return false;
                    }
                    return step == w.tutorialStep && Progress(w, Kind(step)) >= w.goalTarget;
            }
        }
        /// <summary>True when a train carrying <paramref name="cargo"/> has been paid for a delivery in the last game year.</summary>
        static bool Earning(WorldState w, Cargo cargo)
        {
            foreach (var t in w.trains)
                if (t.cargo == cargo && t.accounts.LastYear(w.tick).income > 0)
                    return true;
            return false;
        }
        /// <summary>True when a train has a route, carrying <paramref name="cargo"/> (any cargo when null).</summary>
        static bool Running(List<TrainState> trains, Cargo? cargo)
        {
            foreach (var t in trains)
                if (t.a != 0 && (cargo == null || t.cargo == cargo))
                    return true;
            return false;
        }
    }
}
