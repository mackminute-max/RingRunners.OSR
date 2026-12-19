using UnityEngine;
using static BurnWindow.TrialHud;

namespace BurnWindow
{
    public sealed class VesperFreeRoam : MonoBehaviour, IRacePauseActions
    {
        private VesperCity city;
        private IGroundVehicle vehicle;
        private GroundSession groundSession;
        private Transform[] wheels;
        private float previousStep, recoverFor, rememberIn;
        private Vector3 safePosition;
        private Quaternion safeRotation;
        private bool riding, snap;
        private float smokeElapsed;
        private int smokeStage, connectorNode;
        private Vector3[] connector;
        private int FinishedStage => city.RampCount + 3;
        private GroundInput input;
        private bool Smoke => TrialVerification.CitySmoke;

        private void Awake()
        {
            groundSession = new GroundSession();
            previousStep = Time.fixedDeltaTime;
            Time.fixedDeltaTime = .01f;
            city = new VesperCity(transform);
            riding = TitanHub.GroundMotorcycle;
            Vehicle selected = CareerProfile.Current.SelectedVehicle(Discipline.Ground);
            (vehicle, _, wheels) = GroundTimeTrial.CreateVehicle(transform, city, riding, Contact, selected.Paint,
                riding ? null : selected.CreateGroundHandlingProfile(), groundSession);
            var lamp = new GameObject("Vehicle headlights", typeof(Light));
            lamp.transform.SetParent(vehicle.Body.transform, false);
            lamp.transform.SetLocalPositionAndRotation(new Vector3(0f, .66f, riding ? .87f : 2.28f),
                Quaternion.Euler(7.2f, 0f, 0f));
            Light headlight = lamp.GetComponent<Light>();
            headlight.type = LightType.Spot;
            headlight.spotAngle = 66f;
            headlight.innerSpotAngle = 32f;
            headlight.range = 83f;
            headlight.intensity = 4.35f;
            headlight.color = new Color(.70f, .88f, 1f);
            headlight.shadows = LightShadows.None;
            ResetToPlaza();
            if (Smoke)
            {
                Time.timeScale = 7f;
                if (!VerifyRoadLayout())
                    Fail("The street, freeway levels or their connections could not be driven.");
            }
        }

        private void OnDisable() => groundSession?.UpdateHaptics(false);

        private void OnDestroy()
        {
            groundSession?.End();
            Time.fixedDeltaTime = previousStep;
        }

        private void Update()
        {
            if (!DevPanel.BlocksControls && !Smoke)
                input = DevPanel.GroundEditorCapturesKeyboard ? default : GroundTimeTrial.ReadControls(riding);
        }

        private void FixedUpdate()
        {
            if (DevPanel.BlocksControls)
                return;

            float dt = Time.fixedDeltaTime;
            if (Smoke)
            {
                VerifyDrive(dt);
                return;
            }

            Vector3 position = vehicle.Body.position;
            Vector3 up = vehicle.Body.rotation * Vector3.up;
            bool overturned = Vector3.Dot(up, Vector3.up) < .34f || vehicle is MotorcycleDriving { Fallen: true };
            bool outside = position.y < -7f || Mathf.Abs(position.x) > VesperCity.CityLimit + 5f ||
                Mathf.Abs(position.z) > VesperCity.CityLimit + 5f;
            recoverFor = outside || overturned ? recoverFor + dt : 0f;
            if (recoverFor >= 1.35f)
                ResetVehicle(safePosition, safeRotation);

            rememberIn -= dt;
            if (rememberIn <= 0f && !outside && !overturned && up.y > .88f &&
                vehicle.Contacts == (riding ? 2 : 4) && city.ProbeSurface(position + Vector3.up * .64f, 1.9f, out RaycastHit road))
            {
                safePosition = road.point + Vector3.up * .29f;
                safeRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(vehicle.Body.rotation * Vector3.forward, road.normal),
                    road.normal);
                rememberIn = 2.6f;
            }
            vehicle.Step(input, dt);
        }

        private void LateUpdate()
        {
            groundSession.UpdateHaptics(!Smoke);
            vehicle.DrawWheels(wheels);
            city.UpdateLamps(vehicle.Body.position);
            Camera camera = city.Camera;
            Transform target = vehicle.Body.transform;
            Vector3 direction = Vector3.ProjectOnPlane(target.forward, Vector3.up).normalized;
            if (direction.sqrMagnitude < .25f)
                direction = Vector3.ProjectOnPlane(safeRotation * Vector3.forward, Vector3.up).normalized;
            Vector3 velocity = Vector3.ProjectOnPlane(vehicle.Body.linearVelocity, Vector3.up);
            if (velocity.sqrMagnitude > 36f && Vector3.Dot(velocity, direction) > 0f)
                direction = Vector3.Lerp(direction, velocity.normalized, .23f).normalized;
            Vector3 focus = target.position + Vector3.up * (riding ? 1.1f : 1.34f);
            Vector3 desired = focus - direction * 7.4f + Vector3.up * (riding ? 3.07f : 2.85f);
            if (Physics.Linecast(focus, desired, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) &&
                hit.collider.attachedRigidbody != vehicle.Body)
                desired = hit.point + hit.normal * .24f;
            float blend = snap ? 1f : 1f - Mathf.Exp((riding ? -11f : -22f) * Mathf.Min(.06f, Time.unscaledDeltaTime));
            bool switched = !Smoke && GroundCamera.ReadSwitch();
            if (Smoke || !GroundCamera.Place(camera, vehicle.Body, direction, riding, snap || switched))
            {
                Vector3 place = Vector3.Lerp(camera.transform.position, desired, switched ? 1f : blend);
                Quaternion view = Quaternion.LookRotation(focus + direction * 14.6f - place);
                camera.transform.SetPositionAndRotation(place, Quaternion.Slerp(camera.transform.rotation, view, blend));
            }
            camera.fieldOfView = Mathf.Lerp(camera.fieldOfView, GroundSpeedFx.FieldOfView(vehicle.Speed), blend);
            GroundSpeedFx.Show(camera, vehicle.Speed);
            if (switched)
                GroundSpeedFx.Announce(camera);
            snap = false;
        }

        private void OnGUI()
        {
            if (vehicle == null || PauseMenu.FreeLookActive)
                return;
            float scale = Mathf.Min(Screen.width / 1024f, Screen.height / 576f);
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            Rect banner = new(width - 350f, 19f, 326f, 35f);
            Title(banner, VesperCity.DistrictName(vehicle.Body.position), 22, RetroConsole.Ivory, TextAnchor.MiddleRight);
            Label(new Rect(banner.x, 52f, banner.width, 24f), "VESPER DOME  /  FREE ROAM", 16, RetroConsole.Amber,
                TextAnchor.MiddleRight);
            RaceHud.Ground.DrawGround(width, height, vehicle);
            GUI.matrix = previous;
        }

        private void Contact(Collision collision)
        {
            if (vehicle is MotorcycleDriving motorcycle)
                motorcycle.Hit(collision);
        }

        private void ResetToPlaza()
        {
            safePosition = city.Spawn;
            safeRotation = Quaternion.identity;
            ResetVehicle(safePosition, safeRotation);
        }

        private void ResetVehicle(Vector3 position, Quaternion rotation)
        {
            recoverFor = 0f;
            rememberIn = 1.1f;
            input = default;
            snap = true;
            vehicle.Reset(position, rotation);
            Physics.SyncTransforms();
        }

        private bool VerifyRoadLayout()
        {
            Physics.SyncTransforms();
            if (city.DeckCount != 14 || !city.VerifyConnections())
                return false;
            foreach (float height in new[] { 0f, 15f, 26f })
            {
                if (!city.ProbeSurface(new Vector3(0f, height + 2f, 0f), 3f, out RaycastHit hit) ||
                    Mathf.Abs(hit.point.y - height) > .12f)
                    return false;
            }
            if (!city.ProbeSurface(new Vector3(-429.1f, 2f, -387f), 3f, out RaycastHit sidewalk) ||
                Mathf.Abs(sidewalk.point.y - .19f) > .02f || !city.VerifySoffits() || !city.VerifyDistrictLights())
                return false;
            var districts = new System.Collections.Generic.HashSet<string>();
            foreach (Vector3 at in new[] { Vector3.zero, new(-540, 0, -540), new(-540, 0, 540), new(540, 0, 540), new(540, 0, -540) })
                districts.Add(VesperCity.DistrictName(at));
            return districts.Count == 5;
        }

        private void VerifyDrive(float dt)
        {
            if (smokeStage >= FinishedStage)
                return;

            smokeElapsed += dt;
            Vector3 position = vehicle.Body.position;
            if (smokeStage == FinishedStage - 1)
            {
                VerifyCurb(position, dt);
                return;
            }
            if (smokeStage >= 2)
            {
                VerifyConnector(position, dt);
                return;
            }
            if (smokeStage == 0 && smokeElapsed >= 6f)
            {
                if (position.z < 31f || vehicle.Speed < 12f ||
                    !city.ProbeSurface(new Vector3(-1500f, 5f, 0f), 5f, out RaycastHit entry))
                {
                    Fail($"Plaza drive stopped at {position}.");
                    return;
                }

                ResetVehicle(entry.point + Vector3.up * .28f, Quaternion.Euler(0f, 90f, 0f));
                smokeElapsed = 0f;
                smokeStage = 1;
            }
            else if (smokeStage == 1 && smokeElapsed >= 19f)
            {
                if (position.x < -1175f || position.y < 13.5f || vehicle.Contacts < 2 ||
                    VesperCity.DistrictName(position) == VesperCity.DistrictName(city.Spawn))
                {
                    Fail($"Freeway climb stopped at {position}, contacts {vehicle.Contacts}, speed {vehicle.Speed:F1}.");
                    return;
                }

                smokeStage = 2;
                StartConnector();
                return;
            }

            // Use a moderate city speed to keep this check on the same freeway approach for both vehicles.
            vehicle.Step(new GroundInput { Throttle = Mathf.Clamp01((30f - vehicle.Speed) * .22f) }, dt);
        }

        private void StartConnector()
        {
            smokeElapsed = 0f;
            connector = city.ConnectorPath(smokeStage - 2);
            connectorNode = 1;
            Vector3 forward = connector[1] - connector[0];
            ResetVehicle(connector[0] + Vector3.up * .29f, Quaternion.LookRotation(forward));
        }

        private void VerifyConnector(Vector3 position, float dt)
        {
            float look = 6f + vehicle.Speed * .32f;
            while (connectorNode < connector.Length - 1 && Vector3.Distance(position, connector[connectorNode]) < look)
                connectorNode++;

            Vector3 left = connector[^1] - position;
            if (left.sqrMagnitude < 78f && Mathf.Abs(left.y) < .85f && vehicle.Contacts >= 2)
            {
                smokeStage++;
                if (smokeStage == FinishedStage - 1)
                {
                    smokeElapsed = 0f;
                    ResetVehicle(new Vector3(-435.4f, .29f, -387f), Quaternion.Euler(0f, 90f, 0f));
                }
                else
                    StartConnector();
                return;
            }

            if (smokeElapsed > 68f)
            {
                Fail($"Connector {smokeStage - 1} stopped at {position}, node {connectorNode}/{connector.Length}, speed {vehicle.Speed:F1}, fallen {vehicle is MotorcycleDriving { Fallen: true }}.");
                return;
            }

            Vector3 direction = Vector3.ProjectOnPlane(vehicle.Body.rotation * Vector3.forward, Vector3.up);
            Vector3 target = Vector3.ProjectOnPlane(connector[connectorNode] - position, Vector3.up);
            float angle = Vector3.SignedAngle(direction, target, Vector3.up);
            float targetSpeed = Mathf.Lerp(17f, 7.5f, Mathf.InverseLerp(8f, 35f, Mathf.Abs(angle)));
            vehicle.Step(new GroundInput
            {
                Steer = Mathf.Clamp(angle / (riding ? 12f : 22f), -1f, 1f),
                Throttle = Mathf.Clamp01((targetSpeed - vehicle.Speed) * .39f + .12f),
                Brake = Mathf.Clamp01((vehicle.Speed - targetSpeed) * .48f)
            }, dt);
        }

        private void VerifyCurb(Vector3 position, float dt)
        {
            if (position.x >= -429.7f)
            {
                if (position.y is < .33f or > .85f || vehicle is MotorcycleDriving { Fallen: true })
                {
                    Fail($"Curb crossing lost control at {position}.");
                    return;
                }
                smokeStage = FinishedStage;
                Debug.Log($"VESPER DOME FREE ROAM SMOKE PASS: {(riding ? "MR-12" : "CR-04")} crossed the plaza, all {city.RampCount} connectors and a raised curb; four elevated roads, opaque soffits, and district lighting verified.");
                Application.Quit(0);
                return;
            }

            if (smokeElapsed > 6f)
            {
                Fail($"Could not mount the curb at {position}.");
                return;
            }

            vehicle.Step(new GroundInput { Throttle = Mathf.Clamp01((5.4f - vehicle.Speed) * .29f) }, dt);
        }

        private void Fail(string reason)
        {
            Debug.LogError("VESPER DOME FREE ROAM SMOKE FAIL: " + reason);
            smokeStage = FinishedStage;
            Application.Quit(1);
        }

        bool IRacePauseActions.CanRestart => true;
        string IRacePauseActions.ResultMessage => null;
        void IRacePauseActions.RestartRace() => ResetToPlaza();
        void IRacePauseActions.ReturnToRacingHub() => TitanHub.ReturnFromRace(TitanMode.ModifiedTrial, ChampionshipKind.Ground);
    }
}
