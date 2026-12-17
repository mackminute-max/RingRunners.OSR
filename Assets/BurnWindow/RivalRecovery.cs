using System;
using UnityEngine;

namespace BurnWindow
{
    [Flags]
    internal enum RivalIncident
    {
        None = 0, CraftContact = 1, EnvironmentContact = 2, MissedGate = 4
    }

    internal sealed class RivalRecovery
    {
        private readonly float caution;
        private readonly float recoveryDepth;
        private float settleUntil;
        private int retryGate;
        private Vector2 returnLane;

        internal bool Returning { get; private set; }
        internal bool IsRetrying => retryGate >= 0;
        internal float TerrainClimb => Tune(.45f, .65f, .85f);
        internal bool IsSettling(float time) => time < settleUntil;

        internal RivalRecovery(int pilot, float recoveryDepth)
        {
            caution = RivalTemperament.For(pilot).RecoveryCaution;
            this.recoveryDepth = recoveryDepth;
            Reset();
        }

        internal void Reset()
        {
            Returning = false;
            retryGate = -1;
            settleUntil = 0f;
            returnLane = Vector2.zero;
        }

        internal void OnIncident(RivalIncident incident, float time)
        {
            bool contact = (incident & (RivalIncident.CraftContact | RivalIncident.EnvironmentContact)) != 0;
            float duration = contact ? Tune(.48f, .85f, 1.25f) : .25f;
            settleUntil = Mathf.Max(settleUntil, time + duration);
        }

        internal Vector3 Target(RaceGate gate, int gateIndex, Vector2 line, Vector3 position, float runThrough)
        {
            if (IsRetrying && retryGate != gateIndex)
            {
                retryGate = -1;
                Returning = false;
            }

            Vector3 local = Quaternion.Inverse(gate.Orientation) * (position - gate.Center);
            float resetDistance = Tune(38f, 42f, 48f);
            if (!Returning && local.z >= 0f)
            {
                Returning = true;
                retryGate = gateIndex;
                float side = Mathf.Sign(Mathf.Abs(local.x) > 3f ? local.x : line.x);
                float width = Tune(.10f, .18f, .31f);
                returnLane = new Vector2(side * gate.Width * width, Mathf.Clamp(line.y, -gate.Height * .18f, gate.Height * .18f));
            }
            else if (Returning && local.z <= -resetDistance)
            {
                Returning = false;
            }

            if (Returning)
            {
                float depth = Mathf.Max(resetDistance + 12f, recoveryDepth + Tune(0f, 0f, 6f));
                return gate.Center + gate.Orientation * new Vector3(returnLane.x, returnLane.y, -depth);
            }

            if (IsRetrying)
                line *= Tune(.68f, .12f, .32f);
            return gate.Center + gate.Orientation * new Vector3(line.x, line.y, runThrough);
        }

        internal float TitanPower(float power, float heading, float distance, float time)
        {
            if (Returning)
                power = Mathf.Min(power, Tune(-.29f, -.41f, -.50f));
            else if (IsRetrying && distance < 80f && heading < 47f)
                power = Mathf.Min(power, Tune(.77f, .58f, .40f));

            if (IsSettling(time))
                power = Mathf.Min(power, Tune(.56f, .24f, -.10f));
            return power;
        }

        internal float OrbitalPace(float pace, float distance, float time)
        {
            if (Returning)
                pace = Mathf.Min(pace, Tune(25f, 22f, 18f));
            else if (IsRetrying && distance < 80f)
                pace = Mathf.Min(pace, Tune(36f, 30f, 25f));

            if (IsSettling(time))
                pace = Mathf.Min(pace, Tune(33f, 25f, 19f));
            return pace;
        }

        private float Tune(float quick, float steady, float careful) => caution <= .5f ?
            Mathf.Lerp(quick, steady, caution * 2f) : Mathf.Lerp(steady, careful, (caution - .5f) * 2f);

        internal bool UseRetroBrake(Vector3 velocity, Vector3 toTarget, float time)
        {
            if (!Returning && !IsSettling(time))
                return false;
            float minSpeed = Tune(17f, 14f, 11f);
            float alignment = Tune(-.10f, .05f, .24f);
            return velocity.sqrMagnitude > minSpeed * minSpeed &&
                Vector3.Dot(velocity.normalized, toTarget.normalized) < alignment;
        }
    }
}
