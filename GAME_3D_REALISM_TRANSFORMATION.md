# Tomorrow's Crime (Meridian House) — Extreme 3D Realism Transformation Log

> **Completed:** 2026-12-21  
> **Engine:** Unity `6000.6.7f1` | **RP:** URP `17.6.0` (Linear HDR)  
> **New Free Open-Source 3D Pipeline Installed:** **`Blender 4.5.10 LTS`** (`BlenderFoundation.Blender.LTS.4.5` via `winget`, GPL / $0) + Python `3.14` (`numpy` + `PIL`)  
> **Paid Services Used:** **NONE** ($0 spent; Tripo 3D balance remains `0`; Figma AI credits not used in this pass)  
> **Latest Compile:** `0 errors, 0 warnings` | **Live Play Mode Console:** `error: 0, consoleErrors: 0, consoleWarnings: 0`  
> **EditMode Tests:** `125 / 125 Passed` (run prior to the final 1-line `180°` Y rotation on `Bed_BlenderMesh`; final orientation change recompiled `0 errors, 0 warnings` and visually verified in `05_fixed_bed_front.png`)

---

## 1. Tool & Skill Discovery

| Tool / Skill | Status | Action Taken |
|---|---|---|
| `Blender 4.5.10 LTS` (`winget`) | **Installed & Used** | Headless `bpy` + `bmesh` sculpting, lathe turning, beveling, cloth drape solidification, UV unwrapping, normal recalculation, FBX export |
| Python `3.14` (`numpy`, `PIL`) | **Already installed & Used** | Generated 17 high-res seamless PBR & painted UV maps (`Tex_*.png`) |
| `unity-cli` & `unity-pipeline` | Active | Live asset import, NormalMap setup, compilation, 125 EditMode tests, 1280×720 verification captures |
| `Tripo 3D` / `Meshy` / `Mint` | Paid/0 balance | **Not used** |

---

## 2. Real Blender 4.5.10 LTS `.fbx` Assets Created & Integrated

Stored under `Assets/_Project/Resources/Models/` (loaded at runtime in Editor & Standalone Builds via `Resources.Load<GameObject>`):

| Asset | Sub-Parts | Triangles | Size | Reconstructed Features |
|---|---|---:|---:|---|
| [Bed_LuxuryFourPoster.fbx](file:///d:/cluedo/Assets/_Project/Resources/Models/Bed_LuxuryFourPoster.fbx) | 7 | `15,952` | `359 KB` | Stepped Art Deco carved mahogany headboard + footboard with brass inlay, diamond-tufted velvet headboard panel, 4 lathe-turned fluted bedposts with brass acorn finials & foot ferrules, rounded pillowed mattress, cloth-draped quilted velvet duvet with gravity side folds, turned-down Egyptian cotton linen cuff, 2 plump pinched down pillows |
| [Nightstand_ArtDeco.fbx](file:///d:/cluedo/Assets/_Project/Resources/Models/Nightstand_ArtDeco.fbx) | 4 | `3,140` | `68 KB` | Tapered turned walnut legs with brass feet, beveled cabinet & recessed drawers with brass pulls, overhanging ivory marble slab top, lathe-turned brass urn lamp base, real flared radial-pleated silk Empire lampshade |
| [Character_Head_Sculpted.fbx](file:///d:/cluedo/Assets/_Project/Resources/Models/Character_Head_Sculpted.fbx) | 6 | `7,908` | `177 KB` | Single continuous oval sculpted human head + seamless neck: soft brow ridge, real recessed orbital eye sockets, continuous sculpted nose bridge/tip/nostrils, integrated Cupid's bow & parted lips, ears, snug upper eyelids, symmetrical curved eyebrow arches (`recalc_face_normals` verified!), recessed eyeball spheres with planar iris UVs, fitted hair cap |
| [Police_PeakedCap.fbx](file:///d:/cluedo/Assets/_Project/Resources/Models/Police_PeakedCap.fbx) | 3 | `1,078` | `36 KB` | Authentic 1930s Metropolitan Police flared wool crown, curved drooping patent-leather visor hugging brow seamlessly, brass band & beveled crest badge |

---

## 3. Procedural PBR & Painted Face Textures Created (`Assets/_Project/Resources/Textures/PBR/`)

- **Carpet:** `Tex_Carpet_WiltonWool.png` + `_Normal.png` (deep matte burgundy-and-gold diamond wool, `smoothness=0.04` — eliminates shiny plastic ripples)
- **Bedding:** `Tex_Duvet_VelvetEmerald.png` + `_Normal.png`, `Tex_Duvet_VelvetBurgundy.png` + `_Normal.png` (diamond-quilted silk velvet), `Tex_Linen_Percale.png` + `_Normal.png` (warm ivory Egyptian cotton)
- **Lighting:** `Tex_LampShade_PleatedSilk.png` + `_Normal.png` (warm honey-amber radial pleated silk shade; eliminated glowing mint-green cylinder can)
- **Eyes:** `Tex_Eye_Brown.png`, `Tex_Eye_Blue.png`, `Tex_Eye_Green.png` (radial iris fibers, dark limbal ring, golden pupil halo, corneal catchlight, `smoothness=0.90`)
- **Faces & Skin:** `Tex_Skin_WarmNatural.png`, `Tex_Skin_Micro_Normal.png`, **`Tex_Face_Painted_Male.png`** (soft brow/socket shading, warm cheek/nose zones, nostril AO, crisp lips & mouth line, subtle jaw stubble), **`Tex_Face_Painted_Female.png`** (rosy blush, crisp rose lips, lashline shading)

*All 6 `*_Normal.png` textures configured as `TextureImporterType.NormalMap` inside Unity.*

---

## 4. Files Modified in Unity

- [HotelBuilder.cs](file:///d:/cluedo/Assets/_Project/Scripts/Procedural/Hotel/HotelBuilder.cs): Replaced boxy `BuildLuxuryFourPosterBed` & `BuildNightstandWithLamp` with real Blender FBX loaders + cached PBR material helpers + Wilton wool carpet binding (`CarpetBurgundy`/`CarpetSapphire`) + preserved direct `"Headboard"` anchor for test parity + fixed `180°` Y bed orientation so headboard sits flush against wall.
- [NPCWorldSpawner.cs](file:///d:/cluedo/Assets/_Project/Scripts/Procedural/NPCs/NPCWorldSpawner.cs): Replaced primitive sphere head & floating bean/hotdog face with sculpted Blender `Character_Head_Sculpted.fbx` + painted face & detailed iris eye materials + Blender `Police_PeakedCap.fbx` + scaled headwear (`hU = 0.27f`) across all roles + converted Celeste's boxy red `SilkScarf` cube to a sleek rounded collar capsule.

---

## 5. Bugs Caught & Fixed During Visual Inspection

1. `Bed_Duvet` loop mutation stretched blanket length to `2.56m` → fixed (`yy = y - 0.03 * ft`, exact `1.39m` fit).
2. `Head_Eyebrows` left side had inverted winding (backface-culled in Unity!) → fixed with `bmesh.ops.recalc_face_normals`.
3. `gen_face_textures.py` fractional exponent on negative numbers produced `NaN` warnings → fixed with `np.abs(...)`.
4. `Bed_BlenderMesh` faced `180°` backwards (headboard out in room, pillows into wall) → fixed with `Quaternion.Euler(0f, 180f, 0f)`.
5. `GuestSuites_ContainLuxuryFourPosterBedsAndEnSuiteShowers` expected direct `"Headboard"` child → added `"Headboard"` anchor (`125 / 125 Passed`).

---

## 6. Verified In-Engine Captures (`1280×720`)

- **Fixed Suite 101 Luxury Four-Poster Bed (front view, pillows, duvet, nightstands, pleated lamps, Wilton wool carpet):** [05_fixed_bed_front.png](file:///C:/Users/arshi/.gemini/antigravity/brain/5af0fc11-b23e-481c-84e6-d324e2a6fba5/scratch/captures/05_fixed_bed_front.png)
- **Officer Miller (sculpted head, brown radial irises, symmetrical brows, painted lips/nostrils, 1930s peaked cap):** [01_final_miller.png](file:///C:/Users/arshi/.gemini/antigravity/brain/5af0fc11-b23e-481c-84e6-d324e2a6fba5/scratch/captures/01_final_miller.png)
- **Vivian Monroe (blue radial irises, symmetrical brows, crisp rose lips, warm blush):** [02_final_vivian.png](file:///C:/Users/arshi/.gemini/antigravity/brain/5af0fc11-b23e-481c-84e6-d324e2a6fba5/scratch/captures/02_final_vivian.png)
- **Celeste Moreau (green radial irises, sleek rounded silk scarf):** [03_final_celeste.png](file:///C:/Users/arshi/.gemini/antigravity/brain/5af0fc11-b23e-481c-84e6-d324e2a6fba5/scratch/captures/03_final_celeste.png)

---

## 7. Remaining Honest Limitations & Next Steps

1. **Suite 105 minor prop overlap (`01_blender_bed.png`):** Spotted a suite desk overlapping `room_guest_105_Bed` in the background; worth auditing suite desk offsets across secondary suites (`105`, etc.).
2. **Full skeletal character body rigs:** The heads, eyes, and police peaked cap are now real sculpted Blender FBX meshes, while torsos/arms/legs remain stylized procedural capsules. Next major leap: author a matching sculpted Blender blazer/coat/trousers/hands torso rig with smooth arm joints and swap in cleanly.
3. **Standalone build rebuild:** After these new Blender FBX assets, run a fresh `Windows x64 Development Build` (`TomorrowsCrime.exe`) when ready to package them into the standalone player (current `Builds/Win64_Dev/TomorrowsCrime.exe` predates this Blender pass).
4. **Greenish bounce tint on Miller's chin in Suite 102:** Check if an emerald fixture or suite light casts green onto the lower chin inside the crime scene suite.
