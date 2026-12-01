# Vikra ASV Mission Planner — 16-Lesson Master Learning Roadmap

> **Protocol update:** This learning document contains historical 5005/5006 examples. For current endpoints, message framing, and command limitations, use [06 — Data Flows and Kamikaze UDP Protocol](06_DATA_FLOWS_AND_COMMUNICATION.md) and [Kamikaze Integration Handoff](KAMIKAZE_INTEGRATION_HANDOFF.md).

This structured curriculum is designed for **ChatGPT** (or any technical mentor) to teach a software developer the entire Vikra ASV Mission Planner codebase interactively, one lesson at a time.

---

## Curriculum Overview

| Lesson | Topic | Focus |
| :--- | :--- | :--- |
| **Lesson 1** | Project Identity & Repository Anatomy | Purpose, domain context, source tree, taxonomy |
| **Lesson 2** | WinForms Fundamentals in Vikra ASV | Programmatic UI, double buffering, layout panels |
| **Lesson 3** | Boot Sequence, Splash Screen & Lifecycle | `Program.cs`, 1.8s timer, modal launch, disposal |
| **Lesson 4** | Shell Navigation & Event Routing | `Form1.cs`, page visibility swapping, tab states |
| **Lesson 5** | Domain Models & Geometry Primitives | `MissionPlan`, `MissionStage`, `MissionPoint`, `PointD` |
| **Lesson 6** | UDP Networking & Target Telemetry | `TargetUdpReceiver`, port 5005, WSAEADDRINUSE guard |
| **Lesson 7** | Camera Pipeline & OpenCV Frame Pump | `CameraManager`, RTSP/Webcam, 33ms timer, `Bitmap` |
| **Lesson 8** | Target Tracking & Aspect Ratio Scaling | `TargetTracker`, IoU math, letterbox transforms |
| **Lesson 9** | Mission Planning & Route Optimization | `MissionManager`, `MissionRouteOptimizer`, lawnmower |
| **Lesson 10**| Geospatial Mapping with GMap.NET | Tile providers, caching, overlays, mouse events |
| **Lesson 11**| Autopilot MAVLink Communication | `MissionPlannerAdapter`, `MainV2.comPort`, telemetry |
| **Lesson 12**| Autonomous Behavioral Integration (MOOS)| MOOSDB socket concepts, ASV helm, `MoosTest.cs` |
| **Lesson 13**| Toolchain, Build & Native Dependencies | MSBuild, x64 requirement, Mission Planner references |
| **Lesson 14**| Threading, Logging & Resource Safety | `BeginInvoke`, CancellationToken, socket cleanup |
| **Lesson 15**| Automated Testing & Synthetic Mocking | Unit testing via reflection, synthetic target testing |
| **Lesson 16**| Architectural Roadmap & Future Evolution| UserControls extraction, SITL harness, MOOS bridge |

---

## Lesson 1: Project Identity & Repository Anatomy

### Learning Objectives
- Understand the real-world operational domain of an Autonomous Surface Vehicle (ASV).
- Identify the five stages of an ASV mission (Cruise, Survey, Burst, Return Cruise, Home).
- Navigate the physical directory structure and map classes to architectural layers.

### Relevant Source Files
- `docs/01_PROJECT_OVERVIEW.md`
- `docs/03_DIRECTORY_AND_FILE_GUIDE.md`
- `VikraASVMissionPlanner.slnx`

### Simple Explanation
Vikra ASV Mission Planner is the cockpit software running on an operator's laptop on the shore or a mother vessel. It plans routes, shows live maps, streams onboard video, and connects to the robot boat's autopilot.

### Deep Technical Explanation
The application acts as a distributed node in a maritime robotics architecture. It coordinates two distinct network interfaces:
1. **Low-bandwidth, long-range telemetry**: Serial/MAVLink over 433MHz/915MHz radio or serial USB.
2. **High-bandwidth, medium-range video & target telemetry**: UDP/IP over Wi-Fi or LTE (ports 5005 and 5006).

### Practical Exercise
Open PowerShell in the project root. Run:
```powershell
Get-ChildItem -Directory -Recurse | Where-Object { $_.FullName -notmatch '\\(bin|obj|\.git)\\' }
```
Locate the four core architectural folders: `Controls/`, `Forms/`, `Managers/`, `Services/`.

### Questions You Should Be Able to Answer
1. Why does an ASV require a "Burst" stage distinct from standard "Cruise"?
2. What are the two primary external hardware devices Vikra ASV connects to?

### Self-Assessment Quiz
- **Q**: What framework and language are used?
  - *Answer*: C# on .NET Framework 4.8 using Windows Forms.

---

## Lesson 2: WinForms Fundamentals in Vikra ASV

### Learning Objectives
- Understand programmatic WinForms UI generation vs. Designer WYSIWYG.
- Master GDI+ double buffering to eliminate viewport flickering.
- Understand `TableLayoutPanel` and docking containers.

### Relevant Source Files
- `VikraASVMissionPlanner/Form1.Designer.cs`
- `VikraASVMissionPlanner/Form1.cs` (`BuildUi`)
- `VikraASVMissionPlanner/Controls/RoundedPanel.cs`

### Simple Explanation
Instead of dragging and dropping buttons in Visual Studio's visual editor, 95% of this application's user interface is created directly in C# code when the program starts.

### Deep Technical Explanation
`Form1.Designer.cs` contains almost nothing except an empty form container. All panels, buttons, cards, and sidebars are constructed in methods like `BuildUi()`, `BuildHeader()`, and `BuildMissionPage()`. Double buffering is enforced:
```csharp
SetStyle(
    ControlStyles.AllPaintingInWmPaint |
    ControlStyles.UserPaint |
    ControlStyles.OptimizedDoubleBuffer |
    ControlStyles.ResizeRedraw,
    true);
```
This forces all drawing operations to render offscreen in memory before blitting to the display, preventing screen tearing during live video and map updates.

### Practical Exercise
Inspect `Controls/RoundedPanel.cs`. Identify how `OnPaintBackground` uses `GraphicsPath` and `AntiAlias` smoothing to draw curved card corners.

### Questions You Should Be Able to Answer
1. Why is `DoubleBuffered = true` essential on forms displaying live camera streams?
2. How does `Form1` manage child layout resizing without hardcoding fixed screen positions?

### Self-Assessment Quiz
- **Q**: Which method sets the form to start maximized?
  - *Answer*: `WindowState = FormWindowState.Maximized;` in `BuildUi()`.

---

## Lesson 3: Boot Sequence, Splash Screen & Lifecycle

### Learning Objectives
- Trace execution from `Program.Main()` to `Form1`.
- Understand the role and timing of `SplashScreen`.
- Master clean disposal in `OnFormClosing`.

### Relevant Source Files
- `VikraASVMissionPlanner/Program.cs`
- `VikraASVMissionPlanner/Forms/SplashScreen.cs`
- `VikraASVMissionPlanner/Form1.cs` (`OnFormClosing`)

### Simple Explanation
When you click the application icon, it first shows a stylish dark splash screen for 1.8 seconds while initializing resources, then launches the full control station. When you close the window, all sockets and camera connections are neatly shut down.

### Deep Technical Explanation
`SplashScreen` is passed to `Application.Run()`. Inside `SplashScreen.cs`, a timer with an interval of `1800` ms runs. When it expires, `Hide()` is called, and `mainForm.ShowDialog(this)` is invoked. When `Form1` closes, `OnFormClosing` guarantees that `targetUdpReceiver.Stop()` and `cameraManager.Stop()` release OS handles before `SplashScreen.Close()` allows the process to terminate.

### Practical Exercise
In `Forms/SplashScreen.cs`, find the `Timer_Tick` method and trace the transition to `Form1`.

### Questions You Should Be Able to Answer
1. Why was `Hide()` called before `new Form1()` in the original code, and how did that affect error visibility?
2. What happens to background threads if `targetUdpReceiver` is not stopped on form close?

### Self-Assessment Quiz
- **Q**: What attribute must precede `Main()` in `Program.cs`?
  - *Answer*: `[STAThread]`

---

## Lesson 4: Shell Navigation & Event Routing

### Learning Objectives
- Understand page visibility swapping in WinForms.
- Learn how navigation rail buttons maintain active state colors.

### Relevant Source Files
- `VikraASVMissionPlanner/Form1.cs` (`BuildNavigation`, `NavigateToPage`)

### Simple Explanation
Rather than opening multiple separate popup windows, Vikra ASV keeps one main window and simply swaps which page panel is visible when you click buttons on the left sidebar.

### Deep Technical Explanation
All primary pages (`missionPage`, `dataPage`, `simulationPage`, `targetModePage`, `helpPage`) are docked fills inside `contentHost`. In `NavigateToPage(string target)`:
```csharp
missionPage.Visible = (target == "mission");
dataPage.Visible = (target == "data");
simulationPage.Visible = (target == "simulation");
targetModePage.Visible = (target == "target");
helpPage.Visible = (target == "help");
```
Active buttons are visually highlighted using `currentTheme.AccentBlue` (#2563EB).

### Practical Exercise
Run the application and click between **Mission** and **Target Mode**. Verify that map rendering pauses when hidden and resumes instantly when selected.

---

## Lesson 5: Domain Models & Geometry Primitives

### Learning Objectives
- Master the `MissionPlan`, `MissionStage`, and `MissionPoint` data hierarchy.
- Understand the `PointD` metric Cartesian coordinate struct.

### Relevant Source Files
- `VikraASVMissionPlanner/Models/MissionPlan.cs`
- `VikraASVMissionPlanner/Models/MissionStage.cs`
- `VikraASVMissionPlanner/Models/MissionPoint.cs`
- `VikraASVMissionPlanner/Models/PointD.cs`

### Technical Explanation
- `MissionPoint`: Represents an individual 3D geospatial point:
  - `Latitude`, `Longitude` (WGS84 degrees)
  - `AltitudeMeters` (default 2.0m for surface vessels)
  - `SpeedKnots` (stage-dependent velocity)
  - `HeadingDegrees` (calculated azimuth)
- `PointD`: Local metric Cartesian offset $(X, Y)$ in meters relative to a survey reference origin. Used for metric geometric algorithms (strip spacing, polygon clipping) where spherical trigonometry would be computationally expensive.

### Practical Exercise
Calculate distance in meters between two `PointD` coordinates $(x_1, y_1)$ and $(x_2, y_2)$:
$$D = \sqrt{(x_2 - x_1)^2 + (y_2 - y_1)^2}$$

---

## Lesson 6: UDP Networking & Target Telemetry

### Learning Objectives
- Understand UDP socket binding and asynchronous datagram reception.
- Understand the WinSock `WSAEADDRINUSE` (10048) error and how it is prevented.
- Parse CSV telemetry strings safely.

### Relevant Source Files
- `VikraASVMissionPlanner/Services/TargetUdpReceiver.cs`
- `docs/07_UDP_DIAGNOSTICS.md`

### Deep Technical Explanation
`TargetUdpReceiver` creates a `UdpClient` bound to port 5005. It avoids designer conflicts by checking:
```csharp
if (LicenseManager.UsageMode == LicenseUsageMode.Designtime || DesignMode)
    return;
```
It runs a background async task. When datagrams arrive, `Encoding.UTF8.GetString(result.Buffer)` extracts the string. `ParseTargetMessage` validates that 6 tokens parse into integers. If port 5005 is occupied by an external process, it catches `SocketException`, logs diagnostics, and updates UI status without popping up a blocking modal dialog.

### Practical Exercise
Inspect `TargetUdpReceiver.cs`. Trace what happens when `Stop()` cancels the `CancellationTokenSource`.

---

## Lesson 7: Camera Pipeline & OpenCV Frame Pump

### Learning Objectives
- Connect to camera sources using OpenCvSharp.
- Convert unmanaged OpenCV `Mat` structures into GDI+ `Bitmap` objects.
- Marshal video frames to the UI thread safely.

### Relevant Source Files
- `VikraASVMissionPlanner/Services/CameraManager.cs`
- `VikraASVMissionPlanner/Form1.cs` (`CameraManager_FrameAcquired`)

### Technical Explanation
`CameraManager` uses `VideoCapture(cameraIndex)` for local webcams or `VideoCapture(source, VideoCaptureAPIs.FFMPEG)` for RTSP network streams. A 33ms timer (~30 FPS) triggers `capture.Read(currentMat)`. `BitmapConverter.ToBitmap` creates a managed `Bitmap`. In `Form1`, `BeginInvoke` dispatches frame clones to both `cameraPictureBox` and `targetCameraPictureBox`, properly disposing previous frames to prevent GDI+ memory leaks.

---

## Lesson 8: Target Tracking & Aspect Ratio Scaling

### Learning Objectives
- Master the Intersection-over-Union (IoU) target matching algorithm.
- Implement dimension-relative normalized center distance squared ($normDistSq$).
- Compute letterbox viewport transformations for bounding box rendering.

### Relevant Source Files
- `VikraASVMissionPlanner/Managers/TargetTracker.cs`
- `VikraASVMissionPlanner/UI/TargetOverlayRenderer.cs`

### Deep Technical Explanation
To prevent an edge detector's frame-to-frame bounding box jitter from spawning dozens of duplicate targets, `TargetTracker` computes:
1. Candidate size ratio: $0.5 \le w_1/w_2 \le 2.0$.
2. Exact integer IoU: $\text{IntersectionArea} / \text{UnionArea}$.
3. Center distance squared normalized by average width and height.
4. If $IoU \ge 0.25$ or $normDistSq \le 0.36$, it updates the existing track!

### Practical Exercise
Work through the math in `TargetOverlayRenderer.GetTargetDisplayRectangle`. Why is `viewScale = Math.Min(boxWidth / imgWidth, boxHeight / imgHeight)`?
- *Answer*: To preserve the camera image's native aspect ratio inside any PictureBox shape without stretching.

---

## Lesson 9: Mission Planning & Route Optimization

### Learning Objectives
- Understand linear lawnmower strip slicing and polygon clipping.
- Understand concentric circular survey generation.
- Understand transit cost minimization in `MissionRouteOptimizer`.

### Relevant Source Files
- `VikraASVMissionPlanner/Managers/MissionManager.cs`
- `VikraASVMissionPlanner/Managers/MissionRouteOptimizer.cs`
- `VikraASVMissionPlanner/Form1.cs` (`GenerateLinearSurvey`, `GenerateCircularSurvey`)

### Technical Explanation
In `MissionRouteOptimizer.cs`, the survey entry and exit costs are compared:
- Forward Traversal Cost: $\text{Dist}(\text{Cruise}_{\text{end}}, \text{Survey}_1) + \text{Dist}(\text{Survey}_{\text{end}}, \text{Next}_1)$
- Reverse Traversal Cost: $\text{Dist}(\text{Cruise}_{\text{end}}, \text{Survey}_{\text{end}}) + \text{Dist}(\text{Survey}_1, \text{Next}_1)$
If `reverseCost < forwardCost`, the survey points are reversed with `survey.Points.Reverse()`, reducing overall mission transit time.

---

## Lesson 10: Geospatial Mapping with GMap.NET

### Learning Objectives
- Configure GMap.NET map providers and SQLite local caching.
- Add custom map markers and color-coded route overlays.
- Handle map click and drag events.

### Relevant Source Files
- `VikraASVMissionPlanner/Form1.cs` (`InitializeMap`, `RefreshMapFromMission`)

### Technical Explanation
GMap.NET caches map tiles locally in an SQLite database file (`Data.gmdb`), enabling offline operations on the water where internet is unavailable. Routes are drawn using `GMapRoute` with custom pens matching stage colors (Cyan, Orange, Red, Green). Waypoint markers use custom labels with stage prefixes (`C1`, `S1`, `B1`, `R1`).

---

## Lesson 11: Autopilot MAVLink Communication

### Learning Objectives
- Connect to Pixhawk via serial COM port using Mission Planner libraries.
- Parse live telemetry packets (`MAV.cs`).
- Upload waypoint lists using MAVLink waypoint protocol.

### Relevant Source Files
- `VikraASVMissionPlanner/Services/MissionPlannerAdapter.cs`
- `VikraASVMissionPlanner/Form1.cs` (`HudTimer_Tick`)

### Technical Explanation
`MissionPlannerAdapter` initializes `MainV2.comPort.BaseStream = new MissionPlanner.Comms.SerialPort()`. It opens the port at 115200 baud and runs an async packet loop. Every 100ms, `HudTimer_Tick` polls `MainV2.comPort.MAV.cs.roll`, `pitch`, and `yaw` to update the artificial horizon display.

---

## Lesson 12: Autonomous Behavioral Integration (MOOS)

### Learning Objectives
- Understand MOOS-IvP publish/subscribe architecture.
- Identify the role of `MoosTest.cs`.

### Relevant Source Files
- `VikraASVMissionPlanner/MoosTest.cs`
- `docs/05_MODULES_AND_FEATURES.md`

### Technical Explanation
MOOS-IvP is an open-source autonomous decision-making middleware developed at MIT/Oxford. While ArduPilot controls the low-level thrusters, MOOS-IvP runs high-level collision avoidance and autonomous behaviors. `MoosTest.cs` is the designated interface stub for future socket communication with `MOOSDB`.

---

## Lesson 13: Toolchain, Build & Native Dependencies

### Learning Objectives
- Build Debug|x64 using MSBuild from command line.
- Understand unmanaged C++ DLL dependencies (OpenCvSharpExtern, SQLite.Interop).
- Resolve assembly references to Mission Planner core libraries.

### Relevant Source Files
- `VikraASVMissionPlanner/VikraASVMissionPlanner.csproj`
- `docs/08_BUILD_RUN_AND_CONFIGURATION.md`

### Build Command
```powershell
& "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" VikraASVMissionPlanner\VikraASVMissionPlanner.csproj /p:Configuration=Debug /p:Platform=x64
```

---

## Lesson 14: Threading, Logging & Resource Safety

### Learning Objectives
- Prevent cross-thread UI violations using `BeginInvoke`.
- Ensure graceful cancellation of async socket tasks via `CancellationToken`.
- Dispose unmanaged OpenCV and GDI+ resources.

### Relevant Source Files
- `VikraASVMissionPlanner/Services/TargetUdpReceiver.cs`
- `VikraASVMissionPlanner/Services/CameraManager.cs`
- `VikraASVMissionPlanner/Form1.cs` (`OnFormClosing`)

---

## Lesson 15: Automated Testing & Synthetic Mocking

### Learning Objectives
- Execute reflection-based automated tests on compiled assemblies.
- Test synthetic targets without physical vision hardware using `btnTestTarget`.
- Verify stale target timeout pruning.

### Relevant Source Files
- `docs/09_TESTING_AND_TROUBLESHOOTING.md`
- `VikraASVMissionPlanner/Form1.cs` (`BtnTestTarget_Click`)

---

## Lesson 16: Architectural Roadmap & Future Evolution

### Learning Objectives
- Understand remaining technical debt and refactoring milestones.
- Plan the extraction of `Form1.cs` into modular `UserControl` views.
- Integrate ArduPilot SITL virtual autopilot simulation.

### Relevant Source Files
- `docs/12_KNOWN_LIMITATIONS_AND_ROADMAP.md`
- `docs/10_ARCHITECTURE_DECISIONS_AND_TRADEOFFS.md`
