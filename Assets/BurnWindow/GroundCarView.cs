using UnityEngine;

namespace BurnWindow
{
    // Per-model camera settings, added to the car body by whichever code builds its visual model.
    // GroundCamera reads it for the hood view; cars without one use GroundCamera's defaults.
    internal sealed class GroundCarView : MonoBehaviour
    {
        // Hood camera position in the car body's local space (metres) and its downward pitch (degrees).
        public Vector3 HoodSeat = new(0f, 1.2f, .42f);
        public float HoodPitch = 4f;

        internal static GroundCarView Add(GameObject body, Vector3 hoodSeat, float hoodPitch)
        {
            if (!body.TryGetComponent(out GroundCarView view))
                view = body.AddComponent<GroundCarView>();
            view.HoodSeat = hoodSeat;
            view.HoodPitch = hoodPitch;
            return view;
        }
    }
}
