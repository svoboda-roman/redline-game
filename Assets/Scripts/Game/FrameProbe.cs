using System.Diagnostics;
using System.Text;
using Debug = UnityEngine.Debug;

namespace Redline.Game
{
    /// <summary>
    /// Diagnosis of long frames (REDLINE_TIMING=1 only; otherwise every call returns at once): times the named sections
    /// of RedlineGame.Update and, whenever a frame's own sections or the gap since the previous frame (which includes
    /// rendering and the GPU) exceed <see cref="Threshold"/> ms, logs a "[FrameProbe]" line with each section's time.
    /// </summary>
    /// <example><code>
    /// FrameProbe.Begin(); ... FrameProbe.Mark("sim"); ... FrameProbe.Mark("views"); FrameProbe.End("steps=3");
    /// </code></example>
    public static class FrameProbe
    {
        public static readonly bool On = System.Environment.GetEnvironmentVariable("REDLINE_TIMING") == "1";
        private const double Threshold = 200.0;
        private static readonly Stopwatch Section = new Stopwatch();
        private static readonly Stopwatch Gap = new Stopwatch();
        private static readonly StringBuilder Line = new StringBuilder(256);
        private static double _sum;

        // Rendering of the last frame: from the first camera context to the last one ending, and what followed it.
        private static readonly Stopwatch Render = new Stopwatch();
        private static double _renderMs, _renderStartAfterUpdateMs;
        private static bool _hooked;

        private static void HookRendering()
        {
            if (_hooked) return;
            _hooked = true;
            // The player pauses while its window is not focused (runInBackground off): log it so such gaps are not
            // mistaken for freezes.
            UnityEngine.Application.focusChanged += focused => Debug.Log("[FrameProbe] window focus " + (focused ? "regained" : "LOST") + " at " + System.DateTime.Now.ToString("HH:mm:ss"));
            UnityEngine.Rendering.RenderPipelineManager.beginContextRendering += (_, __) =>
            {
                if (!Render.IsRunning) { _renderStartAfterUpdateMs = Gap.Elapsed.TotalMilliseconds; Render.Restart(); }
            };
            UnityEngine.Rendering.RenderPipelineManager.endContextRendering += (_, __) =>
            {
                _renderMs = Render.Elapsed.TotalMilliseconds;
            };
        }

        public static void Begin()
        {
            if (!On) return;
            HookRendering();
            double gap = Gap.IsRunning ? Gap.Elapsed.TotalMilliseconds : 0.0;
            Line.Clear();
            if (gap > Threshold)
                Line.Append("gapSinceLastFrame=").Append(gap.ToString("F0")).Append("ms (renderStartsAfter=")
                    .Append(_renderStartAfterUpdateMs.ToString("F0")).Append(" renderCpu=").Append(_renderMs.ToString("F0"))
                    .Append(" afterRender=").Append((gap - _renderStartAfterUpdateMs - _renderMs).ToString("F0")).Append(") ");
            Render.Reset();
            _sum = 0.0;
            Section.Restart();
        }

        public static void Mark(string name)
        {
            if (!On) return;
            double ms = Section.Elapsed.TotalMilliseconds;
            _sum += ms;
            Line.Append(name).Append('=').Append(ms.ToString("F1")).Append(' ');
            Section.Restart();
        }

        public static void End(string state)
        {
            if (!On) return;
            if (_sum > Threshold || Line.ToString().StartsWith("gap")) Debug.Log("[FrameProbe] " + Line + "| " + state);
            Gap.Restart();
        }
    }
}
