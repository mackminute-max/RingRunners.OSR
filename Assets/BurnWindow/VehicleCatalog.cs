using System;
using System.Collections.Generic;
using UnityEngine;

namespace BurnWindow
{
    internal sealed record Vehicle
    {
        internal readonly string Id;
        internal readonly string Name;
        internal readonly Discipline Discipline;
        internal readonly int Cost;
        internal readonly int RequiredLevel;
        internal readonly Color Paint;
        private readonly Func<GroundHandlingProfile> createGroundHandlingProfile;

        internal Vehicle(string id, string name, Discipline discipline, int cost, int requiredLevel, Color paint,
            Func<GroundHandlingProfile> createGroundHandlingProfile = null)
        {
            Id = id;
            Name = name;
            Discipline = discipline;
            Cost = cost;
            RequiredLevel = requiredLevel;
            Paint = paint;
            this.createGroundHandlingProfile = createGroundHandlingProfile;
        }

        internal GroundHandlingProfile CreateGroundHandlingProfile() => createGroundHandlingProfile?.Invoke();
        internal string ClassName => createGroundHandlingProfile?.Invoke().ClassName;
    }

    internal static class VehicleCatalog
    {
        private static readonly Vehicle[] All =
        {
            new("stratos-s4", "STRATOS S-4 KESTREL", Discipline.Atmospheric, 0, 1, new Color(.90f, .64f, .24f)),
            new("crius-u12", "CRIUS U-12 DOCKHAND", Discipline.Orbital, 0, 1, new Color(.71f, .76f, .83f)),
            new("van-rijn-vr80", HoverCourse.Chassis, Discipline.AntiGrav, 0, 1, new Color(.29f, .57f, .88f)),
            new("vanden-v240", GroundCourse.Car, Discipline.Ground, 0, 1, new Color(.549f, .125f, .169f), GroundHandlingProfile.Club),
            // Racing class. Free for now so it can be tested; PLACEHOLDER price and level.
            new("vanden-v990x", "Vanden V-990X", Discipline.Ground, 0, 1, new Color(.549f, .125f, .169f), GroundHandlingProfile.Racing),
            // Offroad class. Free for now so it can be tested; PLACEHOLDER price and level.
            new("vanden-v740r", "Vanden V-740R", Discipline.Ground, 0, 1, new Color(.549f, .125f, .169f), GroundHandlingProfile.Offroad),

            // PLACEHOLDER roster and prices, retune
            new("meridian-m7", "Meridian M-7 Skiff", Discipline.Atmospheric, 500, 2, new Color(.79f, .23f, .16f)),
            new("kessler-k3", "Kessler K-3 Courier", Discipline.Orbital, 600, 2, new Color(.25f, .66f, .39f)),
            new("van-rijn-vr95", "Van Rijn VR-95 Sprint", Discipline.AntiGrav, 600, 3, new Color(.62f, .35f, .83f)),
            new("vanden-v310", "Vanden V-310 Sport", Discipline.Ground, 800, 3, new Color(.88f, .36f, .13f), GroundHandlingProfile.Club)
        };

        internal static IEnumerable<Vehicle> For(Discipline discipline)
        {
            foreach (Vehicle vehicle in All)
                if (vehicle.Discipline == discipline)
                    yield return vehicle;
        }

        internal static Vehicle Find(string id)
        {
            foreach (Vehicle vehicle in All)
                if (vehicle.Id == id)
                    return vehicle;
            return null;
        }

        internal static Vehicle Stock(Discipline discipline)
        {
            // The first entry for each discipline is its stock vehicle.
            foreach (Vehicle vehicle in All)
                if (vehicle.Discipline == discipline)
                    return vehicle;
            throw new ArgumentOutOfRangeException(nameof(discipline));
        }
    }
}
