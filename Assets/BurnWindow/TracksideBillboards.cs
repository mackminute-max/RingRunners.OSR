using System.Collections.Generic;
using UnityEngine;

namespace BurnWindow
{
    // Large printed billboards behind the barriers (Mack, 2026-12-19: on Kraken Grand Prix, in place of the small kit
    // signs). The art is Resources/Ground/Billboards; each board picks the kit frame that matches its art's shape:
    // Billboard_Large (12 x 3.9 m) for the long 3:1 prints, Billboard_Wide (10 x 5 m) for the 2:1 ones.
    internal sealed partial class GroundCourse
    {
        private const float BillboardSetback = 4.2f;   // board centre beyond the barrier line
        private const float BillboardPitch = 150f;
        private readonly Dictionary<Texture2D, Material> boardPrints = new();
        internal readonly List<float> BillboardStations = new();

        private void PlaceBillboards(TracksideKit kit, Transform venue, List<(Vector3 Point, float Radius)> taken)
        {
            Texture2D[] art = Resources.LoadAll<Texture2D>("Ground/Billboards");
            if (art.Length == 0)
            {
                Debug.LogError($"{Title}: no billboard art in Resources/Ground/Billboards.");
                return;
            }
            System.Array.Sort(art, (a, b) => string.CompareOrdinal(a.name, b.name));
            int next = 0;
            // Boards go where drivers look: on the outside of the braking zones and down the straights, alternating
            // sides on the straights. A board needs the whole of its width clear of every other part of the circuit.
            for (float s = 70f; s < Length - 40f; s += 20f)
            {
                float turn = Vector3.SignedAngle(Sample(s + 30f).Forward, Sample(s + 90f).Forward, Vector3.up);
                int side = Mathf.Abs(turn) > 20f ? (turn > 0f ? -1 : 1) : ((int)(s / BillboardPitch) % 2 == 0 ? 1 : -1);
                Frame frame = Sample(s);
                Vector3 outward = side * Flat(frame.Right);
                Vector3 at = Ground(frame.At(side * (Shoulder + BillboardSetback)));
                Texture2D print = art[next % art.Length];
                bool wide = print.width < print.height * 2.5f;
                float half = wide ? 5.5f : 6.5f;
                Vector3 along = Flat(frame.Forward);
                bool fits = Clear(at, Shoulder + 2.5f, taken) && Clear(at + along * half, Shoulder + 2.5f, taken) &&
                            Clear(at - along * half, Shoulder + 2.5f, taken);
                if (!fits)
                    continue;
                GameObject board = kit.Place(venue, wide ? "Billboard_Wide" : "Billboard_Large", at, Quaternion.LookRotation(-outward, Vector3.up), solid: true);
                if (board == null)
                    return;
                Transform face = TracksideKit.Find(board, "Board_Face");
                if (face != null)
                    face.GetComponent<Renderer>().sharedMaterial = BoardPrint(print);
                taken.Add((at, half + 4f));
                BillboardStations.Add(s);
                next++;
                s += BillboardPitch - 20f;
            }
        }

        // A printed vinyl face, lit by its own lamps so it reads under the dome by day and night.
        private Material BoardPrint(Texture2D art)
        {
            if (boardPrints.TryGetValue(art, out Material print))
                return print;
            print = Material(Color.white);
            print.mainTexture = art;
            print.SetFloat("_Glossiness", .25f);
            print.EnableKeyword("_EMISSION");
            print.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            print.SetTexture("_EmissionMap", art);
            print.SetColor("_EmissionColor", Color.white * (Night ? .75f : .45f));
            return boardPrints[art] = print;
        }
    }
}
