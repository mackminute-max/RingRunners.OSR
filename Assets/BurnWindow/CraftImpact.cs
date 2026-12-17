using UnityEngine;

namespace BurnWindow
{
    internal sealed class CraftImpact
    {
        internal int Damage { get; private set; }
        internal int Condition => Mathf.Clamp(initialWear + Damage, 0, 100);
        internal bool Crashed { get; private set; }
        internal bool ImmediateExplosion { get; private set; }
        internal int Revision { get; private set; }
        internal Vector3 Contact { get; private set; }
        internal Vector3 Direction { get; private set; }
        internal Vector3 WreckVelocity { get; private set; }
        internal float Strength { get; private set; }

        private int initialWear;

        internal void Reset(int wear)
        {
            initialWear = wear;
            Damage = Revision = 0;
            Crashed = ImmediateExplosion = false;
        }

        internal void Hit(Vector3 contact, Vector3 normal, Vector3 velocity, float strength, int damage = 0,
            bool crash = false, bool extreme = false)
        {
            if (Crashed)
                return;
            Contact = contact;
            Direction = normal;
            Strength = Mathf.Clamp01(strength);
            Damage = Mathf.Min(100, Damage + damage);
            Crashed = crash || Condition >= 100;
            ImmediateExplosion = extreme;
            WreckVelocity = Vector3.ProjectOnPlane(velocity, normal) * .67f + normal * 5f;
            if (Crashed)
                Damage = Mathf.Max(Damage, 100 - initialWear);
            Revision++;
        }

        internal void HitGate(GateImpact hit, Vector3 velocity, bool orbital)
        {
            float severe = orbital ? 65f : 132f;
            float extreme = orbital ? 95f : 184f;
            float intensity = hit.Speed / severe;
            int damage = Mathf.Clamp(Mathf.RoundToInt(hit.Speed * (orbital ? .48f : .28f)), 2, 45);
            Hit(hit.Surface, hit.Normal, velocity, intensity, damage,
                hit.Speed >= severe, hit.Speed >= extreme);
        }
    }
}
