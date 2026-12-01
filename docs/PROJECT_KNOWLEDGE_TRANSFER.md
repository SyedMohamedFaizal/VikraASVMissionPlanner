# Vikra ASV Mission Planner — Master Project Knowledge Transfer

> **Primary Purpose**: This document serves as the authoritative, encyclopedic reference for ChatGPT (or any technical tutor/senior engineer) to teach a software developer the Vikra ASV Mission Planner project from **A to Z**. It covers every class, method, data flow, mathematical algorithm, hardware protocol, and known limitation verified directly against the codebase.

> **Target UDP correction (current source audit)**: Later sections in this older transfer document that describe UDP port 5005/5006, wildcard binding, six-field-only detection CSV, `LOCK,...`/`UNLOCK` commands, or acknowledged target locking are stale. For actual endpoints, framed detections, the `x,y` command, and Kamikaze-side gaps, use [06_DATA_FLOWS_AND_COMMUNICATION.md](06_DATA_FLOWS_AND_COMMUNICATION.md) and [KAMIKAZE_INTEGRATION_HANDOFF.md](KAMIKAZE_INTEGRATION_HANDOFF.md).

---

## 1. Project Identity & Purpose

### 1.1 What is Vikra ASV Mission Planner?
**Vikra ASV Mission Planner** is a specialized Ground Control System (GCS) and mission workstation engineered specifically for **Autonomous Surface Vehicles (ASVs)** / unmanned surface vessels (USVs). Built using C# and Windows Forms on .NET Framework 4.8, it integrates:
- Interactive satellite/street mapping via **GMap.NET**.
- High-level multi-stage maritime mission planning (**Cruise**, **Survey**, **Burst**, **Return Cruise**, **Home**).
- Automated mathematical survey generation (**Linear Lawnmower** & **Concentric Circular** multi-revolution surveys).
- Autopilot hardware communication via **MAVLink** (interfacing with Pixhawk running ArduPilot/ArduBoat using Mission Planner libraries).
- Video feed acquisition and processing via **OpenCvSharp** (USB webcam and FFMPEG RTSP streams).
- Real-time **UDP target detection ingestion** (port 5005), Intersection-over-Union (IoU) target tracking, stale track pruning, and dynamic survey-interruption target lock behaviors (port 5006).

### 1.2 The Real-World ASV Mission Profile
Unlike aerial quadcopters or terrestrial rovers, an ASV deployed on water operates under distinct hydrodynamic, endurance, and payload conditions. A typical autonomous mission consists of five continuous stages:
1. **Cruise Stage**: High-efficiency, medium-speed transit from harbor or slipway launch point out to the designated operational survey zone.
2. **Survey Stage**: Slow, precision-track execution (acoustic bathymetric sounding, water quality sensor sampling, optical seafloor scanning) over an area. Tracks follow an automated linear lawnmower pattern or circular inspection rings.
3. **Burst Stage**: Dynamic, high-speed throttle response. Triggered when an object of interest, hazard, or floating target is detected. The ASV breaks off its survey pattern cleanly and sprints directly to the target coordinates.
4. **Return Cruise Stage**: Energy-optimized return leg navigating the vessel back to the retrieval zone after mission completion or payload exhaustion.
5. **Home Stage**: Terminal loiter or docking hold point at the home coordinates.

---

## 2. Technology Stack & Technical Rationale

| Technology | Role in Project | Technical Rationale |
| :--- | :--- | :--- |
| **C# / .NET Framework 4.8** | Core Application Language & Runtime | High performance, rich standard networking library, mature WinForms support, native interop with C++ assemblies. |
| **Windows Forms (WinForms)** | Presentation Framework | Native Windows GDI+ acceleration, pixel-precise layout control, lightweight memory footprint, low latency rendering. |
| **Mission Planner Core Libraries** | Autopilot Communication Bridge | Reuses battle-tested ArduPilot ecosystem libraries (`MAVLink.dll`, `MissionPlanner.Comms.dll`, `MainV2`) for robust serial communication and waypoint protocol handling. |
| **MAVLink Protocol** | Autopilot Telemetry Protocol | Standard binary micro air vehicle protocol used by Pixhawk / ArduPilot. Transmits attitude (`roll`, `pitch`, `yaw`), GPS coordinates, battery voltage, and waypoint commands. |
| **GMap.NET** | Geospatial Map Engine | High-performance WinForms map control supporting offline tile caching (SQLite), custom polygon drawing, marker overlays, and multi-provider map tiles (Bing Satellite, OpenStreetMap). |
| **OpenCvSharp4** | Computer Vision & Frame Pipeline | C# wrapper for native OpenCV. Manages video capture devices (DirectShow webcams) and network video streams (FFMPEG RTSP) with minimal CPU overhead. |
| **UDP Sockets (System.Net.Sockets)** | Low-Latency Vision Telemetry | Asynchronous, connectionless datagram transport on ports 5005 (inbound targets) and 5006 (outbound lock commands). Ensures target data is never delayed by TCP handshake or head-of-line blocking. |
| **Newtonsoft.Json** | Settings Serialization | High-speed JSON serialization of application preferences (`AppSettings.cs`). |

---

## 3. Complete Source Inventory (Application-Owned Code)

```
D:\Projects\VikraASVMissionPlanner\VikraASVMissionPlanner\
│
├── Controls\                     <-- Reusable UI controls and drawing helpers
│   ├── LogoControl.cs            - Vector boat logo painted using GDI+ AntiAlias paths
│   ├── RoundedPanel.cs           - Container panel with customizable border radius & clipping
│   ├── SectionPanel.cs           - Dark-themed card panel with header title bar
│   ├── ThemeAwareControl.cs      - Abstract base control that invalidates on theme switch
│   ├── ThemeColors.cs            - Palette definitions for Dark and Light themes
│   ├── ThemeToggleControl.cs     - Animated toggle switch control for theme switching
│   └── UiDrawing.cs              - Helper creating rounded rectangle GraphicsPath objects
│
├── Forms\                        <-- Top-level Windows Forms dialogs
│   └── SplashScreen.cs           - Borderless 1.8-second launch splash window with dark branding
│
├── Managers\                     <-- Pure business logic, tracking, and route calculations
│   ├── MissionManager.cs         - In-memory mission state, waypoint editing, stage definitions
│   ├── MissionRouteOptimizer.cs  - Lawnmower survey reversal optimization based on transit cost
│   └── TargetTracker.cs          - IoU-based target matching, stale target timeout, command dispatch
│
├── Models\                       <-- Pure domain entities and geometry primitives
│   ├── AppSettings.cs            - Application preferences model (theme, startup page, auto-connect)
│   ├── MissionPlan.cs            - Top-level mission entity aggregating all stages
│   ├── MissionPoint.cs           - Waypoint entity (Lat, Lon, Alt, Speed, Heading, Stage type)
│   ├── MissionStage.cs           - Stage container (Name, Type, DefaultSpeed, DefaultAlt, Points)
│   └── PointD.cs                 - High-precision 2D Cartesian coordinate (X, Y in meters)
│
├── Services\                     <-- Hardware, networking, and video infrastructure
│   ├── CameraManager.cs          - OpenCvSharp VideoCapture lifecycle, 33ms frame pump, disposal
│   ├── MissionPlannerAdapter.cs  - Serial MAVLink communication, packet loop, waypoint sync
│   └── TargetUdpReceiver.cs      - Port 5005 UDP listener, WSAEADDRINUSE guard, CSV packet parser
│
├── UI\                           <-- Presentation rendering and coordinate transformation
│   └── TargetOverlayRenderer.cs  - Letterbox aspect scaling, target bounding box rendering, hit testing
│
├── Properties\                   <-- Assembly metadata and resource generation
│   ├── AssemblyInfo.cs           - Application version and assembly attributes
│   ├── Resources.Designer.cs     - Auto-generated resource manager
│   └── Settings.Designer.cs      - User settings manager
│
├── Form1.cs                      <-- Shell Coordinator Form
├── Form1.Designer.cs             - WinForms designer backing file for Form1
├── MoosTest.cs                   - Stub reserved for future MOOS-IvP naval autonomy integration
├── Program.cs                    - STAThread entry point; launches SplashScreen
├── SettingsForm.cs               - Preferences configuration dialog (Theme, COM, Refresh rate)
├── SettingsForm.Designer.cs      - WinForms designer backing file for SettingsForm
├── TargetData.cs                 - Model representing a single target detection
├── WaypointEditForm.cs           - Reserved form stub for waypoint attribute editing
├── App.config                    - Assembly binding redirects (System.Resources.Extensions)
└── VikraASVMissionPlanner.csproj - MSBuild project file (configured for x64 build)
```

---

## 4. Startup & Application Lifecycle (Step-by-Step)

```
[1. Program.Main()]
       │
       ▼
[2. Application.Run(new SplashScreen())]
       │
       ▼
[3. SplashScreen Constructor & Shown Event]
       │  - Loads mpdesktop.ico and splashdark.jpg
       │  - Starts 1800ms timer
       ▼
[4. SplashScreen.Timer_Tick]
       │  - timer.Stop()
       │  - SplashScreen.Hide()
       │  - using (Form1 mainForm = new Form1())
       ▼
[5. Form1 Constructor]
       │  - InitializeComponent()
       │  - BuildUi() (Creates Header, Nav Rail, Mission/Data/Sim/Target/Help pages)
       │  - InitializeMap() (Configures GMap.NET providers and overlays)
       │  - StartTargetReceiver() (Checks DesignMode; binds UDP 5005 asynchronously)
       │  - LoadSettings()
       ▼
[6. mainForm.ShowDialog(this)]
       │  - Main window renders; normal operator interaction
       ▼
[7. Form1.OnFormClosing]
       │  - targetUdpReceiver.Stop() & Dispose() (releases port 5005 immediately)
       │  - cameraManager.Stop() & Dispose() (releases webcam / RTSP)
       ▼
[8. SplashScreen.Close()]
       │  - Process exits cleanly with Exit Code 0
```

---

## 5. Main UI & Navigation Architecture

The user interface uses a **Single-Shell Multi-Page Viewport** layout:

```
┌─────────────────────────────────────────────────────────────────────────────┐
│ HEADER PANEL: [Logo] Vikra ASV  | Stage: CRUISE | 12:45:00 UTC | [CONNECT]  │
├──────────────┬──────────────────────────────────────────────────────────────┤
│ NAV RAIL     │ CONTENT HOST PANEL (Active Page Swapped via Visible=true)   │
│              │                                                              │
│ [MISSION]    │  • MISSION PAGE: GMapControl (Left), Stage Control (Right)  │
│ [DATA]       │  • DATA PAGE: Primary HUD, Live Camera, Telemetry Metrics    │
│ [SIMULATION] │  • SIMULATION PAGE: Kinematic physics simulation loop        │
│ [TARGET MODE]│  • TARGET MODE: Target camera view, target data panel, lock  │
│ [HELP]       │  • HELP PAGE: Operating instructions and keyboard shortcuts  │
└──────────────┴──────────────────────────────────────────────────────────────┘
```

Navigation is handled by `Form1.NavigateToPage(string target)`:
- Sets `targetPage.Visible = true;`
- Sets all other pages `Visible = false;`
- Highlights active rail button with `currentTheme.AccentBlue` (#2563EB).

---

## 6. Core Modules Deep Dive

### 6.1 UDP Target Detection & State Tracking Pipeline

#### Flow Sequence:
1. **Reception (`TargetUdpReceiver`)**:
   - Listens on UDP port `5005` on `IPAddress.Any`.
   - Datagram format: `px, py, xc, yc, w, h` (e.g. `"120, 240, 50, 60, 100, 150"`).
   - Validates that all 6 tokens parse into integers.
   - Raises `TargetDataReceived` event.
2. **State & IoU Matching (`TargetTracker`)**:
   - Compares incoming bounding box against all existing tracks in `targets`.
   - **Size Check**: Discards candidates if width or height differs by $>2\times$ or $<0.5\times$.
   - **Intersection-over-Union (IoU)**:
     $$\text{IoU} = \frac{\text{Area}(\text{Box}_1 \cap \text{Box}_2)}{\text{Area}(\text{Box}_1 \cup \text{Box}_2)}$$
   - **Normalized Center Distance Squared**:
     $$dx = cx_1 - cx_2, \quad dy = cy_1 - cy_2$$
     $$normDx = \frac{dx}{\text{avgW}}, \quad normDy = \frac{dy}{\text{avgH}}$$
     $$normDistSq = (normDx)^2 + (normDy)^2$$
   - **Match Condition**: If $\text{IoU} \ge 0.25$ or $normDistSq \le 0.36$, matches existing track and updates coordinates. Otherwise, registers a new target track.
3. **Stale Target Pruning**:
   - Every packet cycle, `PruneStaleTargets()` checks timestamps. Targets unobserved for $>3.0$ seconds are pruned. If the selected target is pruned, selection is automatically reset.
4. **Rendering (`TargetOverlayRenderer`)**:
   - Projects detector pixel space into the display PictureBox applying letterbox scaling.
   - Draws Red rectangle for detected targets; Lime Green rectangle for selected target.
5. **Target Locking**:
   - Double-clicking a target selects it.
   - Clicking **LOCK TARGET** sends `LOCK,px,py,xc,yc,w,h` over UDP to port `5006`.
   - If circular survey is active, ASV breaks off survey to burst towards the target.

### 6.2 Mission Planning & Mathematical Survey Generation

#### 1. Linear Survey (`Form1.GenerateLinearSurvey`)
- Takes the polygon vertices defined by the operator on GMap.
- Converts GPS coordinates into local metric Cartesian coordinates (`PointD`) relative to the polygon center.
- Computes bounding box $[minX, maxX] \times [minY, maxY]$.
- Slices parallel strip segments separated by `nudSurveySpacing` (meters).
- Computes exact polygon boundary line intersections via `ClipSegmentToPolygon`.
- Alternates traversal direction across consecutive strips to form an optimal lawnmower route.
- Converts Cartesian points back into GPS Latitude/Longitude and adds them to `MissionManager` under the **Survey** stage.

#### 2. Circular Survey (`Form1.GenerateCircularSurvey`)
- Computes center coordinate and radius.
- Slices discrete angular steps around the circumference:
  $$\text{Lat} = \text{CenterLat} + \frac{R \cos(\theta)}{111320}$$
  $$\text{Lon} = \text{CenterLon} + \frac{R \sin(\theta)}{111320 \cos(\text{CenterLat})}$$
- Supports multi-revolution continuous tracking (`nudRevolutions`).

#### 3. Survey Direction Optimization (`MissionRouteOptimizer`)
- Compares transit distance:
  $$\text{ForwardCost} = \text{Dist}(\text{Cruise}_{\text{last}}, \text{Survey}_1) + \text{Dist}(\text{Survey}_{\text{last}}, \text{Next}_1)$$
  $$\text{ReverseCost} = \text{Dist}(\text{Cruise}_{\text{last}}, \text{Survey}_{\text{last}}) + \text{Dist}(\text{Survey}_1, \text{Next}_1)$$
- If $\text{ReverseCost} < \text{ForwardCost}$, the survey waypoint list is reversed, saving transit fuel and mission time.

### 6.3 OpenCV Camera Module (`CameraManager`)
- Encapsulates `OpenCvSharp.VideoCapture`.
- Connects to USB webcam (`"0"`) or network RTSP stream via `VideoCaptureAPIs.FFMPEG`.
- Frame timer fires at 33ms (~30 FPS).
- Reads frame into `Mat`, converts via `BitmapConverter.ToBitmap`, and dispatches `FrameAcquired`.
- Clones frame for both `cameraPictureBox` and `targetCameraPictureBox`.
- Properly releases native memory on `Stop()` and `Dispose()`.

### 6.4 Autopilot MAVLink Interface (`MissionPlannerAdapter`)
- Bridges serial COM port (115200 baud) to Pixhawk.
- Runs background thread: `while(!cts.IsCancellationRequested) await MainV2.comPort.readPacketAsync();`.
- Telemetry HUD timer reads `MainV2.comPort.MAV.cs`:
  - `roll`, `pitch`, `yaw` → Artificial Horizon HUD.
  - `battery_voltage`, `battery_remaining` → Battery metric chip.
  - `gpsstatus`, `satcount` → GPS chip.
- Waypoint uploading: converts `MissionPoint` instances to MAVLink `Locationwp` packets, sending `setWPTotal`, `setWP`, and awaiting `setWPACK`.

---

## 7. The UDP Socket Conflict Post-Mortem

### The Root Cause:
`Form1()` parameterless constructor previously contained an unconditional call to `new UdpClient(5005)`. When Visual Studio loaded `Form1.cs` in the WinForms Designer, Visual Studio's `devenv.exe` executed the constructor, binding port 5005. When the user pressed F5, `VikraASVMissionPlanner.exe` ran `Form1()` constructor and failed with `WSAEADDRINUSE` (10048). Because `SplashScreen.Hide()` had just run, the error displayed a modal popup before the main window ever opened.

### The Architectural Fix:
1. Created `TargetUdpReceiver.cs` with design-time detection (`LicenseManager.UsageMode == LicenseUsageMode.Designtime || DesignMode`).
2. Sockets are never bound inside Visual Studio Designer.
3. Socket exceptions are handled gracefully without modal blocking popups.
4. Clean disposal in `Form1.OnFormClosing` guarantees port 5005 is freed immediately when the window closes.

---

## 8. Threading & Asynchronous Concurrency Model

```
┌────────────────────────────────────────────────────────┐
│ WINFORMS UI THREAD                                     │
│  - Form1 message loop                                  │
│  - GMapControl rendering & click events                │
│  - Button clicks & page switching                      │
│  - GDI+ drawing (TargetOverlayRenderer)                │
└───────────────▲────────────────────────▲───────────────┘
                │                        │
       BeginInvoke()            BeginInvoke()
                │                        │
┌───────────────┴────────┐      ┌────────┴───────────────┐
│ BACKGROUND UDP TASK    │      │ CAMERA TIMER THREAD    │
│  - TargetUdpReceiver   │      │  - CameraManager       │
│  - ReceiveAsync() loop │      │  - VideoCapture.Read() │
│  - Datagram parsing    │      │  - BitmapConverter     │
└────────────────────────┘      └────────────────────────┘
```

Cross-thread marshaling rule: **Any event originating from a background task or timer MUST use `this.BeginInvoke(new Action(() => { ... }))` before updating controls or labels.**

---

## 9. Likely Questions a Senior Developer or CEO May Ask

### Q1: "Why does the application run strictly on x64 instead of AnyCPU?"
**Answer**: OpenCvSharp and SQLite utilize native unmanaged C++ DLLs compiled specifically for 64-bit Windows (`OpenCvSharpExtern.dll`, `SQLite.Interop.dll`). Running under 32-bit (`x86`) or `AnyCPU` on a 32-bit process will trigger a fatal `BadImageFormatException`.

### Q2: "Why can't we just use SO_REUSEADDR to fix the UDP socket error?"
**Answer**: `SO_REUSEADDR` for UDP allows multiple processes to bind the exact same port simultaneously. Windows distributes incoming datagrams arbitrarily between the listeners, meaning the companion computer's target packets would randomly go to Visual Studio or an orphaned process instead of our active GCS window. The correct fix is single ownership, design-time detection, and deterministic shutdown disposal.

### Q3: "What happens if target detection data drops out during a mission?"
**Answer**: The `TargetTracker` implements a 3.0-second stale timeout (`TargetStaleTimeout`). If no fresh detection packets arrive for a target within 3 seconds, it is automatically purged from the track list, preventing the ASV from chasing ghost targets.

### Q4: "How does the ASV handle dynamic survey interruption?"
**Answer**: When an operator locks a target during a circular survey, `BtnLockTarget_Click` does not simply abort the mission. It calculates the nearest tangent exit point along the circle, completes the transition, and dynamically inserts a high-speed **Burst** stage heading directly to the target coordinates.

---

## 10. Glossary of Technical Terms

- **ASV / USV**: Autonomous Surface Vehicle / Unmanned Surface Vessel.
- **GCS**: Ground Control System — the operator workstation software monitoring and commanding autonomous vehicles.
- **MAVLink**: Micro Air Vehicle Link — standard binary serial protocol for unmanned vehicles.
- **IoU (Intersection-over-Union)**: Metric calculating the ratio of overlap area between two bounding boxes over their union area. Used to prevent duplicate tracking of the same physical object.
- **Lawnmower Pattern**: Systematic back-and-forth parallel sweep pattern used for sensor survey coverage.
- **SITL**: Software-in-the-Loop simulation — running autopilot firmware as a virtual software process on PC.
- **MOOS-IvP**: Mission Oriented Operating Suite - Interval Programming — autonomous marine robotics behavioral software architecture.
- **WSAEADDRINUSE (10048)**: Windows Sockets error code indicating that a requested protocol, network address, or port is already bound by another process.
