# Vikra ASV Mission Planner — Technical Documentation

Welcome to the comprehensive technical documentation for **Vikra ASV Mission Planner** (Autonomous Surface Vehicle Ground Control System).

This documentation provides complete architectural guides, source inventories, data flow diagrams, startup lifecycle specifications, debugging walk-throughs, and an exhaustive knowledge-transfer curriculum designed for technical onboarding.

---

## Documentation Index

| Document | Focus & Description |
| :--- | :--- |
| [01. Project Overview](01_PROJECT_OVERVIEW.md) | Mission, real-world role, ASV survey operations, capabilities, and operational taxonomy. |
| [02. Architecture](02_ARCHITECTURE.md) | Structural layers, component boundaries, dependency graph, and modular design. |
| [03. Directory & File Guide](03_DIRECTORY_AND_FILE_GUIDE.md) | Comprehensive source inventory, class responsibilities, dependencies, and roles. |
| [04. Startup & Lifecycle](04_APPLICATION_STARTUP_AND_LIFECYCLE.md) | Boot sequence (`Program.cs` → `SplashScreen` → `Form1`), lifecycle events, and clean disposal. |
| [05. Modules & Features](05_MODULES_AND_FEATURES.md) | Deep dive into Mission Planning, Simulation, Target Mode, OpenCV Camera, MAVLink, and Telemetry. |
| [06. Data Flows & Communication](06_DATA_FLOWS_AND_COMMUNICATION.md) | Current Kamikaze UDP detection format, Vikra receive pipeline, coordinate command, and peer-side limitations. |
| [07. UDP Diagnostics & Socket Conflict](07_UDP_DIAGNOSTICS.md) | Current UDP endpoints, receiver lifecycle, packet validation, and simulation diagnostics. |
| [Kamikaze Integration Handoff](KAMIKAZE_INTEGRATION_HANDOFF.md) | Verified peer source findings, protocol compatibility, required changes, and safe simulation steps. |
| [08. Build, Run & Configuration](08_BUILD_RUN_AND_CONFIGURATION.md) | Toolchain, MSBuild commands, x64 configuration, dependency resolution, and runtime environment. |
| [09. Testing & Troubleshooting](09_TESTING_AND_TROUBLESHOOTING.md) | Automated parser/network tests, safe synthetic UDP procedure, and verification limits. |
| [10. Architecture Decisions & Tradeoffs](10_ARCHITECTURE_DECISIONS_AND_TRADEOFFS.md) | Technical rationale for modular refactoring, winforms patterns, thread safety, and decoupling. |
| [11. Developer Maintenance Guide](11_DEVELOPER_MAINTENANCE_GUIDE.md) | Practical how-to guide for adding stages, custom UDP commands, new controls, and telemetry panels. |
| [12. Known Limitations & Roadmap](12_KNOWN_LIMITATIONS_AND_ROADMAP.md) | Current architectural debt, unverified hardware integrations, and prioritized roadmap. |
| [Project Knowledge Transfer (for ChatGPT)](PROJECT_KNOWLEDGE_TRANSFER.md) | **Primary Master Transfer Document**: Complete technical reference for ChatGPT to teach the project from A to Z. |
| [Personal Learning Roadmap](LEARNING_ROADMAP.md) | 16-lesson progressive curriculum with code references, quizzes, exercises, and mastery goals. |

---

## Quick Start & Verification

For target UDP protocol details, use the current [data-flow specification](06_DATA_FLOWS_AND_COMMUNICATION.md) and [Kamikaze handoff](KAMIKAZE_INTEGRATION_HANDOFF.md). They supersede older knowledge-transfer notes where UDP details conflict.

### Prerequisites
- **Operating System**: Windows 10/11 (64-bit)
- **Framework**: .NET Framework 4.8 Runtime & Developer Pack
- **Build Tool**: Visual Studio 2022 / Visual Studio Build Tools (MSBuild 17/18+)
- **Target Platform**: `x64` (Required due to 64-bit OpenCvSharp and SQLite native binaries)

### Build Command
Run MSBuild targeting `Debug|x64`:
```powershell
& "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" VikraASVMissionPlanner\VikraASVMissionPlanner.csproj /p:Configuration=Debug /p:Platform=x64
```

### Run Executable
```powershell
& "D:\Projects\VikraASVMissionPlanner\VikraASVMissionPlanner\bin\x64\Debug\VikraASVMissionPlanner.exe"
```
