# unity-bug-reporter-console

Unity developer QA suite combining an always-active In-Game Bug Reporter & Repro Capture system with a release-stripped Debug Command Console and a UI Toolkit Editor Workbench.

## Highlights

- **Zero hard dependencies:** Core runtime compiles with zero external packages. `com.unity.inputsystem` is strictly optional and auto-wired via `versionDefines` (`DEVQA_INPUT_SYSTEM`), with Legacy Input Manager fallback and custom input hooks (`DevQAInputHooks`).
- **Release-build command stripping:**
  - `Diagnostics.BugReporting` is active in **all builds** (Editor, Development, and Release).
  - `Diagnostics.Commands` and `Diagnostics.Console` keep all public APIs (`[DebugCommand]`, `IDebugCommandProvider`, `DevConsoleController.RegisterCommand`, etc.) compiling cleanly in every build, while runtime command discovery, execution, and console IMGUI rendering are guarded by `UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE`.
- **Console ↔ Bug Reporter cross-integration:**
  - Built-in `bugreport` console command (`bugreport`, `bugreport "Title" "Description"`, or `bugreport --submit "Title" ["Description"]`).
  - Automatic attachment of debug console command history and output lines (`console_history.txt` & `console_history.json`) inside exported `.zip` bug bundles.
  - Zero-prefab IMGUI runtime overlays coordinated so opening the Bug Reporter automatically hides the console before capturing a clean end-of-frame PNG screenshot.
- **Unified UI Toolkit Workbench (`DevQAWorkbenchWindow`):**
  - **Debug Console tab:** Live Play/Edit mode badge, Enter-to-run, Tab autocomplete, Up/Down history, clickable suggestion chips, searchable command catalog, and live output log.
  - **Bug Report Viewer tab:** Inspect `.zip` bundles with screenshot preview, performance KPIs, device/build info, custom context, searchable/filterable logs, input timeline, scene snapshot, and attached console history.
  - **Settings & Build Status tab:** Inline `BugReporterConfig` inspector, quick asset creation, and live build-stripping + input backend status badges.

## Requirements

- Unity `6000.0` or newer
- Zero required external packages
- Optional: `com.unity.inputsystem` (`1.0.0+`) for automatic New Input System breadcrumb & hotkey bridging

## Installation

### Unity Package Manager (Git URL)

1. Open **Window > Package Manager** in Unity 6 (`6000.0+`).
2. Click **+** (top-left) and choose **Install package from git URL...**.
3. Enter:

```text
https://github.com/haruchanz64/unity-bug-reporter-console.git
```

### Local package

Add `com.haruchanz64.bug-reporter-console` to `Packages/manifest.json`:

```json
{
  "dependencies": {
    "com.haruchanz64.bug-reporter-console": "file:../Plugins/unity-bug-reporter-console"
  }
}
```

## Quick Start

1. Open **Tools > Bug Reporter Console > DevQA Workbench**.
2. Enter Play Mode:
   - Press **`** (`BackQuote`) to open the in-game Debug Console (Editor & Development builds). Try `help`, `clear`, or `bugreport "Test issue"`.
   - Press **F9** to open the in-game Bug Reporter overlay (all builds).
3. *(Optional)* Create `Assets/Resources/BugReporterConfig.asset` via the **Settings & Build Status** tab (or **Assets > Create > Diagnostics > Bug Reporter Config**) to customize hotkeys, ring-buffer capacities, local output directory, or Webhook/GitHub/Trello transports.
4. *(Optional)* Add a scene-configured controller via **Tools > Bug Reporter Console > Add DevConsoleController to Scene** or **GameObject > Bug Reporter Console > DevConsoleController**.

## Assemblies & Namespaces

| Assembly | Root Namespace | Notes |
| :--- | :--- | :--- |
| `Diagnostics.Runtime` | `Diagnostics` | Zero external references; contains `Diagnostics.BugReporting`, `Diagnostics.Commands`, and `Diagnostics.Console`. |
| `Diagnostics.InputSystem` | `Diagnostics.InputSystemBridge` | Auto-compiled only when `com.unity.inputsystem >= 1.0.0` is installed (`DEVQA_INPUT_SYSTEM`). |
| `Diagnostics.Editor` | `Diagnostics.Editor` | Unified UI Toolkit Workbench (`DevQAWorkbenchWindow`), `BugReporterConfigEditor`, and `DevConsoleSceneUtility`. |
| `Diagnostics.Editor.Tests` | `Diagnostics.Tests` | EditMode NUnit test suite covering ring buffers, `.zip` round-trips, tokenizer/history, typed commands, `bugreport` command, and Editor utilities. |

## Code Examples

### Custom Bug Context (`IBugContextProvider`)

```csharp
using System.Collections.Generic;
using Diagnostics.BugReporting;
using UnityEngine;

public sealed class PlayerContextProvider : MonoBehaviour, IBugContextProvider
{
    public string SectionName => "Player State";

    private void OnEnable() => BugReporter.RegisterContextProvider(this);
    private void OnDisable() => BugReporter.UnregisterContextProvider(this);

    public void PopulateContext(IDictionary<string, string> target)
    {
        target["Position"] = transform.position.ToString("F2");
    }
}
```

### Static `[DebugCommand]` with Typed Arguments

```csharp
using Diagnostics.Commands;
using Diagnostics.Console;
using UnityEngine;

public static class GameplayCheats
{
    [DebugCommand("tp", "Teleports to world coordinates", "tp <x,y,z>")]
    public static void Teleport(Vector3 destination)
    {
        DevConsoleController.Instance?.LogOutput($"Teleported to {destination}");
    }
}
```

## License

[MIT](LICENSE.md)
