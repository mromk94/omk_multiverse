using OMK.Hunt;
using UnityEngine;

namespace OMK.App
{
    /// <summary>
    /// ORACLE — the voice of the hunt. One rotating line of guidance per
    /// screen/state, rendered as "ORACLE // <line>" beneath headers.
    /// Pure string selection; screens own placement. Keeps the interface
    /// feeling inhabited without assets, portraits, or audio.
    /// </summary>
    public static class OMKVoice
    {
        public const string Tag = "ORACLE";

        /// <summary>Preformatted label: "ORACLE // line".</summary>
        public static string Say(string line) => Tag + "  //  " + line;

        public static string Menu(int collected, int total)
        {
            if (collected <= 0)
                return "Five signals sleep inside your sector. Wake the first.";
            if (collected < total)
                return (total - collected) + " signal" + (total - collected == 1 ? "" : "s") + " left. The hunt remembers you.";
            return "Sector cleared. Every signal carries your name now.";
        }

        public static string Discovery(int inRange)
        {
            if (inRange <= 0)
                return "Nothing inside the rim. Walk — the map is patient.";
            if (inRange == 1)
                return "One signal answers. It is waiting to be found.";
            return inRange + " signals answer your sweep. The nearest is yours to take.";
        }

        public static string Radar(int inRange)
        {
            return inRange <= 0
                ? "The sweep is clean. Range is a promise, not a wall."
                : "Watch the blips breathe — closest first, always.";
        }

        public static string CameraHunt(DiscoveryState? state)
        {
            switch (state)
            {
                case DiscoveryState.Nearby: return "The signal strengthens. Close the distance — fifteen metres.";
                case DiscoveryState.Discoverable: return "Locked. Hold steady and take it.";
                case DiscoveryState.ClaimPending: return "Do not move. The claim is binding.";
                case DiscoveryState.Collected: return "It is yours. The map re-weaves itself.";
                default: return "Sweep the horizon. Signals hide just past the edge.";
            }
        }

        /// <summary>Short barks for the wisp companion — personality, not guidance.</summary>
        public static string Bark(DiscoveryState? state)
        {
            switch (state)
            {
                case DiscoveryState.Nearby: return "closer. it's listening.";
                case DiscoveryState.Discoverable: return "now. take it.";
                case DiscoveryState.ClaimPending: return "hold still…";
                case DiscoveryState.Collected: return "ours.";
                default: return "scanning…";
            }
        }

        public static string Inventory(int collected, int total)
        {
            if (collected <= 0)
                return "Empty hands. The city will fill them.";
            if (collected < total)
                return "A growing collection. The remaining signals feel heavier.";
            return "Complete. This is what the whole sector looks like, owned.";
        }
    }
}
