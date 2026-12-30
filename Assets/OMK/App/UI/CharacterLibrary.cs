using System.Collections.Generic;
using OMK.Core;
using UnityEngine;

namespace OMK.App
{
    /// <summary>
    /// Async loader/cache for character bodies. Each profile's GLB model
    /// prefab + its imported AnimationClips load once via
    /// Resources.LoadAsync — never synchronously, never all creatures
    /// unless they're needed. Tick-driven (no coroutine host required);
    /// a character that hasn't finished loading simply stays a crystal.
    /// </summary>
    public sealed class CharacterLibrary
    {
        sealed class Entry
        {
            public string Path;
            public ResourceRequest Req;
            public GameObject Prefab;
            public AnimationClip[] Clips;
            public bool Done;
        }

        readonly Dictionary<string, Entry> _byId =
            new Dictionary<string, Entry>(8);

        /// <summary>Starts loading a profile's body (idempotent).</summary>
        public void Prefetch(CharacterProfile p)
        {
            if (_byId.ContainsKey(p.CharacterId)) return;
            _byId[p.CharacterId] = new Entry
            {
                Path = p.ResourcePath,
                Req = Resources.LoadAsync<GameObject>(p.ResourcePath)
            };
        }

        /// <summary>
        /// Finishes loads whose requests completed; clips arrive as
        /// sub-assets of the same GLB (LoadAll filters the type).
        /// </summary>
        public void Tick()
        {
            foreach (var kv in _byId)
            {
                Entry e = kv.Value;
                if (e.Done || e.Req == null || !e.Req.isDone) continue;
                e.Prefab = e.Req.asset as GameObject;
                e.Clips = Resources.LoadAll<AnimationClip>(e.Path);
                e.Done = true;
                if (e.Prefab == null)
                    OMKLog.Warning("Characters", "Model missing for '" + kv.Key
                        + "' at " + e.Path + " — crystal fallback stays");
            }
        }

        /// <summary>Ready body for a character id (prefab may be null).</summary>
        public bool TryGet(string characterId, out GameObject prefab, out AnimationClip[] clips)
        {
            prefab = null;
            clips = null;
            Entry e;
            if (!_byId.TryGetValue(characterId, out e) || !e.Done) return false;
            prefab = e.Prefab;
            clips = e.Clips;
            return true;
        }
    }
}
