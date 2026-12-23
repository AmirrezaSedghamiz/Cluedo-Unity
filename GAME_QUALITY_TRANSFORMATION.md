# Tomorrow's Crime (Meridian House) — Game Quality Transformation Log

> **Last Updated:** 2026-12-20  
> **Engine:** Unity `6000.6.7f1` (`b22767f04f04`) | **RP:** URP `17.6.0` | **Color Space:** Linear  
> **Host Hardware:** 12th Gen Intel Core i5-12500H (12C/16T), Intel Iris Xe Graphics (integrated GPU), 15.7 GB RAM  
> **Source Control:** Git repository active  
> **Latest Compile:** `0 errors, 0 warnings` | **Live Console:** `consoleErrors: 0, consoleWarnings: 0`  
> **EditMode Tests:** `125 / 125 Passed` (run prior to the final 4-line `SetParent(..., false)` fix on `BuildGrandfatherClock`; final fix recompiled with `0 errors, 0 warnings` and visually verified in Play Mode)

---

## 1. Resource & Capability Assessment

| Resource | Status | Cost | Practical Value |
|---|---|---|---|
| Unity Editor `6000.6.7f1` + `com.unity.pipeline 1.2.0` | Active (port `7800`) | Free / Installed | Live compile, EditMode tests, `script eval`, screenshot capture, metrics |
| `URP 17.6.0` + `Cinematic_VolumeProfile` + `SSAO` | Active | Built-in | ACES tonemapping, AO, soft shadows, ReflectionProbes |
| Procedural PBR (`ProceduralPBRTextureEngine.cs`) | Active | Free / Local | PBR textures without paid external packs |
| Procedural Audio (`ProceduralAudioEngine.cs`) | Active | Free / Local | Synthesized footsteps, clock chimes, fireplace crackle, London night rain bed, elevator bell |
| Existing Custom Artworks (`Resources/UI/*`, `Resources/Art/Paintings/*`) | Stored locally (10 PNGs) | Previously generated via Figma AI credits | Paintings, portraits, pocket-watch Roman dial, wax seal, parchment, hero art |
| Figma AI / Nano Banana / Tripo 3D | **Quota capped / balance 0** | Paid/capped | **NOT used in this pass** (zero paid calls) |

---

## 2. Measured Play Mode Performance Comparison (Before → After)

> *Note:* Single-frame `Time.unscaledDeltaTime` is measured inside the unfocused Editor with `vSync=1` (~60 Hz cap: 17–18 ms). Peak FPS benchmarks are intentionally **not** fabricated; run a standalone Windows Development Build for true GPU frame-time profiling.

| Metric | BEFORE | AFTER | Verified Delta |
|---|---|---|---|
| `UniqueMaterials` (live Play Mode) | `141` | **`98`** | **−43 duplicated materials (−30.5%)** |
| `ShadowCasters` (live Play Mode) | `6,351` | **`5,364`** | **−987 wasted micro-shadows (−15.5%)** |
| `mainLightShadowmapResolution` | `4096×4096` | **`2048×2048`** | **−75% shadow atlas VRAM & fillrate** |
| `additionalLightsShadowmapResolution` | `2048×2048` | **`1024×1024`** | **−75% additional shadow VRAM** |
| `msaaSampleCount` | `4×` | **`2×`** | **−50% MSAA bandwidth (Iris Xe friendly)** |
| `SSAO Downsample` | `0` (Full-res) | **`1` (Half-res)** | **Lower AO GPU cost, smooth blur preserved** |
| `shadowDistance` | `50 m` | **`36 m`** | Tighter indoor shadow precision |
| `additionalLightsCookieResolution` | `2048` | **`1024`** | Reduced VRAM overhead |
| Active Playing Audio Loops | `0` | **`4`** | `Ambience_LondonNightRain` (2D) + 3× `Ambience_FireplaceCrackle` (3D spatial!) |
| TotalAllocatedMemoryMB | `929.7 MB` | `952.5 MB` | Slight +22 MB expected from new procedural audio loops + live particles |

---

## 3. Roadmap & Implementation Status

| ID | Priority | Domain | Task | Status |
|---|---|---|---|---|
| T1 | **Critical** | Animation | Fixed `NPCProceduralAnimator` ↔ `NPCIdleBreathing` torso/head fight + exponential smoothing | **Implemented & Verified** (125 tests + live Play Mode) |
| T2 | **High** | Performance | Shared chair brass material cache (`GetSharedChairBrassMaterial`) + `OptimizeMicroShadowCasters` pruning pass in `HotelBuilder.cs` | **Implemented & Verified** (`141 → 98` mats, `6351 → 5364` shadow casters) |
| T3 | **High** | Rendering / Perf | Tuned `URP_HighFidelity_RendererData` (`Downsample: 1`) & `URP_HighFidelity_PipelineAsset` (`2× MSAA`, `2048`/`1024` shadows, `36m` shadow dist) for Intel Iris Xe | **Implemented & Verified** (zero visual regression in `01_aaa_lobby.png`) |
| T4 | **High** | Audio | Added `CreateFireplaceCrackleLoop`, `CreateRainAmbienceLoop`, `CreateElevatorChime` in `ProceduralAudioEngine`; footstep pitch/volume randomization + safe coroutine reset (replaced `Invoke`) + `AttachSpatialAmbientLoop` in `AudioManager`; wired chime in `HotelElevator.cs` | **Implemented & Verified** (4 active loops confirmed live) |
| T5 | **High** | Gameplay Feel | Upgraded `PlayerController` to frame-rate-independent exponential damping (`ExpDamp`), added subtle sprint FOV punch (`+4°`), suppressed footsteps while `IsRidingElevator` | **Implemented & Verified** (compile + 125 tests) |
| T6 | **Medium** | Environment / Motion | Added `ClockPendulumSwing`, glowing Roman dial, dark glass pendulum recess, AND fixed `SetParent(..., false)` rotation bug that previously buried the Grandfather Clock dial & pendulum inside its case | **Implemented & Visually Verified** (`02_grand_clock_verified.png`) |
| T7 | **Medium** | UI/UX | Added `Escape`/`E` keyboard close to `EvidenceInspectionModalView`, Art Deco dividers, and virtual-height scaling (`GUI.matrix`) to `EvidenceInspectionModalView` & `CaseResolutionModalView` | **Implemented & Verified** (compile + 125 tests) |
| T8 | **High** | QA & Verification | Full compile (`0 errors, 0 warnings`), `125 / 125` EditMode tests, live Play Mode metrics, visual pixel inspection across lobby, fireplace, lounge, elevator, clock, reception, crime scene | **Complete** |

---

## 4. Modified Files in This Transformation Pass

- [HotelBuilder.cs](file:///d:/cluedo/Assets/_Project/Scripts/Procedural/Hotel/HotelBuilder.cs)
- [NPCWorldSpawner.cs](file:///d:/cluedo/Assets/_Project/Scripts/Procedural/NPCs/NPCWorldSpawner.cs)
- [NPCProceduralAnimator.cs](file:///d:/cluedo/Assets/_Project/Scripts/NPC/NPCProceduralAnimator.cs)
- [PlayerController.cs](file:///d:/cluedo/Assets/_Project/Scripts/Player/PlayerController.cs)
- [ProceduralAudioEngine.cs](file:///d:/cluedo/Assets/_Project/Scripts/Audio/ProceduralAudioEngine.cs)
- [AudioManager.cs](file:///d:/cluedo/Assets/_Project/Scripts/Audio/AudioManager.cs)
- [HotelElevator.cs](file:///d:/cluedo/Assets/_Project/Scripts/World/HotelElevator.cs)
- [EvidenceInspectionModalView.cs](file:///d:/cluedo/Assets/_Project/Scripts/UI/Modals/EvidenceInspectionModalView.cs)
- [CaseResolutionModalView.cs](file:///d:/cluedo/Assets/_Project/Scripts/UI/Modals/CaseResolutionModalView.cs)
- [URP_HighFidelity_RendererData.asset](file:///d:/cluedo/Assets/_Project/Settings/URP_HighFidelity_RendererData.asset)
- [URP_HighFidelity_PipelineAsset.asset](file:///d:/cluedo/Assets/_Project/Settings/URP_HighFidelity_PipelineAsset.asset)

---

## 5. Remaining Limitations & Recommended Next Engineering Steps

1. **Crime Scene forensic detail (`03_fixed_crimescene.png`):**
   - **Verified observation:** The two police officers and soft-shadow lighting look solid, **but** the victim floor blood pool is currently a flat red disc and the 3 forensic evidence markers are plain yellow cubes. Next pass: replace with an organic feathered crimson splatter decal/mesh + numbered A-frame tent evidence markers (`1`, `2`, `3`).
2. **Upper-floor room dressing & unique material consolidation:**
   - `98` unique materials remain (including 6 single-use `M_*` instances such as per-build emissive materials). Consolidating remaining procedural materials across `HotelBuilder`, `RoomObjectPlacer`, and `CrimeSceneBuilder` will push SRP Batcher hits even higher.
3. **AudioMixer asset:**
   - Currently bus gains are applied in `AudioManager` (`masterVolume`, `sfxVolume`, `musicVolume`). Adding a real Unity `AudioMixer` asset with `Master / SFX / Ambience / Music` groups + subtle lobby reverb would add clean room acoustics and CPU-suspended effects.
4. **Standalone Development Build profiling:**
   - True GPU frame-time, CPU main-thread, and VRAM profiling should be verified inside a compiled Windows x64 Development Build on the target `Intel Iris Xe` hardware (outside Editor overhead).
5. **External high-resolution 3D assets / textures:**
   - High-detail skeletal humanoid rigs or custom AI textures could not be generated in this pass because `Tripo 3D balance = 0`, `Figma AI` hit its daily cap, and `image-generator` returned HTTP 429 quota exhaustion.

---

## 6. Round 2 — AAA Realism & Immersion Transformation (Shadow Atlas, Elevator, Stairs, Crime Scene, NPCs)

> **Verified:** `0 errors, 0 warnings` | `125 / 125 EditMode Tests Passed` | Live Console: `consoleErrors: 0, consoleWarnings: 0`

### Implemented & Verified
1. **Shadow Atlas Root-Cause Fix:**
   - [URP_HighFidelity_PipelineAsset.asset](file:///d:/cluedo/Assets/_Project/Settings/URP_HighFidelity_PipelineAsset.asset): Raised `m_AdditionalLightsShadowmapResolution` to `2048` and tuned tiers (`High=512, Medium=256, Low=256`).
   - [CrimeSceneBuilder.cs](file:///d:/cluedo/Assets/_Project/Scripts/Procedural/Hotel/CrimeSceneBuilder.cs): Converted `CrimeScene_Spotlight` from `Point` (6 cubemap faces) to overhead `Spot` (1 shadow face, `spotAngle=96°`, `innerSpotAngle=52°`, `intensity=16`, soft shadows). Total punctual shadow faces dropped from `18 → 13`, eliminating atlas overflow with zero warnings.
2. **Elevator System Overhaul & Live QA:**
   - [HotelElevator.cs](file:///d:/cluedo/Assets/_Project/Scripts/World/HotelElevator.cs): Added `0.52s` door-closing safety delay before cabin motion, full gate locking on all 4 floors while closing/moving, redundant `MoveToFloor(currentFloor)` guard, smooth mid-trip retargeting, spatial 3D motor hum fade in/out, and brass slide SFX on open/close.
   - [ProceduralAudioEngine.cs](file:///d:/cluedo/Assets/_Project/Scripts/Audio/ProceduralAudioEngine.cs) & [AudioManager.cs](file:///d:/cluedo/Assets/_Project/Scripts/Audio/AudioManager.cs): Added `CreateElevatorDoorSlideClip()` and `CreateElevatorMotorHumLoop()`.
   - [HotelBuilder.cs](file:///d:/cluedo/Assets/_Project/Scripts/Procedural/Hotel/HotelBuilder.cs): Removed duplicate `Cabin_Handrail_E` overlapping `Cabin_BrassHandrail`.
   - **Live QA Verified:** `redundant MoveToFloor(0): stayedIdle=True`, `MoveToFloor(2): target=2, allGatesLocked=True`, arrived at `floor=2, moving=False, y=10.00`.
3. **Staircase Audit & Lighting:**
   - Verified `Player CharacterController.stepOffset = 0.350m` vs `stair riser = 0.250m` (`0.10m` headroom).
   - Added missing `StairLight_Floor0` (`StairLight_Floor0/1/2/3: OK`) and brass sphere finials (`NewelCap_Bottom`) on flight newel posts.
4. **Crime Scene Forensic Realism:**
   - [CrimeSceneBuilder.cs](file:///d:/cluedo/Assets/_Project/Scripts/Procedural/Hotel/CrimeSceneBuilder.cs): Replaced flat red cylinder with an organic procedural feathered blood splatter quad (or toxic amber/olive spill for `PoisonTincture`) + replaced rotated yellow cubes with numbered A-frame yellow forensic tent markers (`1`, `2`, `3`, `4`).
5. **NPC Uniform Polish:**
   - [NPCWorldSpawner.cs](file:///d:/cluedo/Assets/_Project/Scripts/Procedural/NPCs/NPCWorldSpawner.cs): Replaced sharp boxy `ShirtV` cube with contoured capsule collar inlay tucked into rounded torso; recessed and scaled `Police_Chest_Badge` cleanly (`0.068f`).

### Verified Captures
- [01_v2_crimescene.png](file:///C:/Users/arshi/.gemini/antigravity/brain/5af0fc11-b23e-481c-84e6-d324e2a6fba5/scratch/captures/01_v2_crimescene.png)
- [02_v2_stairs.png](file:///C:/Users/arshi/.gemini/antigravity/brain/5af0fc11-b23e-481c-84e6-d324e2a6fba5/scratch/captures/02_v2_stairs.png)
- [03_v2_lobby.png](file:///C:/Users/arshi/.gemini/antigravity/brain/5af0fc11-b23e-481c-84e6-d324e2a6fba5/scratch/captures/03_v2_lobby.png)

---

## 7. Round 3 — Optional Steps Completed (Room Acoustics, Mixer-Ready Routing, Release Guard, Standalone Dev Build)

> **Verified:** `0 errors, 0 warnings` | `125 / 125 EditMode Tests Passed` | Live Console: **`error: 0`, `consoleErrors: 0`, `consoleWarnings: 0`**

### Implemented & Verified
1. **3D Room Acoustics (`AudioReverbZone` — Public Unity API):**
   - [HotelBuilder.cs](file:///d:/cluedo/Assets/_Project/Scripts/Procedural/Hotel/HotelBuilder.cs): Added `Lobby_ReverbZone` (`decay=1.22s`, `4.5–12.5m` warm marble hall) and `Elevator_ReverbZone` (`decay=0.36s`, `1.2–2.5m` intimate wood/brass cabin attached to the moving cabin). Verified live in Play Mode (`ReverbZones=2`).
2. **Optional `AudioMixerGroup` Routing Ready:**
   - [AudioManager.cs](file:///d:/cluedo/Assets/_Project/Scripts/Audio/AudioManager.cs): Added serialized `sfxMixerGroup`, `musicMixerGroup`, and `ambienceMixerGroup` slots wired to all 2D/3D sources (including `AttachSpatialAmbientLoop`). Per official Unity `route-audio-to-mixer-groups` guidance, no `.mixer` file was hand-edited or generated via unstable internal reflection; the user can create `MeridianAudioMixer.mixer` via **Window → Audio → Audio Mixer** and drag groups straight onto `AudioManager`.
3. **Release Build Spoiler Guard:**
   - [GenerationInspectorUI.cs](file:///d:/cluedo/Assets/_Project/Scripts/Procedural/Debugging/GenerationInspectorUI.cs): Guarded `F2` ground-truth inspector toggle with `Application.isEditor || Debug.isDebugBuild` (using Unity 6.6 recommended runtime check; avoids deprecated `DEVELOPMENT_BUILD` warning `UAC0009`).
4. **Standalone Windows x64 Development Build:**
   - Built via `UnityEditor.BuildPipeline.BuildPlayer` (`StandaloneWindows64`, `BuildOptions.Development`).
   - **Verified Output:** `Result=Succeeded | Errors=0 | Warnings=3 | SizeMB=185.3 | TimeSec=214.7 | ExeExists=True`
   - Executable: [TomorrowsCrime.exe](file:///D:/cluedo/Builds/Win64_Dev/TomorrowsCrime.exe)
5. **Skeletal 3D Character Import Status (Honest Limitation):**
   - Not fabricated or purchased: Tripo 3D balance remains `0` and Figma AI credits hit cap. Existing procedural stylized-realistic NPCs remain clean, cohesive, animated, and passing all tests. Importing custom rigged FBX/GLB characters remains open whenever external free assets or credits become available.
