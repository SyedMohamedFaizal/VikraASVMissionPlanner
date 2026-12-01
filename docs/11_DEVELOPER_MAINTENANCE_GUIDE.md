# 11 — Developer Maintenance Guide

This practical guide instructs software engineers on how to safely maintain, extend, and debug Vikra ASV Mission Planner without violating architectural boundaries or breaking existing features.

---

## 1. Adding a New Mission Stage

To add a new operational ASV stage (e.g. `Loiter` or `Station Keeping`):

1. **Update `MissionManager.cs`**:
   In the constructor, register the new stage with default altitude and speed:
   ```csharp
   missionPlan.Stages.Add(new MissionStage {
       Name = "Station Keeping",
       MissionType = "Station Keeping",
       DefaultAltitudeMeters = 2.0,
       DefaultSpeedKnots = 1.0
   });
   ```
2. **Assign Route Color & Marker Prefix in `Form1.cs`**:
   In `GetStageColor(string stageName)`, map the stage to a color:
   ```csharp
   if (string.Equals(stageName, "Station Keeping", StringComparison.OrdinalIgnoreCase))
       return Color.OrangeRed;
   ```
3. **Update Route Optimizer (`MissionRouteOptimizer.cs`)**:
   If the new stage transitions to/from Survey, incorporate its entry/exit points into `OptimizeSurveyDirection`.

---

## 2. Adding a New Page or Navigation Tab

To add a new primary view (e.g., `DiagnosticsPage`):

1. **Construct Page Panel in `Form1.cs`**:
   Create a factory method:
   ```csharp
   private Panel BuildDiagnosticsPage()
   {
       Panel page = new Panel { Dock = DockStyle.Fill, BackColor = currentTheme.AppBackground };
       // Add child controls using CreateSection, CreateCard, etc.
       return page;
   }
   ```
2. **Register in `BuildUi()`**:
   ```csharp
   diagnosticsPage = BuildDiagnosticsPage();
   diagnosticsPage.Visible = false;
   contentHost.Controls.Add(diagnosticsPage);
   ```
3. **Add Navigation Button in `BuildNavigation()`**:
   ```csharp
   Button btnDiagnostics = CreateNavButton("DIAGNOSTICS", "diagnostics");
   btnDiagnostics.Click += (s, e) => NavigateToPage("diagnostics");
   navPanel.Controls.Add(btnDiagnostics);
   ```
4. **Update `NavigateToPage(string target)`**:
   Include `diagnosticsPage.Visible = (target == "diagnostics");`.

---

## 3. Extending Target Detection Data

The current Kamikaze wire format is fixed to the framed detection documented in [06 — Data Flows and Kamikaze UDP Protocol](06_DATA_FLOWS_AND_COMMUNICATION.md). Do not add fields to Vikra's parser alone; coordinate any protocol extension with the Kamikaze developer and update both sides and their tests.

To ingest additional edge detection fields (e.g., target classification label or confidence score):

1. **Update `TargetData.cs`**:
   ```csharp
   public string Label { get; set; } = "Unknown";
   public float Confidence { get; set; } = 1.0f;
   ```
2. **Update the parser in `Services/TargetUdpReceiver.cs` only as part of a coordinated protocol change**:
   Extend `TryParseTargetMessage` to support the newly agreed framing and validation. The prior example of adding arbitrary CSV label/confidence fields does not describe the current protocol and must not be used as-is.
   ```csharp
   // If payload contains 8 tokens: px, py, xc, yc, w, h, label, confidence
   if (parts.Length >= 8)
   {
       target.Label = parts[6].Trim();
       float.TryParse(parts[7].Trim(), out float conf);
       target.Confidence = conf;
   }
   ```
3. **Update Overlay Drawing in `UI/TargetOverlayRenderer.cs`**:
   In `RenderTargets()`, draw the text label above the bounding box:
   ```csharp
   string text = $"{target.Label} ({target.Confidence:P0})";
   g.DrawString(text, font, brush, rect.X, rect.Y - 16);
   ```

---

## 4. Safely Modifying Communication Endpoints

- Target Data UDP Port defaults to `10050` in `Services/TargetUdpReceiver.cs`; the form binds the configured local interface address `192.168.56.2` and validates sender `192.168.56.1:10050`.
- Target coordinate commands are sent to the configured `192.168.56.1:10050` endpoint through `Services/TargetCoordinateCommandSender.cs`.
- If ports must be made configurable via GUI, expose properties in `AppSettings.cs` and connect them to `SettingsForm.cs`.

---

## 5. Adding New Source Files to the Project

Because `VikraASVMissionPlanner.csproj` is a non-SDK style project targeting .NET Framework 4.8, **new C# files must be explicitly declared in the project file**:

```xml
<ItemGroup>
  <Compile Include="Path\To\NewClass.cs" />
</ItemGroup>
```

---

## 6. Development Workflow & Verification Checklist

Always adhere to this workflow:
1. **Inspect Git Status**: `git status`
2. **Make Incremental Change**: Modify one module at a time.
3. **Compile**:
   ```powershell
   & "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" VikraASVMissionPlanner\VikraASVMissionPlanner.csproj /p:Configuration=Debug /p:Platform=x64
   ```
4. **Run Automated Unit Tests**: Execute reflection tests for `TargetTracker` and `TargetUdpReceiver`.
5. **Verify Runtime**: Launch `bin\x64\Debug\VikraASVMissionPlanner.exe` and confirm startup without popups.
6. **Review Diff**: Ensure no unintended lines or files were touched.
