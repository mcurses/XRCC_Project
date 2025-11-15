using UnityEngine;
using System;
using System.IO;
using System.Linq;
namespace HandRecording
{
    /// <summary>
    /// Contains helper classes to import and export JSON data
    /// </summary>
    public class JsonManager
    {
        /// <summary>
        /// Overrides the persistent data path (used mainly for tests).
        /// </summary>
        public static string PersistentPathOverride { get; set; }

        public static string PersistentDataPath
        {
            get
            {
                if (!string.IsNullOrEmpty(PersistentPathOverride))
                {
                    return PersistentPathOverride;
                }

                return Application.persistentDataPath;
            }
        }

        /// <summary>
        /// Exports HandRecording data to Json and saves on file system.
        /// </summary>
        /// <returns>Whether the save threw an error.</returns>
        public static bool ExportHandRecordingToJSON(HandRecording record)
        {
            return ExportHandRecordingToJSON(record, out _);
        }

        /// <summary>
        /// Exports HandRecording data to Json and saves on file system.
        /// </summary>
        /// <param name="record">Recording payload.</param>
        /// <param name="destinationPath">Full filesystem path that was written.</param>
        /// <returns>True when save succeeds.</returns>
        public static bool ExportHandRecordingToJSON(HandRecording record, out string destinationPath)
        {
            try
            {
                string json = JsonUtility.ToJson(record);
                string basePath = PersistentDataPath;
                Directory.CreateDirectory(basePath);
                destinationPath = string.Format(@"{0}/HandRecording_{1}.JSON", basePath, DateTime.Now.ToString("yyyy-MM-dd-HH-mm-ss"));
                File.WriteAllText(destinationPath, json);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError(ex.Message);
                destinationPath = null;
                return false;
            }
        }

        /// <summary>
        /// Parses JSON into HandRecording object from file.
        /// </summary>
        /// <param name="path">The path of the Json.</param>
        /// <returns>The parsed Json data as HandRecording object.</returns>
        public static HandRecording ImportHandRecordingToJSON(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    return JsonUtility.FromJson<HandRecording>(json);
                }
                else
                {
                    Debug.LogError("File " + path + " does not exist!");
                    return null;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError(ex.Message);
                return null;
            }
        }

        /// <summary>
        /// Finds the newest recording file written to persistentDataPath and loads it.
        /// </summary>
        /// <returns>The latest HandRecording or null if none available.</returns>
        public static HandRecording LoadLatestRecording()
        {
            try
            {
                if (!Directory.Exists(PersistentDataPath))
                {
                    Debug.LogWarning("No recordings found: persistent data path is missing.");
                    return null;
                }

                var files = Directory.GetFiles(PersistentDataPath, "HandRecording_*.JSON");
                if (files == null || files.Length == 0)
                {
                    Debug.LogWarning("No recordings found at " + PersistentDataPath);
                    return null;
                }

                string latestPath = files
                    .OrderBy(f => f)
                    .Last();

                return ImportHandRecordingToJSON(latestPath);
            }
            catch (Exception ex)
            {
                Debug.LogError($"Failed to load latest recording: {ex.Message}");
                return null;
            }
        }
    }
}
