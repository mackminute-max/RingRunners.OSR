using UnityEngine;
using static BurnWindow.TrialHud;

namespace BurnWindow
{
    public sealed class ProvingGround : MonoBehaviour, IRacePauseActions
    {
        private static readonly Vector3 Spawn = new(0f, .27f, 0f);
        private IGroundVehicle vehicle;
        private GroundSession groundSession;
        private Camera chase;
        private Transform[] wheels;
        private GroundInput input;
        private float previousStep, smokeTime;
        private bool smoke, smokeFinished, snap;

        private void Awake()
        {
            groundSession = new GroundSession();
            previousStep = Time.fixedDeltaTime;
            Time.fixedDeltaTime = .01f;
            var course = new ProvingGroundCourse(transform);
            var cameraHost = new GameObject("Proving ground chase camera", typeof(Camera), typeof(AudioListener));
            cameraHost.transform.SetParent(transform, false);
            chase = cameraHost.GetComponent<Camera>();
            chase.clearFlags = CameraClearFlags.SolidColor;
            chase.backgroundColor = new Color(.55f, .48f, .42f);
            chase.nearClipPlane = .15f;
            chase.farClipPlane = 1200f;

            Vehicle selected = CareerProfile.Current.SelectedVehicle(Discipline.Ground);
            (vehicle, _, wheels) = GroundTimeTrial.CreateVehicle(transform, course, false, null, selected.Paint,
                selected.CreateGroundHandlingProfile(), groundSession);
            ResetToStart();
            smoke = TrialVerification.ProvingGroundSmoke;
            if (smoke)
                Time.timeScale = 6f;
        }

        private void OnDisable() => groundSession?.UpdateHaptics(false);

        private void OnDestroy()
        {
            groundSession?.End();
            Time.fixedDeltaTime = previousStep;
        }

        private void Update()
        {
            if (DevPanel.BlocksControls || smoke)
                return;
            if (DevPanel.GroundEditorCapturesKeyboard)
            {
                input = default;
                return;
            }
            if (TrialInput.Back && TrialInput.HasMenu)
            {
                ReturnToHub();
                return;
            }
            if (Input.GetKeyDown(KeyCode.R))
                ResetToStart();
            input = GroundTimeTrial.ReadControls(false);
        }

        private void FixedUpdate()
        {
            if (DevPanel.BlocksControls)
                return;
            float dt = Time.fixedDeltaTime;
            Vector3 position = vehicle.Body.position;
            if (smoke)
            {
                if (smokeFinished)
                    return;
                smokeTime += dt;
                if (position.y < -.1f || smokeTime >= 4f)
                {
                    smokeFinished = true;
                    bool passed = position.y >= -.1f && position.z - Spawn.z > 10f && vehicle.Contacts >= 2;
                    if (passed)
                        Debug.Log($"PROVING GROUND SMOKE PASS: drove to {position} with {vehicle.Contacts} wheel contacts.");
                    else
                        Debug.LogError($"PROVING GROUND SMOKE FAIL: ended at {position} with {vehicle.Contacts} wheel contacts.");
                    Application.Quit(passed ? 0 : 1);
                    return;
                }
                vehicle.Step(new GroundInput { Throttle = 1f }, dt);
                return;
            }

            if (position.y < -3f)
                ResetToStart();
            vehicle.Step(input, dt);
        }

        private void LateUpdate()
        {
            groundSession.UpdateHaptics(!smoke);
            vehicle.DrawWheels(wheels);
            Rigidbody body = vehicle.Body;
            Vector3 direction = Vector3.ProjectOnPlane(body.transform.forward, Vector3.up).normalized;
            if (direction.sqrMagnitude < .25f)
                direction = Vector3.forward;
            Vector3 velocity = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
            if (velocity.sqrMagnitude > 36f && Vector3.Dot(velocity, direction) > 0f)
                direction = Vector3.Lerp(direction, velocity.normalized, .23f).normalized;
            Vector3 focus = body.transform.position + Vector3.up * 1.34f;
            Vector3 desired = focus - direction * 7.4f + Vector3.up * 2.85f;
            if (Physics.Linecast(focus, desired, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) &&
                hit.collider.attachedRigidbody != body)
                desired = hit.point + hit.normal * .24f;
            float blend = snap ? 1f : 1f - Mathf.Exp(-22f * Mathf.Min(.06f, Time.unscaledDeltaTime));
            bool switched = !smoke && GroundCamera.ReadSwitch();
            if (smoke || !GroundCamera.Place(chase, body, direction, false, snap || switched))
            {
                Vector3 place = Vector3.Lerp(chase.transform.position, desired, switched ? 1f : blend);
                Quaternion view = Quaternion.LookRotation(focus + direction * 14.6f - place);
                chase.transform.SetPositionAndRotation(place, Quaternion.Slerp(chase.transform.rotation, view, blend));
            }
            chase.fieldOfView = Mathf.Lerp(chase.fieldOfView, GroundSpeedFx.FieldOfView(vehicle.Speed), blend);
            GroundSpeedFx.Show(chase, vehicle.Speed);
            if (switched)
                GroundSpeedFx.Announce(chase);
            snap = false;
        }

        private void OnGUI()
        {
            if (PauseMenu.FreeLookActive)
                return;
            float scale = Mathf.Min(Screen.width / 1024f, Screen.height / 576f);
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            Title(new Rect(width - 350f, 19f, 326f, 35f), "PROVING GROUND", 22, RetroConsole.Ivory, TextAnchor.MiddleRight);
            Label(new Rect(width - 350f, 52f, 326f, 24f), "R  RESET   /   ESC  RACING HUB", 16, RetroConsole.Amber,
                TextAnchor.MiddleRight);
            RaceHud.Ground.DrawGround(width, height, vehicle);
            GUI.matrix = previous;
        }

        private void ResetToStart()
        {
            input = default;
            snap = true;
            vehicle.Reset(Spawn, Quaternion.identity);
            Physics.SyncTransforms();
        }

        private static void ReturnToHub() => TitanHub.ReturnFromRace(TitanMode.ModifiedTrial, ChampionshipKind.Ground);
        bool IRacePauseActions.CanRestart => true;
        string IRacePauseActions.ResultMessage => null;
        void IRacePauseActions.RestartRace() => ResetToStart();
        void IRacePauseActions.ReturnToRacingHub() => ReturnToHub();
    }
}
