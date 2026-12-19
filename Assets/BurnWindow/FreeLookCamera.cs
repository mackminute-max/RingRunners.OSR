using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BurnWindow
{
    /// <summary>
    /// Pause menu free look: a fly camera for inspecting the track and cars while the race stays frozen.
    /// It copies the game camera's settings, switches the game cameras off, and turns them back on when it ends.
    /// Runs on unscaled time because the game is paused underneath it.
    /// </summary>
    internal sealed class FreeLookCamera : MonoBehaviour
    {
        private const float BaseSpeed = 12f;
        private const float StickLookRate = 120f;
        private const float MouseLookRate = .12f;

        private readonly List<Camera> switchedOff = new();
        private Camera view;
        private Vector3 startPosition;
        private float startYaw;
        private float startPitch;
        private float yaw;
        private float pitch;
        private float speedScale = 1f;
        private bool showHelp = true;

        internal Camera View => view;
        internal Vector3 StartPosition => startPosition;

        internal static FreeLookCamera Begin()
        {
            Camera source = null;
            foreach (Camera camera in Camera.allCameras)
                if (camera.targetTexture == null && (source == null || camera.depth > source.depth))
                    source = camera;

            var host = new GameObject("Free look camera");
            var freeLook = host.AddComponent<FreeLookCamera>();
            Camera view = host.AddComponent<Camera>();
            if (source != null)
            {
                view.CopyFrom(source);
                host.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            }
            view.targetTexture = null;
            view.depth = 100f;
            view.nearClipPlane = .05f;
            view.farClipPlane = Mathf.Max(view.farClipPlane, 6000f);
            freeLook.view = view;

            foreach (Camera camera in Camera.allCameras)
                if (camera != view && camera.targetTexture == null)
                {
                    camera.enabled = false;
                    freeLook.switchedOff.Add(camera);
                }

            Vector3 euler = host.transform.eulerAngles;
            freeLook.startPosition = host.transform.position;
            freeLook.startYaw = freeLook.yaw = euler.y;
            freeLook.startPitch = freeLook.pitch = Mathf.DeltaAngle(0f, euler.x);
            return freeLook;
        }

        internal void End()
        {
            foreach (Camera camera in switchedOff)
                if (camera != null)
                    camera.enabled = true;
            switchedOff.Clear();
            Destroy(gameObject);
        }

        private void Update()
        {
            Gamepad pad = TrialInput.Pad;
            Keyboard keys = Keyboard.current;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);

            if (Input.GetKeyDown(KeyCode.H) || pad?.buttonNorth.wasPressedThisFrame == true)
                showHelp = !showHelp;
            if (Input.GetKeyDown(KeyCode.R) || pad?.buttonSouth.wasPressedThisFrame == true)
            {
                yaw = startYaw;
                pitch = startPitch;
                transform.SetPositionAndRotation(startPosition, Quaternion.Euler(pitch, yaw, 0f));
                return;
            }
            float wheel = Mouse.current?.scroll.ReadValue().y ?? 0f;
            if (wheel != 0f)
                speedScale = Mathf.Clamp(speedScale * (wheel > 0f ? 1.25f : .8f), .1f, 10f);
            if (pad?.dpad.up.wasPressedThisFrame == true)
                speedScale = Mathf.Min(speedScale * 1.5f, 10f);
            if (pad?.dpad.down.wasPressedThisFrame == true)
                speedScale = Mathf.Max(speedScale / 1.5f, .1f);

            Vector2 look = (pad?.rightStick.ReadValue() ?? Vector2.zero) * (StickLookRate * dt);
            if (Mouse.current != null)
                look += Mouse.current.delta.ReadValue() * MouseLookRate;
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -89f, 89f);
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

            Vector2 move = pad?.leftStick.ReadValue() ?? Vector2.zero;
            float rise = (pad?.rightTrigger.ReadValue() ?? 0f) - (pad?.leftTrigger.ReadValue() ?? 0f);
            if (keys != null)
            {
                move.x += (keys.dKey.isPressed ? 1f : 0f) - (keys.aKey.isPressed ? 1f : 0f);
                move.y += (keys.wKey.isPressed ? 1f : 0f) - (keys.sKey.isPressed ? 1f : 0f);
                rise += (keys.eKey.isPressed ? 1f : 0f) - (keys.qKey.isPressed ? 1f : 0f);
            }
            move = Vector2.ClampMagnitude(move, 1f);
            rise = Mathf.Clamp(rise, -1f, 1f);

            float speed = BaseSpeed * speedScale;
            if (pad?.rightShoulder.isPressed == true || keys?.leftShiftKey.isPressed == true)
                speed *= 4f;
            if (pad?.leftShoulder.isPressed == true || keys?.leftCtrlKey.isPressed == true)
                speed *= .25f;
            Vector3 velocity = transform.forward * move.y + transform.right * move.x + Vector3.up * rise;
            transform.position += velocity * (speed * dt);
        }

        private void OnGUI()
        {
            if (!showHelp)
                return;
            float scale = Mathf.Min(Screen.width / 1100f, Screen.height / 650f);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            var bar = new Rect(0f, height - 92f, width, 92f);
            RetroConsole.Fill(bar, new Color(0f, 0f, 0f, .78f));
            RetroConsole.Fill(new Rect(0f, bar.y, width, 2f), RetroConsole.Amber);
            float x = Mathf.Max(24f, (width - 1052f) * .5f);
            Vector3 p = transform.position;
            TrialHud.Title(new Rect(x, bar.y + 10f, 300f, 26f), "FREE LOOK", 20, RetroConsole.Amber);
            TrialHud.Label(new Rect(x + 320f, bar.y + 10f, 732f, 26f),
                $"X {p.x:0.0}   Y {p.y:0.0}   Z {p.z:0.0}     SPEED  x{speedScale:0.0#}", 16, RetroConsole.Ivory,
                TextAnchor.MiddleRight);
            string controls = FrontEnd.UsingPad
                ? "L STICK  MOVE    R STICK  LOOK    R2 / L2  UP / DOWN    R1  FAST    L1  SLOW    D-PAD  SPEED    CROSS  RESET    TRIANGLE  HIDE    CIRCLE  BACK"
                : "WASD  MOVE    MOUSE  LOOK    E / Q  UP / DOWN    SHIFT  FAST    CTRL  SLOW    WHEEL  SPEED    R  RESET    H  HIDE    ESC  BACK";
            TrialHud.Label(new Rect(x, bar.y + 48f, 1052f, 26f), controls, 15, RetroConsole.Ivory);
            GUI.matrix = previous;
        }
    }
}
