# 01 — Project Overview

## 1. What is Vikra ASV Mission Planner?

**Vikra ASV Mission Planner** is a specialized Ground Control System (GCS) and mission-planning workstation engineered specifically for **Autonomous Surface Vehicles (ASVs)** / unmanned surface vessels (USVs). Built on top of Microsoft .NET Framework 4.8 and Windows Forms, it integrates:
- Interactive geospatial mapping (GMap.NET)
- High-level multi-stage autonomous mission generation (Cruise, Survey, Burst, Return Cruise, Home)
- Autonomous survey path generation (Linear lawnmower strips, grid patterns, and concentric/multi-revolution circular survey patterns)
- Hardware autopilot communication via MAVLink (interfacing with Pixhawk / ArduPilot via Mission Planner core libraries)
- Live video acquisition and computer vision rendering (OpenCvSharp / FFMPEG RTSP)
- Real-time UDP target tracking, IoU-based multi-target filtering, and autonomous target lock & survey-interruption behavior.

---

## 2. What Problems Does It Solve?

Standard GCS software (such as generic Mission Planner or QGroundControl) is heavily tailored towards aerial drones (quadcopters, fixed-wing aircraft) or generic rovers. Maritime autonomous surface vessels face distinct operational constraints:

1. **Multi-Stage Marine Missions**:
   ASV operations typically demand distinct hydro-dynamic behaviors:
   - **Cruise**: High-speed transit from launch slipway to operational sector.
   - **Survey**: Slow, steady sweeps (acoustic bathymetry, water-quality sampling, or optical inspection).
   - **Burst**: Sprinting at maximum throttle towards a detected floating target, obstacle, or distress beacon.
   - **Return Cruise**: Energy-conservative route back to recovery dock.
   - **Home**: Safe vessel shutdown and mooring hold.

2. **Automated Marine Survey Geometries**:
   Rather than manually placing dozens of waypoints on open water, operators specify a survey polygon or circle center and let the engine automatically calculate optimal track lines, strip intervals, revolution counts, and ingress/egress points.

3. **Dynamic Survey Interruption on Target Acquisition**:
   When onboard edge vision (e.g. YOLO/thermal detector) identifies an obstacle or target of interest in real time, the ASV operator can lock onto the target. The system calculates an optimal exit point along the circular or grid survey, breaks off the survey track cleanly, and commands the vessel to burst towards the target without destabilizing the autopilot mission queue.

---

## 3. Operational Taxonomy & Feature Status

To ensure absolute engineering clarity, every capability in this codebase is classified under one of three statuses:

```
┌────────────────────────────────────────────────────────────────────────┐
│                        CAPABILITY CLASSIFICATION                       │
├────────────────────────────────────────────────────────────────────────┤
│ 1. IMPLEMENTED & VERIFIED                                              │
│    Fully operational in software, verified via build & test execution. │
│                                                                        │
│ 2. SIMULATED                                                           │
│    Operational in-software kinematic simulation for testing algorithms │
│    without physical vessel deployment.                                 │
│                                                                        │
│ 3. HARDWARE-DEPENDENT                                                  │
│    Requires physical tether/radio to external Pixhawk, camera, or edge │
│    detector. Code is fully implemented but requires hardware setup.   │
└────────────────────────────────────────────────────────────────────────┘
```

### Detailed Capability Matrix

| Feature | Category | Implementation Location | Operational Status |
| :--- | :--- | :--- | :--- |
| **Splash Screen & Boot** | Implemented & Verified | `Forms/SplashScreen.cs` | Runs on startup, displays branding, launches `Form1` smoothly. |
| **Geospatial Mapping** | Implemented & Verified | `Form1.cs` (`InitializeMap`, `gmapControl`) | Interactive pan, zoom, custom Bing/OSM/Satellite providers, waypoint overlays. |
| **Multi-Stage Mission Planning** | Implemented & Verified | `Managers/MissionManager.cs`, `Models/` | Waypoint addition, reordering, deletion, stage grouping, altitude & speed settings. |
| **Linear Survey Generation** | Implemented & Verified | `Form1.cs` (`GenerateLinearSurvey`) | Bounding-box strip slicing, polygon boundary clipping, spacing configuration. |
| **Circular Survey Generation** | Implemented & Verified | `Form1.cs` (`GenerateCircularSurvey`) | Radius calculation, angular discretization, multi-revolution continuous tracking. |
| **Survey Route Optimization** | Implemented & Verified | `Managers/MissionRouteOptimizer.cs` | Lawnmower reversal based on entry/exit transition cost calculation. |
| **Dynamic Survey Interruption**| Not verified for target lock | `Form1.cs`, Kamikaze peer required | Vikra command transmission is not an acknowledgement; Kamikaze lock application is not wired in the inspected source. |
| **Target UDP Reception** | Implemented & Synthetic-Tested | `Services/TargetUdpReceiver.cs` | Receives Kamikaze framed pixel detections on `192.168.56.2:10050`; live peer/hardware integration is not implied. |
| **Target IoU & State Tracker** | Implemented & Verified | `Managers/TargetTracker.cs` | IoU overlap math, normalized center distance matching, 3-second stale pruning. |
| **Target Overlay Rendering** | Implemented & Verified | `UI/TargetOverlayRenderer.cs` | Aspect ratio scaling, letterbox offset math, bounding box and label rendering. |
| **Synthetic Target Testing** | Implemented & Verified | `Form1.cs` (`BtnTestTarget_Click`) | Generates simulated target bounding boxes for UI verification without vision hardware. |
| **Kinematic Simulation Mode** | Simulated | `Form1.cs` (`SimulationTimer_Tick`) | Simulates vessel motion along generated waypoints with heading and speed physics. |
| **OpenCV Camera Pipeline** | Hardware-Dependent / Simulated | `Services/CameraManager.cs` | OpenCvSharp frame capture via webcam device or RTSP network stream. |
| **MAVLink Pixhawk Telemetry** | Hardware-Dependent | `Services/MissionPlannerAdapter.cs`, `Form1.cs` | Serial connection to Pixhawk autopilot, packet pumping, attitude/GPS parsing. |
| **MOOS Integration** | Stub / In-Progress | `MoosTest.cs` | Reserved interface for MOOS-IvP autonomous behavior architecture. |
