# 02 — Architecture

## 1. Architectural Philosophy

Vikra ASV Mission Planner is designed around a **Layered Coordinator Architecture** within the Windows Forms framework.

Historically, large WinForms applications suffer from "God Object" anti-patterns, where the main form becomes an unmaintainable monolith that combines UI layouts, socket communication, threading, mathematical algorithms, and hardware drivers.

Through safe, incremental modularization, the system separates:
1. **Presentation & Viewport Coordination** (`Form1`, `SplashScreen`, `SettingsForm`)
2. **Domain Models & Geometries** (`MissionPlan`, `MissionStage`, `MissionPoint`, `PointD`, `AppSettings`)
3. **Business Logic & Managers** (`MissionManager`, `MissionRouteOptimizer`, `TargetTracker`)
4. **Hardware & Infrastructure Services** (`TargetUdpReceiver`, `CameraManager`, `MissionPlannerAdapter`)
5. **Reusable Controls & UI Utilities** (`TargetOverlayRenderer`, `ThemeColors`, `UiDrawing`, `ThemeAwareControl`, `RoundedPanel`, `SectionPanel`, `LogoControl`, `ThemeToggleControl`)

---

## 2. Text-Based Architecture Diagram

```
┌────────────────────────────────────────────────────────────────────────────────────────┐
│                                 PRESENTATION LAYER                                     │
│  ┌───────────────────────┐  ┌───────────────────────────────────┐  ┌────────────────┐  │
│  │   SplashScreen.cs     │  │            Form1.cs               │  │ SettingsForm.cs│  │
│  │  (App Splash / Entry) │  │  (Shell Coordinator & Navigation) │  │(Config Dialog) │  │
│  └──────────┬────────────┘  └───────────────┬───────────────────┘  └───────┬────────┘  │
│             │                               │                              │           │
│             └───────────────────────────────┼──────────────────────────────┘           │
│                                             │                                          │
├─────────────────────────────────────────────┼──────────────────────────────────────────┤
│                                             ▼                                          │
│                               UI & RENDERING SUBSYSTEM                                 │
│  ┌─────────────────────────────────┐     ┌──────────────────────────────────────────┐  │
│  │     TargetOverlayRenderer       │     │         Custom Controls & Theming        │  │
│  │  - Letterbox coordinate scaling │     │  - ThemeColors (Dark/Light)              │  │
│  │  - Target bounding box drawing  │     │  - SectionPanel, RoundedPanel            │  │
│  │  - Hit testing on click         │     │  - LogoControl, ThemeToggleControl       │  │
│  └─────────────────────────────────┘     └──────────────────────────────────────────┘  │
│                                             ▲                                          │
├─────────────────────────────────────────────┼──────────────────────────────────────────┤
│                                             ▼                                          │
│                             BUSINESS MANAGERS & DOMAIN LAYER                           │
│  ┌─────────────────────────────────┐     ┌──────────────────────────────────────────┐  │
│  │         TargetTracker           │     │          Mission Planning                │  │
│  │  - IoU target matching          │     │  - MissionManager (Stages & Points)      │  │
│  │  - Normalized distance tiebreak │     │  - MissionRouteOptimizer (Lawnmower dir) │  │
│  │  - Stale target timeout (3s)    │     │  - Models: MissionPlan, MissionStage,    │  │
│  │  - Target lock/unlock command   │     │            MissionPoint, PointD          │  │
│  └─────────────────────────────────┘     └──────────────────────────────────────────┘  │
│                                             ▲                                          │
├─────────────────────────────────────────────┼──────────────────────────────────────────┤
│                                             ▼                                          │
│                        COMMUNICATION & HARDWARE SERVICES LAYER                         │
│  ┌─────────────────────────┐  ┌─────────────────────────┐  ┌────────────────────────┐  │
│  │    TargetUdpReceiver    │  │      CameraManager      │  │ MissionPlannerAdapter  │  │
│  │  - UDP Port 5005 Bind   │  │  - OpenCvSharp Video    │  │  - MAVLink Serial Port │  │
│  │  - WSAEADDRINUSE Guard  │  │  - RTSP FFMPEG Stream   │  │  - Pixhawk Telemetry   │  │
│  │  - CancellationToken    │  │  - Webcam (Index 0)     │  │  - Waypoint Sync Loop  │  │
│  │  - CSV Packet Parser    │  │  - Frame Dispatch Timer │  │  - MainV2 Integration  │  │
│  └─────────────────────────┘  └─────────────────────────┘  └────────────────────────┘  │
│               │                            │                            │              │
└───────────────┼────────────────────────────┼────────────────────────────┼──────────────┘
                ▼                            ▼                            ▼
      [Edge Vision Engine]            [Camera / Stream]           [Pixhawk Autopilot]
```

---

## 3. Layer Responsibilities & Boundaries

### 3.1 Presentation Layer (`Form1`, `Forms/`, `SettingsForm`)
- **Role**: Coordinates screen layout, tab switching (Mission, Data, Simulation, Target Mode, Help), user inputs, and GMapControl click events.
- **Boundary**: Does not create raw UDP sockets or instantiate OpenCvSharp capture pipelines directly. Instead, delegates state management to `TargetTracker`, frame acquisition to `CameraManager`, and socket lifecycle to `TargetUdpReceiver`.
- **Thread Safety**: Form1 uses `BeginInvoke` to marshal callbacks originating from background threads (UDP receiver tasks, OpenCV timer ticks) onto the WinForms UI thread.

### 3.2 UI & Custom Controls Layer (`Controls/`, `UI/`)
- **Role**: Encapsulates drawing routines, smooth animations, rounded graphics paths, and color palettes.
- **Classes**:
  - `ThemeColors`: Strongly typed palette tokens for Dark and Light modes.
  - `ThemeAwareControl`: Base control that responds to palette switches.
  - `SectionPanel`, `RoundedPanel`: Reusable container panels with anti-aliased border radii.
  - `LogoControl`, `ThemeToggleControl`: Custom vector controls with anti-aliased GDI+ rendering.
  - `TargetOverlayRenderer`: Transforms bounding boxes from detector pixel space $(px, py, w, h)$ into the current viewport $(X, Y, W, H)$ preserving aspect ratio.

### 3.3 Domain Models & Geometry (`Models/`)
- **Role**: Pure data classes without UI dependencies.
- **Classes**:
  - `MissionPoint`: Waypoint entity with coordinates (Lat, Lon, Alt, Speed, Heading, Stage type).
  - `MissionStage`: Container representing an ASV operational stage (Cruise, Survey, Burst, Return Cruise, Home).
  - `MissionPlan`: Complete mission holding multiple stages.
  - `PointD`: High-precision 2D Cartesian coordinate $(X, Y)$ used for metric survey slicing and polygon math.
  - `AppSettings`: Application preferences (theme, startup page, auto-connect).

### 3.4 Business Logic & Managers (`Managers/`)
- **Role**: Algorithmic decision making, tracking, and geometric calculations.
- **Classes**:
  - `MissionManager`: Maintains the in-memory `MissionPlan`, adds/removes waypoints, updates survey polygon vertices, and fires `MissionChanged`.
  - `MissionRouteOptimizer`: Inspects stage transitions and reverses survey paths when reverse traversal minimizes transit distance from the previous stage.
  - `TargetTracker`: Tracks detected targets, matches incoming detections via Intersection-over-Union (IoU) and center distance, prunes stale targets older than 3 seconds, and formats target lock commands.

### 3.5 Infrastructure & Hardware Communication (`Services/`)
- **Role**: Interfacing with external operating system sockets, video feeds, and serial telemetry.
- **Classes**:
  - `TargetUdpReceiver`: Manages a dedicated UDP socket on port 5005. Features duplicate-bind prevention, design-time detection, cancellation token integration, and non-blocking error handling.
  - `CameraManager`: Manages OpenCV `VideoCapture` streams, acquisition timers, and `BitmapConverter` frame generation.
  - `MissionPlannerAdapter`: Bridges Vikra ASV to ArduPilot / Pixhawk hardware using Mission Planner core assemblies (`MissionPlanner.Comms.SerialPort`, `MAVLinkInterface`, `MainV2`).
