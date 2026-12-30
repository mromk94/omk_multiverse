using System;
using OMK.Core;
using UnityEngine;

namespace OMK.Hunt
{
    /// <summary>
    /// Tunable hunt thresholds. Serializable so the same shape serves the
    /// local asset (<see cref="OMKConfiguration"/>), a remote JSON document
    /// delivered over <see cref="OMK.Networking.INetworkingService"/>, and a
    /// persisted copy in <see cref="OMK.Storage.IStorageService"/>.
    /// </summary>
    [Serializable]
    public sealed class HuntSettings
    {
        /// <summary>Distance at which an object becomes NEARBY.</summary>
        public float searchRadiusMeters = 100f;

        /// <summary>Distance at which an object becomes DISCOVERABLE.</summary>
        public float discoveryRadiusMeters = 15f;

        /// <summary>Worst GPS horizontal accuracy accepted for a claim, in meters.</summary>
        public float requiredAccuracyMeters = 20f;

        /// <summary>Seconds a claim interaction takes to complete.</summary>
        public float claimSeconds = 1.5f;

        /// <summary>Defaults mirrored out of the central configuration asset.</summary>
        public static HuntSettings FromConfiguration(OMKConfiguration config)
        {
            var settings = new HuntSettings();
            if (config != null)
            {
                settings.searchRadiusMeters = config.huntSearchRadiusMeters;
                settings.discoveryRadiusMeters = config.huntDiscoveryRadiusMeters;
                settings.requiredAccuracyMeters = config.huntRequiredAccuracyMeters;
                settings.claimSeconds = config.huntClaimSeconds;
            }
            return settings.Sanitized();
        }

        /// <summary>Clamps values into sane ranges; returns the same instance.</summary>
        public HuntSettings Sanitized()
        {
            if (searchRadiusMeters < 1f) searchRadiusMeters = 1f;
            if (discoveryRadiusMeters < 0.5f) discoveryRadiusMeters = 0.5f;
            if (discoveryRadiusMeters > searchRadiusMeters) discoveryRadiusMeters = searchRadiusMeters;
            if (requiredAccuracyMeters <= 0f) requiredAccuracyMeters = 20f;
            if (claimSeconds <= 0f) claimSeconds = 0.1f;
            return this;
        }

        public string ToJson() => JsonUtility.ToJson(this);

        /// <summary>
        /// Parses a remote/local JSON document. Returns null on malformed or
        /// empty input; the result is always <see cref="Sanitized"/>.
        /// </summary>
        public static HuntSettings FromJson(string json)
        {
            if (string.IsNullOrEmpty(json))
                return null;
            try
            {
                var settings = JsonUtility.FromJson<HuntSettings>(json);
                return settings?.Sanitized();
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
