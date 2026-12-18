using UnityEngine;

namespace BurnWindow
{
    internal enum GroundView { Chase, LowChase, Hood }

    // The extra driving views. Each scene keeps its own standard chase camera and asks here for the others.
    internal static class GroundCamera
    {
        private const string Saved = "ground-camera-view";

        internal static GroundView View
        {
            get => (GroundView)Mathf.Clamp(PlayerPrefs.GetInt(Saved, 0), 0, 2);
            private set => PlayerPrefs.SetInt(Saved, (int)value);
        }

        internal static string Name(GroundView view) => view switch
        {
            GroundView.LowChase => "LOW CHASE",
            GroundView.Hood => "HOOD",
            _ => "CHASE"
        };

        // Triangle or C steps through the views. Returns true on the frame it changes.
        internal static bool ReadSwitch()
        {
            if (DevPanel.BlocksControls || DevPanel.GroundEditorCapturesKeyboard ||
                !(Input.GetKeyDown(KeyCode.C) || TrialInput.Pad?.buttonNorth.wasPressedThisFrame == true))
                return false;
            View = (GroundView)(((int)View + 1) % 3);
            return true;
        }

        // Places the camera for the low or hood view. Returns false when the standard chase camera is wanted.
        internal static bool Place(Camera camera, Rigidbody body, Vector3 heading, bool riding, bool snap)
        {
            GroundView view = View;
            Transform car = body.transform;
            if (view == GroundView.Hood)
            {
                // Fixed to the car, just above the nose, so only the front end is in the picture.
                // Each car model sets its own seat with a GroundCarView on the body.
                Vector3 seat = riding ? new Vector3(0f, 1.32f, .28f) : new Vector3(0f, 1.2f, .42f);
                float pitch = riding ? 7f : 4f;
                if (!riding && car.TryGetComponent(out GroundCarView carView))
                {
                    seat = carView.HoodSeat;
                    pitch = carView.HoodPitch;
                }
                camera.transform.SetPositionAndRotation(car.TransformPoint(seat),
                    car.rotation * Quaternion.Euler(pitch, 0f, 0f));
                return true;
            }
            if (view != GroundView.LowChase)
                return false;

            Vector3 focus = car.position + Vector3.up * (riding ? 1f : 1.05f);
            Vector3 desired = focus - heading * (riding ? 4f : 4.9f) + Vector3.up * (riding ? .65f : .6f);
            if (Physics.Linecast(focus, desired, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) &&
                hit.collider.attachedRigidbody != body)
                desired = hit.point + hit.normal * .25f;
            // Follows tightly: at speed a soft camera would trail far behind the car.
            float blend = snap ? 1f : 1f - Mathf.Exp(-30f * Mathf.Min(.05f, Time.unscaledDeltaTime));
            Vector3 place = Vector3.Lerp(camera.transform.position, desired, blend);
            Quaternion look = Quaternion.LookRotation(focus + heading * 9f - place);
            camera.transform.SetPositionAndRotation(place, Quaternion.Slerp(camera.transform.rotation, look, blend));
            return true;
        }
    }
}
