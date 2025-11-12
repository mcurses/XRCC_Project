using UnityEngine;
using System;
using System.IO;
namespace HandRecording
{
    /// <summary>
    /// Contains helper classes to import and export JSON data
    /// </summary>
    public class JsonManager
    {
        /// <summary>
        /// Exports HandRecording data to Json and saves on file system.
        /// </summary>
        /// <returns>Wether the save threw an error.</returns>
        public static bool ExportHandRecordingToJSON(HandRecording record)
        {
            try
            {
                string json = JsonUtility.ToJson(record);

                string destination = string.Format(@"{0}/HandRecording_{1}.JSON", Application.persistentDataPath, DateTime.Now.ToString("yyyy-MM-dd-hh-mm-ss"));
                File.WriteAllText(destination, json); //Creates new file or overwrites it otherwise
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError(ex.Message);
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
    }
}
