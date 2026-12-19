using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace BurnWindow
{
    /// <summary>
    /// -front-end-smoke: drives the Ground main menu, pause menu, free look and dev tools with a virtual controller.
    /// Main menu shows only Ground modes; Time Trial launches; Start pauses; free look moves a separate camera and
    /// restores the game camera; Dev tools opens and closes the handling panel; the delete row needs a second press;
    /// Quit returns to the Time Trial page; Quick Race and Free Roam launch from the menu.
    /// </summary>
    internal sealed class FrontEndVerification : MonoBehaviour
    {
        private static bool started;
        private Gamepad pad;

        internal static void Begin()
        {
            if (started)
                return;
            started = true;
            var runner = new GameObject("Front end verification", typeof(FrontEndVerification));
            DontDestroyOnLoad(runner);
        }

        private IEnumerator Start()
        {
            pad = InputSystem.AddDevice<Gamepad>();
            pad.MakeCurrent();
            yield return Frames(4);

            RacingMenu menu = RacingMenu.Instance;
            if (menu == null)
            {
                Fail("The racing menu did not open at boot.");
                yield break;
            }
            string labels = string.Join(",", RacingMenu.EntryLabels);
            if (labels != "Career,Quick Race,Time Trial,Free Roam,Garage,Options,Quit" ||
                GameObject.Find("Racing hub") != null)
            {
                Fail("The main menu shows something other than the Ground modes: " + labels);
                yield break;
            }
            if (!CareerProfile.Current.arrived)
            {
                Fail("A new profile was not registered for Ground racing.");
                yield break;
            }

            // Career page previews the Ground championship.
            yield return Press(GamepadButton.South);
            if (!menu.InPage || menu.Current != RacingMenu.Page.Career || menu.PageRowIndex("Enter round 1") != 0)
            {
                Fail("Career did not open the Ground championship page.");
                yield break;
            }
            yield return Press(GamepadButton.East);
            if (menu.InPage)
            {
                Fail("Circle did not leave the Career page.");
                yield break;
            }

            // Garage lists Ground cars only.
            yield return Press(GamepadButton.DpadDown, 4);
            yield return Press(GamepadButton.South);
            if (menu.Current != RacingMenu.Page.Garage || menu.PageRowIndex("Vanden V-990X") < 0)
            {
                Fail("The Garage did not list the Ground cars.");
                yield break;
            }
            yield return Press(GamepadButton.East);

            // Main menu Options is the pause menu without race actions; the delete row needs a second press.
            yield return Press(GamepadButton.Start);
            if (!PauseMenu.IsOpen || PauseMenu.SectionIndex("Resume") >= 0 || PauseMenu.SectionIndex("Settings") != 0)
            {
                Fail("Options did not open from the main menu.");
                yield break;
            }
            yield return Press(GamepadButton.South);
            int delete = PauseMenu.PageRowIndex("Delete saved game");
            yield return Press(GamepadButton.DpadDown, delete);
            yield return Press(GamepadButton.South);
            if (!PauseMenu.DeleteArmed || !PauseMenu.IsOpen || RacingMenu.Instance != menu)
            {
                Fail("The first press on Delete saved game did not ask for confirmation, or deleted at once.");
                yield break;
            }
            yield return Press(GamepadButton.DpadUp);
            if (PauseMenu.DeleteArmed)
            {
                Fail("Moving off Delete saved game did not cancel it.");
                yield break;
            }
            yield return Press(GamepadButton.East);
            yield return Press(GamepadButton.East);
            if (PauseMenu.IsOpen || menu.InPage)
            {
                Fail("Circle did not close Options back to the main menu.");
                yield break;
            }

            // Time Trial from the Garage row: up two.
            yield return Press(GamepadButton.DpadUp, 2);
            yield return Press(GamepadButton.South);
            if (menu.Current != RacingMenu.Page.TimeTrial || menu.PageRowLabel(0) != "Start time trial")
            {
                Fail("Time Trial did not open its setup page.");
                yield break;
            }
            yield return Press(GamepadButton.South);
            yield return WaitForScene(TrialCourses.CopperRidge);
            if (SceneManager.GetActiveScene().name != TrialCourses.CopperRidge)
            {
                Fail("Start time trial did not load the track.");
                yield break;
            }
            yield return new WaitForSecondsRealtime(1.5f);

            yield return VerifyPause();
            if (failed)
                yield break;

            yield return WaitForScene(TrialCourses.Menu);
            yield return Frames(4);
            menu = RacingMenu.Instance;
            if (menu == null || !menu.InPage || menu.Current != RacingMenu.Page.TimeTrial || Time.timeScale != 1f || AudioListener.pause)
            {
                Fail("Quit to main menu did not come back to the Time Trial page with the game running.");
                yield break;
            }

            // Quick Race.
            yield return Press(GamepadButton.East);
            yield return Press(GamepadButton.DpadUp);
            yield return Press(GamepadButton.South);
            if (menu.Current != RacingMenu.Page.QuickRace || menu.PageRowLabel(0) != "Start race")
            {
                Fail("Quick Race did not open its setup page.");
                yield break;
            }
            yield return Press(GamepadButton.South);
            yield return WaitForScene(TrialCourses.CopperRidge);
            if (SceneManager.GetActiveScene().name != TrialCourses.CopperRidge)
            {
                Fail("Start race did not load the track.");
                yield break;
            }
            yield return new WaitForSecondsRealtime(1f);
            yield return QuitToMenu();
            menu = RacingMenu.Instance;
            if (menu == null || menu.Current != RacingMenu.Page.QuickRace)
            {
                Fail("Quick Race did not return to its page.");
                yield break;
            }

            // Free Roam.
            yield return Press(GamepadButton.East);
            yield return Press(GamepadButton.DpadDown, 2);
            yield return Press(GamepadButton.South);
            yield return Press(GamepadButton.South);
            yield return WaitForScene(TrialCourses.VesperDome);
            if (SceneManager.GetActiveScene().name != TrialCourses.VesperDome)
            {
                Fail("Drive Vesper Dome did not load the city.");
                yield break;
            }
            yield return new WaitForSecondsRealtime(1f);
            yield return QuitToMenu();
            if (RacingMenu.Instance == null || RacingMenu.Instance.Current != RacingMenu.Page.FreeRoam)
            {
                Fail("Free Roam did not return to its page.");
                yield break;
            }

            Debug.Log("FRONT END SMOKE PASS");
            Application.Quit(0);
        }

        private bool failed;

        private IEnumerator VerifyPause()
        {
            yield return Press(GamepadButton.Start);
            if (!PauseMenu.IsOpen || Time.timeScale != 0f || !AudioListener.pause || !DevPanel.BlocksControls ||
                PauseMenu.SectionIndex("Resume") != 0 || PauseMenu.SectionIndex("FreeLook") < 0)
            {
                Fail("Start did not pause the race and open the pause menu.");
                yield break;
            }

            // Free look.
            Camera gameCamera = null;
            foreach (Camera camera in Camera.allCameras)
                if (camera.targetTexture == null && (gameCamera == null || camera.depth > gameCamera.depth))
                    gameCamera = camera;
            yield return Press(GamepadButton.DpadDown, PauseMenu.SectionIndex("FreeLook"));
            yield return Press(GamepadButton.South);
            FreeLookCamera freeLook = PauseMenu.FreeLook;
            if (freeLook == null || freeLook.View == null || !freeLook.View.enabled || (gameCamera != null && gameCamera.enabled) ||
                Time.timeScale != 0f)
            {
                Fail("Free look did not take over from the game camera with the race still paused.");
                yield break;
            }
            Vector3 start = freeLook.transform.position;
            Quaternion startRotation = freeLook.transform.rotation;
            InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = Vector2.up, rightStick = Vector2.right, rightTrigger = 1f });
            yield return new WaitForSecondsRealtime(1f);
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return Frames(2);
            float moved = Vector3.Distance(start, freeLook.transform.position);
            float turned = Quaternion.Angle(startRotation, freeLook.transform.rotation);
            if (moved < .5f || turned < 2f || freeLook.transform.position.y <= start.y)
            {
                Fail($"Free look did not fly with the sticks (moved {moved:0.00} m, turned {turned:0.0} deg).");
                yield break;
            }
            yield return Press(GamepadButton.South);
            if (Vector3.Distance(freeLook.transform.position, freeLook.StartPosition) > .01f)
            {
                Fail("Cross did not reset the free look view.");
                yield break;
            }
            yield return Press(GamepadButton.East);
            if (PauseMenu.FreeLookActive || !PauseMenu.IsOpen || (gameCamera != null && !gameCamera.enabled) || Time.timeScale != 0f)
            {
                Fail("Circle did not return from free look to the pause menu with the game camera back on.");
                yield break;
            }

            // Dev tools: the handling panel opens on top and Circle comes back to the pause menu.
            int dev = PauseMenu.SectionIndex("DevTools");
            yield return Press(GamepadButton.DpadDown, dev - PauseMenu.SelectedSection);
            yield return Press(GamepadButton.South);
            if (!PauseMenu.InPage || PauseMenu.SectionName != "DevTools")
            {
                Fail("Dev tools did not open.");
                yield break;
            }
            yield return Press(GamepadButton.DpadDown, PauseMenu.PageRowIndex("Car handling tuning"));
            yield return Press(GamepadButton.South);
            if (!DevPanel.TuningOpen)
            {
                Fail("Car handling tuning did not open the handling panel.");
                yield break;
            }
            yield return Press(GamepadButton.East);
            if (DevPanel.TuningOpen || !PauseMenu.IsOpen || !PauseMenu.InPage || Time.timeScale != 0f)
            {
                Fail("Closing the handling panel did not return to Dev tools with the race paused.");
                yield break;
            }
            yield return Press(GamepadButton.East);
            yield return Press(GamepadButton.Start);
            if (PauseMenu.IsOpen || DevPanel.BlocksControls || Time.timeScale != 1f || AudioListener.pause)
            {
                Fail("Start did not resume the race.");
                yield break;
            }

            // Every anti-aliasing mode renders the track without errors.
            string renderError = null;
            void Watch(string text, string stack, LogType type)
            {
                if (type is LogType.Error or LogType.Exception or LogType.Assert || text.StartsWith("Post-process anti-aliasing"))
                    renderError ??= text;
            }
            Application.logMessageReceived += Watch;
            AntiAliasingMode original = DevPanel.Settings.AntiAliasing;
            for (var mode = AntiAliasingMode.Off; mode <= AntiAliasingMode.Taa; mode++)
            {
                DevPanel.Settings.AntiAliasing = mode;
                Smoothing.Apply();
                yield return Frames(12);
                bool post = mode >= AntiAliasingMode.Fxaa;
                foreach (Camera camera in Camera.allCameras)
                {
                    if (camera.targetTexture != null)
                        continue;
                    var layer = camera.GetComponent<UnityEngine.Rendering.PostProcessing.PostProcessLayer>();
                    bool active = layer != null && layer.enabled;
                    if (active != post || camera.allowMSAA != (mode is AntiAliasingMode.Msaa2 or AntiAliasingMode.Msaa4 or AntiAliasingMode.Msaa8))
                        renderError ??= $"{Smoothing.Name(mode)} was not applied to {camera.name}.";
                }
            }
            DevPanel.Settings.AntiAliasing = original;
            Smoothing.Apply();
            Application.logMessageReceived -= Watch;
            if (renderError != null)
            {
                Fail("Anti-aliasing check: " + renderError);
                yield break;
            }
            yield return QuitToMenu();
        }

        private IEnumerator QuitToMenu()
        {
            yield return Press(GamepadButton.Start);
            int quit = PauseMenu.SectionIndex("Quit");
            if (!PauseMenu.IsOpen || quit < 0)
            {
                Fail("The pause menu had no Quit to main menu.");
                yield break;
            }
            yield return Press(GamepadButton.DpadDown, quit);
            yield return Press(GamepadButton.South);
            yield return WaitForScene(TrialCourses.Menu);
            yield return Frames(4);
        }

        private IEnumerator Press(GamepadButton button, int count = 1)
        {
            for (int i = 0; i < count; i++)
            {
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
                yield return Frames(2);
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return Frames(2);
            }
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
                yield return null;
        }

        private static IEnumerator WaitForScene(string scene)
        {
            float timeout = Time.realtimeSinceStartup + 20f;
            while (SceneManager.GetActiveScene().name != scene && Time.realtimeSinceStartup < timeout)
                yield return null;
            yield return null;
        }

        private void Fail(string reason)
        {
            failed = true;
            Debug.LogError("FRONT END SMOKE FAILED: " + reason);
            Application.Quit(1);
        }
    }
}
