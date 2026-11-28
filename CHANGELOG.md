# Changelog

All notable changes to this package will be documented in this file.

## [1.0.0] - 2026-11-28
### Added
- Initial unified Unity 6 release merging `BugReportToolkit` and `DebugCommandSystem` under `com.haruchanz64.devqa-toolkit` (`DevQAToolkit.*` namespaces).
- Zero-dependency runtime architecture with optional `DevQAToolkit.InputSystem` bridge compiled automatically via `versionDefines` (`DEVQA_INPUT_SYSTEM`).
- Automatic release-build stripping for Debug Commands and in-game console (`UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE`) while keeping all public APIs compilable and Bug Reporting active in all builds.
- Built-in `bugreport` command supporting interactive overlay launch, pre-filled title/description, and `--submit` direct capture.
- Automatic attachment of debug console command history and output lines (`console_history.txt` and `console_history.json`) in exported `.zip` bug bundles.
- Expanded typed argument parsing in `CommandArgumentParser` for `Vector2`, `Vector3`, and `Color` alongside `string`, `int`, `float`, `double`, `bool`, and enums.
- Unified Unity 6 UI Toolkit Editor Workbench (**Tools > HaruChanZ64 > Analysis > DevQAToolkit > DevQA Workbench**) combining Debug Console, Bug Report Viewer (with Console tab), and Settings / Build Status.
- Combined `Samples~/BasicIntegration` sample and EditMode NUnit test suite.
