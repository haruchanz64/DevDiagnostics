using System;
using System.Collections.Generic;
using UnityEngine;

namespace Haru.Diagnostics.BugReporting
{
    /// <summary>
    /// Severity level assigned to a captured bug report.
    /// </summary>
    public enum BugSeverity
    {
        /// <summary>Minor defect or cosmetic issue with minimal gameplay impact.</summary>
        Low = 0,
        /// <summary>Standard functional issue with a workaround available.</summary>
        Medium = 1,
        /// <summary>Major defect that significantly disrupts gameplay or features.</summary>
        High = 2,
        /// <summary>Blocker, softlock, data loss, or crash requiring immediate attention.</summary>
        Critical = 3
    }

    /// <summary>
    /// Functional area category assigned to a captured bug report.
    /// </summary>
    public enum BugCategory
    {
        /// <summary>Gameplay mechanics, physics, AI, or progression issues.</summary>
        Gameplay = 0,
        /// <summary>HUD, menus, input focus, or layout issues.</summary>
        UI = 1,
        /// <summary>Sound effects, music, mixing, or spatial audio issues.</summary>
        Audio = 2,
        /// <summary>Rendering, lighting, shaders, animations, or art issues.</summary>
        Visual = 3,
        /// <summary>Frame drops, stutters, memory spikes, or loading slowdowns.</summary>
        Performance = 4,
        /// <summary>Unhandled exceptions, freezes, or application crashes.</summary>
        Crash = 5,
        /// <summary>Any issue that does not fit the other predefined categories.</summary>
        Other = 6
    }

    /// <summary>
    /// Serializable record of a single Unity console log entry captured by <see cref="LogCaptureService"/>.
    /// </summary>
    [Serializable]
    public sealed class LogEntry
    {
        /// <summary>ISO-8601 UTC timestamp when the log message was received.</summary>
        public string timestampUtc;
        /// <summary>Seconds elapsed since log capture started.</summary>
        public float elapsedSeconds;
        /// <summary>Stringified <see cref="LogType"/> value (for example, <c>"Log"</c>, <c>"Warning"</c>, or <c>"Error"</c>).</summary>
        public string logType;
        /// <summary>Log condition message text.</summary>
        public string message;
        /// <summary>Captured stack trace text, or empty string when unavailable.</summary>
        public string stackTrace;
    }

    /// <summary>
    /// Serializable record of a single player input event captured by <see cref="InputBreadcrumbRecorder"/>.
    /// </summary>
    [Serializable]
    public sealed class InputBreadcrumb
    {
        /// <summary>ISO-8601 UTC timestamp when the input event was recorded.</summary>
        public string timestampUtc;
        /// <summary>Seconds elapsed since input recording started.</summary>
        public float elapsedSeconds;
        /// <summary>Source device name (for example, <c>"Keyboard"</c>, <c>"Mouse"</c>, or an Input System device display name).</summary>
        public string device;
        /// <summary>Control name or key identifier.</summary>
        public string control;
        /// <summary>Action description (for example, <c>"Pressed"</c>).</summary>
        public string action;
        /// <summary>Optional formatted value such as button state or screen-space pointer coordinates.</summary>
        public string value;
    }

    /// <summary>
    /// Point-in-time frame rate and memory telemetry captured by <see cref="PerformanceSampler"/>.
    /// </summary>
    [Serializable]
    public sealed class PerformanceSnapshot
    {
        /// <summary>Instantaneous FPS derived from the most recent frame delta, rounded to one decimal place.</summary>
        public float currentFps;
        /// <summary>Mean FPS across the rolling sample window, rounded to one decimal place.</summary>
        public float averageFps;
        /// <summary>Minimum FPS observed within the rolling sample window, rounded to one decimal place.</summary>
        public float minFps;
        /// <summary>Most recent frame duration in milliseconds, rounded to two decimal places.</summary>
        public float frameTimeMs;
        /// <summary>GC bytes allocated on the last frame from Unity's <c>ProfilerRecorder</c>, or <c>0</c> if unavailable.</summary>
        public long gcAllocatedBytesLastFrame;
        /// <summary>Total Unity-allocated memory in megabytes, rounded to two decimal places.</summary>
        public float totalAllocatedMemoryMb;
        /// <summary>Managed Mono heap memory currently in use in megabytes, rounded to two decimal places.</summary>
        public float monoUsedMemoryMb;
    }

    /// <summary>
    /// Hardware, OS, display, and build metadata captured at report creation time.
    /// </summary>
    [Serializable]
    public sealed class DeviceSnapshot
    {
        /// <summary>Operating system version string reported by <see cref="SystemInfo.operatingSystem"/>.</summary>
        public string operatingSystem;
        /// <summary>Hardware model string reported by <see cref="SystemInfo.deviceModel"/>.</summary>
        public string deviceModel;
        /// <summary>CPU description reported by <see cref="SystemInfo.processorType"/>.</summary>
        public string processorType;
        /// <summary>Installed system RAM in megabytes.</summary>
        public int systemMemoryMb;
        /// <summary>GPU name reported by <see cref="SystemInfo.graphicsDeviceName"/>.</summary>
        public string graphicsDeviceName;
        /// <summary>Dedicated graphics memory in megabytes.</summary>
        public int graphicsMemoryMb;
        /// <summary>Current screen dimensions formatted as <c>"{width}x{height}"</c>.</summary>
        public string screenResolution;
        /// <summary>Unity runtime version string.</summary>
        public string unityVersion;
        /// <summary>Application build version from <see cref="Application.version"/>.</summary>
        public string applicationVersion;
        /// <summary>Application product name from <see cref="Application.productName"/>.</summary>
        public string productName;
        /// <summary>Stringified <see cref="RuntimePlatform"/> value.</summary>
        public string platform;
        /// <summary>Active quality preset name or numeric fallback index.</summary>
        public string qualityLevel;

        /// <summary>
        /// Captures a new <see cref="DeviceSnapshot"/> from Unity's <see cref="SystemInfo"/>, <see cref="Screen"/>,
        /// <see cref="Application"/>, and <see cref="QualitySettings"/> APIs.
        /// </summary>
        /// <returns>A populated <see cref="DeviceSnapshot"/> for the current runtime environment.</returns>
        public static DeviceSnapshot CaptureCurrent()
        {
            string quality = QualitySettings.names != null && QualitySettings.GetQualityLevel() < QualitySettings.names.Length
                ? QualitySettings.names[QualitySettings.GetQualityLevel()]
                : QualitySettings.GetQualityLevel().ToString();

            return new DeviceSnapshot
            {
                operatingSystem = SystemInfo.operatingSystem,
                deviceModel = SystemInfo.deviceModel,
                processorType = SystemInfo.processorType,
                systemMemoryMb = SystemInfo.systemMemorySize,
                graphicsDeviceName = SystemInfo.graphicsDeviceName,
                graphicsMemoryMb = SystemInfo.graphicsMemorySize,
                screenResolution = $"{Screen.width}x{Screen.height}",
                unityVersion = Application.unityVersion,
                applicationVersion = Application.version,
                productName = Application.productName,
                platform = Application.platform.ToString(),
                qualityLevel = quality
            };
        }
    }

    /// <summary>
    /// Lightweight summary of a root <see cref="GameObject"/> captured inside a <see cref="SceneSnapshot"/>.
    /// </summary>
    [Serializable]
    public sealed class SceneObjectSummary
    {
        /// <summary>GameObject name.</summary>
        public string name;
        /// <summary>Whether the GameObject is active in the scene hierarchy.</summary>
        public bool activeInHierarchy;
        /// <summary>Number of direct child transforms.</summary>
        public int childCount;
        /// <summary>World-space position formatted with two decimal places.</summary>
        public string position;
        /// <summary>Comma-separated component type names attached to this GameObject, using <c>"MissingScript"</c> for null references.</summary>
        public string components;
    }

    /// <summary>
    /// Serializable summary of loaded scenes, main camera pose, and active scene root GameObjects.
    /// </summary>
    [Serializable]
    public sealed class SceneSnapshot
    {
        /// <summary>Name of the active Unity scene, or <c>"(None)"</c> when invalid.</summary>
        public string activeSceneName;
        /// <summary>Names of all currently loaded valid scenes.</summary>
        public List<string> loadedScenes = new List<string>();
        /// <summary>World-space position of <see cref="Camera.main"/> formatted to two decimal places, or <c>null</c> when no main camera exists.</summary>
        public string mainCameraPosition;
        /// <summary>Euler rotation of <see cref="Camera.main"/> in degrees formatted to one decimal place, or <c>null</c> when no main camera exists.</summary>
        public string mainCameraRotationEuler;
        /// <summary>Root GameObject summaries sampled from the active scene up to the configured object cap.</summary>
        public List<SceneObjectSummary> rootObjects = new List<SceneObjectSummary>();
    }

    /// <summary>
    /// Serializable snapshot of developer console command history and output lines captured alongside a bug report.
    /// </summary>
    [Serializable]
    public sealed class ConsoleSnapshot
    {
        /// <summary>Chronological list of commands executed in the debug console.</summary>
        public List<string> commandHistory = new List<string>();
        /// <summary>Chronological console output lines recorded in the debug console buffer.</summary>
        public List<string> outputLines = new List<string>();

        /// <summary>
        /// Gets whether either command history or console output contains any entries.
        /// </summary>
        public bool HasEntries =>
            (commandHistory != null && commandHistory.Count > 0) ||
            (outputLines != null && outputLines.Count > 0);
    }

    /// <summary>
    /// Serializable key-value pair used to persist <see cref="IBugContextProvider"/> dictionary entries with <see cref="JsonUtility"/>.
    /// </summary>
    [Serializable]
    public sealed class KeyValueEntry
    {
        /// <summary>Context entry key.</summary>
        public string key;
        /// <summary>Context entry value.</summary>
        public string value;

        /// <summary>
        /// Creates an empty <see cref="KeyValueEntry"/> for serialization.
        /// </summary>
        public KeyValueEntry() { }

        /// <summary>
        /// Creates a <see cref="KeyValueEntry"/> with the specified key and value.
        /// </summary>
        /// <param name="key">Entry key name.</param>
        /// <param name="value">Entry string value.</param>
        public KeyValueEntry(string key, string value)
        {
            this.key = key;
            this.value = value;
        }
    }

    /// <summary>
    /// Named group of custom key-value diagnostics contributed by a single <see cref="IBugContextProvider"/>.
    /// </summary>
    [Serializable]
    public sealed class ContextSection
    {
        /// <summary>Display heading for this custom context group.</summary>
        public string sectionName;
        /// <summary>Ordered key-value entries collected from the provider.</summary>
        public List<KeyValueEntry> entries = new List<KeyValueEntry>();
    }

    /// <summary>
    /// <see cref="JsonUtility"/> root wrapper for serializing a list of <see cref="LogEntry"/> items.
    /// </summary>
    [Serializable]
    public sealed class LogListWrapper
    {
        /// <summary>Wrapped log entries.</summary>
        public List<LogEntry> logs = new List<LogEntry>();
    }

    /// <summary>
    /// <see cref="JsonUtility"/> root wrapper for serializing <c>inputs.json</c> inside a bug report archive.
    /// </summary>
    [Serializable]
    public sealed class InputListWrapper
    {
        /// <summary>Wrapped input breadcrumb entries.</summary>
        public List<InputBreadcrumb> inputs = new List<InputBreadcrumb>();
    }

    /// <summary>
    /// <see cref="JsonUtility"/> root wrapper for serializing <c>context.json</c> inside a bug report archive.
    /// </summary>
    [Serializable]
    public sealed class ContextListWrapper
    {
        /// <summary>Wrapped custom context sections.</summary>
        public List<ContextSection> sections = new List<ContextSection>();
    }

    /// <summary>
    /// Root serializable payload representing a complete captured bug report, its diagnostics,
    /// attached console command history/output, and optional screenshot bytes.
    /// </summary>
    [Serializable]
    public sealed class BugReportData
    {
        /// <summary>Short 8-character hexadecimal report identifier.</summary>
        public string reportId;
        /// <summary>ISO-8601 UTC creation timestamp.</summary>
        public string createdAtUtc;
        /// <summary>User-entered or default bug title.</summary>
        public string title;
        /// <summary>User-entered description or reproduction steps.</summary>
        public string description;
        /// <summary>Assigned severity level.</summary>
        public BugSeverity severity;
        /// <summary>Assigned bug category.</summary>
        public BugCategory category;
        /// <summary>Hardware, OS, and application build snapshot.</summary>
        public DeviceSnapshot device;
        /// <summary>Frame rate and memory telemetry snapshot, or <c>null</c> if unavailable.</summary>
        public PerformanceSnapshot performance;
        /// <summary>Scene and root object snapshot, or <c>null</c> if omitted.</summary>
        public SceneSnapshot scene;
        /// <summary>Chronological console log entries included in the report.</summary>
        public List<LogEntry> logs = new List<LogEntry>();
        /// <summary>Chronological player input breadcrumbs included in the report.</summary>
        public List<InputBreadcrumb> inputs = new List<InputBreadcrumb>();
        /// <summary>Custom game-state sections collected from registered <see cref="IBugContextProvider"/> instances.</summary>
        public List<ContextSection> customContext = new List<ContextSection>();
        /// <summary>Captured developer console command history and output lines, or <c>null</c> if omitted.</summary>
        public ConsoleSnapshot console;

        /// <summary>
        /// Raw PNG-encoded screenshot bytes stored separately as <c>screenshot.png</c> in exported bundles
        /// rather than inline inside <c>report.json</c>.
        /// </summary>
        [NonSerialized]
        public byte[] screenshotPng;

        /// <summary>
        /// Convenience accessor returning the attached console command history list (never <c>null</c>).
        /// </summary>
        public List<string> ConsoleHistory => console?.commandHistory ?? new List<string>();

        /// <summary>
        /// Convenience accessor returning the attached console output lines list (never <c>null</c>).
        /// </summary>
        public List<string> ConsoleOutput => console?.outputLines ?? new List<string>();
    }
}
