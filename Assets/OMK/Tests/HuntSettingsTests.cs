using NUnit.Framework;
using OMK.Hunt;

namespace OMK.Tests
{
    /// <summary>Settings DTO: remote JSON parsing, round-trip and sanitization clamps.</summary>
    public class HuntSettingsTests
    {
        [Test]
        public void FromJson_ValidDocument_AppliesAllFields()
        {
            const string json = "{\"searchRadiusMeters\":250,\"discoveryRadiusMeters\":30,\"requiredAccuracyMeters\":10,\"claimSeconds\":2.5}";

            HuntSettings s = HuntSettings.FromJson(json);

            Assert.IsNotNull(s);
            Assert.AreEqual(250f, s.searchRadiusMeters);
            Assert.AreEqual(30f, s.discoveryRadiusMeters);
            Assert.AreEqual(10f, s.requiredAccuracyMeters);
            Assert.AreEqual(2.5f, s.claimSeconds);
        }

        [Test]
        public void FromJson_RejectsMalformedAndEmpty()
        {
            Assert.IsNull(HuntSettings.FromJson(null));
            Assert.IsNull(HuntSettings.FromJson(""));
            Assert.IsNull(HuntSettings.FromJson("   "));
            Assert.IsNull(HuntSettings.FromJson("not json {"));
        }

        [Test]
        public void ToJson_RoundTrips()
        {
            var original = new HuntSettings
            {
                searchRadiusMeters = 120f,
                discoveryRadiusMeters = 18f,
                requiredAccuracyMeters = 25f,
                claimSeconds = 2f
            };

            HuntSettings parsed = HuntSettings.FromJson(original.ToJson());

            Assert.AreEqual(original.searchRadiusMeters, parsed.searchRadiusMeters);
            Assert.AreEqual(original.discoveryRadiusMeters, parsed.discoveryRadiusMeters);
            Assert.AreEqual(original.requiredAccuracyMeters, parsed.requiredAccuracyMeters);
            Assert.AreEqual(original.claimSeconds, parsed.claimSeconds);
        }

        [Test]
        public void Sanitized_ClampsOutOfRangeValues()
        {
            var s = new HuntSettings
            {
                searchRadiusMeters = -50f,
                discoveryRadiusMeters = 500f, // > search after clamp → pulled to search
                requiredAccuracyMeters = -1f,
                claimSeconds = 0f
            }.Sanitized();

            Assert.GreaterOrEqual(s.searchRadiusMeters, 1f);
            Assert.LessOrEqual(s.discoveryRadiusMeters, s.searchRadiusMeters);
            Assert.Greater(s.requiredAccuracyMeters, 0f);
            Assert.Greater(s.claimSeconds, 0f);
        }

        [Test]
        public void Defaults_MatchSpec()
        {
            var s = new HuntSettings();
            Assert.AreEqual(100f, s.searchRadiusMeters);
            Assert.AreEqual(15f, s.discoveryRadiusMeters);
            Assert.AreEqual(20f, s.requiredAccuracyMeters);
        }
    }
}
