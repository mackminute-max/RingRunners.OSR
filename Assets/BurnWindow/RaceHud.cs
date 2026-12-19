using UnityEngine;
using static BurnWindow.TrialHud;

namespace BurnWindow
{
    internal sealed class RaceHud
    {
        internal static readonly RaceHud Titan = new(
            new Color(.35f, .90f, 1f), new Color(.67f, .92f, 1f),
            new Color(.87f, .99f, 1f), new Color(.012f, .055f, .09f, .98f), new Color(.16f, .34f, .42f));
        internal static readonly RaceHud Orbital = new(
            new Color(.49f, 1f, .66f), new Color(.72f, .96f, .78f),
            new Color(.89f, 1f, .60f), new Color(.015f, .085f, .04f, .98f), new Color(.19f, .38f, .27f));

        internal static readonly RaceHud Antigravity = new(
            new Color(.44f, .94f, .93f), new Color(.67f, .88f, .87f),
            new Color(1f, .59f, .26f), new Color(.025f, .07f, .08f, .98f), new Color(.20f, .37f, .39f));

        internal static readonly RaceHud Ground = new(
            new Color(.62f, 1f, .59f), new Color(.78f, .91f, .71f),
            new Color(1f, .64f, .31f), new Color(.039f, .082f, .028f, .98f), new Color(.26f, .37f, .22f));

        private readonly Color phosphor;
        private readonly Color muted;
        private readonly Color alert;
        private readonly Color shadow;
        private readonly Color emptyMeter;
        private const float Margin = 20f;

        private RaceHud(Color phosphor, Color muted, Color alert, Color shadow, Color emptyMeter)
        {
            this.phosphor = phosphor;
            this.muted = muted;
            this.alert = alert;
            this.shadow = shadow;
            this.emptyMeter = emptyMeter;
        }

        internal void DrawRaceControl(float width, string name, TimedGates timing, TrialGhost ghost, ArcadeRace arcade)
        {
            const float centerWidth = 238f;
            float center = (width - centerWidth) * .5f;
            float rightWidth = Mathf.Min(340f, center - 2f * Margin);
            float right = width - rightWidth - Margin;
            bool orbital = this == Orbital;
            if (this == Ground)
            {
                DrawGroundTiming(timing);
                DrawGroundCenter(center, centerWidth, timing, arcade);
                DrawGroundStandings(ghost, arcade);
                return;
            }
            if (!orbital)
                Text(new Rect(right, 14, rightWidth, 25), name, 20, phosphor, TextAnchor.MiddleRight, title: true);
            Text(new Rect(right, 39, rightWidth, 43), TimeText(timing.AdjustedTime), 39, phosphor, TextAnchor.MiddleRight);

            ArcadeRace.Entry[] order = arcade?.Standings;
            int position = order == null ? 0 : System.Array.FindIndex(order, entry => entry.Index == 0) + 1;
            Field(center, "POSITION", order == null ? "SOLO" : $"{position:00} / {order.Length:00}");
            Field(center + centerWidth * .5f, "GATE", GateProgress(timing));
            if (timing.LapCount > 1)
            {
                Text(new Rect(center, 62, centerWidth, 21), $"LAP {timing.CurrentLap} / {timing.LapCount}",
                    15, phosphor, TextAnchor.MiddleCenter);
                int best = timing.BestLapIndex;
                if (best >= 0 && !timing.Finished && arcade?.Player.Retired != true)
                {
                    Text(new Rect(center, 83, centerWidth, 20), $"BEST LAP  {TimeText(timing.LapTime(best))}",
                        15, muted, TextAnchor.MiddleCenter);
                    int last = timing.CompletedLaps - 1;
                    if (timing.Elapsed - timing.LastLapAt < 3f)
                        Text(new Rect(center, 104, centerWidth, 22), $"LAP {last + 1}  {TimeText(timing.LapTime(last))}",
                            19, best == last ? alert : phosphor, TextAnchor.MiddleCenter);
                }
            }

            string penalty = !timing.Finished && timing.LastPenalty != null && timing.Elapsed - timing.LastPenaltyAt <= 3f
                ? timing.LastPenalty : "PENALTIES";
            Text(new Rect(right, 83, rightWidth, 19), $"{penalty}  +{timing.Penalty:0.00} s", 14,
                timing.Penalty > 0f ? alert : muted, TextAnchor.MiddleRight);
            float sectorWidth = rightWidth / 3f;
            for (int sector = 0; sector < 3; sector++)
            {
                string time = timing.CompletedSectors > sector ? TimeText(timing.SectorTime(sector)) : "—";
                Text(new Rect(right + sector * sectorWidth, 103, sectorWidth - 2f, 18),
                    $"S{sector + 1}  {time}", 12, muted, TextAnchor.MiddleRight);
            }

            float left = Margin;
            float standingsY = 15f;
            if (orbital)
            {
                RetroConsole.Panel(new Rect(Margin, 10, 278, order == null ? 65 : 84 + order.Length * 20));
                left += 10f;
                Text(new Rect(left, 17, 258, 25), name, 20, phosphor, title: true);
                standingsY = 45f;
            }

            if (order != null)
                DrawStandings(arcade, order, left, standingsY);
            else
            {
                string best = ghost?.SaveError ?? (ghost?.NewBest == true ? "NEW PERSONAL BEST" :
                    ghost?.Best == null ? "PERSONAL BEST  —" : $"PERSONAL BEST  {TimeText(ghost.Best.OfficialTime)}");
                Text(new Rect(left, standingsY + 1, orbital ? 258 : 310, 22), best, 15, phosphor);
            }
        }

        // Ground (Mack, 2026-12-19): no track name; the clock, penalties and splits sit top left above the
        // personal best or the race order, and the right side is left for the mini-map.
        private void DrawGroundTiming(TimedGates timing)
        {
            const float width = 300f;
            Text(new Rect(Margin, 10, width, 43), TimeText(timing.AdjustedTime), 39, phosphor);
            string penalty = !timing.Finished && timing.LastPenalty != null && timing.Elapsed - timing.LastPenaltyAt <= 3f
                ? timing.LastPenalty : "PENALTIES";
            Text(new Rect(Margin, 54, width, 19), $"{penalty}  +{timing.Penalty:0.00} s", 14,
                timing.Penalty > 0f ? alert : muted);
            const float sectorWidth = width / 3f;
            for (int sector = 0; sector < 3; sector++)
            {
                string time = timing.CompletedSectors > sector ? TimeText(timing.SectorTime(sector)) : "—";
                Text(new Rect(Margin + sector * sectorWidth, 74, sectorWidth - 4f, 18),
                    $"S{sector + 1}  {time}", 12, muted);
            }
        }

        private void DrawGroundCenter(float center, float centerWidth, TimedGates timing, ArcadeRace arcade)
        {
            ArcadeRace.Entry[] order = arcade?.Standings;
            int position = order == null ? 0 : System.Array.FindIndex(order, entry => entry.Index == 0) + 1;
            Field(center, "POSITION", order == null ? "SOLO" : $"{position:00} / {order.Length:00}");
            Field(center + centerWidth * .5f, "GATE", GateProgress(timing));
            if (timing.LapCount > 1)
            {
                Text(new Rect(center, 62, centerWidth, 21), $"LAP {timing.CurrentLap} / {timing.LapCount}",
                    15, phosphor, TextAnchor.MiddleCenter);
                int best = timing.BestLapIndex;
                if (best >= 0 && !timing.Finished && arcade?.Player.Retired != true)
                {
                    Text(new Rect(center, 83, centerWidth, 20), $"BEST LAP  {TimeText(timing.LapTime(best))}",
                        15, muted, TextAnchor.MiddleCenter);
                    int last = timing.CompletedLaps - 1;
                    if (timing.Elapsed - timing.LastLapAt < 3f)
                        Text(new Rect(center, 104, centerWidth, 22), $"LAP {last + 1}  {TimeText(timing.LapTime(last))}",
                            19, best == last ? alert : phosphor, TextAnchor.MiddleCenter);
                }
            }
        }

        private const float GroundStandingsTop = 102f;

        private void DrawGroundStandings(TrialGhost ghost, ArcadeRace arcade)
        {
            ArcadeRace.Entry[] order = arcade?.Standings;
            if (order != null)
                DrawStandings(arcade, order, Margin, GroundStandingsTop);
            else
            {
                string best = ghost?.SaveError ?? (ghost?.NewBest == true ? "NEW PERSONAL BEST" :
                    ghost?.Best == null ? "PERSONAL BEST  —" : $"PERSONAL BEST  {TimeText(ghost.Best.OfficialTime)}");
                Text(new Rect(Margin, GroundStandingsTop + 1, 310, 22), best, 15, phosphor);
            }
        }

        // The track map in the top right corner (Mack, 2026-12-19), clear of the centre position/gate block.
        internal Rect GroundMapRect(float width, float height)
        {
            const float centerRight = 238f * .5f + 12f;
            float size = Mathf.Clamp(Mathf.Min(height * .32f, width * .5f - centerRight - Margin), 120f, 190f);
            return new Rect(width - Margin - size, 12f, size, size);
        }

        internal TrackMiniMap CreateMiniMap(GroundCourse course) =>
            new(course, phosphor, new Color(shadow.r, shadow.g, shadow.b, .95f), Color.white);

        internal void DrawMiniMap(Rect rect, TrackMiniMap map, Vector3 player, Vector3[] rivals)
        {
            if (map == null || Event.current.type != EventType.Repaint)
                return;
            RetroConsole.Fill(rect, new Color(shadow.r, shadow.g, shadow.b, .42f));
            GUI.DrawTexture(rect, map.Texture);
            if (rivals != null)
                foreach (Vector3 rival in rivals)
                    map.Dot(rect, rival, 7f, shadow, alert);
            map.Dot(rect, player, 10f, shadow, phosphor);
        }

        private void Field(float x, string label, string value)
        {
            Text(new Rect(x, 15, 119, 18), label, 14, muted, TextAnchor.MiddleCenter);
            Text(new Rect(x, 33, 119, 30), value, 25, phosphor, TextAnchor.MiddleCenter);
        }

        private static string GateProgress(TimedGates timing, bool compact = false)
        {
            if (timing.Finished)
                return "CLEAR";
            if (timing.Next == 0)
                return "START";
            if (timing.Next == timing.Gates.Length - 1)
                return "FINISH";
            int next = timing.NextPhysicalGate;
            string gate = next == 0 ? "LINE" : $"{next:00}";
            if (compact)
                return timing.LapCount > 1 ? $"L{timing.CurrentLap} {gate}" : gate;
            int total = timing.LapCount > 1 ? timing.Layout.Length - 1 : timing.Gates.Length - 2;
            return next == 0 ? gate : $"{gate} / {total:00}";
        }

        private void DrawStandings(ArcadeRace arcade, ArcadeRace.Entry[] order, float x, float top)
        {
            Text(new Rect(x, top, 258, 21), arcade.Over ? "FINAL STANDINGS" : "RACE ORDER", 15, phosphor, title: true);
            Text(new Rect(x + 170, top + 23, 78, 16), arcade.Over ? "TIME" : "GATE", 12, muted, TextAnchor.MiddleRight);
            for (int i = 0; i < order.Length; i++)
            {
                ArcadeRace.Entry entry = order[i];
                float y = top + 40 + i * 20;
                bool player = entry.Index == 0;
                Color color = player ? phosphor : muted;
                Text(new Rect(x, y, 47, 19), player ? $"> {i + 1:00}" : $"  {i + 1:00}", 15, color);
                Text(new Rect(x + 56, y, 109, 19), ArcadeRace.Names[entry.Index], 15, color);
                string status = entry.Timing.Finished ? TimeText(entry.Timing.AdjustedTime) : entry.Retired ? "DNF" :
                    GateProgress(entry.Timing, compact: true);
                Text(new Rect(x + 167, y, 81, 19), status, 15, color, TextAnchor.MiddleRight);
            }
        }

        internal void DrawTitanFlight(float width, float height, RotorcraftFlight craft, float clearance)
        {
            DrawSpeed(width, height, "AIRSPEED", craft.Speed);
            float y = height - 124f;
            Row(y, "CLEARANCE", $"{clearance:F0} m");
            Row(y + 19, "FRAME WEAR", $"{craft.Impact.Condition}%", craft.Impact.Damage > 0);
            Row(y + 38, "BURST HEAT", $"{craft.Heat:P0}", craft.BurstLimited);
            bool empty = craft.BoostFuel <= .01f;
            Row(y + 57, "BOOST FUEL", $"{craft.BoostFuelFraction:P0}", craft.BoostFuelFraction < .24f);
            Meter(y + 80, craft.BoostFuelFraction, craft.BoostFuelFraction < .24f);
            if (empty || craft.BurstLimited)
                Text(new Rect(Margin, y + 89, 247, 19), empty ? "BOOST TANK EMPTY" : "BURST COOLING", 14, alert);
        }

        internal void DrawOrbitalFlight(float width, float height, ShuttleFlight craft, bool threatened, bool holding)
        {
            float speed = craft.Velocity.magnitude;
            const float rowHeight = 22f;
            const float blockWidth = 247f;
            float x = width - Margin - blockWidth;
            float y = height - 184f;
            DrawSpeed(width, y, "RELATIVE SPEED", speed);
            Row(x, y, rowHeight, "BRAKING DIST", $"{speed * speed / (2f * craft.BrakingAcceleration):F0} m");
            Row(x, y + 26, rowHeight, "MANEUVER Δv", $"{craft.UsableBudget:F0} m/s");
            Row(x, y + 52, rowHeight, "BRAKE RESERVE", $"{craft.Recovery:F0} m/s");
            Row(x, y + 78, rowHeight, "HULL", $"{100 - craft.HullDamage}%", craft.HullDamage >= 25);
            Row(x, y + 104, rowHeight, "PROPELLANT", $"{craft.PropellantFraction:P0}", craft.PropellantLow);
            Meter(y + 131, craft.PropellantFraction, craft.PropellantLow, x);
            if (threatened || holding || craft.PropellantLow)
            {
                string status = threatened ? "DEBRIS AHEAD" :
                    craft.OnBrakeReserve ? "BRAKE RESERVE ONLY" :
                    holding ? (craft.Velocity == Vector3.zero ? "POSITION HELD" : "BRAKING TO HOLD") :
                    "LOW PROPELLANT";
                Text(new Rect(x, y + 142, blockWidth, rowHeight), status, 14, threatened || craft.PropellantLow ? alert : phosphor);
            }
        }

        internal void DrawHover(float width, float height, HoverFlight craft, float rampDistance, string routeCue)
        {
            DrawSpeed(width, height, "SPEED", craft.Speed);
            bool warning = craft.Heat >= .78f || craft.Cooling;
            Row(height - 95, "BOOST HEAT", $"{craft.Heat:P0}", warning);
            Meter(height - 72, craft.Heat, warning);
            Row(height - 61, "SLIP", $"{craft.Slip:F0}°", craft.Slip > 24f);
            bool approaching = rampDistance >= 0f && rampDistance < 110f;
            bool fast = approaching && craft.Speed > 91f;
            string jump = craft.Airborne ? "LAND BETWEEN CYAN BEACONS" : craft.BottomingOut ? "COMPRESSION CONTACT" :
                fast ? $"LIFT FOR JUMP    {rampDistance:F0} m" : approaching ? $"JUMP APPROACH    {rampDistance:F0} m" : null;
            string cue = jump ?? routeCue;
            if (cue != null)
                Text(new Rect(width * .5f - 200f, height - 60f, 400, 23), cue, 17,
                    craft.BottomingOut || fast ? alert : phosphor, TextAnchor.MiddleCenter);
            if (craft.Cooling || craft.Boosting)
                Text(new Rect(Margin, height - 39, 247, 19), craft.Cooling ? "BOOST COOLING" : "BOOST ACTIVE", 14, warning ? alert : phosphor);
        }

        internal void DrawGround(float width, float height, IGroundVehicle vehicle)
        {
            DrawSpeed(width, height, "ROAD SPEED", vehicle.Speed * 3.6f, "km/h");
            Row(height - 106f, "GEAR", vehicle.Gear);
            Row(height - 84f, "ENGINE", $"{vehicle.EngineRpm:F0} RPM", vehicle.EngineRpm > 6500f);
            Meter(height - 62f, vehicle.EngineRpm / 7300f, vehicle.EngineRpm > 6500f);
            if (vehicle is MotorcycleDriving bike)
            {
                if (bike.Fallen) Row(height - 44f, "RIDER DOWN", "REJOINING", true);
                else if (bike.FrontLight) Row(height - 44f, "FRONT LIGHT", $"{Mathf.Abs(bike.Lean):F0}°", true);
                else if (bike.Tuck > .15f) Row(height - 44f, "RIDER TUCK", $"{bike.Tuck:P0}");
                else Row(height - 44f, "LEAN", $"{Mathf.Abs(bike.Lean):F0}°", Mathf.Abs(bike.Lean) > 45f);
            }
            else if (vehicle is GroundDriving car && car.RearSlip >= 9f)
                Row(height - 44f, "REAR SLIP", $"{car.RearSlip:F0}°", car.RearSlip > 19f);
        }

        private void DrawSpeed(float width, float height, string label, float speed, string units = "m/s")
        {
            float x = width - Margin - 263f;
            Text(new Rect(x, height - 117, 263, 20), label, 16, muted, TextAnchor.MiddleRight);
            Text(new Rect(x, height - 94, 210, 75), $"{Mathf.RoundToInt(speed):000}", 66, phosphor, TextAnchor.MiddleRight);
            Text(new Rect(x + 215, height - 47, 48, 22), units, 17, phosphor, TextAnchor.MiddleRight);
        }

        private void Row(float y, string key, string value, bool warning = false) => Row(Margin, y, 18f, key, value, warning);

        private void Row(float x, float y, float height, string key, string value, bool warning = false)
        {
            Text(new Rect(x, y, 141, height), key, 14, muted);
            Text(new Rect(x + 145, y, 102, height), value, 15, warning ? alert : phosphor, TextAnchor.MiddleRight);
        }

        private void Meter(float y, float fraction, bool warning, float x = Margin)
        {
            const int segments = 20;
            float fill = Mathf.Clamp01(fraction) * segments;
            for (int i = 0; i < segments; i++)
            {
                var cell = new Rect(x + i * 12.4f, y, 9.8f, 4f);
                RetroConsole.Fill(new Rect(cell.x - 1f, cell.y - 1f, cell.width + 2f, cell.height + 2f), shadow);
                RetroConsole.Fill(cell, i < fill ? (warning ? alert : phosphor) : emptyMeter);
            }
        }

        internal void DrawRaceState(float width, float height, TimedGates timing, ArcadeRace arcade, bool ready, bool crashed, string readyText = "READY TO LAUNCH")
        {
            float x = width * .5f - 177f;
            const float launchY = 71f;
            if (arcade?.Countdown > 0f && arcade.Armed)
            {
                int remaining = Mathf.CeilToInt(arcade.Countdown);
                for (int i = 0; i < 3; i++)
                    RetroConsole.Fill(new Rect(width * .5f - 32 + i * 24, launchY + 9, 15, 5),
                        i < remaining ? phosphor : shadow);
                return;
            }
            bool retired = crashed || arcade?.Player.Retired == true;
            if (!retired && !timing.Finished && !ready)
                return;
            float y = ready && !retired && !timing.Finished ? launchY : height * .20f;
            string title = crashed ? "CRAFT LOST   /   DNF" : retired ? "DID NOT FINISH" : timing.Finished ? $"FINISHED   {TimeText(timing.AdjustedTime)}" : readyText;
            Text(new Rect(x, y + 8, 354, 23), title, 18, phosphor, TextAnchor.MiddleCenter, title: true);
            if (arcade != null && !arcade.Over && (retired || timing.Finished))
                Text(new Rect(x, y + 34, 354, 19), "WAITING FOR REMAINING PILOTS", 14, muted, TextAnchor.MiddleCenter);
            if (timing.LapCount > 1 && (timing.Finished || retired))
                DrawLapResults(width, y + 58, timing);
        }

        internal bool DrawTimeTrialReturn(float width, float height, TimedGates timing, string resultMessage = null)
        {
            float y = height * .20f + (timing.LapCount > 1 ? 118f : 48f);
            string label = TrialInput.Pad == null ? "Return to Hub  [Enter]" : "Return to Hub  [Cross]";
            if (resultMessage != null)
                Text(new Rect(0, y + 38f, width, 23), resultMessage, 14, alert, TextAnchor.MiddleCenter);
            return RetroConsole.Button(new Rect(width * .5f - 120f, y, 240f, 35f), label, selected: true);
        }

        private void DrawLapResults(float width, float y, TimedGates timing)
        {
            // Long races squeeze the columns so every lap stays on screen.
            float column = Mathf.Min(132f, (width - 20f) / timing.LapCount);
            int labelSize = column < 100f ? 11 : 14;
            float left = (width - column * timing.LapCount) * .5f;
            int best = timing.BestLapIndex;
            for (int lap = 0; lap < timing.LapCount; lap++)
            {
                float x = left + column * lap;
                bool fastest = lap == best;
                Color color = fastest ? alert : phosphor;
                string label = fastest ? column < 100f ? $"L{lap + 1} BEST" : $"LAP {lap + 1} / BEST" : $"LAP {lap + 1}";
                string time = lap < timing.CompletedLaps ? TimeText(timing.LapTime(lap)) : "—";
                Text(new Rect(x, y, column, 20), label, labelSize, color, TextAnchor.MiddleCenter);
                Text(new Rect(x, y + 20, column, 28), time, column < 100f ? 15 : 23, color, TextAnchor.MiddleCenter);
            }
        }

        private void Text(Rect rect, string message, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool title = false)
        {
            RetroConsole.DrawText(rect, message, size, color, anchor, title, outline: shadow, scanlined: true);
        }
    }
}
