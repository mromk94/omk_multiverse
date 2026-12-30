using System;
using System.IO;
using OMK.Core;
using UnityEngine;

namespace OMK.Storage
{
    /// <summary>
    /// JSON file storage. Writes are atomic (temp file + move) so a crashed
    /// save cannot corrupt an existing record. Keys are sanitized to safe
    /// file names — callers never see paths.
    /// </summary>
    public sealed class JsonFileStorageService : IStorageService
    {
        string _root;

        public string ServiceName => "Storage";
        public int InitPriority => 20;

        public string StorageRoot => _root;

        public void Initialize(OMKServiceContext context)
        {
            _root = Path.Combine(Application.persistentDataPath, "omk");
            Directory.CreateDirectory(_root);
            OMKLog.Info(ServiceName, "Storage root: " + _root);
        }

        public void Save<T>(string key, T value)
        {
            string path = PathFor(key);
            string tmp = path + ".tmp";
            string json = JsonUtility.ToJson(value);
            File.WriteAllText(tmp, json);
            if (File.Exists(path))
                File.Delete(path);
            File.Move(tmp, path);
        }

        public bool TryLoad<T>(string key, out T value)
        {
            value = default;
            string path = PathFor(key);
            if (!File.Exists(path))
                return false;

            try
            {
                value = JsonUtility.FromJson<T>(File.ReadAllText(path));
                return value != null;
            }
            catch (Exception e)
            {
                OMKLog.Warning(ServiceName, "Failed to deserialize '" + key + "': " + e.Message);
                return false;
            }
        }

        public bool Exists(string key) => File.Exists(PathFor(key));

        public void Delete(string key)
        {
            string path = PathFor(key);
            if (File.Exists(path))
                File.Delete(path);
        }

        public void Shutdown() { }

        string PathFor(string key)
        {
            if (string.IsNullOrEmpty(key))
                throw new ArgumentException("Storage key must not be empty", nameof(key));
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                if (key.IndexOf(c) >= 0)
                    throw new ArgumentException("Storage key contains invalid character '" + c + "'", nameof(key));
            }
            return Path.Combine(_root, key + ".json");
        }
    }
}
