using OMK.Core;

namespace OMK.Storage
{
    /// <summary>
    /// Keyed persistence layer backed by JSON files under
    /// Application.persistentDataPath. Values are serialized with
    /// UnityEngine.JsonUtility — pass [Serializable] reference types;
    /// primitive values must be wrapped in a serializable container.
    /// </summary>
    public interface IStorageService : IOMKService
    {
        void Save<T>(string key, T value);
        bool TryLoad<T>(string key, out T value);
        bool Exists(string key);
        void Delete(string key);
        string StorageRoot { get; }
    }
}
