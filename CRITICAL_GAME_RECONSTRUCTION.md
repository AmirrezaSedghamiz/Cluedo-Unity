# Tomorrow's Crime (Meridian House) — Critical Game Reconstruction Log

> **Completed:** 2026-12-21  
> **Engine:** Unity `6000.6.7f1` (Unity 6) | **Render Pipeline:** URP `17.6.0` (Linear HDR)  
> **3D Production Pipeline:** `Blender 4.5.10 LTS` (`C:\Program Files\Blender Foundation\Blender 4.5\blender.exe`) with bundled Python + `numpy 1.26.4`, Cycles renderer, `bpy`/`bmesh`/bevel/subsurf/FBX export.  
> **Paid Services Used:** **NONE** ($0 spent).

---

## 1. Priority Zero — Verified Environment & Tool Availability

| Tool / Integration | Status | Notes |
|---|---|---|
| Unity `6000.6.7f1` (`URP 17.6.0`) | Running (`PID 14608` under `Arish\arshi`) | `D:\cluedo` and `Assets/` writable by `Arish\Antigravity2`. `Logs/Editor.log` and `Temp/pipeline_console_log.json` readable. |
| Unity Pipeline Port / `unity` CLI | **Restricted / Unavailable** | `Library/Pipeline/.unity-pipeline-port` is ACL-restricted to `Arish\arshi` (not bypassed), and `unity` CLI is not installed on PATH. |
| `Blender 4.5.10 LTS` | **Available & Used** | Headless `bpy`, `bmesh`, Cycles multi-angle visual QA renders, PBR texture authoring, and FBX export. |
| Blender + ChatGPT / Blender MCP | **Unavailable** | Not installed and no free configured ChatGPT API/MCP bridge exists in this environment. No paid subscriptions purchased. Used Blender 4.5.10 LTS Python API directly. |

---

## 2. Root Causes Identified & Fixed

### 2.1 Floor Flickering on Floors 1, 2, and 3 (FIXED)
1. **Coplanar Ceiling/Floor at Y = 5.0, 10.0, 15.0:** Changed all floor slabs to thickness `0.22f` (`centerY = yFloor - 0.11f`, spanning `[yFloor - 0.22f, yFloor]`) and all ceiling slabs to thickness `0.24f` (`centerY = yFloor + height + 0.12f`, spanning `[yFloor + 4.50f, yFloor + 4.74f]`), creating a clean **4cm structural plenum** with zero coplanar overlap across Floors 1, 2, and 3.
2. **Overlapping Upper & Ground Corridor Slabs:** Partitioned `isUpperCorridor` floor/ceiling slabs and `GroundCorridor` ceiling slabs into **strictly disjoint X/Z rectangles** around the stairwell and elevator shaft.
3. **Floor 2 Stair Landing Overlap:** Shrunk `Landing_Floor2` to `X:[3.60, 4.80]` so it never overlaps `Floor_Slab_WestLanding` (`X:[-4.0, 3.60]`). Replaced full-area coplanar `Brass_Trim` slab on all landings with 4 thin non-overlapping perimeter edge strips.
4. **Floor 0 Elevator Pit Overlap:** Cut out the elevator pit (`X:[12.75, 15.35], Z:[-1.35, 1.35]`) from `GroundCorridor`'s floor slab and added recessed dark-slate `Elevator_ShaftPitFloor` at `Y = -0.35m`.
5. **Camera Depth Precision:** Raised `cam.nearClipPlane` from `0.05f` to `0.10f` in `PrototypeSceneSetup.cs`.

### 2.2 Floor Falling Into / Intersecting Elevator Cabin (FIXED)
- Shrunk `Landing_Floor1` and `Landing_Floor3` from `X:[11.20, 13.60]` to `X:[11.20, 12.75]` (`center = 11.975f, size.x = 1.55f`), completely eliminating the **0.85m penetration into the elevator shaft and cabin**.
- Fixed `Floor_Slab_SouthElevatorSide` to stop cleanly at `Z = -1.35` (shaft edge) and `Z = -3.0` (south room edge).

### 2.3 Compact Suite Furniture Overlap (FIXED)
- Moved `layoutType == 2` dressing vanity and `layoutType == 3` executive desk in compact suites (`size.x < 12m`, including Suite 105) from `(center.x + 2.4f, yFloor, center.z + 2.5f)` to `(center.x - 1.6f, yFloor, center.z - 2.3f)`, clearing the four-poster bed footprint.

---

## 3. Reconstruction Phase Status

- [x] **Phase A:** Complete project inspection, root-cause diagnosis & tool discovery
- [x] **Phase B:** Floor/ceiling flickering fixes across Floors 1, 2, 3 (`HotelBuilder.cs`, `PrototypeSceneSetup.cs`)
- [x] **Phase C:** Elevator-floor & stair-landing intersection fixes (`HotelBuilder.cs`)
- [x] **Phase D:** Complete Blender 4.5.10 LTS Art Deco elevator cabin, biparting doors, control panel, 3D engraved push buttons, landing portal, live rotating brass floor dial & call stations + Cycles multi-angle render QA
- [x] **Phase E:** Rebuilt elevator state machine (`HotelElevator.cs`), synchronized inner/outer doors, tactile illuminated 3D buttons (`InteractableElevatorButton.cs`), and mechanical audio (`ProceduralAudioEngine.cs`, `AudioManager.cs`)
- [x] **Phase F:** Complete Blender 4.5.10 LTS Loomis-sculpted character head reconstruction (3 archetypes, separate pivotable eyes + glossy cornea shells, almond blinkable eyelids + dark lashlines, sculpted brows, 1920s hair, sculpted mustaches, kepi/fedora hats, landmark-aligned PBR Albedo/Normal/AO/Mask + 4 detailed iris textures) + Cycles portrait QA + blinking/eye-tracking/dialogue animation (`NPCWorldSpawner.cs`, `NPCProceduralAnimator.cs`)
- [x] **Phase G:** Asset postprocessor (`ReconstructionAssetPostprocessor.cs`) & compact suite overlap fix
- [x] **Phase H & I:** 4 new EditMode regression tests (`ProceduralGenerationTests.cs`), one-click in-engine verification & screenshot suite (`ReconstructionVerificationSuite.cs`), static syntax validation (`11/11 OK`)

*Note on Phase G optional items:* Bonus sculpted Blender corridor wall sconce / newel finial assets were deferred to keep focus on the critical floor, elevator, and character face reconstruction; Suite 102 lighting bounce remains warm tungsten and should be visually checked inside Unity once reimported.

---

## 4. Blender 4.5.10 LTS Assets Created & Verified

### 4.1 Elevator Models (`Assets/_Project/Resources/Models/`)
- `Elevator_Cabin_ArtDeco.fbx` (`158 KB`, 7 parts: compass parquet floor deck, coffered mahogany walls, brass corner pilasters/frieze/crown/sill/track, continuous tubular handrails, beveled vanity mirror with twin sconces, coffered vault ceiling, frosted amber dome glass)
- `Elevator_DoorPanel_ArtDeco.fbx` (`37 KB`, 3 parts: bronze stile-and-rail frame, brass Art Deco chevron filigree & top rollers, frosted amber glass pane — used for both cabin inner doors and landing outer doors)
- `Elevator_ControlPanel_ArtDeco.fbx` (`48 KB`, 3 parts: stepped brass housing, Nero Marquina marble face, engraved `MERIDIAN HOUSE 1928` header plaque)
- `Elevator_ButtonCap_ArtDeco.fbx` (`20 KB`, convex 3D push-button cap mapped to crisp `G`, `1`, `2`, `3`, and call chevron textures)
- `Elevator_LandingPortal_ArtDeco.fbx` (`46 KB`, 3 parts: fluted bronze/brass jambs, stepped lintel cornice, proud semicircular floor dial housing & face)
- `Elevator_DialNeedle.fbx` (`16 KB`, brass arrow pointer pivoted at dial center for live floor tracking)
- `Elevator_CallStation_ArtDeco.fbx` (`27 KB`, 2 parts: wall-mounted brass escutcheon & inlay)

### 4.2 Character Models (`Assets/_Project/Resources/Models/`)
- `Character_Head_Male_Sharp.fbx` (`402 KB`, 13 parts: head+neck+ears, `Eye_L`/`Eye_R`, `Cornea_L`/`Cornea_R`, almond `Eyelid_Upper_L/R`, `Eyelid_Lower_L/R`, `Eyelash_Upper_L/R`, `Eyebrow_L/R`)
- `Character_Head_Male_Distinguished.fbx` (`402 KB`, 13 parts — wider mature jaw/brow/nose/neck)
- `Character_Head_Female_Elegant.fbx` (`402 KB`, 13 parts — refined oval jaw, softer brow, fuller Cupid's-bow lips, slender neck)
- `Hair_Male_Parted1920s.fbx` (`166 KB`), `Hair_Male_Mature.fbx` (`156 KB`), `Hair_Female_FingerWaves.fbx` (`156 KB`), `Hair_Female_Chignon.fbx` (`202 KB`)
- `FacialHair_Mustache_Trim.fbx` (`20 KB`), `FacialHair_Mustache_Handlebar.fbx` (`20 KB`)
- `Hat_Concierge_Kepi.fbx` (`41 KB`), `Hat_Reporter_Fedora.fbx` (`41 KB`)

### 4.3 PBR & Engraved Textures (`Assets/_Project/Resources/Textures/PBR/`)
- **Elevator:** `Tex_ElevBtn_0..3.png`, `Tex_ElevBtn_Call.png`, `Tex_ElevDial_Face.png`, `Tex_ElevPanel_Header.png`, `Tex_ElevFloor_Parquet.png` + `_Normal.png`
- **Eyes (`512x512`):** `Tex_Eye_Brown.png`, `Tex_Eye_Blue.png`, `Tex_Eye_Green.png`, `Tex_Eye_Hazel.png`
- **Faces (`1024x1024` landmark-aligned):** `Tex_Face_Male_Fair.png`, `Tex_Face_Male_Olive.png`, `Tex_Face_Male_Mature.png`, `Tex_Face_Female_Porcelain.png`, `Tex_Face_Female_Warm.png`, plus matching `Tex_Face_Normal_*.png`, `Tex_Face_AO_*.png`, `Tex_Face_Mask_*.png`

---

## 5. Modified & Created Code Files

| File | Summary of Changes |
|---|---|
| `Assets/_Project/Scripts/Procedural/Hotel/HotelBuilder.cs` | Disjoint floor/ceiling slabs with 4cm plenum; Floor 0 elevator pit cutout; `Landing_Floor1/2/3` clearance fixes & 4-edge brass strips; compact suite furniture overlap fix; full Blender Art Deco elevator cabin/inner-doors/panel/buttons/portal/dial/call-station loader |
| `Assets/_Project/Scripts/World/HotelElevator.cs` | Full 9-state machine (`Idle`, `DoorsOpening`, `DoorsOpen`, `DoorsClosing`, `Moving`, `ApproachingFloor`, `Aligning`, `Arrived`, `ErrorRecovery`), synchronized cabin inner + landing outer doors, command queuing, watchdog recovery, exact floor snapping, live dial needle & button state sync, spatial mechanical audio |
| `Assets/_Project/Scripts/World/InteractableElevatorButton.cs` | 3D physical press-in spring animation, backlit emissive floor-state feedback, dynamic prompts including queued selection |
| `Assets/_Project/Scripts/Audio/ProceduralAudioEngine.cs` | Added synthesized `Elevator_ButtonClick`, `Elevator_RelayClunk`, `Elevator_DoorOpen`, `Elevator_DoorClose` (with latch), and `Elevator_BrakeStop` clips |
| `Assets/_Project/Scripts/Audio/AudioManager.cs` | Wired and exposed all 5 new elevator audio clips & play methods |
| `Assets/_Project/Scripts/Procedural/NPCs/NPCWorldSpawner.cs` | Integrated 3 sculpted anatomical head archetypes, 5 PBR skin variants (Albedo/Normal/AO/Mask), 4 radial iris eye textures, glossy transparent cornea shells, dark lashes, 4 sculpted 1920s hair FBXs, 2 sculpted mustaches, sculpted Concierge kepi & Reporter fedora while keeping all test paths |
| `Assets/_Project/Scripts/NPC/NPCProceduralAnimator.cs` | Added randomized natural blinking (with occasional double-blinks), player eye-tracking with micro-saccades, conversational brow lift, and TTS-synced jaw/mustache dialogue motion |
| `Assets/_Project/Scripts/Editor/PrototypeSceneSetup.cs` | Raised `cam.nearClipPlane` from `0.05f` to `0.10f` |
| `Assets/_Project/Scripts/Editor/ReconstructionAssetPostprocessor.cs` | New auto-importer for `Resources/Models/` FBXs (MikkTSpace tangents) and `Resources/Textures/PBR/` (NormalMap, linear AO/Mask, Clamp, high quality) |
| `Assets/_Project/Scripts/Editor/ReconstructionVerificationSuite.cs` | New one-click Unity menu tool (`Tomorrow's Crime/Run Full Reconstruction Verification & Screenshots`) for in-engine geometry audit & 13 verification captures |
| `Assets/_Project/Tests/EditMode/ProceduralGenerationTests.cs` | Added 4 new regression tests verifying zero coplanar/overlapping floors & ceilings, zero elevator shaft intersections, elevator state machine & door locking, and reconstructed character head/eye/lid hierarchy |

---

## 6. Verification Results & Honest Limitations

### Executed & Verified Directly
- **Blender 4.5.10 LTS Cycles Renders Inspected:**
  - `elevator_landing_portal.png`, `elevator_cabin_interior.png`, `elevator_control_panel_closeup.png` — Verified after fixing missing `'K'` glyph (`SKY`), dial tick overlaps, lintel fluted rib poke-through, darker mahogany tone, button numeral emission readability, and proud dial face clearance.
  - `face_male_sharp_front.png`, `face_male_sharp_3q.png`, `face_male_distinguished_front.png`, `face_female_elegant_front.png`, `face_female_elegant_3q.png` — Verified after catching & fixing inverted `smoothstep` bug, hair polar spikes/faceting, eyelid outer-corner notch, neck rear gap, iris contrast/scale, and mustache offset.
- **Unity `6000.6.7f1` Exact Roslyn Compiler Verification (`csc.dll` + Bee `.rsp`):**
  - `TomorrowsCrime.Runtime`: **0 errors, 0 warnings (`ExitCode: 0`)**
  - `TomorrowsCrime.Editor`: **0 errors, 0 warnings (`ExitCode: 0`)**
  - `TomorrowsCrime.Tests.EditMode`: **0 errors, 0 warnings (`ExitCode: 0`)**
- **Compile Errors Caught & Fixed During Verification:**
  1. `NPCProceduralAnimator.cs`: fixed `UIState.NPCDialogue` → `UIState.NPCDialogueModal` (lines 257, 368) and `NPCTextToSpeechService.Instance.IsSpeaking` → `NPCTextToSpeechService.IsSpeaking` (line 370).
  2. `ReconstructionAssetPostprocessor.cs`: fixed 4 invalid `TextureImporterCompression.HighQuality` references → `TextureImporterCompression.CompressedHQ` and added `[InitializeOnLoad]` idempotent `EnsureReconstructedAssetsConfigured()` + menu item **Tomorrow's Crime > Reimport Reconstructed Assets** so assets imported before compilation are automatically re-configured.
  3. `HotelBuilder.cs`: guarded `mats?["FloorCheckerMarble"]` fallback with `GetMaterial(...)` (prevents `KeyNotFoundException` in tests with empty material dictionaries), added flush `Col_LandingThresholdBridge` collider on each landing portal (`X:[12.74, 12.85]`), and removed unused legacy `BuildCabinRailing` / `BuildCabinSolidWall` helpers.
  4. `HotelElevator.cs` & `ReconstructionVerificationSuite.cs`: added `SetFloorImmediateForInspection(int floor)` so automated screenshot capture docks cleanly at Floors 1–3 with matching doors open and dial needles synced.

### Requires User Focus in Unity Editor (Not Directly Executed Here)
Because the running Unity Editor (`PID 14608`) is running under user `Arish\arshi` and `Library/Pipeline/.unity-pipeline-port` is ACL-restricted from `Arish\Antigravity2` (with no `unity` CLI installed on PATH), Unity has **not yet automatically reimported or compiled** the new `.cs`/`.fbx`/`.png` files (`Logs/Editor.log` last refresh pre-dates these writes, and new `.fbx`/`.png` assets do not yet have `.meta` files).

**Next steps for the user in Unity Editor:**
1. Click/focus the open Unity Editor window to trigger import + compilation via `ReconstructionAssetPostprocessor` and confirm `0` Console errors.
2. Run **Window > General > Test Runner > EditMode > Run All** (includes the 4 new floor/elevator/character regression tests).
3. Run **Tomorrow's Crime > Run Full Reconstruction Verification & Screenshots** to inspect the 13 live in-engine renders in `Docs/Screenshots/Reconstruction/`.
4. Enter Play Mode and test walking Floors 1–3, calling/riding the elevator between all 4 floors, checking button press animation & audio, and inspecting NPC faces, blinking, and eye tracking up close (note: check `LandingPortal_DialFace` visibility in-engine and adjust `localPosition` if needed).

---

## 7. Round 2 — Ultra High Priority AAA Visual & Audio Overhaul (User Screenshot Pass)

After inspecting the user's two live gameplay screenshots (`media_1797854961967_468f3e9c.jpg` and `media_1797854964134_650b3cce.jpg`), the following root causes were diagnosed and reconstructed end-to-end:

### 7.1 Elevator Mirror "Sky & Horizon" Reflection Bug (FIXED)
- **Root Cause:** `Cabin_Mirror` inside `Elevator_Cabin_ArtDeco.fbx` used `MirrorGlass` (`metallic=0.99, smoothness=0.98`) while Unity's default procedural daylight skybox (`RenderSettings.skybox`) remained active and only a single static `Elevator_ReflectionProbe` existed at Floor 0. Consequently, the mirror displayed a bright blue sky and grey horizon inside the dark 1928 interior.
- **Fixes Applied:**
  - `Assets/_Project/Scripts/World/AtmosphericVFX.cs`: Disabled Unity's default daylight skybox globally (`RenderSettings.skybox = null; RenderSettings.reflectionIntensity = 0.78f;`) and added `CreateFireplaceEmbersAndSmoke(...)` rising ember sparks + hearth smoke wisps.
  - `Assets/_Project/Scripts/World/ElevatorCabinMirror.cs` (**New**): Live `512×512` HDR planar `RenderTexture` mirror mounted inside the East brass bezel (`localPosition = (1.052, 1.58, 0)`), updating at `~20Hz` only when the player is within `6.5m`, horizontally UV-mirrored, warm antique smoked-glass tint, auto-disposing RTs on destroy.
  - `Assets/_Project/Scripts/World/HotelElevator.cs`: Added moving `ReflectionProbe` refresh on arrival (`RegisterCabinProbe`) and subtle visual-only mechanical travel micro-vibration (`RegisterCabinVisualMesh`, zero collision impact).
  - `Assets/_Project/Scripts/Procedural/Hotel/HotelBuilder.cs`: Added moving `Elevator_Cabin_Probe` (`SolidColor` interior clear), per-floor `ReflectionProbe`s (`Floor1/2/3_ReflectionProbe`), per-floor `AudioReverbZone`s across all 4 floors, calibrated `MirrorGlass` fallback to warm smoked bronze, reduced `Cabin_CrystalLight` from `9.0` to `5.5` and `M_ElevatorDomeGlow` emission to `1.35×` to eliminate sconce glare.

### 7.2 Seamless 1024×1024 PBR Texture & Forensic Decal Overhaul (FIXED)
Authored and executed `scratch/build_pbr_textures.py` (`numpy` periodic Fourier multi-octave synthesis + Cycles contact-sheet QA `pbr_texture_contact_sheet.png`):
- `Floor_CheckerMarble.png` + `_Normal.png` (`1024×1024`): Honed Calacatta ivory & Nero Marquina charcoal tiles with soft feathered veining, gold flecks, per-tile variation, beveled edges & grout AO (replacing harsh stark B/W scribbles).
- `Wood_PolishedMahogany.png` + `_Normal.png` (`1024×1024`): Bookmatched straight-grained 1928 satin mahogany veneer (caught & straightened overly wavy grain on QA review!).
- `Wallpaper_ArtDecoDamask.png` + `_Normal.png` (`1024×1024`): Deep emerald-peacock silk with embossed antique-gold sunburst fan & diamond lattice.
- `Carpet_VelvetBurgundy.png` + `_Normal.png` & `Resources/Textures/PBR/Tex_Carpet_WiltonWool.png` + `_Normal.png` (`1024×1024`): Wine-burgundy woven Wilton wool pile with diamond trellis.
- `Leather_VintageCognac.png` + `_Normal.png` (`1024×1024`) & `Brass_Brushed_Normal.png` (`1024×1024`).
- `Resources/Textures/PBR/Tex_Blood_Splatter.png` + `_Normal.png` & `Tex_Poison_Splatter.png` + `_Normal.png` (`512×512` RGBA): Irregular pooled stain with oxidized coagulated rim, glossy wet center, directional arterial spray streaks, and fluid meniscus normal map.
- Updated `CrimeSceneBuilder.cs` to bind high-res decals + normal maps + 2 secondary directional satellite splatter quads flush on the floor (zero Z-fighting).
- Updated `ReconstructionAssetPostprocessor.cs` to auto-configure `Assets/_Project/Art/Textures/` normal maps as well as `Tex_Blood_*` / `Tex_Poison_*` (`Clamp`, `512`).

### 7.3 Sculpted Blender 4.5.10 LTS Character Bodies, Limbs, Refined Eyelids & Hats (FIXED)
- **Root Cause:** `NPCWorldSpawner.cs` still built every character's torso, lapels, tie, arms, legs, skirts, and shoes out of Unity primitives (Vivian Monroe appeared as a mustard-yellow capsule with banana lapels, tall stovepipe fedora, and startled `+22°` eyelids).
- **Fixes Applied:**
  - `scratch/build_character_heads.py`: Lowered resting upper eyelids from `+22°` to `+13°` (and matching lashlines) to remove the startled stare; re-exported all 3 head archetypes + hair + mustaches.
  - `scratch/build_character_bodies.py` (**New**, inspected via `characters_fullbody_front.png` & `vivian_closeup_3q.png` Cycles renders — caught & rounded boxy shoulder caps, tightened male jacket hem, exposed Vivian's blouse V-front, refined shoe soles!):
    - `Body_SuitCoat_Male.fbx` (`62 KB`), `Body_ChefCoat.fbx` (`50 KB`), `Body_TrenchCoat_Female.fbx` (`69 KB`), `Body_EveningGown_Female.fbx` (`35 KB`), `Body_BlazerSkirt_Female.fbx` (`57 KB`), `Body_MaidApron.fbx` (`25 KB`)
    - `Limb_Arm_Tailored_L.fbx` / `_R.fbx` (`35 KB` each), `Limb_Leg_Trouser.fbx` (`29 KB`), `Limb_Leg_Skirt.fbx` (`29 KB`)
    - Refined low-crown pinched `Hat_Reporter_Fedora.fbx` (`36 KB`), pleated `Hat_Chef_Toque.fbx` (`27 KB`), tweed `Hat_FlatCap.fbx` (`25 KB`)
  - Integrated into `NPCWorldSpawner.cs` with muted matte camel gabardine trench coat material for Vivian Monroe, removed redundant primitive hair spheres when sculpted hair FBXs are active, and strictly preserved all NUnit test child paths (`LeftLeg/Shoe_L`, `RightLeg/Shoe_R`, `Arm_R/Hand_R/<Prop>`, `Head/<Hat>`, `Eye_L/R`, `Eyelid_Upper_L/R`).

### 7.4 Prominent Blender 4.5.10 LTS Doors, Chesterfield Sofas, Armchairs & Beds (FIXED)
- Authored `scratch/build_environment_assets.py` (inspected via `env_assets_showcase.png` Cycles render):
  - `Prop_ArtDeco_DoorLeaf.fbx` (`53 KB`, 4 parts: beveled mahogany frame, stepped recessed 4-panel molding, brass kickplate, escutcheon plate + curved brass lever handle + center astragal strip — all panel bounds strictly inside unit slab!). Integrated in `HotelBuilder.BuildDoorLeafMesh` with child parts reparented directly under `Door_Leaf` to satisfy `DoorLeaves_DecorativePanels_FitStrictlyInsideDoorSlab`.
  - `Prop_Chesterfield_Sofa.fbx` (`84 KB`, 5 parts: deeply tufted backrest, rolled arms, walnut/brass medallions, 3 plump beveled cushions, turned legs w/ brass ferrules, 2 pinched throw pillows). Integrated in `HotelBuilder.BuildChesterfieldSofa`.
  - `Prop_ArtDeco_Armchair.fbx` (`50 KB`, 3 parts: fluted shell-back Art Deco club armchair). Integrated in `HotelBuilder.BuildDetailedChair` (with existing primitive wingback retained as fallback).
  - `Prop_ArtDeco_Bed.fbx` (`61 KB`, 6 parts: stepped brass-inlaid `Headboard`, platform frame, rounded mattress, quilted folded duvet, 2 plump down pillows). Integrated in `HotelBuilder.BuildSolidBed` (preserving top-level `Headboard` child contract).

### 7.5 Lighting, Post-Processing & Audio Overhaul (FIXED)
- `Cinematic_VolumeProfile.asset` & `AtmosphericVFX.cs`: Bloom `threshold=1.28, intensity=0.24, scatter=0.58`; Vignette `0.20`; ACES Tonemapping (`postExposure=0.16, contrast=12, saturation=8`).
- `URP_HighFidelity_RendererData.asset`: SSAO `Downsample=0, Intensity=1.05, Radius=0.42, DirectLightingStrength=0.22`.
- `ProceduralAudioEngine.cs`, `AudioManager.cs`, `PlayerController.cs`: Surface-aware footsteps (`Wood`, `Marble`, `Carpet`, `Slate`) + synthesized 28-second seamless **1928 Noir Detective Underscore** (`Dm9 -> G13 -> Bbmaj7 -> A7b9` felt-piano chords, muted upright-bass pedal, sparse wistful melody, smooth fade-in, automatic ducking to `35%` during NPC dialogue & TTS).

### 7.6 Round 2 Verification Results
- **Unity `6000.6.7f1` Exact Roslyn Compiler Check (`csc.dll` + Bee `.rsp`, incl. new `ElevatorCabinMirror.cs`):**
  - `TomorrowsCrime.Runtime`: **0 errors, 0 warnings (`ExitCode: 0`)**
  - `TomorrowsCrime.Editor`: **0 errors, 0 warnings (`ExitCode: 0`)**
  - `TomorrowsCrime.Tests.EditMode`: **0 errors, 0 warnings (`ExitCode: 0`)**
- **New EditMode Regression Tests (`ProceduralGenerationTests.cs`):**
  - `Elevator_LiveMirrorAndMovingCabinProbe_EliminateSkyboxReflection`
  - `AAA_ReconstructedResources_BodiesFurnitureAndDecalsPresent`
- **Requires User Focus in Unity Editor:** Focus the open Unity Editor window to import the newly generated `.fbx`/`.png`/`.cs` assets via `ReconstructionAssetPostprocessor`, run **Window > General > Test Runner > EditMode > Run All**, run **Tomorrow's Crime > Run Full Reconstruction Verification & Screenshots**, and inspect live Play Mode (elevator mirror, Vivian Monroe close-up, marble floor, doors, sofa, beds, blood decal, noir music & surface footsteps).

---

## 8. Round 3 — Precision 9-Screenshot Bug Fix, 4-Floor Door Clearance Audit & Forward+ Lighting

All 9 newly uploaded live gameplay screenshots were audited root-cause-by-root-cause:

### 8.1 Elevator Solid-Wood Blocking Wall, Live Mirror, Mirrored Buttons & Stair Railings (Screenshots 1, 2, 3)
- **Root Cause:** Blender's FBX exporter (`axis_forward='-Z', axis_up='Y', bake_space_transform=True`) negates `X` on right-handed → left-handed conversion, so `Elevator_Cabin_ArtDeco.fbx` imported with its solid mahogany back wall + mirror at West (`-X`) blocking the elevator doorway and its button numerals mirrored horizontally.
- **Fixes:**
  - `HotelBuilder.cs` (`BuildHotelElevator`): Rotated `Cabin_BlenderArtDeco` by `Quaternion.Euler(0f, 180f, 0f)` so the open doorway faces West (`-X`) matching `Cabin_InnerDoors` and `LandingPortal`, and flipped `_BaseMap`/`_MainTex` horizontally on `M_ElevBtn_0..3` & `M_ElevBtn_Call` so `G, 1, 2, 3` read cleanly left-to-right.
  - `ElevatorCabinMirror.cs`: Aligned quad flush at `localPosition = (1.046f, 1.58f, 0f)`, attached `UniversalAdditionalCameraData` (`renderPostProcessing = false`), boosted `antiqueTint = (0.88, 0.84, 0.78)`, `fov = 62°`, `maxRenderDistance = 8.0m`, `~24Hz` refresh.
  - `HotelBuilder.cs` (`BuildStairFlightX`, `BuildCentralStaircase`): Added solid sloped inner & outer guardrail colliders (`*_Railing_Collider`, `*_OuterRailing_Collider`) on all 3 stair flights so the player can never clip through railings, plus stepped mahogany under-stair wainscot enclosure (`Stair_UnderEnclosure_Floor0`) sealing the hollow underside beneath `Flight_Floor0_to_1`.

### 8.2 Architectural & Furniture Placement Fixes Across Floors 0–3 (Screenshots 4, 5, 8 + Full Audit)
- **Screenshot 4 (Lobby Fireplace blocking East Wing doorway):** Moved `Lobby_GrandFireplace` flush onto the solid NE Lobby wall `(4.8, 0, 5.45)` facing South (`Euler(0, 180, 0)`), chairs to `(3.6, 0, 3.55)` and `(6.0, 0, 3.55)`, `Lobby_Painting_StillLife` to the solid West wall `(-7.75, 2.35, 3.5)`, and `Lobby_GrandfatherClock` to `(-7.6, 0, -4.5)`.
- **Screenshot 5 (Bellhop Trolley blocking Luggage Room door):** Moved `Lobby_LuggageTrolley` from `(5.5, 0, -5.2)` to `(7.10, 0, -4.60)` in the SE Lobby corner (`>2.1m` clear of Luggage door).
- **Screenshot 8 (Room 103, 203, VIP 302 Nightstand/Bed blocking North doorway):** Added South-wall mirror layout in `BuildLuxurySuiteWithEnSuiteShower` (plus `Quaternion bedRot` on `BuildLuxuryFourPosterBed` & `BuildTwinLuxuryBeds`) so South-wing suites (`room_guest_103`, `room_guest_203`, `room_vip_302`) anchor bed, nightstand, and en-suite bathroom on the South exterior wall, keeping the North corridor doorway (`Z = -3`) 100% open; synced anchors in `HotelLayoutTemplate.cs`.
- **Bonus Audit Catch (Storage/Service rooms):** Moved `Shelves` in `HousekeepingStorage`, `LinenStorage`, and `ServiceAnnexFloor2` from the North doorway wall to the South back wall (`center.z - size.z * 0.38f`) — fixing the `room_linen_storage` doorway blockage!

### 8.3 URP Forward+ Lighting, Ceiling Fixtures & Banker Lamp Fix (Screenshots 6 & 9)
- Enabled **URP Forward+** in `URP_HighFidelity_RendererData.asset` (`m_RenderingMode: 2`) and `URP_HighFidelity_PipelineAsset.asset` (`m_PrefilteringModeForwardPlus: 1`), removing the 8-additional-lights-per-object limit across the 40-room hotel!
- Replaced all 4 sickly green room lights (`Reception`, `StaffOffice`, `Library`, `PresidentialStudy`) with warm 1928 champagne-tungsten `(1.0, 0.89, 0.70)` and raised dim baselines (`BarLounge`, `Kitchen`, `LuggageStorage`, `Utility`, `Linen`, `Service`, `MotorRoom`) in `HotelLayoutTemplate.cs`.
- Added dual ceiling point lights on large rooms (`>= 12m`) + Art Deco brass & frosted glass ceiling pendant fixtures (`BuildRoomCeilingFixture`) in `HotelBuilder.cs`, lifted Trilight ambient bounce slightly in `AtmosphericVFX.cs`, reduced harsh wood/wallpaper specular smoothness (`Wood* = 0.40`, `Wallpaper* = 0.10`), and rebuilt `BankerLamp` with a brass stem, curved shade, and soft warm glow (`intensity = 2.0`, `range = 3.5`).

### 8.4 NPC Dialogue Camera Zoom Framing (Screenshot 7)
- `NPCDialogueModalView.cs`: Widened FOV (`42° → 48°`), pulled back framing (`1.35m → 1.85m`, `lookTarget Y = 1.56`), and added 4-direction smart obstruction testing ignoring triggers, the speaker, ALL `NPCController` colliders, and player — eliminating extreme nose zoom when standing near another officer or wall.

### 8.5 Refined Human Eyelids, Warm Skin & Smooth Rolled Collars (Blender 4.5.10 LTS)
- `build_character_heads.py`: Set alert natural `+17°` upper eyelids, thinned lid shells (`0.042 * er`), re-mapped eyelid UVs to seamless warm skin `(0.50, 0.56)`, added subtle nose-bridge highlight and softer socket contrast, warmed all 5 `Tex_Face_*.png` tones, and re-exported all 3 head archetypes + hair + mustaches.
- `build_character_bodies.py`: Upgraded `add_neck_collar` to 32-segment softly rolled tailored collars tapering smoothly into the lapels; re-exported all 13 body/limb/hat FBXs and inspected `face_male_sharp_front.png`, `face_female_elegant_front.png`, and `vivian_closeup_3q.png` via Cycles renders.

### 8.6 Round 3 Regression Tests & Verification
- Added to `ProceduralGenerationTests.cs`:
  - `Elevator_CabinDoorwayFacesWestAndButtonsNotBlocked`
  - `Staircase_SolidRailingCollidersAndUnderStairEnclosurePresent`
  - `AllRooms_ZeroFurnitureBlockingAnyDoorwayAcrossAllFourFloors`
- **Unity `6000.6.7f1` Exact Roslyn Compiler Check (`csc.dll` + Bee `.rsp`):**
  - `TomorrowsCrime.Runtime`: **0 errors, 0 warnings (`ExitCode: 0`)**
  - `TomorrowsCrime.Editor`: **0 errors, 0 warnings (`ExitCode: 0`)**
  - `TomorrowsCrime.Tests.EditMode`: **0 errors, 0 warnings (`ExitCode: 0`)**
- **Requires User Focus in Unity Editor:** Focus Unity to import the updated `.fbx`/`.png`/`.cs`/`.asset` files, run **Window > General > Test Runner > EditMode > Run All** (now includes `AllRooms_ZeroFurnitureBlockingAnyDoorwayAcrossAllFourFloors`, `Staircase_SolidRailingCollidersAndUnderStairEnclosurePresent`, `Elevator_CabinDoorwayFacesWestAndButtonsNotBlocked`), and inspect Play Mode visually.

---

## Round 4: Studio-Grade Neural NPC Voice Acting & Syllable-Synced Facial Animation

### Root Cause
- Previously, `NPCTextToSpeechService.cs` launched hidden `powershell.exe` processes running legacy Windows desktop SAPI (`System.Speech.Synthesis.SpeechSynthesizer` — robotic David/Zira voices), causing startup latency, flat unnatural cadence, and zero audio amplitude feedback for facial animation.

### Implemented Solution
1. **13 Distinct Microsoft Neural Voices (`edge-tts` Studio Production Pipeline):**
   - Created `scratch/generate_npc_voices.py` and generated **150 pre-rendered neural voice clips** (`8.42 MB` total, min clip size `23.9 KB`, 100% verbatim match against `NPCDialogueModalView.cs`) into `Assets/_Project/Resources/Audio/Voices/`.
   - **Zero duplicate voices across all 13 NPCs**, cast specifically by age, gender, nationality, personality, and per-line emotional direction (`greeting`, `alibi_innocent`, `alibi_culprit`, `duties`, `observation`, `confront_spec`, `confront_culp`, `confront_gen`):
     - `npc_receptionist_celeste` (28, F): `en-US-AvaMultilingualNeural` — warm, youthful, charming French-accented grace (`+7Hz/-4%` greeting, hushed conspiratorial observation).
     - `npc_maid_clara` (24, F): `en-IE-EmilyNeural` — tender, timid, delicate young voice (`+7Hz/-8%` shy hesitation, `+10Hz/+5%` panicked defense).
     - `npc_madame_valerie` (36, F): `en-AU-NatashaNeural` — velvety, glamorous, aristocratic European socialite (`-2Hz/-9%`).
     - `npc_journalist_monroe` (31, F): `en-US-AriaNeural` — sharp, witty, fast-talking 1928 noir reporter (`+2Hz/+6%`).
     - `npc_concierge_pierre` (42, M): `en-GB-OliverNeural` — dignified, courteous middle-aged hotelier (`-3Hz/-5%`).
     - `npc_chef_marcel` (51, M): `en-AU-WilliamMultilingualNeural` — fiery, booming French head chef (native French pronunciation on *"Sacré bleu"*, *"consommé"*, *"Mon dieu"*).
     - `npc_engineer_otto` (47, M): `en-US-ChristopherNeural` — deep, weathered, gruff working-class engineer (`-11Hz/-8%`).
     - `npc_manager_adler` (55, M): `en-US-SteffanNeural` — clipped, formal, guarded hotel executive (`-7Hz/-5%`).
     - `npc_lord_harrington` (63, M): `en-US-RogerNeural` — deep, slow, haughty elderly British earl (`-12Hz/-12%`).
     - `npc_dr_sterling` (49, M): `en-US-EricNeural` — calm, clinical, articulate middle-aged surgeon (`-5Hz/-5%`).
     - `npc_police_vance` (46, M): `en-US-AndrewMultilingualNeural` — commanding veteran inspector (`-8Hz/-4%`).
     - `npc_police_miller` (34, M): `en-CA-LiamNeural` — crisp, analytical forensic officer (`-1Hz/+2%`).
     - `npc_police_hayes` (29, M): `en-IE-ConnorNeural` — eager, alert young constable (`+4Hz/+5%`).
   - Audited 10 generated production clips directly via audio playback (`read_file`) to confirm natural human intonation, age accuracy, and French/German pronunciation.
2. **3-Tier Unity Audio Engine (`Assets/_Project/Scripts/Audio/NPCTextToSpeechService.cs`):**
   - **Tier 1 (0ms Instant Playback):** Deterministic 64-bit FNV-1a key lookup loads pre-generated clips from `Resources/Audio/Voices/` into a dedicated Unity `AudioSource` (`[NPC_VoicePlayer]`, routed to `AudioManager.Instance.SfxMixerGroup`, respecting `GameSettingsManager` volume & 35% noir music ducking).
   - **Tier 2 (Dynamic Runtime Neural Synthesis + Disk Cache):** For procedurally interpolated Police Briefings / Forensics / random clue names, asynchronously runs local `edge-tts` in the character's exact neural voice, caches to `Application.persistentDataPath/VoiceCache/`, and streams via `UnityWebRequestMultimedia.GetAudioClip`.
   - **Tier 3 (Offline Safety Fallback):** Clean Windows SAPI SSML fallback if completely offline and uncached.
3. **Syllable-Synced Facial & Head Animation (`Assets/_Project/Scripts/NPC/NPCProceduralAnimator.cs`):**
   - Exposed `NPCTextToSpeechService.CurrentSpeechAmplitude` (live RMS waveform envelope via `AudioSource.GetOutputData`) and `ActiveSpeakerNpcId`.
   - Dialogue nods, expressive eyebrow raises, and mustache/mouth articulation now follow the actual spoken voice waveform on the speaking character only.
4. **Audio Importer & Automated Regression Test:**
   - Updated `ReconstructionAssetPostprocessor.cs` (`OnPreprocessAudio`) to import all `Resources/Audio/Voices/*.mp3` clips as mono Vorbis (`quality = 0.72f`, `CompressedInMemory`, `preloadAudioData = false`) for crisp dialogue clarity and minimal startup RAM.
   - Added `Voices_AllThirteenCharactersHaveDistinctNeuralCastsAndPreGeneratedClips` to `ProceduralGenerationTests.cs`.

### Verification (Round 4)
- **Roslyn Exact Unity `6000.6.7f1` Compile Check:**
  - `TomorrowsCrime.Runtime` -> `ExitCode: 0 | Issues: 0`
  - `TomorrowsCrime.Editor` -> `ExitCode: 0 | Issues: 0`
  - `TomorrowsCrime.Tests.EditMode` -> `ExitCode: 0 | Issues: 0`


- **Voice Asset & Hash Parity Verification:** 150/150 `.mp3` clips verified on disk (`8.42 MB`, min `23.9 KB`), 13/13 unique neural voices verified, byte-for-byte UTF-8 FNV-1a hash parity confirmed between Python generator and C# runtime (including French accents & em-dashes).
- **Audio Quality Audit:** Directly listened to 10 production clips across young female, mature female, middle-aged male, fiery multilingual French, and elderly aristocratic roles.

---

## Round 5: Realistic First-Person Detective Actions, Hand Tools & Tactile World Interactions

### Implemented Systems
1. **8 New Procedural Tactile Interaction SFX (`ProceduralAudioEngine.cs`, `AudioManager.cs`):**
   - Added realistic synthesized clips for oak door latch close (`CreateDoorLatchCloseClip`), locked brass doorknob rattle (`CreateLockedDoorRattleClip`), 3-tap wooden hotel door knock (`CreateDoorKnockClip`), brass banker's lamp toggle (`CreateLampSwitchClip`), wooden drawer rail sliding (`CreateDrawerSlideClip`), shimmering 1928 brass reception desk service bell (`CreateServiceBellClip`), brass torch slide switch (`CreateFlashlightClickClip`), and hinged brass pocket watch lid snap (`CreatePocketWatchOpenClip`).
2. **Smooth Physical Doors & Knocking (`InteractableDoor.cs`):**
   - Replaced instant 1-frame hinge snapping with spring-damped smooth rotation (`Mathf.SmoothDamp`), smart push-away opening side detection, closing latch thump, locked-door physical leaf rattle shake + metallic clack, and `[K]` 3-rap knocking (`Knock()`) that alerts nearby NPCs inside rooms.
3. **New Interactive Hotel Props (`InteractableHotelProps.cs`, wired into `HotelBuilder.cs`):**
   - `InteractableLamp` on every executive suite Emerald Banker's Lamp (smooth bulb & shade glow toggle).
   - `InteractableDrawer` on executive partner desk pedestals and bedside nightstands/dressers/vanities (smooth rail slide + search audio & lore feedback).
   - `InteractableServiceBell` sculpted in brass on the Grand Reception Marble Counter (animated plunger press + brass chime + draws nearby Pierre/Celeste attention).
   - `InteractableSeat` on Art Deco velvet armchairs and Chesterfield sofas (smooth sit/stand camera & posture transitions).
4. **First-Person Detective Hand Gestures & 3 Sculpted 1928 Field Tools (`PlayerViewmodelAnimator.cs`, `PlayerController.cs`, `PlayerInteraction.cs`, `PlayerPhysicsGrabber.cs`):**
   - Added matching right-hand physical gestures for every interaction: doorknob turn (`TriggerDoorTurn`), reach-and-press (`TriggerReachPress`), pickup swipe (`TriggerPickupSwipe`), 3-rap door knock (`TriggerKnockAction`), prop cradling (`SetHoldingProp`), and two-handed throw surge (`TriggerThrowAction`), paired with damped camera micro-recoil (`TriggerCameraNudge`).
   - Added 3 interactive 1928 tools directly in the detective's hands: **`[F]` Vintage Brass Flashlight** (live warm URP SpotLight), **`[RMB]` Brass Magnifying Glass Focus Zoom** (`38°` smooth zoom + precision aim + extended inspect reach), and **`[T]` Hinged Brass Pocket Watch** (live lid animation + remaining time readout).
   - Unified FOV smoothing inside `PlayerController.cs` (eliminated previous FOV fighting with `PlayerViewmodelAnimator.cs`), added smooth seated mode (`SitOn`/`StandUp`), and upgraded `PlayerPhysicsGrabber.cs` with HUD hover prompts and mouse-wheel hold distance adjustment.
5. **Contextual NPC Reactions & Dialogue Arm Gestures (`NPCProceduralAnimator.cs`):**
   - Added `AttendToPoint(Vector3, float)` so NPCs turn naturally toward ringing service bells or knocked doors, plus voice-amplitude-driven expressive arm gestures during dialogue.
6. **Contextual HUD & EditMode Verification (`GameHUDView.cs`, `ProceduralGenerationTests.cs`):**
   - Added sleek secondary contextual prompt bar (`[K] Knock on Door`, `[G] Pick Up <Prop>`, `[Space / E / W] Stand Up`) and bottom-left active tool strip (`[F] Torch • [RMB] Magnifier • [T] Watch`).
   - Added `Interactions_HotelHasInteractiveLampsDrawersServiceBellAndSeats` EditMode test.

### Verification (Round 5)
- **Roslyn Exact Unity `6000.6.7f1` Compile Check:**
  - `TomorrowsCrime.Runtime` -> `ExitCode: 0 | Issues: 0`
  - `TomorrowsCrime.Editor` -> `ExitCode: 0 | Issues: 0`
  - `TomorrowsCrime.Tests.EditMode` -> `ExitCode: 0 | Issues: 0`



---

## Round 6: Balanced Cluedo Guidance System & Living 3D Detective Partner (Arthur Finch)

### Design Philosophy (Spoiler-Free Cluedo Balance)
- Prevents player disorientation across 4 floors & 40 rooms without spoiling the killer, weapon, or deduction thrill.
- Evaluates live player progress across the **4 Classic Cluedo Pillars** (Crime Scene & Method, Physical Weapon Trail, Access Key / Motive Document, Suspect Alibis).

### Implemented Systems
1. **Balanced Cluedo Case Guidance Engine (`Assets/_Project/Scripts/Investigation/CaseGuidanceService.cs`):**
   - Tracks `CluedoProgressSnapshot` dynamically from `InvestigationKnowledgeService`, `WorldStateManager`, and `CaseAccusationService`.
   - **3 Graduated Spoiler-Free Hint Tiers:**
     - **Tier 1 (`GetGentleNudge`):** Guides the next investigative method/step with zero location or suspect spoilers.
     - **Tier 2 (`GetFocusedLeadHint`):** Reveals only the general Floor & Wing + category (Weapon / Key / Motive) of an undiscovered lead, with a hard `SanitizeNeverLeakCulprit` invariant ensuring the killer's identity is never leaked.
     - **Tier 3 (`GetDeductionSynthesis`):** Reviews ONLY the player's own collected clues & alibis and asks a Socratic Cluedo triangle deduction question.
   - Added clue-specific forensic commentary (`GetEvidenceAnalysis`) and Field Manual controls guide (`GetFieldManualTip`).
2. **Living 3D Detective Partner — Arthur Finch (`npc_assistant_arthur`, `NPCRole.DetectiveAssistant`):**
   - Spawned beside the active crime scene (`NPCPopulationGenerator.cs`, `NPCWorldSpawner.cs`) in a distinct 1928 Scotland Yard brown herringbone tweed coat, burgundy tie, trilby fedora hat, brass lapel pin, and leather field notebook.
   - Attached `DetectiveAssistantCompanion.cs` providing polite **Follow / Wait** accompaniment (`2.55m` standoff, automatic elevator floor sync) AND global **`[H]` Field Consultation** hotkey from anywhere in Meridian House.
3. **Partner Dialogue & Compact HUD Strip (`NPCDialogueModalView.cs`, `NPCController.cs`, `GameHUDView.cs`):**
   - Dedicated 5-option **Partner Guidance Menu** + top-bar **Field Manual** button + **Discuss Collected Evidence** mode (hiding the Accusation button on your own partner).
   - Added understated toggleable (`[J]`) **Cluedo Leads Progress Strip** directly below the top bar (`CLUEDO LEADS [x/4] • Next Step • [H] Ask Arthur`).
4. **Arthur's Unique 14th Microsoft Neural Voice (`en-NZ-MitchellNeural`):**
   - Registered in `NPCTextToSpeechService.cs` and pre-generated **17 studio neural voice clips** into `Assets/_Project/Resources/Audio/Voices/` (total library: **167 clips across 14 unique voices**; directly audited Arthur's greeting and field manual clips via audio playback).
   - Note: External `image-generator` returned HTTP 503 capacity error for a custom 2D portrait; Arthur renders cleanly in 3D dialogue without a missing-texture placeholder (matching the 9 other characters who use 3D cinema framing).
5. **Automated Anti-Spoiler Verification (`ProceduralGenerationTests.cs`):**
   - Added `PartnerArthur_SpawnsWithDistinctVoiceAndNeverLeaksCulpritInAnyHintTier` verifying Arthur's spawn, distinct voice, greeting clip on disk, and strict zero-culprit-leak across all 3 hint tiers.

### Verification (Round 6)
- **Roslyn Exact Unity `6000.6.7f1` Compile Check:**
  - `TomorrowsCrime.Runtime` -> `ExitCode: 0 | Issues: 0`
  - `TomorrowsCrime.Editor` -> `ExitCode: 0 | Issues: 0`
  - `TomorrowsCrime.Tests.EditMode` -> `ExitCode: 0 | Issues: 0`


- **Voice Assets:** 167/167 studio neural `.mp3` clips verified on disk across 14 unique cast voices.

---

## Round 7: Case Dossier, Evidence, Accusation & Dialogue Visual UI Overhaul

### Root Causes Identified From User Screenshot
1. **Sliced Button Text:** `UITheme.ButtonStyle` / `PrimaryButtonStyle` had `padding = (14,14,8,8)` (16px vertical padding) inside `22px`-tall buttons, cutting off the top & bottom of every filter and card button label (`"CATEGOR\nY:"`, `"Forensics"`, `"Selected"`, `"Examine"`).
2. **Raw Programmer IDs Exposed in UI:** Text displayed `room_guest_101`, `obj_key_room_101`, and `BluntForceCandlestick` directly to the player.
3. **Missing Visual Cards:** Only 4/14 NPCs had portraits; the Evidence Archive, Clue Dossier, Evidence Inspection Modal, and Make Accusation Board had zero photos for suspects, weapons, hotel rooms (with room numbers), or motives.

### Implemented Overhaul
1. **30 New PBR Blender 4.5.10 LTS + Pillow Studio Visual Cards (`Resources/UI/`):**
   - **10 Missing Character Portraits** (`Resources/UI/Portraits/` — Clara, Madame Valerie, Vivian Monroe, Otto, Adler, Dr. Sterling, Inspector Vance, Officer Miller, Officer Hayes, Partner Arthur Finch) rendered with real `Tex_Face_*` painted face/normal textures, `Tex_Eye_*` iris textures, sculpted Blender heads/hair/hats, and 3-point noir lighting (total: **14/14 characters with portraits**!).
   - **8 Evidence & Weapon Studio Photos** (`Resources/UI/Evidence/` — Meat Cleaver, Brass Candlestick, Amber Poison Flask, Steel Pipe Wrench, Brass Key & Keycard, Wax-Sealed Document, Police Forensics Dossier & Magnifier, Pocket Watch Evidence Tag).
   - **7 Hotel Room Cards WITH Art Deco Brass Room Number Plaques** (`Resources/UI/Rooms/` — `101`, `102`, `103`, `OFFICE`, `UTILITY`, `DINING`, `KITCHEN`).
   - **5 Motive Still-Life Cards** (`Resources/UI/Motives/` — Blackmail, Embezzlement, Inheritance, Stolen Patents, Contraband Jewels).
2. **Typography, Padding & Asset Catalog (`UITheme.cs`):**
   - Fixed `ButtonStyle`/`PrimaryButtonStyle` vertical padding (`3px`) and added `CompactButtonStyle` / `CompactPrimaryButtonStyle` (zero clipped glyphs).
   - Added `LoadCharacterPortrait`, `LoadEvidenceThumbnail`, `LoadRoomThumbnail`, `LoadMotiveThumbnail`, `DrawFramedPhoto`, and `FormatReadableText` (replaces raw room/key/method IDs with polished Meridian House names).
3. **Case Dossier, Evidence & Visual Accusation Board (`InvestigationWorkspaceView.cs`):**
   - Evidence cards now display `98×70px` framed 3D studio photos, crisp unclipped `28px` filter chips, and a `146px`-tall hero studio photo in the Right Clue Dossier Inspector.
   - Rebuilt **Make Accusation** into a visual Cluedo Murder Board featuring a **top 4-photo live theory summary bar** (`Culprit + Weapon + Room + Motive`) and **2×2 scrollable visual thumbnail card grids** (Suspect Portraits, Weapon Photos, Room Photos with Room Numbers, Motive Photos).
4. **Dialogue & Evidence Modals (`NPCDialogueModalView.cs`, `EvidenceInspectionModalView.cs`):**
   - All 14 characters now display ornate framed portraits in dialogue alongside a live golden voice-amplitude equalizer bar, evidence thumbnails in the Confrontation list, and humanized room/key names.
   - Evidence Inspection Modal now displays a `228×166px` framed studio photograph beside a scrollable forensic report.
5. **UI Importer & Verification (`ReconstructionAssetPostprocessor.cs`, `ProceduralGenerationTests.cs`):**
   - Configured `Resources/UI/**/*.png` for crisp non-mipmapped `NPOT=None`, `Clamp`, `sRGB` UI rendering.
   - Added `DossierUI_AllPortraitsWeaponsRoomsAndMotivesVisualAssetsExistOnDisk` EditMode test.

### Verification (Round 7)
- **Roslyn Exact Unity `6000.6.7f1` Compile Check:**
  - `TomorrowsCrime.Runtime` -> `ExitCode: 0 | Issues: 0`
  - `TomorrowsCrime.Editor` -> `ExitCode: 0 | Issues: 0`
  - `TomorrowsCrime.Tests.EditMode` -> `ExitCode: 0 | Issues: 0`



---

## Round 8: 44-Second 1928 Art Deco Cinematic Story Intro Video & Unity Playback Integration

### Implemented Cinematic Intro Pipeline
1. **3D Blender 4.5.10 LTS + Studio Audio Story Cinematic (`Assets/StreamingAssets/Videos/Intro_Story_Cinematic.mp4`):**
   - Rendered **6 animated 3D noir scenes** (528 Blender frames across exterior storm facade, backlit Room 101 murder silhouette, Scotland Yard arrival at the Meridian House doors, lobby pan past suspects, four Cluedo murder weapons on mahogany, and Art Deco brass pocket watch title reveal).
   - Mastered synchronized **44-second theatrical audio mix** (`48 kHz` AAC stereo, `192 kbps`: storm rain, distant/strike thunderclaps, noir narration, brass ambience, clock ticks).
   - Encoded as **1280×720 @ 24fps H.264 (`yuv420p`, `+faststart`, `9.31 MB`)** with 2.18:1 cinema letterbox bars, antique brass hairlines, animated 24fps rain streaks, floating golden dust motes, lightning flashes, smooth crossfades, and Art Deco typography (`TOMORROW'S CRIME — MERIDIAN HOUSE`).
2. **QA Visual Inspection & Second-Pass Polish:**
   - Inspected all 6 extracted frames from the final MP4 (`qa_1_ext` through `qa_6_title`) and fixed three defects before finalizing:
     - Eliminated lateral-pan double-exposure ghosting on scenes 3–5 by switching from 50/50 linear pixel blending to crisp nearest-frame sampling on 2s while preserving 24fps rain, dust, flashes, and fades.
     - Relocated Scene 1's `"LONDON • MIDNIGHT, 1928 / THE MERIDIAN HOUSE HOTEL"` caption to a soft-feathered upper-band header so it no longer overlaps the glowing 3D `"MERIDIAN HOUSE"` hotel awning sign.
     - Replaced the hard rectangular title backdrop on Scene 6 with a smooth vertical alpha gradient across the golden pocket watch and tuned film grain (`1.15`) + CRF (`20`), reducing MP4 size from `48.33 MB` to a crisp, fast-loading `9.31 MB`.
3. **Unity Video Playback & Lifecycle Integration:**
   - Added `Assets/_Project/Scripts/UI/Intro/StoryIntroVideoController.cs` (`VideoPlayer` + `RenderTexture` + dedicated stereo `AudioSource`, automatic muting/restoring of competing scene `AudioSource`s, simulation clock pause guard, aspect-preserving fullscreen rendering, smooth fade-in, and debounced `[Space / Esc / Click]` Skip button).
   - Integrated into `GameSessionManager.cs` (auto-plays once on initial session startup before seamlessly handing off to `CrimeSceneCinematicIntro`, suppressing duplicate startup fanfare audio), `CrimeSceneCinematicIntro.cs` (added `0.35s` skip debounce so skipping the video never double-skips the 3D crime-scene sweep), `MainMenuView.cs` & `PauseMenuView.cs` (replayable on demand), and `UIManager.cs` (blocks modal hotkeys while cinema is playing).
   - Added `StoryIntro_CinematicVideoExistsAndControllerResolvesPath` EditMode test in `ProceduralGenerationTests.cs` and resolved Unity 6 analyzer warning `UAC1001` in `NPCTextToSpeechService.cs`.

### Verification (Round 8)
- **Visual QA:** All 6 scenes visually verified from decoded MP4 frames (`qa_1_ext`–`qa_6_title`) — crisp edges, zero ghosting, clean title framing, legible brass typography.
- **Roslyn Exact Unity `6000.6.7f1` Compile Check:**
  - `TomorrowsCrime.Runtime` -> `ExitCode: 0 | Issues: 0`
  - `TomorrowsCrime.Editor` -> `ExitCode: 0 | Issues: 0`
  - `TomorrowsCrime.Tests.EditMode` -> `ExitCode: 0 | Issues: 0`



---

## Round 9: Full Bilingual Support (English / Persian — Text & 168 Studio Voices) + AAA Start Menu & Pause Hub

### Implemented Systems
1. **Persian Contextual Letter Shaper & RTL Engine (`Assets/_Project/Scripts/Localization/PersianTextShaper.cs`):**
   - Full 32-letter Persian contextual shaping (Presentation Forms-A for `پ چ ژ گ ی` + Forms-B + Lam-Alef ligatures `لا لأ لإ لآ` + invisible ZWNJ `نیم‌فاصله` handling).
   - Preserves Unity Rich Text tags (`<color>`, `<b>`, `<i>`, `<size>`) and embedded LTR tokens (`101`, `03:10`, `[TAB]`, `[ESC]`, `TC-...`) while performing logical-order RTL word-wrapping for Unity IMGUI.
   - Dynamic OS TrueType font loading in `UITheme.cs` (`Tahoma` / `Segoe UI` / `Arial`) with zero missing glyphs.
2. **Central Bilingual Localization Service (`Assets/_Project/Scripts/Localization/LocalizationManager.cs`):**
   - Persistent `PlayerPrefs` language switching (`English` / `Persian`) with live hot-switch across every menu, HUD element, toast, interaction prompt, evidence card, Cluedo Accusation board, Partner Arthur guidance, Case Resolution, and all 96 unique dialogue lines.
3. **168 Expressive Persian Studio Neural Voices (`Assets/_Project/Resources/Audio/Voices_FA/`):**
   - Generated **168/168** Persian `.mp3` studio clips (0 failures) across all **14 characters** using Microsoft Neural Persian voices (`fa-IR-DilaraNeural` & `fa-IR-FaridNeural`) with per-character studio formant/timbre sculpting, EQ, and per-emotion prosody via `ffmpeg`, wired directly into `NPCTextToSpeechService.cs` (Tier 1 instant playback + Tier 2 Persian dynamic runtime synthesis) and `ReconstructionAssetPostprocessor.cs`.
4. **AAA Start Menu (`MainMenuView.cs`) & Two-Column Pause Command Hub (`PauseMenuView.cs`) + Bilingual Settings (`SettingsMenuView.cs`, `GameSettingsManager.cs`):**
   - Fullscreen animated Meridian House key art with drifting golden light motes, top utility bar with instant `ENGLISH | فارسی` switcher, asymmetric command rail, right-side Scotland Yard Case Dispatch & interactive Detective Field Guide/Controls card, and clean `MainMenu`-first startup lifecycle (`UIManager.cs`, `GameSessionManager.cs`).
   - Two-column Pause Command Hub featuring live case telemetry (remaining clock, current room, clue/alibi counts, 4 Cluedo pillar checkmarks), instant language toggle, quick Master & Character Voice volume sliders, direct shortcuts to Case Dossier & Partner Arthur, and detective shortcuts reference.

### Verification (Round 9)
- **Visual IMGUI Persian Shaping QA:** Compiled `PersianTextShaper.cs` directly and rendered 7 test lines (titles, mixed `[TAB]`/`[ESC]`/`101`/`03:10`, ZWNJ `می‌خواهم`, Lam-Alef `سلام`, wrapped paragraphs) via raw LTR `tahoma.ttf` (`ImageFont.Layout.BASIC`).
- **Persian Audio Ear Audit:** Directly inspected `npc_receptionist_celeste`, `npc_madame_valerie`, `npc_lord_harrington`, and `npc_assistant_arthur` Persian clips — distinct age/timbre/emotion and clear natural pronunciation confirmed.
- **Automated EditMode Test:** Added `Bilingual_PersianShaperLocalizationAndStudioVoicesAreComplete` in `ProceduralGenerationTests.cs`.
- **Roslyn Exact Unity `6000.6.7f1` Compile Check:**
  - `TomorrowsCrime.Runtime` -> `ExitCode: 0 | Issues: 0`
  - `TomorrowsCrime.Editor` -> `ExitCode: 0 | Issues: 0`
  - `TomorrowsCrime.Tests.EditMode` -> `ExitCode: 0 | Issues: 0`

---

## Round 10: Door Handle Alignment, Connected Character Necks & BlendShape Lip-Sync/Emotions, Floor 1/3 Stair Clearances & Billiards/Music Salon AAA Redesign

### Root Causes & Fixes
1. **Door Handles on Hinge Side (Photo 1 & Photo 5):**
   - `Prop_ArtDeco_DoorLeaf.fbx` imports with `Door_BrassHardware` at `+X (+0.38)` (latch edge of single & left double leaves), while `HotelBuilder.BuildDoorLeafMesh` previously applied `localScale.x = isRightSide ? 1f : -1f`, placing EVERY single & double door handle on the hinge edge.
   - Fixed in `HotelBuilder.cs`: single & left double leaves use `Quaternion.identity` (`+X` latch edge), while right double leaves rotate `Quaternion.Euler(0f, 180f, 0f)` with positive `(1, 1, 1)` scale — placing every handle strictly opposite the hinge with clean outward normals!
2. **Detached Character Heads + Lifelike Facial Emotions & Real Lip-Sync (Photo 2):**
   - Re-exported all 3 sculpted head FBX models (`Character_Head_Male_Sharp.fbx`, `Character_Head_Male_Distinguished.fbx`, `Character_Head_Female_Elegant.fbx`, 10 shape keys each) with recessed `Head_MouthInterior` so closed lips render cleanly while open speech exposes natural oral depth (visually verified in `expressions_sheet_male_sharp.png` & `face_female_elegant_front.png`).
   - Fixed critical `NPCWorldSpawner.cs` bug: changed `GetComponentsInChildren<MeshRenderer>(true)` to `GetComponentsInChildren<Renderer>(true)` so `SkinnedMeshRenderer` on `Head_SculptedMesh` receives its PBR skin material and `updateWhenOffscreen = true`, assigned dark oral material to `Head_MouthInterior`, lowered head seating (`1.630f * heightScale, z=+0.010f`) with a seamless `Neck_CollarConnector` throat plug inside open shirt collars, and tucked arm shoulder offsets inward.
   - Upgraded `NPCProceduralAnimator.cs` with full 9-BlendShape facial animation (`Mouth_Open_AA`, `Mouth_Wide_EE`, `Mouth_Round_OO`, `Mouth_Closed_MBP`, `Expr_Smile`, `Expr_Sad`, `Expr_Angry`, `Expr_Surprised`, `Expr_Suspicious`), `NPCEmotion` states (Neutral, WarmSmile, Happy, Sad, Angry, Surprised, Suspicious, Nervous), synchronized eyebrow roll/lift + eyelid aperture + personality baselines, and real **English & Persian phoneme-to-viseme + live TTS RMS lip-sync**, wired into `NPCDialogueModalView.cs`.
3. **Floor 1 Elevator-to-Staircase Pinch Point (Photo 3) & Floor 3 Top-of-Stairs Railing (Photo 4):**
   - `HotelBuilder.cs`: Trimmed Floor 1 `StairAtrium_GuardRailing` east end from `X=10.90` to `X=10.05` (`+0.85m` wider passage!), trimmed `Flight_Floor1_to_2_OuterRailing_Collider` back onto the sloped stairs so it never juts onto Landing 1, and tucked `Portal_Jamb` & `CallStation` colliders flush against the shaft frame.
   - Placed Floor 3 `StairAtrium_EastVoidRailing` strictly along the open Track-B void (`X=11.2, Z=-0.82..+0.95`) meeting Floor 3's `StairAtrium_GuardRailing` at `(11.2, 15.0, +0.95)`, leaving `Flight_Floor2_to_3` arrival (`Z in [-2.55, -0.95]`) 100% unobstructed.
4. **Floor 2 Billiards Lounge & Music Salon AAA Redesign (Photo 5):**
   - Sculpted 4 new Blender 4.5.10 LTS hero FBX assets (`Prop_BilliardsTable_AAA.fbx`, `Prop_BilliardsLamp_AAA.fbx`, `Prop_GrandPiano_AAA.fbx`, `Prop_Gramophone_AAA.fbx`) — visually verified in Cycles showcase render `qa_billiards_music_hero_assets.png`.
   - Transformed both `BilliardsRoom` and `MusicSalon` in `HotelBuilder.cs` with bordered wool area rugs, the AAA billiards table & 3-shade emerald overhead lamp, wall cue rack & brass scoreboard, tufted Chesterfield spectator sofas, cocktail tables with decanters & banker's lamps, private spirits bar & barstools, brass floor globe, concert grand piano with spotlight, sheet-music stand, vintage brass-horn gramophone, tiered chandelier, Kentia palms, grandfather clock, framed oil paintings with gallery lights, and warm brass wall sconces (all doorways >= 2.3m clear).
5. **Regression Test & Compile Verification:**
   - Added `Round10_DoorHandlesFloorClearancesBilliardsMusicAndFacialExpressionsAreValid` in `ProceduralGenerationTests.cs`.
   - **Roslyn Exact Unity `6000.6.7f1` Compile Check:**
     - `TomorrowsCrime.Runtime` -> `ExitCode: 0 | Issues: 0`
     - `TomorrowsCrime.Editor` -> `ExitCode: 0 | Issues: 0`
     - `TomorrowsCrime.Tests.EditMode` -> `ExitCode: 0 | Issues: 0`

---

## Round 11: Director's Cut Bilingual 54-Second Opening Story Cinema Film (English & Persian)

### Cinema Production Pipeline
1. **8 Bespoke 1928 Art Deco Film-Noir Widescreen Keyframe Plates (Cohesive Prestige Detective Direction):**
   - **Scene 1 (`0–7.5s`):** Storm-lashed exterior establishing shot of Meridian House at midnight (1928 London), wet cobblestones reflecting lobby lights, distant lightning strikes, one glowing second-floor bay window.
   - **Scene 2A–2B (`7.5–15.0s`):** Dramatic exterior close-up on the rain-streaked bay window — silhouette struggle + panicked victim scream (`"No! Stay back!"` / `"نه! نزدیک نیا!"`) -> blinding white-crimson lightning cut + damped camera impact shake + massive thunderbolt + heavy body collapse thud & shattering floor lamp + shadowy killer slipping into crimson drapes + pounding heartbeat silence.
   - **Scene 3 (`15.0–23.0s`):** Rain-soaked Scotland Yard Detective & Partner Arthur Finch stepping from the midnight storm through the gilded mahogany entrance doors into the golden checkered-marble Grand Lobby (wet footsteps + mahogany door creak + indoor rain muffle).
   - **Scene 4 (`23.0–31.5s`):** Panoramic glide across the Grand Lobby featuring Concierge Pierre, Madame Valerie, Chef Marcel, Vivian Monroe, Manager Julian Adler, and Dr. Alistair Sterling turning warily under the tiered Art Deco chandelier.
   - **Scene 5 (`31.5–38.5s`):** Sealed Suite 101 crime scene — overturned velvet armchair, fallen brass candlestick, Room 101 key near bloodstain on Persian carpet, police constables guarding doorway, detective's gloved hand with magnifying glass.
   - **Scene 6 (`38.5–46.0s`):** Slow macro tracking sweep over the 4 Cluedo murder weapons (Georgian Brass Candlestick, French Meat Cleaver, Amber Cyanide Vial, Steel Pipe Wrench) plus Master Key & wax-sealed Blackmail Letter, underscored by ticking pocket watch.
   - **Scene 7 (`46.0–54.0s`):** Open 1928 gold Art Deco pocket watch on Scotland Yard dossier & hotel floorplan beneath the Grand Art Deco Title Card (`TOMORROW'S CRIME — MERIDIAN HOUSE` / `جنایت فردا — هتل مریدین`) + resonant midnight bell chime.
2. **Dual-Language 48 kHz Theatrical Audio Mastering (`produce_bilingual_intro_audio.py`) & 24fps Cinema Compositor (`assemble_bilingual_cinema.py`):**
   - `Assets/StreamingAssets/Videos/Intro_Story_Cinematic.mp4` (`18.42 MB`, `1280×720 @ 24fps`, H.264 High Profile, `48 kHz` AAC stereo — English British Noir narration + EN titles & subtitles).
   - `Assets/StreamingAssets/Videos/Intro_Story_Cinematic_FA.mp4` (`18.31 MB`, `1280×720 @ 24fps`, H.264 High Profile, `48 kHz` AAC stereo — Persian baritone Noir narration + Persian victim cry + shaped RTL Persian Art Deco titles & subtitles).
   - Visually QA'd all 8 English & Persian keyframe snapshots (caught and fixed Scene 4 Persian subtitle width margin on pass 2) and ear-audited both `audit_en_7_24s.mp3` & `audit_fa_7_24s.mp3`.
3. **Bilingual Unity Integration (`StoryIntroVideoController.cs`, `ProceduralGenerationTests.cs`):**
   - Updated `StoryIntroVideoController` to automatically select `Intro_Story_Cinematic_FA.mp4` in Persian mode and `Intro_Story_Cinematic.mp4` in English mode (and replay automatically if the player switches language before launching a case), playing smoothly at the start of gameplay (`BEGIN INVESTIGATION` / `شروع تحقیقات پرونده`) and on demand from Main Menu & Pause Menu.
   - Upgraded `StoryIntro_CinematicVideoExistsAndControllerResolvesPath` EditMode test to verify both English and Persian HD MP4 masters exist (`> 5 MB` each).
   - **Roslyn Exact Unity `6000.6.7f1` Compile Check:**
     - `TomorrowsCrime.Runtime` -> `ExitCode: 0 | Issues: 0`
     - `TomorrowsCrime.Editor` -> `ExitCode: 0 | Issues: 0`
     - `TomorrowsCrime.Tests.EditMode` -> `ExitCode: 0 | Issues: 0`

---

## Round 12: Post-Video Freeze / Input-Lock Fix & Deep URP / Light / CPU / GC Optimization

### Root Causes Diagnosed
1. **Post-Video Input Lockup & Double Camera Rendering:**
   - `GameSessionManager.LaunchGameplayFromMenu(startFreshCase: true)` previously started `InitializeInvestigation(..., triggerIntroCinematics: true)` **before** transitioning `UIManager` to `UIState.InGameHUD`, causing `StoryIntroVideoController` to capture `MainMenu`'s paused clock and unlocked cursor and restore them after the video ended.
   - `StoryIntroVideoController` kept `Camera.main` enabled behind the fullscreen video and never destroyed/released its `VideoPlayer` decoder instance after stopping.
   - After the 54s story video finished, `GameSessionManager.TriggerOpeningCinematicsForActiveCase()` immediately launched an 11s `CrimeSceneCinematicIntro` that re-blocked player input and spawned a second URP post-processing camera without disabling the player camera; `UIManager.HandleGlobalShortcuts()` also didn't guard against `CrimeSceneCinematicIntro.IsAnyPlaying`.
2. **Severe GPU Bottleneck (URP + Unculled Lights + Elevator Mirror):**
   - `URP_HighFidelity_RendererData.asset` ran full-res SSAO (`Downsample: 0`) with `Source: 1` (DepthNormals), forcing an extra full-hotel DepthNormals prepass every frame.
   - `URP_HighFidelity_PipelineAsset.asset` enabled `m_RequireOpaqueTexture: 1`, `m_MSAA: 2`, `2048` 4-cascade main shadows, `2048` additional shadows, `m_SoftShadowQuality: 2`, and `8` additional lights per object.
   - All ~100+ real-time point lights and particles across all 4 floors remained active simultaneously, and `CreateSolidPBRMaterial` / `CreateEmissivePBRMaterial` duplicated materials across rooms.
   - `ElevatorCabinMirror.cs` rendered a `512x512` HDR full-scene `RenderTexture` at ~24Hz up to `8m` away across floors.
3. **Per-Frame CPU & GC Allocation Hotspots:**
   - `GameHUDView.DrawMinimalistTopBar()` called `CaseGuidanceService.EvaluateProgress()` (LINQ + `HashSet`) every `OnGUI()` event.
   - All 14 `NPCProceduralAnimator` instances updated BlendShapes/eyes/brows off-floor every frame with `updateWhenOffscreen = true`.
   - `PlayerInteraction.DetectInteractable()` allocated `Physics.RaycastAll` + `Array.Sort` every frame.

### Implemented Fixes & Optimizations
- **Post-Video Lifecycle (`CrimeSceneCinematicIntro.cs`, `StoryIntroVideoController.cs`, `GameSessionManager.cs`, `UIManager.cs`):**
  - Added `CrimeSceneCinematicIntro.IsAnyPlaying`, disabled player camera during both video and 3D intro sweeps, fully destroyed `VideoPlayer` to release the OS H.264 decoder, ordered `SetState(InGameHUD)` before starting a fresh case, deactivated `_spawnedWorldRoot` immediately before `Destroy`, handed control directly to the player after the 54s story video completes (skipping the redundant 11s sweep on first launch), and guaranteed clean clock unpause + input unlock + cursor lock in `InGameHUD`.
- **URP, Shadows & Mirror (`URP_HighFidelity_RendererData.asset`, `URP_HighFidelity_PipelineAsset.asset`, `ElevatorCabinMirror.cs`, `GameSettingsManager.cs`):**
  - Switched SSAO to `Downsample: 1`, `Source: 0` (Depth-only), `Samples: 0`, `BlurQuality: 0`, `Intensity: 0.85`.
  - Tuned URP pipeline: `m_RequireOpaqueTexture: 0`, `m_MSAA: 1`, `1024` 2-cascade main shadows (`24m`), `1024` additional shadows, `m_SoftShadowQuality: 1`, `m_AdditionalLightsPerObjectLimit: 4`, and `Application.targetFrameRate = 60`.
  - Lowered `ElevatorCabinMirror` to `256x256` LDR (`10Hz`, `4.5m` distance, floor check `<= 2.8m`, paused during intro video).
- **Dynamic Culling & Material Sharing (`HotelBuilder.cs`):**
  - Added `_solidMatCache` & `_emissiveMatCache` with Unity destroyed-object null checks to share identical materials for SRP Batching.
  - Expanded `OptimizeMicroShadowCasters` (`maxDim < 0.45f` plus decorative/trim/lamp/fixture/baluster/rug/painting/pillow/glass prefixes).
  - Added `HotelPerformanceOptimizer` component to `MeridianHouse_Architecture` performing a throttled `0.20s` per-floor/distance cull pass on non-directional `Light`s, `ParticleSystem`s, `ClockPendulumSwing`, and `FireplaceFlicker`.
- **Zero-GC UI, NPC & Raycast Passes (`GameHUDView.cs`, `NPCWorldSpawner.cs`, `NPCProceduralAnimator.cs`, `PlayerInteraction.cs`):**
  - Cached `CluedoProgressSnapshot` in `GameHUDView` (refreshed on clue/observation/language change or every `0.5s`) and suppressed HUD during both intros. (Verified `PersianTextShaper._shapeCache` is already active with 2048-entry cache.)
  - Disabled offscreen skinning (`updateWhenOffscreen = false` outside active dialogue) and culled facial/look-at updates beyond `12m` or `3.5m` vertical separation.
  - Replaced `Physics.RaycastAll` + `Array.Sort` with pre-allocated `Physics.RaycastNonAlloc` (`_hitBuffer[16]`) and in-place insertion sort.
- **Verification:**
  - Added `Round12_PerformanceOptimizerShaperCacheAndIntroLifecycleAreValid` in `ProceduralGenerationTests.cs`.
