namespace Redline.Core
{
    /// <summary>Formats the endless run time for the HUD.</summary>
    /// <example><code>RunClock.Format(75);   // "1:15"; 3725 -> "1:02:05"</code></example>
    public static class RunClock
    {
        /// <summary>Whole seconds as M:SS, or H:MM:SS from an hour on (negative counts as 0).</summary>
        public static string Format(int seconds)
        {
            if (seconds < 0) seconds = 0;
            int h = seconds / 3600, m = seconds / 60 % 60, s = seconds % 60;
            return h > 0 ? h + ":" + m.ToString("00") + ":" + s.ToString("00") : m + ":" + s.ToString("00");
        }
    }
}
