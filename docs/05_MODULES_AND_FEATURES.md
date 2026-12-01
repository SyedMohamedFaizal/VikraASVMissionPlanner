# 05 — Modules & Features

This document provides an exhaustive breakdown of every operational module in Vikra ASV Mission Planner, detailing implementation locations, classes, data contracts, and error handling.

---

## 1. Main Interface & Page Navigation

- **Purpose**: Provides shell layout, brand identity, navigation rail, and active page switching.
- **Implementation**: `Form1.cs` (`BuildUi`, `BuildHeader`, `BuildNavigation`, `NavigateToPage`).
- **Classes**: `Form1`, `SectionPanel`, `RoundedPanel`, `LogoControl`.
- **Workflow**:
  - Clicking any navigation button (Mission, Data, Simulation, Target Mode, Help) triggers `NavigateToPage(string pageName)`.
  - Hides non-active page panels (`Visible = false`) and displays the selected page (`Visible = true`).
  - Active button changes background to `Theme.AccentBlue` (#2563EB); inactive buttons reset to neutral dark.
- **Verification**: Verified at runtime in Debug|x64. Smooth page transitions without flickering.

---

## 2. Geospatial Mapping Module

- **Purpose**: Interactive mapping for route inspection, waypoint plotting, and survey polygon definition.
- **Implementation**: `Form1.cs` (`InitializeMap`, `RefreshMapFromMission`, `gmapControl_MouseDown`).
- **Dependencies**: `GMap.NET.WindowsForms`, `GMap.NET.Core`.
- **Capabilities**:
  - Supported Providers: Bing Satellite Map, OpenStreetMap.
  - Interactive Actions: Left-click drags the map; right-click adds a waypoint to the currently active stage (Cruise, Survey, Burst, Return Cruise).
  - Overlays:
    - Route lines colored by stage: Cruise = Cyan, Survey = Orange, Burst = Red/Purple, Return Cruise = Green.
    - Waypoint circular markers with stage letter prefix (e.g., `C1`, `S1`, `B1`, `R1`).
    - Survey boundary polygon with semi-transparent fill.
- **Verification**: Fully verified in runtime. Map tiles cache locally via GMap.NET SQLite cache.

---

## 3. Mission Planning & Waypoint Engine

- **Purpose**: Creates, edits, validates, and manages multi-stage autonomous missions.
- **Implementation**: `Managers/MissionManager.cs`, `Models/MissionPlan.cs`, `Models/MissionStage.cs`, `Models/MissionPoint.cs`.
- **Key Methods**:
  - `AddWaypoint(stageName, lat, lon)`: Computes heading from the preceding waypoint, assigns default altitude (2.0m) and stage speed (e.g. Cruise=12 knots, Survey=4 knots, Burst=25 knots).
  - `AddSurveyPolygonPoint(lat, lon)`: Appends a vertex to the survey bounding polygon.
  - `ClearMission()`: Flushes all waypoints across all stages.
  - `MoveWaypointUp()`, `MoveWaypointDown()`: Reorders waypoints within a stage.
- **Verification**: Automated unit tested and verified through UI grid inspection.

---

## 4. Survey Pattern Generation & Route Optimization

- **Purpose**: Generates mathematical survey routes covering a defined marine area.
- **Implementation**:
  - Linear/Grid Survey: `Form1.cs` (`GenerateLinearSurvey`, `ClipSegmentToPolygon`)
  - Circular Survey: `Form1.cs` (`GenerateCircularSurvey`)
  - Route Optimization: `Managers/MissionRouteOptimizer.cs`
- **Algorithms**:
  1. **Linear Survey**:
     - Computes polygon bounding box in local Cartesian space (`PointD`).
     - Slices horizontal or vertical strips separated by `nudSurveySpacing` (meters).
     - Clips each segment against the polygon boundaries.
     - Connects adjacent strips in an alternating lawnmower sequence.
  2. **Circular Survey**:
     - Computes center and radius from survey polygon vertices or user input.
     - Generates discrete waypoints along the circumference based on angular step.
     - Supports multi-revolution continuous tracking via `nudRevolutions` input.
  3. **Route Optimizer (`MissionRouteOptimizer`)**:
     - Calculates transit distance from the last Cruise waypoint to the first vs. last Survey waypoint.
     - Reverses the Survey sequence if reverse traversal reduces total mission transit distance.

---

## 5. Target Mode & Vision Tracking Subsystem

- **Purpose**: Live target detection, visual overlay display, tracking state management, and target locking.
- **Implementation**:
  - Networking: `Services/TargetUdpReceiver.cs`
  - State & Matching: `Managers/TargetTracker.cs`
  - Rendering: `UI/TargetOverlayRenderer.cs`
  - UI Viewport: `Form1.cs` (`BuildTargetModePage`, `lblTargetData`, `btnLockTarget`)
- **Key Capabilities**:
  1. **UDP Packet Ingestion**:
     - Listens on `192.168.56.2:10050` for Kamikaze framed pixel datagrams; see the protocol specification in `06_DATA_FLOWS_AND_COMMUNICATION.md`.
     - Non-blocking socket loop with CancellationToken support.
  2. **IoU & Distance Target Matching (`TargetTracker`)**:
     - Size ratio check: $0.5 \le w_1/w_2 \le 2.0$ and $0.5 \le h_1/h_2 \le 2.0$.
     - Intersection-over-Union (IoU) calculation.
     - Dimension-relative normalized center distance squared $normDistSq \le 0.36$.
     - Hierarchical matching: matches existing target if $IoU \ge 0.25$ or $normDistSq \le 0.36$.
  3. **Stale Target Pruning**:
     - Targets unobserved for $>3$ seconds are automatically pruned from the track list.
  4. **Target Selection & Coordinate Command**:
     - Operator clicks a target box to select it.
     - Clicking **LOCK TARGET** sends the selected box center as `x,y` to Kamikaze at `192.168.56.1:10050`. SENT does not mean acknowledged or locked.
     - Current Kamikaze source does not connect its emitted lock signal to the video streamer lock setter and has no acknowledgement. Vikra therefore treats its result as SENT only; confirmed lock and survey breakoff are not part of the verified integration path.

---

## 6. OpenCV Camera Pipeline

- **Purpose**: Video feed acquisition from onboard cameras or RTSP video streams.
- **Implementation**: `Services/CameraManager.cs`, `Form1.cs` (`StartCamera`, `StopCamera`).
- **Dependencies**: `OpenCvSharp4`, `OpenCvSharp4.Extensions`.
- **Capabilities**:
  - Supports USB webcam device index (e.g. source `"0"`).
  - Supports network RTSP streams via `VideoCaptureAPIs.FFMPEG`.
  - Frame acquisition timer runs at 33ms (~30 FPS).
  - Translates native OpenCV `Mat` structures into GDI+ `Bitmap` objects.
  - Automatically clones and disposes previous frames across both `cameraPictureBox` (Data page) and `targetCameraPictureBox` (Target Mode).
  - Viewport swapping feature allows toggling map and camera between primary and secondary panels.

---

## 7. MAVLink Autopilot Telemetry

- **Purpose**: Serial/radio communication with Pixhawk / ArduPilot hardware running ArduRover/ArduBoat firmware.
- **Implementation**: `Services/MissionPlannerAdapter.cs`, `Form1.cs` (`btnConnect_Click`, `HudTimer_Tick`).
- **Dependencies**: `MissionPlanner.exe`, `MissionPlanner.Comms.dll`, `MAVLink.dll`.
- **Capabilities**:
  - Serial port detection and auto-baud connection (115200 baud default).
  - Background telemetry loop polling `MainV2.comPort.readPacketAsync()`.
  - 10Hz HUD timer reading attitude (`roll`, `pitch`, `yaw`), battery voltage, GPS fix, and armed status.
  - Mission uploading: maps `MissionPlan` points to MAVLink `Locationwp` command packets (`MAV_CMD_WAYPOINT`).
- **Status**: Code complete. Verified via static code inspection and compilation; requires physical Pixhawk hardware or SITL simulation for end-to-end telemetry testing.

---

## 8. Kinematic Mission Simulation

- **Purpose**: Simulates vessel movement along planned waypoints without needing a physical boat.
- **Implementation**: `Form1.cs` (`SimulationTimer_Tick`, `btnStartSimulation_Click`).
- **Capabilities**:
  - Physics tick running at 100ms (10 Hz).
  - Moves the ASV boat icon along waypoints according to stage speed.
  - Computes heading angles and smooth vessel rotation towards the next waypoint.
  - Switches stages automatically as waypoints are reached.
  - Supports runtime target lock interruption during simulation: vessel breaks off its survey track and accelerates toward the target.

---

## 9. MOOS-IvP Integration

- **Purpose**: Reserved module for interoperability with MOOS-IvP marine robotics middleware.
- **Implementation**: `MoosTest.cs`.
- **Status**: Stub. Reserved for future MOOS database (`MOOSDB`) socket pub/sub integration.
