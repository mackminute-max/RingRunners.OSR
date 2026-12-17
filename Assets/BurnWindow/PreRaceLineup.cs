using System;
using System.Collections.Generic;
using UnityEngine;
using static BurnWindow.TrialHud;

namespace BurnWindow
{
    internal sealed class PreRaceLineup
    {
        private static readonly string[] Styles =
        {
            "",
            "Tight gaps and long boosts.\nCovers early and counters fast.",
            "Defends the inside.\nPasses on corner exits.",
            "Leaves room in traffic.\nWaits for a clear straight.",
            "Short, frequent boosts.\nCounters on corner exits.",
            "Holds the inside line.\nWaits for a clear straight.",
            "Sets up passes on exits.\nCounters immediately.",
            "Yields in crowded gates.\nCounters on the next exit.",
            "Attacks narrow openings.\nWaits for a clear counter."
        };

        private readonly int[] rivals;
        private readonly bool orbital;
        private readonly bool modifiedCraft;
        private readonly string eventName;
        private readonly string course;
        private readonly Action launch;
        private readonly CraftPortraits portraits;

        internal PreRaceLineup(int[] rivals, bool orbital, bool modifiedCraft, string eventName,
            string course, Action launch, CraftPortraits portraits)
        {
            this.rivals = rivals;
            this.orbital = orbital;
            this.modifiedCraft = modifiedCraft;
            this.eventName = eventName;
            this.course = course;
            this.launch = launch;
            this.portraits = portraits;
            portraits.Get(0, orbital, modifiedCraft);
            foreach (int rival in rivals)
                portraits.Get(rival, orbital, false);
        }

        internal bool StartSelected { get; private set; } = true;
        internal void SelectStart(bool start) => StartSelected = start;
        internal void Launch() => launch();

        internal void Draw(float width, float height, Action back, Action race)
        {
            float x = (width - 1010f) * .5f;
            float y = (height - 548f) * .5f;
            Title(new Rect(x, y, 1010, 62), "STARTING GRID", 38, RetroConsole.Ivory);
            Label(new Rect(x, y + 65, 1010, 25), $"{eventName}   /   {course}", 21, RetroConsole.Amber);

            int count = rivals.Length + 1;
            for (int slot = 0; slot < count; slot++)
            {
                int pilot = slot == 0 ? 0 : rivals[slot - 1];
                float column = count == 3 && slot == 2 ? 257f : slot % 2 * 514f;
                var card = new Rect(x + column, y + 104f + slot / 2 * 174f, 496f, 156f);
                DrawPilot(card, pilot);
            }

            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !DevPanel.BlocksControls;
            if (RetroConsole.Button(new Rect(x, y + 465, 217, 43), "BACK", !StartSelected))
                back();
            if (RetroConsole.Button(new Rect(x + 773, y + 465, 237, 43), "START RACE", StartSelected))
                race();
            GUI.enabled = enabled;
            Label(new Rect(x + 222, y + 468, 544, 36), "D-PAD / ARROWS   SELECT     CROSS / ENTER   CONFIRM",
                14, RetroConsole.Muted, TextAnchor.MiddleCenter);
        }

        private void DrawPilot(Rect card, int pilot)
        {
            RetroConsole.Panel(card, strong: true);
            bool player = pilot == 0;
            Texture portrait = portraits.Get(pilot, orbital, player && modifiedCraft);
            GUI.DrawTexture(new Rect(card.x + 12, card.y + 15, 200, 126), portrait, ScaleMode.ScaleToFit);
            float textX = card.x + 224;
            Color accent = player ? RetroConsole.Amber : ArcadeRace.Colors[pilot];
            Title(new Rect(textX, card.y + 14, 253, 29), ArcadeRace.Names[pilot], 23, accent);
            string model = player
                ? CareerProfile.Current.SelectedVehicle(orbital ? Discipline.Orbital : Discipline.Atmospheric).Name
                : orbital ? "CRIUS U-12 DOCKHAND" : "STRATOS S-4 KESTREL";
            Label(new Rect(textX, card.y + 50, 253, 22), model, 16, RetroConsole.Ivory);
            if (!player)
            {
                string[] lines = Styles[pilot].Split('\n');
                for (int i = 0; i < lines.Length; i++)
                    Label(new Rect(textX, card.y + 86 + i * 24, 253, 22), lines[i], 15, RetroConsole.Muted);
            }
        }
    }

    internal sealed class CraftPortraits : IDisposable
    {
        private const int PortraitLayer = 30;
        private readonly Dictionary<(int Pilot, bool Orbital, bool Modified), RenderTexture> portraits = new();
        private readonly GameObject stage = new("Lineup photography");
        private readonly Camera camera;
        private BlackshoreTr7 rotorcraft;
        private R47ShuttleArt shuttle;

        internal CraftPortraits()
        {
            var eye = new GameObject("Lineup camera", typeof(Camera));
            eye.transform.SetParent(stage.transform, false);
            camera = eye.GetComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.056f, .077f, .092f);
            camera.cullingMask = 1 << PortraitLayer;
            camera.orthographic = true;
            camera.aspect = 320f / 200f;
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 80f;
            AddLight(new Vector3(-.38f, -.72f, .57f), new Color(1f, .92f, .80f), 1.75f);
            AddLight(new Vector3(.54f, -.32f, -.77f), new Color(.58f, .78f, 1f), .95f);
        }

        private void AddLight(Vector3 direction, Color color, float intensity)
        {
            var source = new GameObject("Lineup light", typeof(Light));
            source.transform.SetParent(stage.transform, false);
            source.transform.rotation = Quaternion.LookRotation(direction);
            Light lamp = source.GetComponent<Light>();
            lamp.type = LightType.Directional;
            lamp.cullingMask = 1 << PortraitLayer;
            lamp.color = color;
            lamp.intensity = intensity;
        }

        internal Texture Get(int pilot, bool orbital, bool modified)
        {
            var key = (pilot, orbital, modified);
            if (portraits.TryGetValue(key, out RenderTexture existing))
                return existing;

            Transform model;
            if (orbital)
            {
                shuttle ??= new R47ShuttleArt(SaturnLighting.For(SaturnEnvironment.Survey));
                model = shuttle.Create(stage.transform, pilot, modified);
            }
            else
            {
                rotorcraft ??= new BlackshoreTr7();
                model = rotorcraft.Create(stage.transform, pilot, modified);
            }

            foreach (Transform part in model.GetComponentsInChildren<Transform>())
                part.gameObject.layer = PortraitLayer;
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer part in renderers)
                bounds.Encapsulate(part.bounds);

            Vector3 direction = new Vector3(.90f, .70f, -1f).normalized;
            camera.transform.SetPositionAndRotation(bounds.center + direction * 24f, Quaternion.LookRotation(-direction));
            camera.orthographicSize = Mathf.Max(bounds.size.x, bounds.size.z) * .48f;
            var preview = new RenderTexture(320, 200, 24) { name = ArcadeRace.Names[pilot] + " lineup portrait" };
            camera.targetTexture = preview;
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                camera.Render();
            camera.targetTexture = null;
            model.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(model.gameObject);
            portraits.Add(key, preview);
            return preview;
        }

        public void Dispose()
        {
            foreach (RenderTexture preview in portraits.Values)
            {
                preview.Release();
                UnityEngine.Object.Destroy(preview);
            }
            UnityEngine.Object.Destroy(stage);
        }
    }
}
