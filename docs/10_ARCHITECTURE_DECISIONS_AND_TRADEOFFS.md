# 10 — Architecture Decisions & Tradeoffs

This document records the architectural decisions made during development and refactoring, explaining the operational rationale, considered alternatives, and technical tradeoffs.

> **Historical note:** Decision 1 below describes the earlier 5005-era implementation. The current binding and wire protocol are `192.168.56.2:10050` and the Kamikaze framed message; use [06 — Data Flows and Kamikaze UDP Protocol](06_DATA_FLOWS_AND_COMMUNICATION.md) as the current specification.

---

## Decision 1: Dedicated UDP Service vs. In-Form Socket Listener

- **Status**: **Newly Introduced Decision**
- **Context**: `Form1.cs` previously initialized raw `UdpClient(5005)` directly inside its constructor. When Visual Studio opened the form in the designer, `devenv.exe` executed the constructor, binding port 5005 and causing a fatal socket conflict (`WSAEADDRINUSE`) when the application was launched. Furthermore, closing the form never disposed the socket.
- **Decision**:
  - Extract a standalone service: `Services/TargetUdpReceiver.cs`.
  - Add design-time check (`LicenseManager.UsageMode == LicenseUsageMode.Designtime || DesignMode`).
  - Implement `CancellationTokenSource` and graceful non-blocking socket error handling.
  - Bind shutdown to `Form1.OnFormClosing`.
- **Alternatives Considered**:
  - *Option B (`SO_REUSEADDR`)*: Set `SocketOptionName.ReuseAddress` on the UDP socket.
    - *Why Rejected*: `SO_REUSEADDR` is an unsafe workaround for UDP sockets under Windows because two independent processes can bind the same port simultaneously, resulting in undefined non-deterministic packet distribution between the two listeners.
  - *Option C (Dynamic Ephemeral Port)*: Allow the operating system to assign any free port.
    - *Why Rejected*: The external companion computer / edge detector is configured to push packets to static port 5005. Changing the port dynamically would break compatibility with onboard hardware.
- **Tradeoffs**:
  - *Pros*: Completely eliminates the startup popup; prevents Visual Studio designer conflicts; provides clean disposal and error logging.
  - *Cons*: Introduces one additional class file and event routing.

---

## Decision 2: Target Tracker State Manager vs. Inline Form Arrays

- **Status**: **Newly Introduced Decision**
- **Context**: Target tracking (IoU overlap math, center distance squared, 3-second stale pruning, selected target state) was previously tangled with Form1 UI controls and thread dispatchers.
- **Decision**:
  - Extract `Managers/TargetTracker.cs` to hold `targets`, `targetLastUpdated`, `selectedTarget`, and command dispatchers.
  - Form1 maintains an instance of `TargetTracker` and updates controls via events.
- **Alternatives Considered**:
  - *Keep in Form1*: Leave all tracking math inside Form1 event handlers.
    - *Why Rejected*: Violates Single Responsibility Principle; impossible to unit-test tracking and stale pruning algorithms without instantiating the entire Windows Forms UI shell.
- **Tradeoffs**:
  - *Pros*: 100% unit-testable target tracking logic; clean separation between mathematical state and GDI+ rendering.
  - *Cons*: Requires synchronization between `targetTracker.Targets` and Form1's legacy lists for complete backward compatibility.

---

## Decision 3: Preserving GMap.NET Event Handlers in Form1 vs. Full Map Controller Extraction

- **Status**: **Newly Introduced Decision (Safety & Preservation Rationale)**
- **Context**: Form1 contains interactive map event handlers (`gmapControl_MouseDown`, route rendering, marker click handlers).
- **Decision**:
  - Keep map interaction event handlers within Form1 at this stage, while delegating waypoint data management to `MissionManager` and route optimization to `MissionRouteOptimizer`.
- **Alternatives Considered**:
  - *Extract a separate `MapManager` / `MapController`*: Move all GMapControl subscriptions, marker collections, and custom overlay drawings into a standalone manager.
    - *Why Deferred*: The application has sensitive user modifications relating to circular survey interruption and stage transitions. Forcibly extracting GMapControl event bindings poses a high risk of breaking interactive map clicks and zoom behavior. Safety and non-regression were prioritized.
- **Tradeoffs**:
  - *Pros*: Zero risk of regression to interactive map operations; protects working survey interruption changes.
  - *Cons*: Form1 retains map coordination responsibilities.

---

## Decision 4: OpenCvSharp Camera Manager vs. Direct Form Capture

- **Status**: **Newly Introduced Decision**
- **Context**: OpenCvSharp native `VideoCapture` handles and GDI+ `Bitmap` objects were created and freed directly inside Form1 tick handlers. If an exception occurred, native camera drivers could hang or leak memory.
- **Decision**:
  - Encapsulate capture initialization, 33ms acquisition loop, and unmanaged `Mat` lifecycle inside `Services/CameraManager.cs`.
- **Alternatives Considered**:
  - *Direct Form Capture*: Retain OpenCV timers inside Form1.
    - *Why Rejected*: Blurs boundary between hardware streaming and UI controls; risks camera device lockups on form close.
- **Tradeoffs**:
  - *Pros*: Thread-safe frame dispatching via `FrameAcquired`; deterministic driver cleanup on `OnFormClosing`.
  - *Cons*: Requires cloning the bitmap frame when displaying on multiple viewports (`cameraPictureBox` and `targetCameraPictureBox`).

---

## Decision 5: Extraction of Custom Controls to Global VikraASVMissionPlanner Namespace

- **Status**: **Newly Introduced Decision**
- **Context**: Classes like `PointD`, `ThemeColors`, `UiDrawing`, `RoundedPanel`, `SectionPanel`, `LogoControl`, and `ThemeToggleControl` were originally declared at the bottom of `Form1.cs` outside any namespace.
- **Decision**:
  - Move each class into its own file under `Controls/` or `Models/`, scoping them under `namespace VikraASVMissionPlanner`.
- **Tradeoffs**:
  - *Pros*: Reduces `Form1.cs` by ~330 lines; makes custom controls cleanly reusable across dialogs like `SettingsForm`; maintains 100% namespace compatibility without requiring new `using` statements.
  - *Cons*: Adds new files to project compilation items.
