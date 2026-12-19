using UnityEngine;

namespace BurnWindow
{
    // Sense of speed for the ground cars: field of view, streaks at the screen edges, drive whine and wind.
    internal sealed class GroundSpeedFx : MonoBehaviour
    {
        private const int Streaks = 46;
        private const float StreakStartSpeed = 28f;
        private const float FullSpeed = 90f;

        private float speed, labelUntil;
        private bool silent;
        private AudioSource drive, wind;

        // Vertical degrees. The old 68 to 102 degree range stretched cars and track at the bottom and edges of the
        // screen at speed, so the default is now 60 widening to 72; both are set in Settings.
        internal const int DefaultFieldOfView = 60;
        internal const int MinFieldOfView = 50;
        internal const int MaxFieldOfView = 80;
        internal const int DefaultBoost = 2;
        internal static readonly (string Name, float Degrees)[] Boosts =
            { ("Off", 0f), ("Low", 6f), ("Standard", 12f), ("High", 20f) };

        // Riding widens a little further at the top end: the bike sits lower and needs more sense of speed.
        internal static float FieldOfView(float speed, bool riding = false)
        {
            ControllerTuning settings = DevPanel.Settings;
            float rest = settings.FieldOfView;
            float boost = settings.ReducedEffects ? 0f : Boosts[settings.SpeedWidening].Degrees;
            float widening = boost * Mathf.Pow(Mathf.Clamp01(speed / 75f), .75f);
            if (riding)
                widening += boost * .5f * Mathf.Pow(Mathf.Clamp01((speed - 30f) / 60f), 1.5f);
            return rest + widening;
        }

        internal static void Show(Camera camera, float speed)
        {
            if (!camera.TryGetComponent(out GroundSpeedFx effects))
                effects = camera.gameObject.AddComponent<GroundSpeedFx>();
            effects.speed = speed;
        }

        // Name the view for a moment after it changes.
        internal static void Announce(Camera camera)
        {
            if (camera.TryGetComponent(out GroundSpeedFx effects))
                effects.labelUntil = Time.unscaledTime + 1.5f;
        }

        private void Awake()
        {
            silent = Application.isBatchMode || TrialVerification.Active;
            if (silent)
                return;
            if (FindAnyObjectByType<AudioListener>() == null)
                gameObject.AddComponent<AudioListener>();
            drive = BlackshoreAudio.Source(transform, "Ground drive whine", BlackshoreSounds.OrbitalEngine, true);
            wind = BlackshoreAudio.Source(transform, "Ground wind", BlackshoreSounds.Wind, true);
            drive.Play();
            wind.Play();
        }

        private void Update()
        {
            if (silent)
                return;
            float amount = Mathf.Clamp01(speed / FullSpeed);
            bool paused = Time.timeScale == 0f;
            drive.pitch = Mathf.Lerp(.55f, 1.9f, amount);
            drive.volume = paused ? 0f : Mathf.Lerp(.05f, .2f, amount);
            wind.pitch = Mathf.Lerp(.8f, 1.5f, amount);
            wind.volume = paused ? 0f : .35f * amount * amount;
        }

        private void OnGUI()
        {
            if (PauseMenu.FreeLookActive)
                return;
            if (Time.unscaledTime < labelUntil)
                RetroConsole.DrawText(new Rect(0f, Screen.height * .8f, Screen.width, 40f),
                    "CAMERA  /  " + GroundCamera.Name(GroundCamera.View), 22, RetroConsole.Amber, TextAnchor.MiddleCenter);
            float strength = Mathf.InverseLerp(StreakStartSpeed, FullSpeed, speed);
            if (strength <= 0f || DevPanel.Settings.ReducedEffects || Event.current.type != EventType.Repaint)
                return;

            // Draw beneath the race displays.
            GUI.depth = 20;
            Matrix4x4 matrix = GUI.matrix;
            Color color = GUI.color;
            var centre = new Vector2(Screen.width * .5f, Screen.height * .46f);
            float reach = centre.magnitude;
            for (int i = 0; i < Streaks; i++)
            {
                // A fixed spread of angles, each streak running outward and starting over.
                float seed = Mathf.Repeat(i * .618034f, 1f);
                float travel = Mathf.Repeat(Time.time * (1.1f + strength * 1.8f + seed) + seed * 7f, 1f);
                float angle = (i + seed) * 360f / Streaks;
                float distance = reach * Mathf.Lerp(.52f, 1.05f, travel);
                float length = reach * (.04f + .16f * strength) * (.4f + travel);
                GUI.color = new Color(.78f, .9f, 1f, .5f * strength * Mathf.Sin(travel * Mathf.PI));
                GUI.matrix = matrix;
                GUIUtility.RotateAroundPivot(angle, centre);
                GUI.DrawTexture(new Rect(centre.x + distance, centre.y, length, Mathf.Max(1f, Screen.height / 540f)),
                    Texture2D.whiteTexture);
            }
            GUI.matrix = matrix;
            GUI.color = color;
        }
    }
}
