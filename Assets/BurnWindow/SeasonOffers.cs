using System;

namespace BurnWindow
{
    internal static class SeasonOffers
    {
        internal const int NoOffer = 0;
        private const int MinOffersPerRound = 2;
        private const int MaxOffersPerRound = 3;

        internal sealed class Offer
        {
            internal readonly int Id;
            internal readonly string Label;
            internal readonly string Description;
            internal readonly int CleanFinishCredits;
            internal readonly int FinishReputation;
            internal readonly int FreeServices;

            internal Offer(int id, string label, string description, int cleanFinishCredits = 0,
                int finishReputation = 0, int freeServices = 0)
            {
                Id = id;
                Label = label;
                Description = string.Format(description, cleanFinishCredits, finishReputation);
                CleanFinishCredits = cleanFinishCredits;
                FinishReputation = finishReputation;
                FreeServices = freeServices;
            }
        }

        private static readonly Offer[] Table =
        {
            new(1, "Sponsor bonus", "+{0} credits for a collision-free finish.", cleanFinishCredits: 120),
            new(2, "Workshop discount", "Earn a free full service after the race.", freeServices: 1),
            new(3, "Manufacturer trial", "+{1} reputation for finishing the race.", finishReputation: 2)
        };
        private static readonly Offer[] HoverOffers = { Table[0], Table[2] };

        internal static Offer Find(int id) => Array.Find(Table, offer => offer.Id == id);

        internal static Offer[] Draw(int seasonId, int round, ChampionshipKind kind = ChampionshipKind.Titan)
        {
            var random = new Random(unchecked(seasonId * 397 ^ round));
            var pool = (Offer[])(kind == ChampionshipKind.Antigravity ? HoverOffers : Table).Clone();
            int count = Math.Min(pool.Length, random.Next(MinOffersPerRound, MaxOffersPerRound + 1));
            var offers = new Offer[count];
            for (int i = 0; i < count; i++)
            {
                int pick = random.Next(i, pool.Length);
                (pool[i], pool[pick]) = (pool[pick], pool[i]);
                offers[i] = pool[i];
            }
            return offers;
        }
    }
}
