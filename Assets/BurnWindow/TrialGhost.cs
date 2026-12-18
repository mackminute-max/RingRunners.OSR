using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BurnWindow
{
    [Serializable]
    internal struct GhostFrame
    {
        public float time;
        public Vector3 position;
        public Quaternion rotation;
    }

    [Serializable]
    internal sealed class TrialRecord
    {
        internal const int CurrentVersion = 1;
        internal const float MaxDuration = 1200f;
        internal const int MaxSamples = 24100;

        public int version;
        public string course;
        public float finishTime;
        public float penaltySeconds;
        internal float OfficialTime => finishTime + penaltySeconds;
        public GhostFrame[] frames;

        internal bool ValidFor(string courseId)
        {
            if (version != CurrentVersion || course != courseId || !Finite(finishTime) ||
                !Finite(penaltySeconds) || penaltySeconds < 0f || !Finite(OfficialTime) ||
                finishTime <= 0f || finishTime > MaxDuration || frames == null ||
                frames.Length < 2 || frames.Length > MaxSamples || frames[0].time != 0f ||
                frames[^1].time != finishTime)
                return false;

            float previous = -1f;
            foreach (GhostFrame frame in frames)
            {
                Vector3 p = frame.position;
                Quaternion q = frame.rotation;
                float norm = Quaternion.Dot(q, q);
                if (!Finite(frame.time) || frame.time <= previous ||
                    !Finite(p.x) || !Finite(p.y) || !Finite(p.z) ||
                    !Finite(norm) || Mathf.Abs(norm - 1f) > .02f)
                    return false;
                previous = frame.time;
            }

            return true;
        }

        private static bool Finite(float value) => !float.IsInfinity(value) && !float.IsNaN(value);

        internal void Sample(float time, ref int index, out Vector3 position, out Quaternion rotation)
        {
            while (index < frames.Length - 2 && frames[index + 1].time < time)
                index++;

            GhostFrame before = frames[index];
            GhostFrame after = frames[index + 1];
            float fraction = Mathf.InverseLerp(before.time, after.time, time);
            position = Vector3.LerpUnclamped(before.position, after.position, fraction);
            rotation = Quaternion.SlerpUnclamped(before.rotation, after.rotation, fraction);
        }
    }

    internal sealed class TrialRecordStore
    {
        private const int MaxBytes = 7200000;
        private readonly string courseId;
        private readonly string path;

        internal TrialRecordStore(string courseId, string folder = null)
        {
            this.courseId = courseId;
            folder ??= Path.Combine(Application.persistentDataPath, "trial-records");
            path = Path.Combine(folder, courseId + ".json");
        }

        internal TrialRecord Read()
        {
            try
            {
                return ReadFile();
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Could not read {courseId} time trial record: {error.Message}");
                return null;
            }
        }

        private TrialRecord ReadFile()
        {
            if (!File.Exists(path) || new FileInfo(path).Length > MaxBytes)
                return null;

            try
            {
                TrialRecord record = JsonUtility.FromJson<TrialRecord>(File.ReadAllText(path));
                return record != null && record.ValidFor(courseId) ? record : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        internal TrialRecord KeepFastest(TrialRecord candidate)
        {
            if (!candidate.ValidFor(courseId))
                throw new ArgumentException("Invalid time trial record.", nameof(candidate));

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using var runLock = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            TrialRecord existing = ReadFile();
            if (existing != null && candidate.OfficialTime >= existing.OfficialTime)
                return existing;

            string pending = path + ".pending";
            try
            {
                using (var stream = new FileStream(pending, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    using (var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false), 4096, true))
                        writer.Write(JsonUtility.ToJson(candidate));
                    stream.Flush(true);
                }

                if (File.Exists(path))
                    File.Replace(pending, path, null);
                else
                    File.Move(pending, path);
            }
            finally
            {
                if (File.Exists(pending))
                    File.Delete(pending);
            }

            return candidate;
        }
    }

    internal sealed class TrialGhost
    {
        private const float SampleInterval = .05f;
        private readonly TrialRecordStore store;
        private readonly TimedGates timing;
        private readonly Transform model;
        private readonly string courseId;
        private readonly List<GhostFrame> recording = new();
        private readonly bool verification;
        private TrialRecord playback;
        private int playbackIndex;
        private float[] referenceGates;
        internal float? GateDelta { get; private set; }

        internal TrialRecord Best { get; private set; }
        internal bool NewBest { get; private set; }
        internal string SaveError { get; private set; }
        internal bool Visible => model.gameObject.activeSelf;
        internal bool HasPlayback => playback != null;

        internal TrialGhost(string courseId, TimedGates timing, Transform model, string verificationFolder)
        {
            this.courseId = courseId;
            this.timing = timing;
            this.model = model;
            verification = verificationFolder != null;
            store = new TrialRecordStore(courseId, verificationFolder);
            Best = store.Read();
        }

        internal static Transform CreateModel(Transform source)
        {
            Transform ghost = UnityEngine.Object.Instantiate(source, source.parent);
            ghost.name = "Personal Best Ghost";
            var material = new Material(Resources.Load<Shader>("TrialGhost"));
            foreach (Renderer renderer in ghost.GetComponentsInChildren<Renderer>())
            {
                var materials = new Material[renderer.sharedMaterials.Length];
                System.Array.Fill(materials, material);
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            foreach (Collider collider in ghost.GetComponentsInChildren<Collider>())
                collider.enabled = false;
            ghost.gameObject.SetActive(false);
            return ghost;
        }

        internal void Reset()
        {
            recording.Clear();
            playback = Best;
            playbackIndex = 0;
            GateDelta = null;
            referenceGates = playback == null ? null : ReferenceGates(playback);
            NewBest = false;
            SaveError = null;
            model.gameObject.SetActive(false);
        }

        internal void RecordStep(int gateBeforeStep, Vector3 position, Quaternion rotation)
        {
            if (timing.Next == 0 || gateBeforeStep == timing.Gates.Length || timing.Elapsed > TrialRecord.MaxDuration)
                return;

            bool finish = timing.Finished;
            if (referenceGates != null && timing.Next > gateBeforeStep && gateBeforeStep > 0)
            {
                float reference = referenceGates[gateBeforeStep];
                if (!float.IsNaN(reference))
                    GateDelta = (finish ? timing.AdjustedTime : timing.Elapsed) - reference;
            }
            if (recording.Count == 0 || finish || timing.Elapsed - recording[^1].time >= SampleInterval - .00001f)
                recording.Add(new GhostFrame { time = timing.Elapsed, position = position, rotation = rotation });

            if (finish && (Best == null || timing.AdjustedTime < Best.OfficialTime))
                SaveRun();
        }

        private float[] ReferenceGates(TrialRecord reference)
        {
            var times = new float[timing.Gates.Length];
            Array.Fill(times, float.NaN);
            int gate = 1;
            for (int i = 1; i < reference.frames.Length && gate < times.Length - 1; i++)
            {
                GhostFrame a = reference.frames[i - 1];
                GhostFrame b = reference.frames[i];
                if (!timing.TryCrossGate(gate, a.position, b.position, out bool legal, out RaceGate next) || !legal)
                    continue;
                float distance = Vector3.Dot(next.Center - a.position, next.Normal);
                float travel = Vector3.Dot(b.position - a.position, next.Normal);
                times[gate++] = Mathf.Lerp(a.time, b.time, distance / travel);
            }
            times[^1] = reference.OfficialTime;
            return times;
        }

        private void SaveRun()
        {
            var candidate = new TrialRecord
            {
                course = courseId,
                version = TrialRecord.CurrentVersion,
                finishTime = timing.Elapsed,
                penaltySeconds = timing.Penalty,
                frames = recording.ToArray()
            };

            try
            {
                Best = store.KeepFastest(candidate);
                NewBest = ReferenceEquals(Best, candidate);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            {
                SaveError = "RECORD COULD NOT BE SAVED";
                Debug.LogWarning($"{SaveError}: {error.Message}");
            }
        }

        internal void Draw(float interpolation, bool visible = true)
        {
            bool show = visible && playback != null && timing.Next > 0 && !timing.Finished && timing.Elapsed <= playback.finishTime;
            if (model.gameObject.activeSelf != show)
                model.gameObject.SetActive(show);
            if (!show)
                return;

            float time = Mathf.Min(timing.Elapsed + interpolation, playback.finishTime);
            playback.Sample(time, ref playbackIndex, out Vector3 position, out Quaternion rotation);
            model.SetPositionAndRotation(position, rotation);
        }

        internal bool CheckReload()
        {
            if (!verification || Best == null)
                return false;

            TrialRecord reloaded = store.Read();
            if (reloaded == null || reloaded.finishTime != Best.finishTime || reloaded.penaltySeconds != Best.penaltySeconds ||
                reloaded.frames.Length != Best.frames.Length)
                return false;

            for (int i = 0; i < reloaded.frames.Length; i++)
            {
                GhostFrame saved = reloaded.frames[i];
                GhostFrame original = Best.frames[i];
                if (saved.time != original.time || saved.position != original.position || saved.rotation != original.rotation)
                    return false;
            }
            return true;
        }
    }
}
