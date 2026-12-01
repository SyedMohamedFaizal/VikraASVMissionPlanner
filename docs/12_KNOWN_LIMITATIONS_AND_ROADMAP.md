# 12 — Known Limitations & Strategic Roadmap

This document outlines known limitations, remaining technical debt, and a prioritized engineering roadmap for Vikra ASV Mission Planner.

---

## 1. Known Limitations & Technical Debt

### 1. Hardcoded Dependency Paths in `.csproj`
- **Issue**: Project file references Mission Planner assemblies via absolute local path `C:\MissionPlanner\MissionPlannerTests\bin\Debug\net472\`.
- **Impact**: Cloning the repository onto a workstation where Mission Planner is not installed at `C:\MissionPlanner` will result in reference resolution failures.
- **Recommendation**: Bundle external assemblies into a repo-local `lib/` directory or package them via local NuGet feed.

### 2. Large Form Coordination File (`Form1.cs`)
- **Issue**: While bottom controls, UDP reception, camera capture, target state, and target overlays were successfully extracted, `Form1.cs` remains large (~8,700 lines) due to programmatic UI creation and interactive GMap event handling.
- **Impact**: Higher cognitive load when modifying UI views.
- **Recommendation**: Incrementally extract page-level panels (e.g. `MissionPageView`, `DataPageView`, `TargetModePageView`) into dedicated WinForms `UserControl` classes.

### 3. MOOS-IvP Integration Incomplete
- **Issue**: `MoosTest.cs` is currently a placeholder class.
- **Impact**: Direct MOOSDB network communication (for naval autonomous behavior coordination) is not yet active.
- **Recommendation**: Implement a managed MOOSDB client using sockets or libmoos wrappers.

### 4. Headless Environment Hardware Testing
- **Issue**: Physical Pixhawk autopilot hardware, USB webcam, and live Jetson YOLO sender were unavailable in the development environment.
- **Impact**: End-to-end telemetry streaming and physical video feeds could not be physically tested on water.
- **Mitigation**: Simulated kinematic physics, reflection unit tests, and synthetic target modes were used for verification.

---

## 2. Prioritized Engineering Roadmap

```
  ┌─────────────────────────────────────────────────────────────┐
  │                    ENGINEERING ROADMAP                      │
  ├─────────────────────────────────────────────────────────────┤
  │ Phase 1: Portability & Dependency Management     (HIGH)     │
  │ Phase 2: Page UserControl Modularization         (MEDIUM)   │
  │ Phase 3: MOOSDB Bi-Directional Bridge            (MEDIUM)   │
  │ Phase 4: SITL Autopilot Simulation Integration   (LOW)      │
  └─────────────────────────────────────────────────────────────┘
```

### Phase 1: Portability & Dependency Management (Priority: High)
- **Objective**: Decouple project build from machine-specific `C:\MissionPlanner` paths.
- **Action Items**:
  1. Create a `ThirdParty/MissionPlanner` directory within the solution root.
  2. Copy verified Mission Planner assemblies into this directory.
  3. Update `VikraASVMissionPlanner.csproj` to reference `$(SolutionDir)ThirdParty\...`.

### Phase 2: Page UserControl Modularization (Priority: Medium)
- **Objective**: Reduce `Form1.cs` to a coordinator under 1,000 lines.
- **Action Items**:
  1. Extract `BuildMissionPage()` into `Views/MissionPageView.cs : UserControl`.
  2. Extract `BuildDataPage()` into `Views/DataPageView.cs : UserControl`.
  3. Extract `BuildTargetModePage()` into `Views/TargetModePageView.cs : UserControl`.
  4. Extract `BuildSimulationPage()` into `Views/SimulationPageView.cs : UserControl`.

### Phase 3: MOOS-IvP Bi-Directional Bridge (Priority: Medium)
- **Objective**: Connect Vikra ASV to MOOS-IvP autonomy architecture.
- **Action Items**:
  1. Implement TCP socket client in `MoosTest.cs` connecting to MOOSDB port (default 9000).
  2. Publish ASV state variables: `NAV_X`, `NAV_Y`, `NAV_SPEED`, `NAV_HEADING`.
  3. Subscribe to Helm desired variables: `DESIRED_HEADING`, `DESIRED_SPEED`.

### Phase 4: Software-in-the-Loop (SITL) Testing Harness (Priority: Low)
- **Objective**: Automated regression testing against a virtual ArduPilot instance.
- **Action Items**:
  1. Launch ArduPilot SITL `rover` in a background process.
  2. Connect `MissionPlannerAdapter` over TCP 5760.
  3. Validate automated waypoint mission upload and ACK verification in CI/CD pipeline.
