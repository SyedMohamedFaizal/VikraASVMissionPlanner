# 03 — Directory & File Guide

This document catalogs every application-owned source file in `VikraASVMissionPlanner`, outlining its architectural role, key methods, dependencies, and classification.

---

## Source Tree Overview

```
D:\Projects\VikraASVMissionPlanner\VikraASVMissionPlanner\
├── Controls\
│   ├── LogoControl.cs
│   ├── RoundedPanel.cs
│   ├── SectionPanel.cs
│   ├── ThemeAwareControl.cs
│   ├── ThemeColors.cs
│   ├── ThemeToggleControl.cs
│   └── UiDrawing.cs
├── Forms\
│   └── SplashScreen.cs
├── Managers\
│   ├── MissionManager.cs
│   ├── MissionRouteOptimizer.cs
│   └── TargetTracker.cs
├── Models\
│   ├── AppSettings.cs
│   ├── MissionPlan.cs
│   ├── MissionPoint.cs
│   ├── MissionStage.cs
│   └── PointD.cs
├── Services\
│   ├── CameraManager.cs
│   ├── MissionPlannerAdapter.cs
│   └── TargetUdpReceiver.cs
├── UI\
│   └── TargetOverlayRenderer.cs
├── Properties\
│   ├── AssemblyInfo.cs
│   ├── Resources.Designer.cs
│   └── Settings.Designer.cs
├── Form1.cs
├── Form1.Designer.cs
├── MoosTest.cs
├── Program.cs
├── SettingsForm.cs
├── SettingsForm.Designer.cs
├── TargetData.cs
├── WaypointEditForm.cs
├── App.config
└── VikraASVMissionPlanner.csproj
```

---

## Detailed File Catalog

### 1. Root & Shell

#### `Program.cs`
- **Class**: `Program`
- **Classification**: Infrastructure / Application Entry
- **Responsibility**: Contains the `[STAThread] Main()` method. Configures visual styles, sets compatible text rendering, and starts the message loop with `SplashScreen`.
- **Key Methods**: `Main()`
- **Dependencies**: `System.Windows.Forms`, `VikraASVMissionPlanner.Forms.SplashScreen`

#### `Form1.cs` & `Form1.Designer.cs`
- **Class**: `Form1 : Form`
- **Classification**: UI / Shell Coordinator
- **Responsibility**: Coordinates top-level page navigation (Mission, Data, Simulation, Target Mode, Help), map setup, live telemetry HUD updates, waypoint interactions, and links all managers and services.
- **Key Methods**: `BuildUi()`, `InitializeMap()`, `StartTargetReceiver()`, `StartCamera()`, `BtnLockTarget_Click()`, `OnFormClosing()`
- **Dependencies**: GMap.NET, MissionPlanner, OpenCvSharp, `TargetTracker`, `TargetUdpReceiver`, `CameraManager`, `MissionManager`, `TargetOverlayRenderer`

#### `Forms/SplashScreen.cs`
- **Class**: `SplashScreen : Form`
- **Classification**: UI / Application Lifecycle
- **Responsibility**: Borderless splash window displayed for 1800ms on startup. Displays `splashdark.jpg` and `mpdesktop.ico`, then instantiates and displays `Form1` before closing.
- **Key Methods**: `SplashScreen_Shown()`, `Timer_Tick()`
- **Dependencies**: `System.Windows.Forms`, `System.Drawing`, `Form1`

#### `SettingsForm.cs` & `SettingsForm.Designer.cs`
- **Class**: `SettingsForm : Form`
- **Classification**: UI / Preferences
- **Responsibility**: Modal dialog allowing configuration of theme (Dark/Light), startup page, auto-connect to Pixhawk, and telemetry refresh intervals.
- **Key Methods**: `BuildUi()`, `LoadSettings()`, `SaveSettings()`
- **Dependencies**: `AppSettings`, `System.Windows.Forms`

#### `WaypointEditForm.cs`
- **Class**: `WaypointEditForm`
- **Classification**: UI Stub
- **Responsibility**: Reserved for future individual waypoint attribute editing dialog.

#### `MoosTest.cs`
- **Class**: `MoosTest`
- **Classification**: Infrastructure / Experimental
- **Responsibility**: Reserved class for MOOS-IvP naval autonomy bridge.

---

### 2. Business Managers (`Managers/`)

#### `Managers/MissionManager.cs`
- **Class**: `MissionManager`
- **Classification**: Business Logic
- **Responsibility**: Manages the lifecycle of stages (Cruise, Survey, Burst, Return Cruise, Home). Adds waypoints, sets speeds/altitudes, manages survey polygon vertices, and fires `MissionChanged`.
- **Key Methods**: `AddWaypoint()`, `AddSurveyPolygonPoint()`, `ClearSurveyPolygon()`, `ClearMission()`, `MoveWaypointUp()`, `MoveWaypointDown()`
- **Inputs/Outputs**: Coordinates (Lat, Lon) → `MissionPoint` entities.
- **Dependencies**: `Models/MissionPlan.cs`, `Models/MissionStage.cs`, `Models/MissionPoint.cs`

#### `Managers/MissionRouteOptimizer.cs`
- **Class**: `MissionRouteOptimizer`
- **Classification**: Business Logic / Optimization
- **Responsibility**: Analyzes survey entrance and exit transition distances from the preceding stage (Cruise) to the succeeding stage (Burst/Return Cruise). Reverses the lawnmower order when reverse traversal produces a shorter overall travel distance.
- **Key Methods**: `OptimizeMission()`, `OptimizeSurveyDirection()`, `Distance()`, `Renumber()`
- **Inputs/Outputs**: `MissionPlan` → Reordered survey points.
- **Dependencies**: `Models/MissionPlan.cs`, `Models/MissionStage.cs`

#### `Managers/TargetTracker.cs`
- **Class**: `TargetTracker`
- **Classification**: Business Logic / State Management
- **Responsibility**: Tracks detected visual targets over time. Implements Intersection-over-Union (IoU) overlap and normalized center-distance matching to update existing tracks rather than duplicating them. Prunes tracks unobserved for >3 seconds. Dispatches target lock and unlock commands over UDP.
- **Key Methods**: `ProcessIncomingTarget()`, `PruneStaleTargets()`, `AddTestTarget()`, `SendLockCommandAsync()`, `SendUnlockCommandAsync()`, `Clear()`
- **Inputs/Outputs**: Raw `TargetData` & `IPEndPoint` → Matched `TargetData` track.
- **Dependencies**: `TargetData.cs`, `System.Net.Sockets`

---

### 3. Services & Infrastructure (`Services/`)

#### `Services/TargetUdpReceiver.cs`
- **Class**: `TargetUdpReceiver : IDisposable`
- **Classification**: Communication / Networking
- **Responsibility**: Dedicated listener on UDP port 5005. Designed with single-bind ownership, non-blocking socket error handling, design-time execution checks, cancellation tokens, and CSV parsing (`px,py,xc,yc,w,h`).
- **Key Methods**: `Start()`, `Stop()`, `ReceiveLoopAsync()`, `ParseTargetMessage()`, `Dispose()`
- **Inputs/Outputs**: UDP datagrams on port 5005 → `TargetDataReceivedEventArgs`.
- **Dependencies**: `System.Net.Sockets`, `TargetData.cs`

#### `Services/CameraManager.cs`
- **Class**: `CameraManager : IDisposable`
- **Classification**: Hardware / Video Streaming
- **Responsibility**: Encapsulates OpenCvSharp `VideoCapture` lifecycle. Connects to USB webcams (index 0) or RTSP streams via FFMPEG. Runs a 33ms acquisition timer, converts native `Mat` to managed `Bitmap`, and fires `FrameAcquired`.
- **Key Methods**: `Start()`, `Stop()`, `FrameTimer_Tick()`, `Dispose()`
- **Inputs/Outputs**: Camera source string → GDI+ `Bitmap` frames.
- **Dependencies**: `OpenCvSharp`, `OpenCvSharp.Extensions`

#### `Services/MissionPlannerAdapter.cs`
- **Class**: `MissionPlannerAdapter`
- **Classification**: Hardware / Autopilot Bridge
- **Responsibility**: Connects to Pixhawk / ArduPilot via Mission Planner core libraries (`MAVLinkInterface`, `MainV2.comPort`). Reads MAVLink telemetry packets and uploads waypoint lists to the autopilot.
- **Key Methods**: `ConnectAsync()`, `StartTelemetryLoop()`, `UploadMissionAsync()`, `ReadMissionAsync()`
- **Dependencies**: `MAVLink`, `MissionPlanner.exe`, `MissionPlanner.Comms`

---

### 4. UI & Custom Controls (`Controls/`, `UI/`)

#### `UI/TargetOverlayRenderer.cs`
- **Class**: `TargetOverlayRenderer`
- **Classification**: UI Rendering / Coordinate Transform
- **Responsibility**: Letterbox coordinate transformation from camera detector pixel coordinates into PictureBox display coordinates. Renders colored bounding boxes (Lime = selected, Red = detected) and performs hit-testing on double-click.
- **Key Methods**: `GetTargetDisplayRectangle()`, `RenderTargets()`, `HitTest()`
- **Dependencies**: `System.Drawing`, `System.Windows.Forms`, `TargetData.cs`

#### `Controls/ThemeColors.cs`
- **Class**: `ThemeColors`
- **Classification**: UI Styling
- **Responsibility**: Defines color palette tokens for Dark and Light themes.
- **Key Methods**: `CreateDark()`, `CreateLight()`

#### `Controls/UiDrawing.cs`
- **Class**: `UiDrawing`
- **Classification**: UI Graphics Utility
- **Responsibility**: Creates rounded rectangle `GraphicsPath` objects for anti-aliased container rendering.
- **Key Methods**: `CreateRoundedRectangle(Rectangle, int radius)`

#### `Controls/ThemeAwareControl.cs`
- **Class**: `ThemeAwareControl : Control`
- **Classification**: UI Component Base
- **Responsibility**: Abstract base class providing automatic invalidation and theme propagation for custom controls.

#### `Controls/RoundedPanel.cs`, `SectionPanel.cs`, `LogoControl.cs`, `ThemeToggleControl.cs`
- **Classes**: Custom WinForms Controls
- **Classification**: Reusable Presentation Components
- **Responsibility**: Self-painting controls implementing rounded borders, animated switches, vector boat logos, and dark-themed section panels.

---

### 5. Domain Models (`Models/`, Root)

#### `TargetData.cs`
- **Class**: `TargetData`
- **Classification**: Domain Model
- **Properties**: `PixelX`, `PixelY`, `XCoordinate`, `YCoordinate`, `Width`, `Height`

#### `Models/PointD.cs`
- **Struct**: `PointD`
- **Classification**: Geometry Value Type
- **Properties**: `double X`, `double Y` (metric local projection)

#### `Models/MissionPoint.cs`
- **Class**: `MissionPoint`
- **Classification**: Domain Model
- **Properties**: `Guid Id`, `string MissionType`, `int PointNumber`, `double Latitude`, `double Longitude`, `double AltitudeMeters`, `double SpeedKnots`, `double HeadingDegrees`, `bool IsSurveyPolygonVertex`

#### `Models/MissionStage.cs`
- **Class**: `MissionStage`
- **Classification**: Domain Model
- **Properties**: `string Name`, `string MissionType`, `double DefaultSpeedKnots`, `double DefaultAltitudeMeters`, `List<MissionPoint> Points`, `List<MissionPoint> SurveyPolygonPoints`, `string SurveyPattern`

#### `Models/MissionPlan.cs`
- **Class**: `MissionPlan`
- **Classification**: Domain Model
- **Properties**: `List<MissionStage> Stages`, `IEnumerable<MissionPoint> AllMissionPoints`, `IEnumerable<MissionPoint> SurveyPolygonPoints`

#### `Models/AppSettings.cs`
- **Class**: `AppSettings`
- **Classification**: Configuration Model
- **Properties**: `Theme`, `StartupPage`, `AutoConnectPixhawk`, `AutoStartTelemetry`, `TelemetryRefreshRate`, `AutoStartCamera`, `SaveSnapshots`
