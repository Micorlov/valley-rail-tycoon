using System.Collections.Generic;
namespace ValleyRail.Core
{
    /// <summary>
    /// Events that keep a running railway lively, at a place one of the player's trains delivers to: a boom pays double for
    /// its deliveries for a few game minutes; a request asks for a couple of trainloads there within a time limit and pays
    /// a bonus when they arrive (more wagons help). One runs at a time, with a quiet spell between. Everything lives in
    /// WorldState, so an event survives a save.
    /// </summary>
    public static class Booms
    {
        public const int Ticks = 3 * 1200, RequestTicks = 5 * 1200, Gap = 6 * 1200, Multiplier = 2;
        public static bool Active(WorldState w) => w.boomProducer != 0 && w.tick < w.boomUntil;
        public static bool RequestActive(WorldState w) => w.requestProducer != 0 && w.tick < w.requestUntil && w.requestDone < w.requestUnits;
        /// <summary>True once the quiet spell after the last event (or the game's first minutes) has passed.</summary>
        public static bool Due(WorldState w) => !Active(w) && w.requestProducer == 0 && w.tick >= System.Math.Max(w.boomUntil, w.requestUntil) + Gap;
        /// <summary>A delivery's pay at <paramref name="producerId"/>: doubled there while its boom lasts.</summary>
        public static int Pay(WorldState w, int producerId, int revenue) => Active(w) && producerId == w.boomProducer ? revenue * Multiplier : revenue;
        /// <summary>Starts a boom at one of the places running trains deliver to (picked by <paramref name="seed"/>); null when there is none.</summary>
        public static ProducerState Start(WorldState w, int seed)
        {
            var places = Places(w);
            if (places.Count == 0)
                return null;
            var place = places[(seed & int.MaxValue) % places.Count].place;
            w.boomProducer = place.id;
            w.boomUntil = w.tick + Ticks;
            return place;
        }
        /// <summary>
        /// Starts a request for the chosen train's cargo at its stop there, within <see cref="RequestTicks"/>, for
        /// <paramref name="reward"/>: sized by <see cref="Fair"/> so the line can meet it. Null when no train delivers anywhere.
        /// </summary>
        public static ProducerState Request(WorldState w, Balance b, int seed, int reward)
        {
            var places = Places(w);
            if (places.Count == 0)
                return null;
            var (place, train) = places[(seed & int.MaxValue) % places.Count];
            w.requestProducer = place.id;
            w.requestCargo = (int)train.cargo;
            w.requestUnits = Fair(w, b, train, place);
            w.requestDone = 0;
            w.requestReward = reward;
            w.requestUntil = w.tick + RequestTicks;
            return place;
        }
        /// <summary>Counts a delivery towards the request under way (CargoService.Unload calls it).</summary>
        public static void Delivered(WorldState w, int producerId, Cargo cargo, int units)
        {
            if (RequestActive(w) && producerId == w.requestProducer && (int)cargo == w.requestCargo)
                w.requestDone += units;
        }
        /// <summary>
        /// Ends a request that is met (pays and returns its reward) or out of time (returns -1); 0 while one runs or none
        /// does. Either way the quiet spell starts now.
        /// </summary>
        public static int Settle(WorldState w)
        {
            if (w.requestProducer == 0 || RequestActive(w))
                return 0;
            bool met = w.requestDone >= w.requestUnits;
            int paid = met ? w.requestReward : -1;
            if (met)
            {
                EconomyService.Credit(w, w.requestReward, false);
                w.requestsMet++;
            }
            w.requestProducer = 0;
            w.requestUntil = w.tick;
            return paid;
        }
        /// <summary>
        /// About 70% (50% for passengers) of what the line can bring to <paramref name="place"/> in a request's time: the smaller
        /// of what its far end holds and makes meanwhile (shared between the trains loading there), and what the train carries
        /// in that many round trips. A multiple of 10, at least 10.
        /// </summary>
        public static int Fair(WorldState w, Balance b, TrainState t, ProducerState place)
        {
            int length = 0;
            foreach (var step in t.path)
                length += step.length;
            foreach (var step in t.returnPath)
                length += step.length;
            long roundTrip = System.Math.Max(1, length * 20L / System.Math.Max(1, b.speed[t.model]) + 2L * b.dwellTicks);
            long carried = RequestTicks / roundTrip * (long)b.Capacity(t);
            StationState far = null;
            foreach (var s in w.stations)
                if ((s.id == t.a || s.id == t.b) && s.producerId != place.id)
                    far = s;
            var source = far == null ? null : w.producers.Find(p => p.id == far.producerId);
            long supply = source == null ? carried : source.inventory + (long)(source.kind == ProducerKind.Town ? source.production : b.CargoProduction(t.cargo)) * RequestTicks / 1200;
            // A town's queue (and any place's stock) is shared by every train that loads that cargo there.
            if (source != null)
                supply /= System.Math.Max(1, Loading(w, source, t.cargo));
            // Passengers spread over every destination their town links to (and some take the road), so they ask for less.
            long units = System.Math.Min(carried, supply) * (t.cargo == Cargo.Passengers ? 5 : 7) / 10 / 10 * 10;
            return (int)System.Math.Max(10, System.Math.Min(units, 100000));
        }
        static int Loading(WorldState w, ProducerState source, Cargo cargo)
        {
            int n = 0;
            foreach (var t in w.trains)
                if (t.a != 0 && t.cargo == cargo)
                    foreach (var s in w.stations)
                        if (s.producerId == source.id && (s.id == t.a || s.id == t.b))
                        {
                            n++;
                            break;
                        }
            return n;
        }
        static List<(ProducerState place, TrainState train)> Places(WorldState w)
        {
            var places = new List<(ProducerState, TrainState)>();
            foreach (var t in w.trains)
            {
                // A train whose route is broken delivers nothing, so it cannot carry an event (or size a request).
                if (t.a == 0 || t.path.Count == 0 || t.state == ServiceState.InvalidRoute)
                    continue;
                foreach (var s in w.stations)
                {
                    if (s.id != t.a && s.id != t.b)
                        continue;
                    var p = w.producers.Find(x => x.id == s.producerId);
                    if (p != null && MapDefinition.Accepts(p.kind, t.cargo) && !places.Exists(e => e.Item1 == p))
                        places.Add((p, t));
                }
            }
            return places;
        }
    }
}
