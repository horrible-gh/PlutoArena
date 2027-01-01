using System;
using System.Globalization;

namespace PlutoArena
{
    /// <summary>
    /// Pluto's real activity in one game, counted from the commands the bridge
    /// sent to StarCraft (bridge.log, "command_frame" lines).
    ///
    /// The APM limit of a rank counts orders only; the bridge lets selections
    /// (packet 0x63) pass for free. StarCraft's APM counts both, so the limit of
    /// 100 on rank F shows up as about 180 APM in the game.
    /// </summary>
    internal sealed class ArenaActivity
    {
        /// <summary>StarCraft "Fastest": 23.81 frames per second.</summary>
        private const double FramesPerMinute = 23.81 * 60.0;

        private const string FrameKey = "{\"command_frame\":";
        private const string PacketKey = "\"packet_hex\":\"";

        public int Orders { get; private set; }
        public int Selections { get; private set; }
        public int LastFrame { get; private set; }

        /// <summary>Counts a line of bridge.log; other lines are ignored.</summary>
        public void Read(string line)
        {
            if (!line.StartsWith(FrameKey, StringComparison.Ordinal))
                return;

            int packet = line.IndexOf(PacketKey, StringComparison.Ordinal);
            int comma = line.IndexOf(',');

            if (packet < 0 || comma < 0)
                return;

            if (int.TryParse(line.AsSpan(FrameKey.Length, comma - FrameKey.Length), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out int frame) && frame > LastFrame)
                LastFrame = frame;

            if (string.CompareOrdinal(line, packet + PacketKey.Length, "63", 0, 2) == 0)
                Selections++;
            else
                Orders++;
        }

        /// <summary>"133 APM (orders 74 + selections 59)" over the given game length (0 = up to the last command).</summary>
        public string Describe(int gameFrames)
        {
            int frames = Math.Max(gameFrames, LastFrame);

            if (frames <= 0)
                return "no commands";

            double minutes = frames / FramesPerMinute;

            return string.Format(CultureInfo.InvariantCulture, "{0:0} APM (orders {1:0} + selections {2:0})",
                (Orders + Selections) / minutes, Orders / minutes, Selections / minutes);
        }
    }
}
