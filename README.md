# Etoile: WoterShoder v2

![Unity 2022.3+](https://img.shields.io/badge/Unity-2022.3%2B-000000?style=for-the-badge&logo=unity)
![VRChat PC & Quest](https://img.shields.io/badge/VRChat-PC%20%26%20Quest-00B4D8?style=for-the-badge)
![Single-Pass Instanced VR](https://img.shields.io/badge/VR-Single--Pass%20Instanced-0096C7?style=for-the-badge)
![Tests 90/90 Passing](https://img.shields.io/badge/EditMode%20Tests-90%2F90%20Passing-2EC4B6?style=for-the-badge)

> **Physically grounded, ultra-fast directional water shader suite for VRChat PC & Meta Quest**—featuring a unified 2D-IFFT + Snell caustic lookup table, interactive avatar & object wakes, indoor wall & ceiling light projection, realtime & baked shadows, auto-baked environment colors, and a wall-mountable in-world control panel with a **40 FPS dynamic auto-scaler**.

![WoterShoder Multi-Angle Showcase](assets/media/01_water_situations_showcase.png)

---

## Live Motion & Interactive Wakes

| Dispersive Animated Waves | Dynamic Bow Wakes & Wall Bounce |
| :---: | :---: |
| ![Dispersive Animated Water Waves Timelapse](assets/media/water_waves_timelapse.gif) | ![Dynamic Bow Wakes and Mesh Edge Bounce](assets/media/dynamic_wakes_showcase.gif) |

---

## Highlights

- **Directional Above & Underwater Optics**: Looking down transmits crystal-clear tinted seabed depth; grazing angles blend into Fresnel sky/probe/mirror reflections; swimming underneath reveals **Snell's Window** with total internal reflection and sunlit wave-crest scatter.
- **Unified Distortion & Caustic LUT**: One seamless `512x512` linear RGBA32 texture (`RG` = surface slope, `B` = wave height, `A` = 1M-ray Snell caustic irradiance) drives the water surface, underwater floor caustics, and indoor wall/ceiling light projector in lockstep.
- **Interactive Wakes & Avatar Displacement**: `96x96` single-pass Verlet wave simulation (`30 Hz` max, `0.00 ms` auto-sleep when calm) generates connected swept-capsule bow waves, mesh-edge bounces, and dynamic caustic distortion from players, avatars, and floating props.
- **Indoor Pool Wall & Ceiling Light Projector**: Drop-in `12`-triangle Depth Volume (1 draw call) or zero-depth Surface Overlay mode projects shimmering reflected water patterns onto indoor walls, pillars, and ceilings—clipped cleanly against opaque walls.
- **Realtime & Baked Shadows**: Supports **Off**, **Realtime** (dirty-tracked `256x256` bilinear PCF sun depth map with `0` draw calls when static), **Baked** (`1`-tap offline soft penumbra + roof sky occlusion + baked Point/Spot lights at `0.00 ms` shadow-pass cost), and **Realtime + Baked Hybrid**.
- **Artist-Friendly Inspector + Auto-Baked Scene Colors**: Plain-English labels with full hover toast explanations, default **Auto-Match Colors to Scene** (samples Skybox, Reflection Probes, Ambient GI, and Sun), plus physical **Refraction Index** (`1.3333` pure water) and **Liquid Viscosity** (`1.00` pure water) sliders.
- **Wall-Mountable In-World Control Panel + 40 FPS Auto-Scaler**: Drop-in `WoterWallControlPanel.prefab` with a 5-tier **Performance Slider** (`Potato` to `Ultra`), **Fine Custom Controls** on top, **reskinnable `WoterControlSkinProfile`**, optional `is.pig.ui` 3D console adapter, and a local per-player **40 FPS dynamic auto-scaler**.

---

## Visual Feature Gallery

### Indoor Pool Wall & Ceiling Light Projection

![Indoor Pool Wall and Ceiling Caustic Projector Showcase](assets/media/02_indoor_pool_projector.png)

### Realtime & Baked Shadows (Specular, Caustics & Ceiling Patterns)

![Realtime and Baked Water Shadows Comparison](assets/media/03_shadows_realtime_and_baked.png)

### Box-Projected Reflections & Dynamic Wakes

| Far-Field Probe & Mirror Reflections | Interactive Wakes & Caustic Distortion |
| :---: | :---: |
| ![Far Field Water Reflections Alignment](assets/media/04_reflections_probes_and_mirror.png) | ![Dynamic Water Displacement and Wakes](assets/media/05_dynamic_wakes_and_caustics.png) |

---

## Included Shaders & Prefabs

| Asset | Path / Shader Name | Purpose |
| :--- | :--- | :--- |
| **Water Surface** | `Etoile/WoterShoder/WaterSurface` | Main transparent directional water surface with Fresnel, reflections, shadows, and wakes |
| **Underwater Caustics** | `Etoile/WoterShoder/UnderwaterCaustics` | Opaque seabed/pool floor shader with refracted Snell caustics, depth absorption, and underwater fog |
| **Wall & Ceiling Projector** | `Etoile/WoterShoder/WallAndCeilingLightProjector` | Indoor pool light bounce projector for walls, columns, and ceilings |
| **Water Body Plane** | [WoterBodyPlane.prefab](Prefabs/WoterBodyPlane.prefab) | Collider-free, instanced, reflection-probe-ready water surface prefab |
| **Indoor Projector Volume** | [WoterPatternProjector.prefab](Prefabs/WoterPatternProjector.prefab) | `12`-triangle room volume box for 1-draw-call wall & ceiling water light patterns |
| **Wall Control Panel** | [WoterWallControlPanel.prefab](Prefabs/WoterWallControlPanel.prefab) | Ready-to-mount VRChat UdonSharp control panel with 40 FPS auto-scaler & custom controls |

---

## Performance Budget (1280x720 GPU-Fenced Telemetry)

| Shader / Pass | Baseline | Optimized v2 | Notes |
| :--- | :---: | :---: | :--- |
| **Water Surface (Probes)** | `0.250 ms` | **`0.015–0.041 ms`** | Single-pass split lighting, vertex-stage UV math, Schlick Fresnel |
| **Underwater Caustics** | `0.141 ms` | **`0.000–0.059 ms`** | Vertex-stage dispersive phase, `3`-tap animated / `2`-tap static |
| **Wall & Ceiling Projector** | `0.141 ms` | **`0.018–0.045 ms`** | `2`-tap `tex2Dlod`, hardware early-Z (`GEqual`), analytical prism |
| **Dynamic Wave Simulation** | `2 blits / 14 taps` | **`1 blit / 5 taps`** | `96x96` `30 Hz` single-pass Verlet, **`0.00 ms` auto-sleep** when calm |
| **Water Shadows (Baked Mode)** | `Realtime cam` | **`0.00 ms` pass** | Single `1`-tap soft penumbra + roof occlusion + baked local lights |

---

## Quick Start (Unity 2022.3+ / VRChat Worlds)

1. **Install via ALCOM / VRChat Creator Companion (VPM)**:
   - Add the VPM repository URL: `https://porkyoot.github.io/woter-shader/index.json`
   - Or open the [1-Click ALCOM / VCC Listing Page](https://porkyoot.github.io/woter-shader/)
   - Or download the latest `.unitypackage` directly from [GitHub Releases](https://github.com/porkyoot/woter-shader/releases/latest) for non-VPM Unity projects.
2. **One-Click Demo Scene**: Open `Tools > WoterShoder > Populate Walkable Water Showcase in Active Scene` to spawn a complete pool, indoor pavilion, dynamic wake field, sun shadow map, and mounted wall control panel.
3. **Drop-In Prefabs**:
   - Place [WoterBodyPlane.prefab](Prefabs/WoterBodyPlane.prefab) at your desired waterline height.
   - Assign `Etoile/WoterShoder/UnderwaterCaustics` to your pool floor or seabed and click **Sync Water Y from Scene** in the Inspector.
   - Place [WoterPatternProjector.prefab](Prefabs/WoterPatternProjector.prefab) inside indoor pool rooms.
   - Mount [WoterWallControlPanel.prefab](Prefabs/WoterWallControlPanel.prefab) onto any wall for instant player performance & custom controls.

---

## In-World Controls, 40 FPS Auto-Scaler & Reskinning

- **Performance Slider (`Potato` / `Low` / `Medium` / `High` / `Ultra`)**: Scales wave motion, dynamic wakes, shadows, wall projection, and VRChat Full Mirror locally per player.
- **Auto 40 FPS Target**: Enabled by default (`3.0 s` join warmup, drops 1 tier if sustained `< 40 FPS` for `2.5 s`, recovers smoothly above `52 FPS` for `8.0 s`, ignores single-frame hitches, and pauses whenever a player edits Custom controls).
- **Reskinning & Optional PiGUI**:
  - Edit [WoterControlSkin_Default.asset](Materials/WoterControlSkin_Default.asset) (`WoterControlSkinProfile`) to swap backing materials, accent colors, or drop in custom replacement prefabs.
  - `is.pig.ui` is **strictly optional**: if `is.pig.ui` (`>= 1.0.0`) is installed in the project, `WOTER_HAS_PIGUI` activates [WoterPigUiAdapter.cs](Udon/PigUi/WoterPigUiAdapter.cs) automatically so you can also build the 3D PiGUI console via `Tools > WoterShoder > Build Water Control Console Prefab (PiGUI Optional)`.

---

## Architecture & Quality Verification

- **Functional Core / Imperative Shell**: Deterministic C# physics & math modules in [Runtime/](Runtime/) (`DispersiveWavePhysics`, `DynamicWaveSimulationCore`, `FluidOpticsAndViscosityMath`, `EnvironmentWaterPaletteMath`, `WaterShadowMath`, `WaterPerformanceProfileMath`) mirror the HLSL `.cginc` kernels `1:1`.
- **Automated Verification**: `90` Unity EditMode NUnit tests in [Tests/Editor/](Tests/Editor/) and strict static governance (`garde-fou`) covering ShaderLab VR stereo macros, `.meta` GUID bijection, UdonSharp VM safety, and zero-debt architecture.
