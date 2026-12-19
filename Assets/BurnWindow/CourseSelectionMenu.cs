using UnityEngine;

namespace BurnWindow
{
    public sealed class CourseSelectionMenu : MonoBehaviour
    {
        private void Awake()
        {
            if (TrialVerification.Boot())
                return;

            var background = new GameObject("Main menu camera", typeof(Camera));
            background.transform.SetParent(transform, false);
            Camera camera = background.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = RetroConsole.ScreenInk;
            if (!FrontEnd.Legacy)
            {
                var menu = new GameObject("Racing menu");
                menu.transform.SetParent(transform, false);
                menu.AddComponent<RacingMenu>().Open();
                if (TrialVerification.Has(FrontEnd.SmokeFlag))
                    FrontEndVerification.Begin();
                return;
            }

            var host = new GameObject("Racing hub");
            host.transform.SetParent(transform, false);
            var hub = host.AddComponent<TitanHub>();
            hub.Open();
            if (TitanVerification.AntigravityActive)
                StartCoroutine(TrialVerification.StartStockChampionship(ChampionshipKind.Antigravity));
            else if (TrialVerification.GroundChampionshipSmoke)
                StartCoroutine(TrialVerification.StartStockChampionship(ChampionshipKind.Ground));
            else if (TrialVerification.HoverSmoke)
                StartCoroutine(TrialVerification.StartHoverRace(hub));
            else if (TrialVerification.GroundSmoke || TrialVerification.GroundHandlingSmoke || TrialVerification.GroundSlideSmoke || TrialVerification.GroundClassSmoke ||
                TrialVerification.GroundArcadeSmoke || TrialVerification.DunehammerDrive || TrialVerification.CitySmoke || TrialVerification.ProvingGroundSmoke)
                StartCoroutine(TrialVerification.StartGroundRace(hub));
        }
    }
}
