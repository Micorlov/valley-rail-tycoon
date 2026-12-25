using System.Collections.Generic;
namespace ValleyRail.Core
{
    /// <summary>
    /// A short tip about the most useful thing to do next: cargo piling up at a station no train collects from (a sawmill's
    /// goods once the wood arrives, say), then a line whose train cannot keep up, a train losing money, a service area the
    /// company can afford, then money enough for the next suggested line. Each place gets each tip once; the caller keeps the set for the session, so the advisor never nags.
    /// </summary>
    public static class Advisor
    {
        /// <summary>Units waiting at a station before they are worth a tip: a couple of trainloads.</summary>
        public const int Stranded = 60;
        public static string Tip(WorldState w, Balance b, HashSet<int> shown) => Tip(w, b, shown, out _);
        /// <param name="place">The place the tip is about, so the player can be shown it.</param>
        public static string Tip(WorldState w, Balance b, HashSet<int> shown, out ProducerState place)
        {
            place = null;
            foreach (var p in w.producers)
            {
                var output = IndustryCatalog.Output(p.kind);
                if (output == null || p.inventory < Stranded || Tutorial.Served(w, p) || !w.stations.Exists(s => s.producerId == p.id) || !shown.Add(p.id * 2))
                    continue;
                place = p;
                return $"{p.name} has {p.inventory:N0} {IndustryCatalog.CargoName(output.Value).ToLowerInvariant()} waiting and no train to take them. AUTO ROUTE → {p.name} puts them to work.";
            }
            foreach (var t in w.trains)
            {
                if (t.a == 0 || TrainCatalog.Wagons(t) >= TrainCatalog.MaxWagons)
                    continue;
                foreach (var s in w.stations)
                {
                    if (s.id != t.a && s.id != t.b)
                        continue;
                    var p = w.producers.Find(x => x.id == s.producerId);
                    if (p == null || IndustryCatalog.Output(p.kind) != t.cargo || p.inventory < 2 * b.Capacity(t) || !shown.Add(p.id * 2 + 1))
                        continue;
                    place = p;
                    return $"Train #{t.number} can't keep up: {p.inventory:N0} {IndustryCatalog.CargoName(t.cargo).ToLowerInvariant()} wait at {p.name}. Tap the train, then WAGONS, to carry more each trip.";
                }
            }
            // A train that has run long enough to judge (ten months' running costs) and still costs more than it earns.
            foreach (var t in w.trains)
            {
                var year = t.accounts.LastYear(w.tick);
                if (t.a == 0 || year.cost < 10 * b.RunningCost(t) || year.Profit >= 0 || !shown.Add(1000000 + t.id))
                    continue;
                var stop = w.stations.Find(s => s.id == t.a);
                place = stop == null ? null : w.producers.Find(p => p.id == stop.producerId);
                if (place == null)
                    continue;
                return $"Train #{t.number} lost ${-year.Profit:N0} this year: its line earns less than it costs. Tap it to try another destination, or sell it.";
            }
            // A highway service area the company can afford: the big buy once the network is built, paying every minute.
            for (int i = 0; i < w.intercityRoads.Count && !Tutorial.Saving(w); i++)
            {
                var road = w.intercityRoads[i];
                if (road.serviceOwned || !Roadside.Open(road))
                    continue;
                ProducerState a = w.producers.Find(p => p.id == road.a), z = w.producers.Find(p => p.id == road.b);
                int people = Residents(w, road.a) + Residents(w, road.b), price = ServiceSales.Price(road.serviceKind, people);
                if (a == null || z == null || w.money < price || !shown.Add(2000000 + i))
                    continue;
                place = a;
                return $"You can buy the {ServiceSales.Title(road.serviceKind).ToLowerInvariant()} on the {a.name} – {z.name} highway for ${price:N0}: it pays about ${ServiceSales.Income(road.serviceKind, people):N0} a minute. Tap it beside the road.";
            }
            // Money in the bank does nothing (unless the goal is to save it): once there is enough for a typical line, the next good one is named.
            if (w.money >= LineMoney && !Tutorial.Saving(w) && Tutorial.Suggested(w, out string from, out string to) && shown.Add(-1 - w.producers.FindIndex(p => p.name == from)))
            {
                place = w.producers.Find(p => p.name == from);
                return $"You have ${w.money:N0}, enough for another line. AUTO ROUTE suggests {from} → {to}.";
            }
            return null;
        }
        static int Residents(WorldState w, int producerId)
        {
            foreach (var c in w.cities)
                if (c.producerId == producerId)
                    return c.population;
            return 0;
        }
        /// <summary>Money that comfortably buys a typical AUTO ROUTE line (they run $15,000-$40,000).</summary>
        public const int LineMoney = 60000;
    }
}
