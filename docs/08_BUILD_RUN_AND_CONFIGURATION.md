# 08 — Build, Run & Configuration Guide

This document describes the compilation toolchain, dependencies, configuration files, and troubleshooting steps for building and executing Vikra ASV Mission Planner.

---

## 1. Prerequisites & Toolchain

- **Target Framework**: `.NET Framework 4.8`
- **Compiler**: Microsoft Visual C# Compiler (Roslyn) / MSBuild 17 or 18
- **Platform Architecture**: `x64` (**Strictly Required** due to 64-bit native OpenCvSharp and SQLite binaries)
- **Visual Studio**: Visual Studio 2022 (Community, Professional, or Enterprise) or Build Tools for Visual Studio 2022.

---

## 2. Solution & Project Files

- **Solution File**: `D:\Projects\VikraASVMissionPlanner\VikraASVMissionPlanner.slnx`
- **Project File**: `D:\Projects\VikraASVMissionPlanner\VikraASVMissionPlanner\VikraASVMissionPlanner.csproj`
- **Executable Output**: `D:\Projects\VikraASVMissionPlanner\VikraASVMissionPlanner\bin\x64\Debug\VikraASVMissionPlanner.exe`

---

## 3. External Dependencies & Local Path Mappings

The project references external assemblies provided by the Mission Planner core ecosystem and standard NuGet packages.

### 3.1 Mission Planner Reference Assemblies
These DLLs are referenced from a local Mission Planner development build at `C:\MissionPlanner\MissionPlannerTests\bin\Debug\net472\`:
- `Interfaces.dll`
- `MAVLink.dll`
- `MissionPlanner.exe`
- `MissionPlanner.ArduPilot.dll`
- `MissionPlanner.Comms.dll`
- `MissionPlanner.Controls.dll`
- `MissionPlanner.Utilities.dll`
- `OpenTK.dll` & `OpenTK.GLControl.dll`
- `SkiaSharp.dll` & `SkiaSharp.Views.Desktop.dll`
- `SvgNet.dll`
- `System.IO.Ports.dll`
- `System.Reactive.dll`
- `Xamarin.Forms.Core.dll`, `Xamarin.Forms.Platform.dll`, `Xamarin.Forms.Platform.WinForms.dll`

> [!WARNING]
> **Portability Note**: If checking out this repository onto a different development machine where `C:\MissionPlanner\` does not exist, you must ensure the Mission Planner net472 output directory exists or update the `<HintPath>` elements in `VikraASVMissionPlanner.csproj`.

### 3.2 NuGet Packages
Configured via `<PackageReference>` in `VikraASVMissionPlanner.csproj`:
- `GMap.NET.WindowsForms` (v1.7.5)
- `Newtonsoft.Json` (v13.0.4)
- `OpenCvSharp4` (v4.13.0.20260627)
- `OpenCvSharp4.Extensions` (v4.13.0.20260627)
- `OpenCvSharp4.runtime.win` (v4.13.0.20260627)
- `System.Data.SQLite.Core` (v1.0.119)

---

## 4. Compilation Instructions

To build the application using MSBuild from the command line:

```powershell
& "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" D:\Projects\VikraASVMissionPlanner\VikraASVMissionPlanner\VikraASVMissionPlanner.csproj /p:Configuration=Debug /p:Platform=x64
```

To clean and rebuild:
```powershell
& "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" D:\Projects\VikraASVMissionPlanner\VikraASVMissionPlanner\VikraASVMissionPlanner.csproj /t:Rebuild /p:Configuration=Debug /p:Platform=x64
```

---

## 5. Visual Studio Launch Configuration

The repository includes Visual Studio workspace configuration in `.vs\launch.vs.json`:

```json
{
  "version": "0.2.1",
  "defaults": {},
  "configurations": [
    {
      "type": "default",
      "project": "VikraASVMissionPlanner/bin/x64/Debug/VikraASVMissionPlanner.exe",
      "projectTarget": "",
      "name": "VikraASVMissionPlanner.exe"
    }
  ]
}
```

---

## 6. Runtime Troubleshooting & Common Errors

1. **`BadImageFormatException` on Startup**:
   - **Cause**: Attempting to run as 32-bit (`x86`) or `AnyCPU` with 32-bit preferred, while OpenCvSharp native DLLs or SQLite Interop DLLs are 64-bit.
   - **Fix**: Verify Platform is set strictly to `x64`.

2. **`FileNotFoundException: Interfaces.dll` or `MissionPlanner.exe`**:
   - **Cause**: Missing reference path `C:\MissionPlanner\MissionPlannerTests\bin\Debug\net472\`.
   - **Fix**: Verify that the dependent Mission Planner binaries exist at that path.

3. **Map Tiles Fail to Load (Gray Grid)**:
   - **Cause**: Lack of active internet connection or map provider rate limit.
   - **Fix**: In `Form1.cs`, switch provider from `BingSatelliteMap` to `OpenStreetMapProvider.Instance` or pre-cache tiles in SQLite.
