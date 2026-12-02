using System;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;

namespace Haru.Diagnostics.BugReporting
{
    /// <summary>
    /// Tracks a rolling window of unscaled frame times and per-frame GC allocations to produce
    /// <see cref="PerformanceSnapshot"/> telemetry for bug reports.
    /// </summary>
    public sealed class PerformanceSampler : IDisposable
    {
        private readonly float[] _frameTimes;
        private int _index;
        private int _sampleCount;
        private float _lastDeltaTime;
        private ProfilerRecorder _gcAllocRecorder;

        /// <summary>
        /// Initializes a new <see cref="PerformanceSampler"/> and starts a <see cref="ProfilerRecorder"/>
        /// for <c>"GC Allocated In Frame"</c> when supported by the target platform.
        /// </summary>
        /// <param name="sampleWindow">Number of frames retained for rolling average and minimum FPS; clamped to a minimum of <c>10</c>.</param>
        public PerformanceSampler(int sampleWindow = 120)
        {
            _frameTimes = new float[Math.Max(10, sampleWindow)];
            try
            {
                _gcAllocRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            }
            catch
            {
                // Safe fallback if ProfilerRecorder metric is unavailable on target platform.
            }
        }

        /// <summary>
        /// Records a single frame duration into the rolling circular sample buffer.
        /// Samples at or below <c>0.00001</c> seconds are ignored to avoid division instability.
        /// </summary>
        /// <param name="unscaledDeltaTime">Frame duration in seconds (typically <see cref="Time.unscaledDeltaTime"/>).</param>
        public void SampleFrame(float unscaledDeltaTime)
        {
            if (unscaledDeltaTime <= 0.00001f)
                return;

            _lastDeltaTime = unscaledDeltaTime;
            _frameTimes[_index] = unscaledDeltaTime;
            _index = (_index + 1) % _frameTimes.Length;
            if (_sampleCount < _frameTimes.Length)
                _sampleCount++;
        }

        /// <summary>
        /// Computes current, rolling average, and minimum FPS alongside frame time, GC allocation,
        /// and Unity/Mono memory usage metrics.
        /// </summary>
        /// <returns>A rounded <see cref="PerformanceSnapshot"/> reflecting the current sample window.</returns>
        public PerformanceSnapshot CaptureSnapshot()
        {
            float sum = 0f;
            float maxDelta = 0f;

            for (int i = 0; i < _sampleCount; i++)
            {
                float dt = _frameTimes[i];
                sum += dt;
                if (dt > maxDelta)
                    maxDelta = dt;
            }

            float avgDelta = _sampleCount > 0 ? sum / _sampleCount : _lastDeltaTime;
            float currentFps = _lastDeltaTime > 0.00001f ? 1f / _lastDeltaTime : 0f;
            float avgFps = avgDelta > 0.00001f ? 1f / avgDelta : 0f;
            float minFps = maxDelta > 0.00001f ? 1f / maxDelta : 0f;

            long gcBytes = _gcAllocRecorder.Valid ? _gcAllocRecorder.LastValue : 0L;

            return new PerformanceSnapshot
            {
                currentFps = (float)Math.Round(currentFps, 1),
                averageFps = (float)Math.Round(avgFps, 1),
                minFps = (float)Math.Round(minFps, 1),
                frameTimeMs = (float)Math.Round(_lastDeltaTime * 1000f, 2),
                gcAllocatedBytesLastFrame = gcBytes,
                totalAllocatedMemoryMb = (float)Math.Round(Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f), 2),
                monoUsedMemoryMb = (float)Math.Round(Profiler.GetMonoUsedSizeLong() / (1024f * 1024f), 2)
            };
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_gcAllocRecorder.Valid)
                _gcAllocRecorder.Dispose();
        }
    }
}
