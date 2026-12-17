using System;
using System.IO;
using System.Collections.Generic;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Runtime.InteropServices;
using System.Text;
#endif
using UnityEngine;

namespace BurnWindow
{
    public static class GameProfile
    {
        public const string Title = "RingRunners OSR";
        private const string LegacyTitle = "Burn Window";
        private const string SettingsFile = "controller-tuning.json";
        private const string RecordsFolder = "trial-records";
        private const string ResetMarker = ".profile-reset";
        internal static string CareerPath => Path.Combine(ProfileFolder, CareerProfile.FileName);
        private static string ProfileFolder => TrialVerification.Folder ?? Application.persistentDataPath;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        private static void CarryForward()
        {
            if (File.Exists(Path.Combine(ProfileFolder, ResetMarker)))
                return;

            string verification = TrialVerification.Folder;
            if (verification != null)
            {
                int option = Array.IndexOf(TrialVerification.Arguments, "-legacy-profile-for-verification");
                if (option >= 0 && option + 1 < TrialVerification.Arguments.Length)
                    ImportMissing(TrialVerification.Arguments[option + 1], verification);
                return;
            }

            string destination = Application.persistentDataPath;
            string company = Path.GetDirectoryName(destination);
            if (!string.IsNullOrEmpty(company) && !string.Equals(Path.GetFileName(destination), LegacyTitle, StringComparison.OrdinalIgnoreCase))
                ImportMissing(Path.Combine(company, LegacyTitle), destination);
        }

        private static void ImportMissing(string oldProfile, string newProfile)
        {
            if (!Directory.Exists(oldProfile))
                return;

            string oldRecords = Path.Combine(oldProfile, RecordsFolder);
            string newRecords = Path.Combine(newProfile, RecordsFolder);
            try
            {
                ImportFile(Path.Combine(oldProfile, SettingsFile), Path.Combine(newProfile, SettingsFile));
                if (Directory.Exists(oldRecords))
                {
                    foreach (string record in Directory.EnumerateFiles(oldRecords, "*.json"))
                    {
                        // Verification uses a flat directory for isolated record storage.
                        string destination = TrialVerification.Folder == null ? newRecords : newProfile;
                        ImportFile(record, Path.Combine(destination, Path.GetFileName(record)));
                    }
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Could not carry forward the previous Burn Window profile: {error.Message}");
            }
        }

        internal static bool DeleteSavedGame()
        {
            string root = ProfileFolder;
            string staging = Path.Combine(root, ".reset-" + Guid.NewGuid().ToString("N"));
            var moved = new List<(string Source, string Target)>();
            try
            {
                Directory.CreateDirectory(staging);
                foreach (string file in SavedFiles(root))
                {
                    string target = Path.Combine(staging, moved.Count.ToString());
                    File.Move(file, target);
                    moved.Add((file, target));
                }

                using (File.Open(Path.Combine(root, ResetMarker), FileMode.OpenOrCreate))
                {
                    // Keep the old title's data from being imported again after a reset.
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Could not reset the profile: {error.Message}");
                for (int i = moved.Count - 1; i >= 0; i--)
                {
                    try
                    {
                        File.Move(moved[i].Target, moved[i].Source);
                    }
                    catch (Exception restoreError) when (restoreError is IOException || restoreError is UnauthorizedAccessException)
                    {
                        Debug.LogError($"Could not restore the save at {moved[i].Target}: {restoreError.Message}");
                    }
                }
                CleanStaging(staging);
                return false;
            }

            foreach (var file in moved)
            {
                try
                {
                    File.Delete(file.Target);
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                {
                    Debug.LogWarning($"Could not remove the inactive save at {file.Target}: {error.Message}");
                }
            }
            CleanStaging(staging);
            RaceLaunch.Reset();
            TitanEvent.Pending = null;
            OrbitalSeasonEvent.Pending = null;
            HoverSeasonEvent.Pending = null;
            GroundSeasonEvent.Pending = null;
            TitanEvent.Cup.Cancel();
            OrbitalSeasonEvent.Cup.Cancel();
            TitanHub.ResetSelection();
            CareerProfile.Reset();
            return true;
        }

        private static void CleanStaging(string staging)
        {
            try
            {
                if (Directory.Exists(staging) && Directory.GetFileSystemEntries(staging).Length == 0)
                    Directory.Delete(staging);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Could not remove the empty reset folder: {error.Message}");
            }
        }

        private static IEnumerable<string> SavedFiles(string root)
        {
            foreach (string name in new[] { SettingsFile, "titan-championship.json", "orbital-championship.json",
                "combined-championship.json", HoverSeasonEvent.SaveFile, GroundSeasonEvent.SaveFile, CareerProfile.FileName })
            {
                foreach (string suffix in new[] { "", ".pending", ".backup", ".lock" })
                {
                    string path = Path.Combine(root, name + suffix);
                    if (File.Exists(path))
                        yield return path;
                }
            }

            bool isolated = TrialVerification.Folder != null;
            string records = isolated ? root : Path.Combine(root, RecordsFolder);
            if (!Directory.Exists(records))
                yield break;
            foreach (string file in Directory.EnumerateFiles(records, "*.json*"))
            {
                string name = Path.GetFileName(file);
                if (name.StartsWith("blackshore-run-", StringComparison.Ordinal) ||
                    name.StartsWith("red-meridian-sprint-", StringComparison.Ordinal) ||
                    name.StartsWith("titan-modified-", StringComparison.Ordinal) ||
                    name.StartsWith("orbital-modified-", StringComparison.Ordinal) ||
                    name.StartsWith("breakwater-stock-", StringComparison.Ordinal) ||
                    name.StartsWith("kestrel-stock-", StringComparison.Ordinal) ||
                    name.StartsWith("switchyard-stock-", StringComparison.Ordinal) ||
                    name.StartsWith("copper-ridge-", StringComparison.Ordinal))
                    yield return file;
            }
        }

        private static void ImportFile(string source, string target)
        {
            if (!File.Exists(source) || File.Exists(target))
                return;

            Directory.CreateDirectory(Path.GetDirectoryName(target));
            try
            {
                File.Copy(source, target, false);
            }
            catch (IOException) when (File.Exists(target))
            {
                // A concurrently opened player already created this save.
            }
        }

        internal static int ReadArcadeDifficulty(string key, int defaultValue)
        {
            if (PlayerPrefs.HasKey(key))
                return PlayerPrefs.GetInt(key, defaultValue);

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            return File.Exists(Path.Combine(ProfileFolder, ResetMarker)) ? defaultValue : ReadLegacyDifficulty(key, defaultValue);
#else
            return defaultValue;
#endif
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private static int ReadLegacyDifficulty(string key, int defaultValue)
        {
            const uint queryValue = 0x0001;
            const uint dword = 4;
            const int moreData = 234;
            var currentUser = new IntPtr(unchecked((int)0x80000001));

            if (RegOpenKeyExW(currentUser, @"Software\Lift and Beyond\Burn Window", 0, queryValue, out IntPtr profile) != 0)
                return defaultValue;

            try
            {
                var name = new StringBuilder(512);
                string hashedPrefix = key + "_h";
                for (uint index = 0; ; index++)
                {
                    uint nameLength = (uint)name.Capacity;
                    uint dataLength = sizeof(int);
                    int result = RegEnumValueW(profile, index, name, ref nameLength, IntPtr.Zero,
                        out uint type, out int saved, ref dataLength);
                    if (result == moreData)
                        continue;
                    if (result != 0)
                        return defaultValue;
                    if (type != dword || dataLength != sizeof(int) || saved < 0 || saved > (int)ArcadeDifficulty.Hard)
                        continue;

                    string preference = name.ToString();
                    if (preference == key || preference.StartsWith(hashedPrefix, StringComparison.Ordinal))
                        return saved;
                }
            }
            finally
            {
                RegCloseKey(profile);
            }
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int RegOpenKeyExW(IntPtr root, string subKey, uint options, uint access, out IntPtr key);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int RegEnumValueW(IntPtr key, uint index, StringBuilder name, ref uint nameLength,
            IntPtr reserved, out uint type, out int data, ref uint dataLength);

        [DllImport("advapi32.dll", ExactSpelling = true)]
        private static extern int RegCloseKey(IntPtr key);
#endif
    }
}
