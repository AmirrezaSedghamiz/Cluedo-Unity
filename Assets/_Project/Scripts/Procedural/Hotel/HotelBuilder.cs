using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using TomorrowsCrime.Core;
using TomorrowsCrime.World;
using TomorrowsCrime.Procedural.Validation;

namespace TomorrowsCrime.Procedural.Hotel
{
    /// <summary>
    /// Procedural architectural builder for Meridian House.
    /// Builds a massive, 4-floor physical hotel environment with continuous solid foundation plinths,
    /// precise doorway cutouts, open sightline archways, a functional 4-floor passenger elevator,
    /// a continuous 4-story walkable staircase, atmospheric lighting, dynamic doors, and solid furnishings.
    /// </summary>
    public static class HotelBuilder
    {
        private enum WallSide { North, South, West, East }

        public static GameObject BuildHotelEnvironment(Transform parent, List<RoomDefinition> rooms, Dictionary<string, Material> mats, TomorrowsCrime.Procedural.Core.SeededRandom rng = null)
        {
            var hotelRoot = new GameObject("MeridianHouse_Architecture");
            if (parent != null) hotelRoot.transform.SetParent(parent);

            if (rng == null) rng = new TomorrowsCrime.Procedural.Core.SeededRandom(1930);

            // 0. Ensure Reciprocal Connections across all rooms so no doorway is ever walled over from either side!
            var roomMap = new Dictionary<string, RoomDefinition>();
            foreach (var r in rooms) roomMap[r.RoomId] = r;

            foreach (var r in rooms)
            {
                var connsSnapshot = new List<DoorwayConnection>(r.Connections);
                foreach (var conn in connsSnapshot)
                {
                    if (roomMap.TryGetValue(conn.ToRoomId, out var targetRoom))
                    {
                        bool exists = false;
                        foreach (var tc in targetRoom.Connections)
                        {
                            if (tc.ConnectionId == conn.ConnectionId || Vector3.Distance(tc.WorldPosition, conn.WorldPosition) < 0.6f)
                            {
                                exists = true;
                                break;
                            }
                        }
                        if (!exists)
                        {
                            targetRoom.AddConnection(new DoorwayConnection(
                                conn.ConnectionId,
                                conn.ToRoomId,
                                conn.FromRoomId,
                                conn.WorldPosition,
                                conn.DoorOrientationEuler,
                                conn.RequiresKey,
                                conn.RequiredKeyId,
                                conn.DoorDisplayName
                            ));
                        }
                    }
                }
            }

            // 1. Build Subterranean Safety Plinths for all 4 floors (Zero falling through floor, zero z-fighting)
            BuildFloorFoundationPlinths(hotelRoot.transform, mats);

            // Precompute bidirectional doorway connections for every room so both adjoining rooms cut out doorways cleanly
            var roomAllConnsMap = new Dictionary<string, List<DoorwayConnection>>();
            foreach (var r in rooms)
            {
                roomAllConnsMap[r.RoomId] = new List<DoorwayConnection>();
            }
            foreach (var r in rooms)
            {
                foreach (var c in r.Connections)
                {
                    if (roomAllConnsMap.TryGetValue(c.FromRoomId, out var fromList) && !fromList.Exists(x => x.ConnectionId == c.ConnectionId))
                    {
                        fromList.Add(c);
                    }
                    if (roomAllConnsMap.TryGetValue(c.ToRoomId, out var toList) && !toList.Exists(x => x.ConnectionId == c.ConnectionId))
                    {
                        toList.Add(c);
                    }
                }
            }

            // 1b. Clone & calibrate PBR materials for realistic world-scale tiling, reflections, and Linear HDR mood
            mats = CreateRealisticMaterialVariants(mats);

            // 2. Build Rooms, Floors, Ceilings, and Solid Walls with Multi-Doorway Cutouts
            foreach (var room in rooms)
            {
                BuildRoomGeometry(hotelRoot.transform, room, roomAllConnsMap[room.RoomId], mats);
            }

            // 3. Build Continuous 4-Story Switchback Grand Staircase
            BuildCentralStaircase(hotelRoot.transform, mats);

            // 4. Build Interactive 4-Floor Passenger Elevator
            BuildHotelElevator(hotelRoot.transform, mats);

            // 5. Instantiate Doors with inward room swing
            BuildDoors(hotelRoot.transform, rooms, roomMap, mats);

            // 6. Build Architectural Furniture & Solid Storage Units across all 40 rooms
            BuildRoomFurniture(hotelRoot.transform, rooms, mats, rng);

            // 6b. Ensure Global URP Post-Processing Volume, Trilight Ambient, Reflection Probes & Lobby Dust Motes
            AtmosphericVFX.EnsureGlobalPostProcessingVolume(hotelRoot.transform);
            AtmosphericVFX.CreateDustMotes(hotelRoot.transform, new Vector3(0f, 2.2f, 0f), new Vector3(14f, 3.8f, 10f));
            AtmosphericVFX.CreateDustMotes(hotelRoot.transform, new Vector3(0f, 7.2f, 0f), new Vector3(14f, 3.8f, 10f));
            SpawnReflectionProbe(hotelRoot.transform, new Vector3(0f, 2.2f, 0f), new Vector3(18f, 6f, 15f), "Lobby_ReflectionProbe", 512);
            SpawnReflectionProbe(hotelRoot.transform, new Vector3(0f, 7.2f, 0f), new Vector3(24f, 5.5f, 16f), "Floor1_ReflectionProbe", 256);
            SpawnReflectionProbe(hotelRoot.transform, new Vector3(0f, 12.2f, 0f), new Vector3(24f, 5.5f, 16f), "Floor2_ReflectionProbe", 256);
            SpawnReflectionProbe(hotelRoot.transform, new Vector3(0f, 17.2f, 0f), new Vector3(24f, 5.5f, 16f), "Floor3_ReflectionProbe", 256);
            SpawnReflectionProbe(hotelRoot.transform, new Vector3(14.0f, 2.0f, 0f), new Vector3(4.5f, 5.5f, 4.5f), "Elevator_ReflectionProbe", 256);
            // Real 3D Room Acoustics (AudioReverbZone) across all 4 hotel floors
            SpawnReverbZone(hotelRoot.transform, new Vector3(0f, 2.0f, 0f), 4.5f, 12.5f,
                room: -650, roomHF: -350, decayTime: 1.22f, reflections: -800, reverb: -520, "Lobby_ReverbZone");
            SpawnReverbZone(hotelRoot.transform, new Vector3(-2f, 7.0f, 0f), 4.0f, 14.0f,
                room: -850, roomHF: -520, decayTime: 0.92f, reflections: -920, reverb: -680, "Floor1_ReverbZone");
            SpawnReverbZone(hotelRoot.transform, new Vector3(0f, 12.0f, 2f), 4.5f, 14.5f,
                room: -720, roomHF: -400, decayTime: 1.15f, reflections: -820, reverb: -560, "Floor2_Salon_ReverbZone");
            SpawnReverbZone(hotelRoot.transform, new Vector3(0f, 17.0f, 0f), 4.5f, 13.5f,
                room: -680, roomHF: -320, decayTime: 1.32f, reflections: -780, reverb: -500, "Floor3_Penthouse_ReverbZone");

            // 7. Run Collision Audit
            var audit = WorldCollisionAuditor.AuditEnvironment(hotelRoot);
            // Optimize micro-primitive shadow casting to reduce GPU draw calls on integrated GPUs
            int culledShadows = OptimizeMicroShadowCasters(hotelRoot);
            // Attach throttled per-floor/distance light, particle, and animated-prop culling for smooth FPS
            if (hotelRoot.GetComponent<HotelPerformanceOptimizer>() == null)
            {
                hotelRoot.AddComponent<HotelPerformanceOptimizer>();
            }
            Debug.Log($"[HotelBuilder] Environment build complete. Disabled shadow casting on {culledShadows} micro-decorative meshes. {audit}");
            foreach (var err in audit.Errors) Debug.LogError($"[CollisionAudit Error] {err}");
            foreach (var warn in audit.Warnings) Debug.LogWarning($"[CollisionAudit Warning] {warn}");

            return hotelRoot;
        }

        private static Material _cachedChairBrassMat;

        private static Material GetSharedChairBrassMaterial()
        {
            if (_cachedChairBrassMat != null) return _cachedChairBrassMat;
            Shader brassShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _cachedChairBrassMat = new Material(brassShader) { name = "M_ChairBrassFoot_Shared" };
            if (_cachedChairBrassMat.HasProperty("_BaseColor")) _cachedChairBrassMat.SetColor("_BaseColor", new Color(0.86f, 0.71f, 0.30f));
            if (_cachedChairBrassMat.HasProperty("_Metallic")) _cachedChairBrassMat.SetFloat("_Metallic", 0.90f);
            if (_cachedChairBrassMat.HasProperty("_Smoothness")) _cachedChairBrassMat.SetFloat("_Smoothness", 0.74f);
            return _cachedChairBrassMat;
        }

        private static int OptimizeMicroShadowCasters(GameObject root)
        {
            if (root == null) return 0;
            int disabled = 0;
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null || mr.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off) continue;
                Vector3 size = mr.bounds.size;
                float maxDim = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
                string n = mr.name;
                bool isMicro = maxDim < 0.45f
                    || n.StartsWith("Tuft_")
                    || n.StartsWith("Sofa_Tuft_")
                    || n.StartsWith("BrassFoot_")
                    || n.StartsWith("SofaBrassFerrule")
                    || n.StartsWith("Chandelier_")
                    || n.StartsWith("Fixture_")
                    || n.StartsWith("Sconce_")
                    || n.StartsWith("TableLamp_")
                    || n.StartsWith("Lobby_CandleFlame_")
                    || n.StartsWith("WorldClock_HourHand_")
                    || n.StartsWith("Balustrade_Spindle_")
                    || n.Contains("Baluster_")
                    || n.StartsWith("Rug_")
                    || n.StartsWith("Painting_")
                    || n.StartsWith("Pillow_")
                    || n.StartsWith("Cushion_")
                    || n.StartsWith("Curtain_")
                    || n.StartsWith("Lamp")
                    || n.Contains("Glass");
                if (isMicro)
                {
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    disabled++;
                }
            }
            return disabled;
        }

        private static void BuildFloorFoundationPlinths(Transform parent, Dictionary<string, Material> mats)
        {
            var plinthsRoot = new GameObject("Hotel_ContinuousFloorPlinths");
            plinthsRoot.transform.SetParent(parent);

            for (int f = 0; f < 4; f++)
            {
                var plinth = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plinth.name = $"FoundationPlinth_Floor_{f}";
                plinth.transform.SetParent(plinthsRoot.transform);
                // Subterranean bedrock shields positioned strictly below ground level Y = 0 to prevent void fall while leaving all upper vertical atriums 100% open
                plinth.transform.position = new Vector3(3.0f, -0.60f - f * 0.40f, 0.0f);
                plinth.transform.localScale = new Vector3(60.0f, 0.4f, 44.0f);

                var col = plinth.GetComponent<BoxCollider>();
                if (col == null) col = plinth.AddComponent<BoxCollider>();
                col.center = Vector3.zero;
                col.size = Vector3.one;
                col.isTrigger = false;

                // Disable renderer entirely: pure bedrock collision shield, zero rendering conflicts or z-fighting!
                var rend = plinth.GetComponent<Renderer>();
                if (rend != null) rend.enabled = false;
            }
        }

        private static void SpawnReflectionProbe(Transform parent, Vector3 worldPos, Vector3 boxSize, string name, int resolution)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.boxProjection = true;
            probe.size = boxSize;
            probe.resolution = resolution;
            probe.intensity = 0.88f;
            probe.hdr = true;
            probe.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = new Color(0.06f, 0.08f, 0.12f);
            probe.RenderProbe();
        }

        private static void SpawnReverbZone(Transform parent, Vector3 localPos, float minDist, float maxDist,
            int room, int roomHF, float decayTime, int reflections, int reverb, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var rz = go.AddComponent<AudioReverbZone>();
            rz.reverbPreset = AudioReverbPreset.User;
            rz.minDistance = minDist;
            rz.maxDistance = maxDist;
            rz.room = room;
            rz.roomHF = roomHF;
            rz.decayTime = decayTime;
            rz.decayHFRatio = 0.72f;
            rz.reflections = reflections;
            rz.reflectionsDelay = 0.018f;
            rz.reverb = reverb;
            rz.reverbDelay = 0.032f;
            rz.diffusion = 85f;
            rz.density = 90f;
        }

        private static Dictionary<string, Material> CreateRealisticMaterialVariants(Dictionary<string, Material> source)
        {
            var result = new Dictionary<string, Material>();
            if (source == null) return result;

            foreach (var kvp in source)
            {
                if (kvp.Value == null) continue;
                var m = new Material(kvp.Value) { name = $"{kvp.Value.name}_Live" };

                // Calibrate realistic world-scale texture tiling & physical roughness/metallic values
                switch (kvp.Key)
                {
                    case "FloorCheckerMarble":
                        SetTiling(m, new Vector2(5.0f, 4.0f));
                        SetPBR(m, smoothness: 0.72f, metallic: 0.03f, normalScale: 0.14f);
                        break;
                    case "WallpaperEmerald":
                        SetTiling(m, new Vector2(4.2f, 2.5f));
                        SetPBR(m, smoothness: 0.16f, metallic: 0.10f, normalScale: 0.09f);
                        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.36f, 0.46f, 0.40f));
                        break;
                    case "WallpaperNavy":
                    case "WallpaperBordeaux":
                    case "WallpaperArtDecoDamask":
                        SetTiling(m, new Vector2(4.0f, 2.4f));
                        SetPBR(m, smoothness: 0.10f, metallic: 0.06f, normalScale: 0.10f);
                        break;
                    case "CarpetBurgundy":
                    case "CarpetSapphire":
                    {
                        var woolTex = Resources.Load<Texture2D>("Textures/PBR/Tex_Carpet_WiltonWool");
                        var woolNrm = Resources.Load<Texture2D>("Textures/PBR/Tex_Carpet_WiltonWool_Normal");
                        if (woolTex != null)
                        {
                            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", woolTex);
                            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", woolTex);
                        }
                        if (woolNrm != null && m.HasProperty("_BumpMap"))
                        {
                            m.SetTexture("_BumpMap", woolNrm);
                            m.EnableKeyword("_NORMALMAP");
                        }
                        SetTiling(m, new Vector2(4.0f, 4.0f));
                        // Matte woven wool: eliminates shiny plastic ripple sheen!
                        SetPBR(m, smoothness: 0.04f, metallic: 0.0f, normalScale: 0.42f);
                        if (m.HasProperty("_BaseColor"))
                            m.SetColor("_BaseColor", kvp.Key == "CarpetSapphire" ? new Color(0.50f, 0.62f, 0.90f) : Color.white);
                        break;
                    }
                    case "MarbleBlack":
                        SetTiling(m, new Vector2(2.0f, 2.0f));
                        SetPBR(m, smoothness: 0.91f, metallic: 0.06f, normalScale: 0.05f);
                        break;
                    case "MarbleIvory":
                        SetTiling(m, new Vector2(2.5f, 2.5f));
                        SetPBR(m, smoothness: 0.88f, metallic: 0.03f, normalScale: 0.05f);
                        break;
                case "WoodMahogany":
                    case "WoodWalnut":
                        SetTiling(m, new Vector2(1.6f, 1.6f));
                        SetPBR(m, smoothness: 0.40f, metallic: 0.02f, normalScale: 0.11f);
                        break;
                    case "BrassGold":
                        SetPBR(m, smoothness: 0.68f, metallic: 0.86f, normalScale: 0.12f);
                        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.84f, 0.68f, 0.28f));
                        break;
                    case "MirrorGlass":
                        // Warm antique smoked-bronze mirror fallback (prevents harsh daylight/blue skybox reflections in EditMode & fireplaces)
                        SetPBR(m, smoothness: 0.86f, metallic: 0.80f, normalScale: 0.0f);
                        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.30f, 0.27f, 0.24f));
                        break;
                    case "VelvetEmerald":
                        SetPBR(m, smoothness: 0.14f, metallic: 0.0f, normalScale: 0.18f);
                        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.08f, 0.28f, 0.18f));
                        break;
                    case "LeatherCognac":
                        SetPBR(m, smoothness: 0.48f, metallic: 0.02f, normalScale: 0.35f);
                        break;
                }

                result[kvp.Key] = m;
            }
            return result;
        }

        private static void SetTiling(Material m, Vector2 scale)
        {
            if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", scale);
            if (m.HasProperty("_MainTex")) m.SetTextureScale("_MainTex", scale);
            if (m.HasProperty("_BumpMap")) m.SetTextureScale("_BumpMap", scale);
        }

        private static void SetPBR(Material m, float smoothness, float metallic, float normalScale)
        {
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", normalScale);
        }

        private static void BuildRoomGeometry(Transform parent, RoomDefinition room, List<DoorwayConnection> allRoomConnections, Dictionary<string, Material> mats)
        {
            var roomGo = new GameObject($"Room_{room.RoomId}_{room.DisplayName.Replace(" ", "")}");
            roomGo.transform.SetParent(parent);

            float yFloor = room.FloorIndex * 5.0f;
            float height = room.Bounds.size.y;
            Vector3 center = room.Bounds.center;
            Vector3 size = room.Bounds.size;

            // Resolve Room Styling Materials
            Material floorMat = null;
            if (room.Styling != null && !string.IsNullOrEmpty(room.Styling.FloorMatKey) && mats != null)
                mats.TryGetValue(room.Styling.FloorMatKey, out floorMat);
            if (floorMat == null && mats != null) mats.TryGetValue("WoodMahogany", out floorMat);

            Material ceilingMat = null;
            if (room.Styling != null && !string.IsNullOrEmpty(room.Styling.CeilingMatKey) && mats != null)
                mats.TryGetValue(room.Styling.CeilingMatKey, out ceilingMat);
            if (ceilingMat == null && mats != null) mats.TryGetValue("WoodMahogany", out ceilingMat);

            Material wallUpperMat = null;
            if (room.Styling != null && !string.IsNullOrEmpty(room.Styling.WallpaperMatKey) && mats != null)
                mats.TryGetValue(room.Styling.WallpaperMatKey, out wallUpperMat);
            if (wallUpperMat == null && mats != null) mats.TryGetValue("WallpaperEmerald", out wallUpperMat);

            Material wallLowerMat = null;
            if (room.Styling != null && !string.IsNullOrEmpty(room.Styling.WainscotMatKey) && mats != null)
                mats.TryGetValue(room.Styling.WainscotMatKey, out wallLowerMat);
            if (wallLowerMat == null && mats != null) mats.TryGetValue("WoodMahogany", out wallLowerMat);

            Material brassMat = null;
            if (mats != null) mats.TryGetValue("BrassGold", out brassMat);

            // 1. Room Floor Slabs
            bool isUpperCorridor = room.FloorIndex > 0 &&
                (room.Type == RoomType.UpperLanding || room.Type == RoomType.Floor2Promenade || room.Type == RoomType.Floor3SkyFoyer);

            if (isUpperCorridor)
            {
                // Exact architectural floor framing leaving wide 2.0m stairwell (X: 3.6-11.2, Z: -2.65-0.95)
                // and elevator shaft (X: 12.75-15.35, Z: -1.35-1.35) 100% unobstructed

                // 1A. North walkway floor (X: -4.0 to 12.75, Z: 0.95 to 3.0) - strictly disjoint from NorthElevatorSide
                var floorNorth = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floorNorth.name = "Floor_Slab_NorthWalkway";
                floorNorth.transform.SetParent(roomGo.transform);
                floorNorth.transform.position = new Vector3(4.375f, yFloor - 0.11f, 1.975f);
                floorNorth.transform.localScale = new Vector3(16.75f, 0.22f, 2.05f);
                var fRendN = floorNorth.GetComponent<Renderer>();
                if (fRendN != null && floorMat != null) fRendN.sharedMaterial = floorMat;

                // 1B. West floor slab (X: -4.0 to 3.6, Z: -3.0 to 0.95) - strictly disjoint from stair atrium & Landing_Floor2
                var floorWest = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floorWest.name = "Floor_Slab_WestLanding";
                floorWest.transform.SetParent(roomGo.transform);
                floorWest.transform.position = new Vector3(-0.2f, yFloor - 0.11f, -1.025f);
                floorWest.transform.localScale = new Vector3(7.6f, 0.22f, 3.95f);
                var fRendW = floorWest.GetComponent<Renderer>();
                if (fRendW != null && floorMat != null) fRendW.sharedMaterial = floorMat;

                // 1C. East landing floor in front of elevator (X: 11.20 to 12.75) - strictly clear of elevator shaft (X >= 12.75)!
                if (room.FloorIndex == 2)
                {
                    var floorEast = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    floorEast.name = "Floor_Slab_EastLanding";
                    floorEast.transform.SetParent(roomGo.transform);
                    floorEast.transform.position = new Vector3(11.975f, yFloor - 0.11f, -1.025f);
                    floorEast.transform.localScale = new Vector3(1.55f, 0.22f, 3.95f);
                    var fRendE = floorEast.GetComponent<Renderer>();
                    if (fRendE != null && floorMat != null) fRendE.sharedMaterial = floorMat;
                }
                else
                {
                    // Floors 1 & 3: Landing_Floor1 / Landing_Floor3 occupy X:[11.20, 12.75], Z:[-2.60, 0.70]
                    // Add strictly disjoint North and South filler strips so there is zero gap and zero overlap
                    var floorEastN = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    floorEastN.name = "Floor_Slab_EastLandingNorthStrip";
                    floorEastN.transform.SetParent(roomGo.transform);
                    floorEastN.transform.position = new Vector3(11.975f, yFloor - 0.11f, 0.825f);
                    floorEastN.transform.localScale = new Vector3(1.55f, 0.22f, 0.25f);
                    if (floorEastN.GetComponent<Renderer>() != null && floorMat != null) floorEastN.GetComponent<Renderer>().sharedMaterial = floorMat;

                    var floorEastS = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    floorEastS.name = "Floor_Slab_EastLandingSouthStrip";
                    floorEastS.transform.SetParent(roomGo.transform);
                    floorEastS.transform.position = new Vector3(11.975f, yFloor - 0.11f, -2.80f);
                    floorEastS.transform.localScale = new Vector3(1.55f, 0.22f, 0.40f);
                    if (floorEastS.GetComponent<Renderer>() != null && floorMat != null) floorEastS.GetComponent<Renderer>().sharedMaterial = floorMat;
                }

                // 1D. North perimeter walkway alongside elevator (X: 12.75 to 16.0, Z: 1.35 to 3.0)
                var floorElevN = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floorElevN.name = "Floor_Slab_NorthElevatorSide";
                floorElevN.transform.SetParent(roomGo.transform);
                floorElevN.transform.position = new Vector3(14.375f, yFloor - 0.11f, 2.175f);
                floorElevN.transform.localScale = new Vector3(3.25f, 0.22f, 1.65f);
                if (floorElevN.GetComponent<Renderer>() != null && floorMat != null) floorElevN.GetComponent<Renderer>().sharedMaterial = floorMat;

                // 1E. South perimeter walkway alongside elevator & Housekeeping entrance (X: 12.75 to 16.0, Z: -3.0 to -1.35)
                // Stops cleanly at Z = -3.0 (south rooms) and Z = -1.35 (elevator shaft) - zero overlap!
                var floorElevS = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floorElevS.name = "Floor_Slab_SouthElevatorSide";
                floorElevS.transform.SetParent(roomGo.transform);
                floorElevS.transform.position = new Vector3(14.375f, yFloor - 0.11f, -2.175f);
                floorElevS.transform.localScale = new Vector3(3.25f, 0.22f, 1.65f);
                if (floorElevS.GetComponent<Renderer>() != null && floorMat != null) floorElevS.GetComponent<Renderer>().sharedMaterial = floorMat;

                // 1F. East shaft perimeter border (X: 15.35 to 16.0, Z: -1.35 to 1.35)
                var floorShaftE = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floorShaftE.name = "Floor_Slab_EastShaftPerimeter";
                floorShaftE.transform.SetParent(roomGo.transform);
                floorShaftE.transform.position = new Vector3(15.675f, yFloor - 0.11f, 0f);
                floorShaftE.transform.localScale = new Vector3(0.65f, 0.22f, 2.70f);
                if (floorShaftE.GetComponent<Renderer>() != null && floorMat != null) floorShaftE.GetComponent<Renderer>().sharedMaterial = floorMat;

                // 1G. South stair margin border under south wall (X: 3.6 to 11.2, Z: -3.0 to -2.60)
                var floorStairMargin = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floorStairMargin.name = "Floor_Slab_SouthStairMargin";
                floorStairMargin.transform.SetParent(roomGo.transform);
                floorStairMargin.transform.position = new Vector3(7.4f, yFloor - 0.11f, -2.80f);
                floorStairMargin.transform.localScale = new Vector3(7.6f, 0.22f, 0.40f);
                if (floorStairMargin.GetComponent<Renderer>() != null && floorMat != null) floorStairMargin.GetComponent<Renderer>().sharedMaterial = floorMat;

                // 1H. Protective Art Deco Brass Balustrades along upper corridor voids (Never blocks stair landing entry or intersects flights!)
                // Floor 1 trims east end to X=10.05 so the passage between elevator & staircase is wide and effortless;
                // Floor 3 extends to X=11.20 to form a closed L-corner with StairAtrium_EastVoidRailing around the Track-B void.
                float guardEndX = room.FloorIndex == 1 ? 10.05f : (room.FloorIndex == 3 ? 11.20f : 10.60f);
                BuildMezzanineBalustrade(roomGo.transform, new Vector3(3.6f, yFloor, 0.95f), new Vector3(guardEndX, yFloor, 0.95f), wallLowerMat, brassMat, "StairAtrium_GuardRailing");
                if (room.FloorIndex == 1 || room.FloorIndex == 3)
                {
                    BuildMezzanineBalustrade(roomGo.transform, new Vector3(3.6f, yFloor, -2.60f), new Vector3(3.6f, yFloor, 0.95f), wallLowerMat, brassMat, "StairAtrium_WestRailing");
                }
                if (room.FloorIndex == 2)
                {
                    BuildMezzanineBalustrade(roomGo.transform, new Vector3(11.2f, yFloor, -2.60f), new Vector3(11.2f, yFloor, 0.95f), wallLowerMat, brassMat, "StairAtrium_EastRailing");
                }
                if (room.FloorIndex == 3)
                {
                    // Guard the remaining South & North-East stairwell void edges on the top floor without blocking Flight_Floor2_to_3 arrival (Z in [-2.55, -0.95]).
                    // Start at Z = -0.82 so Balustrade_Newel_Start stays cleanly clear of Flight_Floor2_to_3_Newel_Top (Z = -0.91) and meets StairAtrium_GuardRailing at (11.2, y, +0.95).
                    BuildMezzanineBalustrade(roomGo.transform, new Vector3(3.6f, yFloor, -2.60f), new Vector3(11.2f, yFloor, -2.60f), wallLowerMat, brassMat, "StairAtrium_SouthRailing");
                    BuildMezzanineBalustrade(roomGo.transform, new Vector3(11.2f, yFloor, -0.82f), new Vector3(11.2f, yFloor, 0.95f), wallLowerMat, brassMat, "StairAtrium_EastVoidRailing");
                }
                BuildMezzanineBalustrade(roomGo.transform, new Vector3(12.75f, yFloor, 1.35f), new Vector3(15.35f, yFloor, 1.35f), wallLowerMat, brassMat, "ElevatorShaft_NorthRailing");
                BuildMezzanineBalustrade(roomGo.transform, new Vector3(12.75f, yFloor, -1.35f), new Vector3(15.35f, yFloor, -1.35f), wallLowerMat, brassMat, "ElevatorShaft_SouthRailing");
                BuildMezzanineBalustrade(roomGo.transform, new Vector3(15.35f, yFloor, -1.35f), new Vector3(15.35f, yFloor, 1.35f), wallLowerMat, brassMat, "ElevatorShaft_EastRailing");
            }
            else if (room.Type == RoomType.GroundCorridor)
            {
                // GroundCorridor bounds: X:[8,16], Z:[-6,6]. Partition floor cleanly around elevator pit X:[12.75,15.35], Z:[-1.35,1.35]
                var gcFloorW = GameObject.CreatePrimitive(PrimitiveType.Cube);
                gcFloorW.name = "Floor_Slab_GroundWest";
                gcFloorW.transform.SetParent(roomGo.transform);
                gcFloorW.transform.position = new Vector3(10.375f, yFloor - 0.11f, 0f);
                gcFloorW.transform.localScale = new Vector3(4.75f, 0.22f, 12.0f);
                if (gcFloorW.GetComponent<Renderer>() != null && floorMat != null) gcFloorW.GetComponent<Renderer>().sharedMaterial = floorMat;

                var gcFloorN = GameObject.CreatePrimitive(PrimitiveType.Cube);
                gcFloorN.name = "Floor_Slab_GroundNorth";
                gcFloorN.transform.SetParent(roomGo.transform);
                gcFloorN.transform.position = new Vector3(14.375f, yFloor - 0.11f, 3.675f);
                gcFloorN.transform.localScale = new Vector3(3.25f, 0.22f, 4.65f);
                if (gcFloorN.GetComponent<Renderer>() != null && floorMat != null) gcFloorN.GetComponent<Renderer>().sharedMaterial = floorMat;

                var gcFloorS = GameObject.CreatePrimitive(PrimitiveType.Cube);
                gcFloorS.name = "Floor_Slab_GroundSouth";
                gcFloorS.transform.SetParent(roomGo.transform);
                gcFloorS.transform.position = new Vector3(14.375f, yFloor - 0.11f, -3.675f);
                gcFloorS.transform.localScale = new Vector3(3.25f, 0.22f, 4.65f);
                if (gcFloorS.GetComponent<Renderer>() != null && floorMat != null) gcFloorS.GetComponent<Renderer>().sharedMaterial = floorMat;

                var gcFloorE = GameObject.CreatePrimitive(PrimitiveType.Cube);
                gcFloorE.name = "Floor_Slab_GroundEastShaftEdge";
                gcFloorE.transform.SetParent(roomGo.transform);
                gcFloorE.transform.position = new Vector3(15.675f, yFloor - 0.11f, 0f);
                gcFloorE.transform.localScale = new Vector3(0.65f, 0.22f, 2.70f);
                if (gcFloorE.GetComponent<Renderer>() != null && floorMat != null) gcFloorE.GetComponent<Renderer>().sharedMaterial = floorMat;

                // Recessed dark slate elevator shaft pit floor (top Y = -0.35m, zero Z-fighting with cabin deck at Y = 0.00m)
                Material pitMat = GetMaterial(mats, "FloorSlate", new Color(0.10f, 0.11f, 0.13f));
                var shaftPit = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shaftPit.name = "Elevator_ShaftPitFloor";
                shaftPit.transform.SetParent(roomGo.transform);
                shaftPit.transform.position = new Vector3(14.05f, -0.45f, 0f);
                shaftPit.transform.localScale = new Vector3(2.60f, 0.20f, 2.70f);
                if (shaftPit.GetComponent<Renderer>() != null && pitMat != null) shaftPit.GetComponent<Renderer>().sharedMaterial = pitMat;

                // Ground Floor Elevator Shaft Side Guardrails
                BuildMezzanineBalustrade(roomGo.transform, new Vector3(12.75f, yFloor, 1.35f), new Vector3(15.35f, yFloor, 1.35f), wallLowerMat, brassMat, "ElevatorShaft_NorthRailing_G");
                BuildMezzanineBalustrade(roomGo.transform, new Vector3(12.75f, yFloor, -1.35f), new Vector3(15.35f, yFloor, -1.35f), wallLowerMat, brassMat, "ElevatorShaft_SouthRailing_G");
                BuildMezzanineBalustrade(roomGo.transform, new Vector3(15.35f, yFloor, -1.35f), new Vector3(15.35f, yFloor, 1.35f), wallLowerMat, brassMat, "ElevatorShaft_EastRailing_G");
            }
            else
            {
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.name = "Floor_Slab";
                floor.transform.SetParent(roomGo.transform);
                floor.transform.position = new Vector3(center.x, yFloor - 0.11f, center.z);
                floor.transform.localScale = new Vector3(size.x, 0.22f, size.z);
                var floorRend = floor.GetComponent<Renderer>();
                if (floorRend != null && floorMat != null) floorRend.sharedMaterial = floorMat;

                // Grand Hotel Main Entrance Double Doorway on South wall of Grand Marble Lobby
                if (room.Type == RoomType.Lobby)
                {
                    BuildHotelMainEntrancePortal(roomGo.transform, new Vector3(1.0f, yFloor, -5.82f), wallLowerMat, brassMat);
                }
            }

            // 2. Room Ceiling Slab (thickness 0.24m -> [yFloor+4.50, yFloor+4.74], leaving a clean 4cm plenum below floor above [yFloor+4.78, yFloor+5.00])
            float ceilCenterY = yFloor + height + 0.12f;
            float ceilThick = 0.24f;
            if (room.Type == RoomType.Lobby)
            {
                // Floor 0 Lobby: Cutout for Stair Flight 0 rising into Floor 1 (X: 3.8 to 8.0, Z: -2.65 to 0.05)
                var ceilN = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ceilN.name = "Ceiling_Slab_North";
                ceilN.transform.SetParent(roomGo.transform);
                ceilN.transform.position = new Vector3(0f, ceilCenterY, 3.025f);
                ceilN.transform.localScale = new Vector3(16f, ceilThick, 5.95f);
                if (ceilN.GetComponent<Renderer>() != null && ceilingMat != null) ceilN.GetComponent<Renderer>().sharedMaterial = ceilingMat;

                var ceilSW = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ceilSW.name = "Ceiling_Slab_SouthWest";
                ceilSW.transform.SetParent(roomGo.transform);
                ceilSW.transform.position = new Vector3(-2.1f, ceilCenterY, -2.975f);
                ceilSW.transform.localScale = new Vector3(11.8f, ceilThick, 6.05f);
                if (ceilSW.GetComponent<Renderer>() != null && ceilingMat != null) ceilSW.GetComponent<Renderer>().sharedMaterial = ceilingMat;

                var ceilSMargin = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ceilSMargin.name = "Ceiling_Slab_SouthMargin";
                ceilSMargin.transform.SetParent(roomGo.transform);
                ceilSMargin.transform.position = new Vector3(5.9f, ceilCenterY, -4.325f);
                ceilSMargin.transform.localScale = new Vector3(4.2f, ceilThick, 3.35f);
                if (ceilSMargin.GetComponent<Renderer>() != null && ceilingMat != null) ceilSMargin.GetComponent<Renderer>().sharedMaterial = ceilingMat;
            }
            else if (room.Type == RoomType.GroundCorridor)
            {
                // Floor 0 Corridor: Strictly disjoint ceiling slabs around Stair Opening (X:[8.0,11.4], Z:[-2.65,0.05]) & Elevator Shaft (X:[12.75,15.35], Z:[-1.35,1.35])
                var ceilN = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ceilN.name = "Ceiling_Slab_North";
                ceilN.transform.SetParent(roomGo.transform);
                ceilN.transform.position = new Vector3(10.375f, ceilCenterY, 3.675f);
                ceilN.transform.localScale = new Vector3(4.75f, ceilThick, 4.65f);
                if (ceilN.GetComponent<Renderer>() != null && ceilingMat != null) ceilN.GetComponent<Renderer>().sharedMaterial = ceilingMat;

                var ceilW = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ceilW.name = "Ceiling_Slab_West";
                ceilW.transform.SetParent(roomGo.transform);
                ceilW.transform.position = new Vector3(10.375f, ceilCenterY, 0.7f);
                ceilW.transform.localScale = new Vector3(4.75f, ceilThick, 1.3f);
                if (ceilW.GetComponent<Renderer>() != null && ceilingMat != null) ceilW.GetComponent<Renderer>().sharedMaterial = ceilingMat;

                var ceilS = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ceilS.name = "Ceiling_Slab_South";
                ceilS.transform.SetParent(roomGo.transform);
                ceilS.transform.position = new Vector3(10.375f, ceilCenterY, -4.325f);
                ceilS.transform.localScale = new Vector3(4.75f, ceilThick, 3.35f);
                if (ceilS.GetComponent<Renderer>() != null && ceilingMat != null) ceilS.GetComponent<Renderer>().sharedMaterial = ceilingMat;

                var ceilElevN = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ceilElevN.name = "Ceiling_Slab_ElevatorN";
                ceilElevN.transform.SetParent(roomGo.transform);
                ceilElevN.transform.position = new Vector3(14.375f, ceilCenterY, 3.675f);
                ceilElevN.transform.localScale = new Vector3(3.25f, ceilThick, 4.65f);
                if (ceilElevN.GetComponent<Renderer>() != null && ceilingMat != null) ceilElevN.GetComponent<Renderer>().sharedMaterial = ceilingMat;

                var ceilElevS = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ceilElevS.name = "Ceiling_Slab_ElevatorS";
                ceilElevS.transform.SetParent(roomGo.transform);
                ceilElevS.transform.position = new Vector3(14.375f, ceilCenterY, -3.675f);
                ceilElevS.transform.localScale = new Vector3(3.25f, ceilThick, 4.65f);
                if (ceilElevS.GetComponent<Renderer>() != null && ceilingMat != null) ceilElevS.GetComponent<Renderer>().sharedMaterial = ceilingMat;

                var ceilShaftE = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ceilShaftE.name = "Ceiling_Slab_ShaftE";
                ceilShaftE.transform.SetParent(roomGo.transform);
                ceilShaftE.transform.position = new Vector3(15.675f, ceilCenterY, 0f);
                ceilShaftE.transform.localScale = new Vector3(0.65f, ceilThick, 2.70f);
                if (ceilShaftE.GetComponent<Renderer>() != null && ceilingMat != null) ceilShaftE.GetComponent<Renderer>().sharedMaterial = ceilingMat;
            }
            else if (isUpperCorridor)
            {
                // Floors 1, 2, 3 Upper Corridors: Strictly disjoint ceiling slabs matching floor cutout partition
                var ceilWalkway = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ceilWalkway.name = "Ceiling_Slab_Walkway";
                ceilWalkway.transform.SetParent(roomGo.transform);
                ceilWalkway.transform.position = new Vector3(4.375f, ceilCenterY, 1.975f);
                ceilWalkway.transform.localScale = new Vector3(16.75f, ceilThick, 2.05f);
                if (ceilWalkway.GetComponent<Renderer>() != null && ceilingMat != null) ceilWalkway.GetComponent<Renderer>().sharedMaterial = ceilingMat;

                var ceilWest = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ceilWest.name = "Ceiling_Slab_WestLanding";
                ceilWest.transform.SetParent(roomGo.transform);
                ceilWest.transform.position = new Vector3(-0.2f, ceilCenterY, -1.025f);
                ceilWest.transform.localScale = new Vector3(7.6f, ceilThick, 3.95f);
                if (ceilWest.GetComponent<Renderer>() != null && ceilingMat != null) ceilWest.GetComponent<Renderer>().sharedMaterial = ceilingMat;

                var ceilEast = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ceilEast.name = "Ceiling_Slab_EastVestibule";
                ceilEast.transform.SetParent(roomGo.transform);
                ceilEast.transform.position = new Vector3(11.975f, ceilCenterY, -1.025f);
                ceilEast.transform.localScale = new Vector3(1.55f, ceilThick, 3.95f);
                if (ceilEast.GetComponent<Renderer>() != null && ceilingMat != null) ceilEast.GetComponent<Renderer>().sharedMaterial = ceilingMat;

                var ceilStairS = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ceilStairS.name = "Ceiling_Slab_SouthStairMargin";
                ceilStairS.transform.SetParent(roomGo.transform);
                ceilStairS.transform.position = new Vector3(7.4f, ceilCenterY, -2.80f);
                ceilStairS.transform.localScale = new Vector3(7.6f, ceilThick, 0.40f);
                if (ceilStairS.GetComponent<Renderer>() != null && ceilingMat != null) ceilStairS.GetComponent<Renderer>().sharedMaterial = ceilingMat;

                var ceilElevN = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ceilElevN.name = "Ceiling_Slab_ElevatorN";
                ceilElevN.transform.SetParent(roomGo.transform);
                ceilElevN.transform.position = new Vector3(14.375f, ceilCenterY, 2.175f);
                ceilElevN.transform.localScale = new Vector3(3.25f, ceilThick, 1.65f);
                if (ceilElevN.GetComponent<Renderer>() != null && ceilingMat != null) ceilElevN.GetComponent<Renderer>().sharedMaterial = ceilingMat;

                var ceilElevS = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ceilElevS.name = "Ceiling_Slab_ElevatorS";
                ceilElevS.transform.SetParent(roomGo.transform);
                ceilElevS.transform.position = new Vector3(14.375f, ceilCenterY, -2.175f);
                ceilElevS.transform.localScale = new Vector3(3.25f, ceilThick, 1.65f);
                if (ceilElevS.GetComponent<Renderer>() != null && ceilingMat != null) ceilElevS.GetComponent<Renderer>().sharedMaterial = ceilingMat;

                var ceilShaftE = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ceilShaftE.name = "Ceiling_Slab_ShaftE";
                ceilShaftE.transform.SetParent(roomGo.transform);
                ceilShaftE.transform.position = new Vector3(15.675f, ceilCenterY, 0f);
                ceilShaftE.transform.localScale = new Vector3(0.65f, ceilThick, 2.70f);
                if (ceilShaftE.GetComponent<Renderer>() != null && ceilingMat != null) ceilShaftE.GetComponent<Renderer>().sharedMaterial = ceilingMat;

                if (room.FloorIndex == 3)
                {
                    // Floor 3 Roof: Solid Roof Cap sealing the elevator shaft top (X: 12.75 to 15.35, Z: -1.35 to 1.35)
                    var ceilElevRoof = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    ceilElevRoof.name = "Ceiling_Slab_ElevatorRoofCap";
                    ceilElevRoof.transform.SetParent(roomGo.transform);
                    ceilElevRoof.transform.position = new Vector3(14.05f, ceilCenterY, 0f);
                    ceilElevRoof.transform.localScale = new Vector3(2.60f, ceilThick, 2.70f);
                    if (ceilElevRoof.GetComponent<Renderer>() != null && ceilingMat != null) ceilElevRoof.GetComponent<Renderer>().sharedMaterial = ceilingMat;

                    // Solid Roof Cap sealing the central stairwell atrium (disjoint from Walkway, West, East, SouthStairMargin)
                    var ceilStairRoof = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    ceilStairRoof.name = "Ceiling_Slab_StaircaseRoofCap";
                    ceilStairRoof.transform.SetParent(roomGo.transform);
                    ceilStairRoof.transform.position = new Vector3(7.4f, ceilCenterY, -0.825f);
                    ceilStairRoof.transform.localScale = new Vector3(7.6f, ceilThick, 3.55f);
                    if (ceilStairRoof.GetComponent<Renderer>() != null && ceilingMat != null) ceilStairRoof.GetComponent<Renderer>().sharedMaterial = ceilingMat;

                    // Decorative Art Deco Brass Skylight Trim Frame sitting cleanly above the roof cap (no overlap)
                    var skylight = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    skylight.name = "Atrium_Skylight_RoofFrame";
                    skylight.transform.SetParent(roomGo.transform);
                    skylight.transform.position = new Vector3(7.4f, ceilCenterY + 0.19f, -0.825f);
                    skylight.transform.localScale = new Vector3(7.6f, 0.12f, 3.55f);
                    if (skylight.GetComponent<Renderer>() != null && brassMat != null) skylight.GetComponent<Renderer>().sharedMaterial = brassMat;
                }
            }
            else
            {
                var ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ceiling.name = "Ceiling_Slab";
                ceiling.transform.SetParent(roomGo.transform);
                ceiling.transform.position = new Vector3(center.x, ceilCenterY, center.z);
                ceiling.transform.localScale = new Vector3(size.x, ceilThick, size.z);
                var ceilRend = ceiling.GetComponent<Renderer>();
                if (ceilRend != null && ceilingMat != null) ceilRend.sharedMaterial = ceilingMat;
            }

            // 3. Atmospheric Room Point Lights + Architectural Ceiling Pendant Fixtures (Forward+ supports all lights cleanly!)
            Color lightCol = room.Styling != null ? room.Styling.LightColor : new Color(1f, 0.89f, 0.70f);
            float baseInt = room.Styling != null ? room.Styling.LightIntensity : 2.6f;
            float baseRange = room.Styling != null ? room.Styling.LightRange : 16.0f;
            bool isLobby = room.Type == RoomType.Lobby;
            bool needsDualLights = (size.x >= 12f || size.z >= 12f) && !isLobby;

            if (needsDualLights)
            {
                bool longX = size.x >= size.z;
                for (int li = -1; li <= 1; li += 2)
                {
                    Vector3 lPos = longX
                        ? new Vector3(center.x + li * size.x * 0.24f, yFloor + height - 0.68f, center.z)
                        : new Vector3(center.x, yFloor + height - 0.68f, center.z + li * size.z * 0.24f);
                    var lightGo = new GameObject($"{room.RoomId}_PointLight_{(li < 0 ? "A" : "B")}");
                    lightGo.transform.SetParent(roomGo.transform);
                    lightGo.transform.position = lPos;
                    var roomLight = lightGo.AddComponent<Light>();
                    roomLight.type = LightType.Point;
                    roomLight.color = lightCol;
                    roomLight.intensity = Mathf.Clamp(baseInt * 3.6f, 9.5f, 16.0f);
                    roomLight.range = Mathf.Max(16.0f, baseRange + 4.0f);
                    BuildRoomCeilingFixture(roomGo.transform, new Vector3(lPos.x, yFloor + height, lPos.z), brassMat, $"{room.RoomId}_CeilingFixture_{(li < 0 ? "A" : "B")}");
                }
            }
            else
            {
                var lightGo = new GameObject($"{room.RoomId}_PointLight");
                lightGo.transform.SetParent(roomGo.transform);
                lightGo.transform.position = new Vector3(center.x, yFloor + height - 0.72f, center.z);
                var roomLight = lightGo.AddComponent<Light>();
                roomLight.type = LightType.Point;
                roomLight.color = lightCol;
                roomLight.intensity = Mathf.Clamp(baseInt * 5.2f, 13.0f, 24.0f);
                roomLight.range = Mathf.Max(18.0f, baseRange + 6.0f);
                if (!isLobby)
                {
                    BuildRoomCeilingFixture(roomGo.transform, new Vector3(center.x, yFloor + height, center.z), brassMat, $"{room.RoomId}_CeilingFixture");
                }
            }

            // 4. Perimeter Walls with Multi-Doorway Cutouts & Inward Placement
            var conns = allRoomConnections ?? room.Connections;
            BuildWallWithDoorwayCutouts(roomGo.transform, room, conns, WallSide.North, yFloor, height, wallLowerMat, wallUpperMat, brassMat);
            BuildWallWithDoorwayCutouts(roomGo.transform, room, conns, WallSide.South, yFloor, height, wallLowerMat, wallUpperMat, brassMat);
            BuildWallWithDoorwayCutouts(roomGo.transform, room, conns, WallSide.West, yFloor, height, wallLowerMat, wallUpperMat, brassMat);
            BuildWallWithDoorwayCutouts(roomGo.transform, room, conns, WallSide.East, yFloor, height, wallLowerMat, wallUpperMat, brassMat);
        }

        private static void BuildWallWithDoorwayCutouts(Transform parent, RoomDefinition room, List<DoorwayConnection> allRoomConnections, WallSide side,
            float yFloor, float height, Material lowerMat, Material upperMat, Material trimMat)
        {
            Vector3 center = room.Bounds.center;
            Vector3 size = room.Bounds.size;
            float halfX = size.x * 0.5f;
            float halfZ = size.z * 0.5f;
            float wallThickness = 0.20f;
            float halfThick = wallThickness * 0.5f;

            // Gather ALL doorway connections on this wall (bidirectional across adjoining rooms)
            var wallConns = new List<DoorwayConnection>();
            var sourceConns = allRoomConnections ?? room.Connections;
            foreach (var conn in sourceConns)
            {
                if (side == WallSide.North && Mathf.Abs(conn.WorldPosition.z - (center.z + halfZ)) < 1.0f && conn.WorldPosition.x >= center.x - halfX - 0.5f && conn.WorldPosition.x <= center.x + halfX + 0.5f)
                {
                    wallConns.Add(conn);
                }
                else if (side == WallSide.South && Mathf.Abs(conn.WorldPosition.z - (center.z - halfZ)) < 1.0f && conn.WorldPosition.x >= center.x - halfX - 0.5f && conn.WorldPosition.x <= center.x + halfX + 0.5f)
                {
                    wallConns.Add(conn);
                }
                else if (side == WallSide.West && Mathf.Abs(conn.WorldPosition.x - (center.x - halfX)) < 1.0f && conn.WorldPosition.z >= center.z - halfZ - 0.5f && conn.WorldPosition.z <= center.z + halfZ + 0.5f)
                {
                    wallConns.Add(conn);
                }
                else if (side == WallSide.East && Mathf.Abs(conn.WorldPosition.x - (center.x + halfX)) < 1.0f && conn.WorldPosition.z >= center.z - halfZ - 0.5f && conn.WorldPosition.z <= center.z + halfZ + 0.5f)
                {
                    wallConns.Add(conn);
                }
            }

            string sideName = $"Wall_{side}";

            if (side == WallSide.North || side == WallSide.South)
            {
                // Inward wall placement: offset inward so adjacent partition walls sit back-to-back at boundary with ZERO overlap
                float wallZ = side == WallSide.North ? (center.z + halfZ - halfThick) : (center.z - halfZ + halfThick);
                float minX = center.x - halfX;
                float maxX = center.x + halfX;

                // Sort doorways from West to East (ascending X)
                wallConns.Sort((a, b) => a.WorldPosition.x.CompareTo(b.WorldPosition.x));

                if (wallConns.Count == 0)
                {
                    BuildSolidWallSection(parent,
                        new Vector3(center.x, yFloor + height * 0.5f, wallZ),
                        new Vector3(size.x, height, wallThickness),
                        lowerMat, upperMat, trimMat, sideName);
                    return;
                }

                float currX = minX;
                for (int i = 0; i < wallConns.Count; i++)
                {
                    var conn = wallConns[i];
                    bool isStairArch = conn.DoorDisplayName.Contains("Grand Staircase Open Archway") || conn.ConnectionId.Contains("staircase");
                    float doorOpeningHeight = isStairArch ? height : 2.8f;
                    float lintelHeight = height - doorOpeningHeight;
                    float doorX = conn.WorldPosition.x;
                    float doorWidth;
                    if (isStairArch)
                    {
                        doorWidth = 3.60f;
                    }
                    else if (conn.ConnectionId == "conn_lobby_corridor")
                    {
                        doorWidth = 2.40f;
                    }
                    else
                    {
                        doorWidth = (conn.DoorDisplayName.Contains("Archway") || conn.DoorDisplayName.Contains("Double") || conn.DoorDisplayName.Contains("French")) ? 3.4f : 2.2f;
                    }
                    float doorLeft = doorX - doorWidth * 0.5f;
                    float doorRight = doorX + doorWidth * 0.5f;

                    // Wall segment before door
                    float segWidth = doorLeft - currX;
                    if (segWidth > 0.15f)
                    {
                        float segCenterX = currX + segWidth * 0.5f;
                        BuildSolidWallSection(parent,
                            new Vector3(segCenterX, yFloor + height * 0.5f, wallZ),
                            new Vector3(segWidth, height, wallThickness),
                            lowerMat, upperMat, trimMat, $"{sideName}_Segment_{i}");
                    }

                    // Overhead lintel header
                    if (lintelHeight > 0.1f)
                    {
                        string lintelName = wallConns.Count == 1 ? $"{sideName}_DoorLintel" : $"{sideName}_DoorLintel_{i}";
                        BuildLintelWallSection(parent,
                            new Vector3(doorX, yFloor + doorOpeningHeight + lintelHeight * 0.5f, wallZ),
                            new Vector3(doorWidth, lintelHeight, wallThickness),
                            upperMat, lintelName);
                    }

                    currX = doorRight;
                }

                // Final wall segment after last door
                float finalWidth = maxX - currX;
                if (finalWidth > 0.15f)
                {
                    float finalCenterX = currX + finalWidth * 0.5f;
                    BuildSolidWallSection(parent,
                        new Vector3(finalCenterX, yFloor + height * 0.5f, wallZ),
                        new Vector3(finalWidth, height, wallThickness),
                        lowerMat, upperMat, trimMat, $"{sideName}_Segment_End");
                }
            }
            else // West or East Wall
            {
                // Inward wall placement: offset inward so adjacent partition walls sit back-to-back at boundary with ZERO overlap
                float wallX = side == WallSide.West ? (center.x - halfX + halfThick) : (center.x + halfX - halfThick);
                float minZ = center.z - halfZ;
                float maxZ = center.z + halfZ;

                // Sort doorways from South to North (ascending Z)
                wallConns.Sort((a, b) => a.WorldPosition.z.CompareTo(b.WorldPosition.z));

                if (wallConns.Count == 0)
                {
                    BuildSolidWallSection(parent,
                        new Vector3(wallX, yFloor + height * 0.5f, center.z),
                        new Vector3(wallThickness, height, size.z),
                        lowerMat, upperMat, trimMat, sideName);
                    return;
                }

                float currZ = minZ;
                for (int i = 0; i < wallConns.Count; i++)
                {
                    var conn = wallConns[i];
                    bool isStairArch = conn.DoorDisplayName.Contains("Grand Staircase Open Archway") || conn.ConnectionId.Contains("staircase");
                    float doorOpeningHeight = isStairArch ? height : 2.8f;
                    float lintelHeight = height - doorOpeningHeight;
                    float doorZ = conn.WorldPosition.z;
                    float doorWidth;
                    if (isStairArch)
                    {
                        doorWidth = 3.60f;
                    }
                    else if (conn.ConnectionId == "conn_lobby_corridor")
                    {
                        doorWidth = 2.40f;
                    }
                    else
                    {
                        doorWidth = (conn.DoorDisplayName.Contains("Archway") || conn.DoorDisplayName.Contains("Double") || conn.DoorDisplayName.Contains("French")) ? 3.4f : 2.2f;
                    }
                    float doorSouth = doorZ - doorWidth * 0.5f;
                    float doorNorth = doorZ + doorWidth * 0.5f;

                    // Wall segment before door
                    float segLength = doorSouth - currZ;
                    if (segLength > 0.15f)
                    {
                        float segCenterZ = currZ + segLength * 0.5f;
                        BuildSolidWallSection(parent,
                            new Vector3(wallX, yFloor + height * 0.5f, segCenterZ),
                            new Vector3(wallThickness, height, segLength),
                            lowerMat, upperMat, trimMat, $"{sideName}_Segment_{i}");
                    }

                    // Overhead lintel header
                    if (lintelHeight > 0.1f)
                    {
                        string lintelName = wallConns.Count == 1 ? $"{sideName}_DoorLintel" : $"{sideName}_DoorLintel_{i}";
                        BuildLintelWallSection(parent,
                            new Vector3(wallX, yFloor + doorOpeningHeight + lintelHeight * 0.5f, doorZ),
                            new Vector3(wallThickness, lintelHeight, doorWidth),
                            upperMat, lintelName);
                    }

                    currZ = doorNorth;
                }

                // Final wall segment after last door
                float finalLength = maxZ - currZ;
                if (finalLength > 0.15f)
                {
                    float finalCenterZ = currZ + finalLength * 0.5f;
                    BuildSolidWallSection(parent,
                        new Vector3(wallX, yFloor + height * 0.5f, finalCenterZ),
                        new Vector3(wallThickness, height, finalLength),
                        lowerMat, upperMat, trimMat, $"{sideName}_Segment_End");
                }
            }
        }

        private static void BuildLintelWallSection(Transform parent, Vector3 center, Vector3 size,
            Material upperMat, string name)
        {
            var lintelGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lintelGo.name = name;
            lintelGo.transform.SetParent(parent);
            lintelGo.transform.position = center;
            lintelGo.transform.localScale = size;
            var rend = lintelGo.GetComponent<Renderer>();
            if (rend != null && upperMat != null) rend.sharedMaterial = upperMat;
            var col = lintelGo.GetComponent<BoxCollider>();
            if (col != null) col.isTrigger = false;
        }

        private static void BuildSolidWallSection(Transform parent, Vector3 center, Vector3 size,
            Material lowerMat, Material upperMat, Material trimMat, string name)
        {
            var wallRoot = new GameObject(name);
            wallRoot.transform.SetParent(parent);
            wallRoot.transform.position = center;

            bool isXLong = size.x >= size.z;
            float lowerHeight = 1.56f;
            float trimHeight = 0.08f;
            float upperHeight = Mathf.Max(0.1f, size.y - lowerHeight - trimHeight);
            float thickness = isXLong ? size.z : size.x;
            float length = isXLong ? size.x : size.z;

            // Lower Wainscoting (Solid Box Collider)
            var lower = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lower.name = $"{name}_Wainscoting";
            lower.transform.SetParent(wallRoot.transform);
            lower.transform.localPosition = new Vector3(0f, -size.y * 0.5f + lowerHeight * 0.5f, 0f);
            lower.transform.localScale = isXLong
                ? new Vector3(length, lowerHeight, thickness)
                : new Vector3(thickness, lowerHeight, length);
            var lowerRend = lower.GetComponent<Renderer>();
            if (lowerRend != null && lowerMat != null) lowerRend.sharedMaterial = lowerMat;

            // Brass Trim (Chair Rail) - exactly fits between lower and upper with zero vertical overlap and flush partition thickness
            var trim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            trim.name = $"{name}_ChairRail";
            trim.transform.SetParent(wallRoot.transform);
            trim.transform.localPosition = new Vector3(0f, -size.y * 0.5f + lowerHeight + trimHeight * 0.5f, 0f);
            trim.transform.localScale = isXLong
                ? new Vector3(length, trimHeight, thickness)
                : new Vector3(thickness, trimHeight, length);
            var trimRend = trim.GetComponent<Renderer>();
            if (trimRend != null && trimMat != null) trimRend.sharedMaterial = trimMat;

            // Upper Wallpaper (Solid Box Collider)
            var upper = GameObject.CreatePrimitive(PrimitiveType.Cube);
            upper.name = $"{name}_Wallpaper";
            upper.transform.SetParent(wallRoot.transform);
            upper.transform.localPosition = new Vector3(0f, -size.y * 0.5f + lowerHeight + trimHeight + upperHeight * 0.5f, 0f);
            upper.transform.localScale = isXLong
                ? new Vector3(length, upperHeight, thickness)
                : new Vector3(thickness, upperHeight, length);
            var upperRend = upper.GetComponent<Renderer>();
            if (upperRend != null && upperMat != null) upperRend.sharedMaterial = upperMat;
        }

        private static void BuildCentralStaircase(Transform parent, Dictionary<string, Material> mats)
        {
            var stairsRoot = new GameObject("Staircase_CentralHub_4Floors");
            stairsRoot.transform.SetParent(parent);

            Material woodMat = GetMaterial(mats, "WoodMahogany", new Color(0.35f, 0.18f, 0.12f));
            Material walnutMat = GetMaterial(mats, "WoodWalnut", new Color(0.28f, 0.16f, 0.10f));
            Material brassMat = GetMaterial(mats, "BrassGold", new Color(0.88f, 0.75f, 0.35f));
            Material carpetMat = GetMaterial(mats, "VelvetGold", new Color(0.65f, 0.12f, 0.15f)); // Rich ruby crimson runner
            Material marbleMat = GetMaterial(mats, "FloorCheckerMarble", new Color(0.92f, 0.90f, 0.85f));

            // Grand 1.6m-Wide Switchback Staircase connecting all 4 floors:
            // Track A at Z = -1.75m (width 1.6m, Z in [-2.55, -0.95]) - Clean 0.35m clearance from South partition wall at Z = -2.90m!
            // Track B at Z = -0.15m (width 1.6m, Z in [-0.95, +0.65])
            // Walkway at Z in [0.95m, 3.0m] is clear and unobstructed on all 4 floors!

            // Flight 0: Floor 0 -> Floor 1 (Track A: X = 4.8 -> 11.2m, Y = 0.0 -> 5.0m, Z = -1.75m, width = 1.6m)
            BuildLandingLight(stairsRoot.transform, new Vector3(6.8f, 3.6f, -1.2f), "StairLight_Floor0");
            BuildStairFlightX(stairsRoot.transform, 4.8f, 0.0f, -1.75f, 5.0f, 6.4f, 20, 1.6f, woodMat, walnutMat, brassMat, carpetMat, "Flight_Floor0_to_1");
            // Stepped mahogany under-stair architectural enclosure closing the hollow triangle beneath Flight 0 (Screenshot 4)
            BuildUnderStairEnclosure(stairsRoot.transform, 4.8f, 0.0f, -1.75f, 5.0f, 6.4f, 1.60f, woodMat, walnutMat, brassMat, "Stair_UnderEnclosure_Floor0");

            // Landing 1 at Floor 1 connecting Track A and Track B (X in [11.20, 12.75], Z in [-2.60, 0.70])
            // Strictly clears elevator shaft (X >= 12.75) and South wall (Z = -2.90)!
            BuildStairLanding(stairsRoot.transform, new Vector3(11.975f, 4.89f, -0.95f), new Vector3(1.55f, 0.22f, 3.30f), woodMat, walnutMat, brassMat, marbleMat, "Landing_Floor1");
            BuildLandingLight(stairsRoot.transform, new Vector3(12.0f, 8.5f, -0.95f), "StairLight_Floor1");

            // Flight 1: Floor 1 -> Floor 2 (Track B: X = 11.2 -> 4.8m, Y = 5.0 -> 10.0m, Z = -0.15f, width = 1.6m)
            BuildStairFlightX(stairsRoot.transform, 11.2f, 5.0f, -0.15f, 5.0f, -6.4f, 20, 1.6f, woodMat, walnutMat, brassMat, carpetMat, "Flight_Floor1_to_2");

            // Landing 2 at Floor 2 connecting Track B and Track A (X in [3.60, 4.80], Z in [-2.60, 0.70])
            // Strictly clears Floor_Slab_WestLanding (X <= 3.60)!
            BuildStairLanding(stairsRoot.transform, new Vector3(4.20f, 9.89f, -0.95f), new Vector3(1.20f, 0.22f, 3.30f), woodMat, walnutMat, brassMat, marbleMat, "Landing_Floor2");
            BuildLandingLight(stairsRoot.transform, new Vector3(4.20f, 13.5f, -0.95f), "StairLight_Floor2");

            // Flight 2: Floor 2 -> Floor 3 (Track A: X = 4.8 -> 11.2m, Y = 10.0 -> 15.0m, Z = -1.75f, width = 1.6m)
            BuildStairFlightX(stairsRoot.transform, 4.8f, 10.0f, -1.75f, 5.0f, 6.4f, 20, 1.6f, woodMat, walnutMat, brassMat, carpetMat, "Flight_Floor2_to_3");

            // Landing 3 at Floor 3 (X in [11.20, 12.75], Z in [-2.60, 0.70]) - strictly clears elevator shaft (X >= 12.75)!
            BuildStairLanding(stairsRoot.transform, new Vector3(11.975f, 14.89f, -0.95f), new Vector3(1.55f, 0.22f, 3.30f), woodMat, walnutMat, brassMat, marbleMat, "Landing_Floor3");
            BuildLandingLight(stairsRoot.transform, new Vector3(12.0f, 18.5f, -0.95f), "StairLight_Floor3");
        }

        private static void BuildLandingLight(Transform parent, Vector3 position, string name)
        {
            var lightGo = new GameObject(name);
            lightGo.transform.SetParent(parent);
            lightGo.transform.position = position;
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.90f, 0.72f);
            l.intensity = 10.5f;
            l.range = 16.5f;
        }

        private static void BuildStairFlightX(Transform parent, float startX, float startY, float posZ,
            float rise, float run, int steps, float width, Material woodMat, Material walnutMat, Material brassMat, Material carpetMat, string name)
        {
            var flightRoot = new GameObject(name);
            flightRoot.transform.SetParent(parent);

            float stepRise = rise / steps;
            float stepRun = run / steps;
            float absRun = Mathf.Abs(stepRun);
            float angle = Mathf.Atan2(rise, Mathf.Abs(run)) * Mathf.Rad2Deg;
            float rotZ = run > 0f ? angle : -angle;
            float midX = startX + run * 0.5f;
            float midY = startY + rise * 0.5f;
            float totalLength = Mathf.Sqrt(rise * rise + run * run);

            // 1. Individual Architectural Steps with Treads, Brass Nosing, and Velvet Carpet Runner
            for (int i = 0; i < steps; i++)
            {
                float x = startX + (i + 0.5f) * stepRun;
                float y = startY + (i + 0.5f) * stepRise;

                // Base Step Block
                var step = GameObject.CreatePrimitive(PrimitiveType.Cube);
                step.name = $"{name}_Step_{i:D2}";
                step.transform.SetParent(flightRoot.transform);
                step.transform.position = new Vector3(x, y, posZ);
                step.transform.localScale = new Vector3(absRun, stepRise, width);
                var rend = step.GetComponent<Renderer>();
                if (rend != null && woodMat != null) rend.sharedMaterial = woodMat;

                // Walnut Step Tread Nosing Lip (slight overhang)
                var tread = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tread.name = $"{name}_Tread_{i:D2}";
                tread.transform.SetParent(step.transform);
                tread.transform.localPosition = new Vector3(0f, 0.5f - 0.015f / stepRise, 0f);
                tread.transform.localScale = new Vector3(1.10f, 0.035f / stepRise, 1.02f);
                var tRend = tread.GetComponent<Renderer>();
                if (tRend != null && walnutMat != null) tRend.sharedMaterial = walnutMat;
                var tCol = tread.GetComponent<Collider>();
                if (tCol != null) DestroySafe(tCol);

                // Polished Brass Front Edge Nosing Strip
                var nosing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                nosing.name = $"{name}_BrassNosing_{i:D2}";
                nosing.transform.SetParent(step.transform);
                float nosingX = (run > 0f ? 0.5f : -0.5f);
                nosing.transform.localPosition = new Vector3(nosingX, 0.5f - 0.02f / stepRise, 0f);
                nosing.transform.localScale = new Vector3(0.12f, 0.045f / stepRise, 1.02f);
                var nRend = nosing.GetComponent<Renderer>();
                if (nRend != null && brassMat != null) nRend.sharedMaterial = brassMat;
                var nCol = nosing.GetComponent<Collider>();
                if (nCol != null) DestroySafe(nCol);

                // Center Plush Carpet Runner
                var runner = GameObject.CreatePrimitive(PrimitiveType.Cube);
                runner.name = $"{name}_Runner_{i:D2}";
                runner.transform.SetParent(step.transform);
                runner.transform.localPosition = new Vector3(0f, 0.5f + 0.008f / stepRise, 0f);
                runner.transform.localScale = new Vector3(1.08f, 0.02f / stepRise, 0.65f);
                var runRend = runner.GetComponent<Renderer>();
                if (runRend != null && carpetMat != null) runRend.sharedMaterial = carpetMat;
                var runCol = runner.GetComponent<Collider>();
                if (runCol != null) DestroySafe(runCol);
            }

            // 2. Solid Hardwood Side Stringers (encloses the stair flight)
            var strLeft = GameObject.CreatePrimitive(PrimitiveType.Cube);
            strLeft.name = $"{name}_Stringer_Left";
            strLeft.transform.SetParent(flightRoot.transform);
            strLeft.transform.position = new Vector3(midX, midY - 0.10f, posZ - width * 0.5f - 0.04f);
            strLeft.transform.rotation = Quaternion.Euler(0f, 0f, rotZ);
            strLeft.transform.localScale = new Vector3(totalLength + 0.25f, 0.35f, 0.08f);
            var slRend = strLeft.GetComponent<Renderer>();
            if (slRend != null && walnutMat != null) slRend.sharedMaterial = walnutMat;
            var slCol = strLeft.GetComponent<Collider>();
            if (slCol != null) DestroySafe(slCol);

            var strRight = GameObject.CreatePrimitive(PrimitiveType.Cube);
            strRight.name = $"{name}_Stringer_Right";
            strRight.transform.SetParent(flightRoot.transform);
            strRight.transform.position = new Vector3(midX, midY - 0.10f, posZ + width * 0.5f + 0.04f);
            strRight.transform.rotation = Quaternion.Euler(0f, 0f, rotZ);
            strRight.transform.localScale = new Vector3(totalLength + 0.25f, 0.35f, 0.08f);
            var srRend = strRight.GetComponent<Renderer>();
            if (srRend != null && walnutMat != null) srRend.sharedMaterial = walnutMat;
            var srCol = strRight.GetComponent<Collider>();
            if (srCol != null) DestroySafe(srCol);

            // 3. Finished Architectural Underside Soffit Ceiling
            var soffit = GameObject.CreatePrimitive(PrimitiveType.Cube);
            soffit.name = $"{name}_Underside_Soffit";
            soffit.transform.SetParent(flightRoot.transform);
            soffit.transform.position = new Vector3(midX, midY - stepRise * 0.5f - 0.05f, posZ);
            soffit.transform.rotation = Quaternion.Euler(0f, 0f, rotZ);
            soffit.transform.localScale = new Vector3(totalLength, 0.06f, width + 0.16f);
            var sofRend = soffit.GetComponent<Renderer>();
            if (sofRend != null && woodMat != null) sofRend.sharedMaterial = woodMat;
            var sofCol = soffit.GetComponent<Collider>();
            if (sofCol != null) DestroySafe(sofCol);

            // 4. Art Deco Balustrade & Polished Handrail along the inner open side (facing atrium)
            float railZ = name.Contains("Floor1_to_2") ? (posZ - width * 0.5f - 0.04f) : (posZ + width * 0.5f + 0.04f);

            var handrail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            handrail.name = $"{name}_Handrail";
            handrail.transform.SetParent(flightRoot.transform);
            handrail.transform.position = new Vector3(midX, midY + 1.05f, railZ);
            handrail.transform.rotation = Quaternion.Euler(0f, 0f, rotZ);
            handrail.transform.localScale = new Vector3(totalLength + 0.1f, 0.09f, 0.10f);
            var hrRend = handrail.GetComponent<Renderer>();
            if (hrRend != null && walnutMat != null) hrRend.sharedMaterial = walnutMat;
            var hrCol = handrail.GetComponent<Collider>();
            if (hrCol != null) DestroySafe(hrCol);

            // Decorative Brass Baluster Spindles along the flight
            int spindleCount = 8;
            for (int s = 0; s <= spindleCount; s++)
            {
                float t = (float)s / spindleCount;
                float sx = startX + t * run;
                float sy = startY + t * rise + 0.52f;
                var spindle = GameObject.CreatePrimitive(PrimitiveType.Cube);
                spindle.name = $"{name}_Baluster_{s:D2}";
                spindle.transform.SetParent(flightRoot.transform);
                spindle.transform.position = new Vector3(sx, sy, railZ);
                spindle.transform.localScale = new Vector3(0.04f, 0.96f, 0.04f);
                var spRend = spindle.GetComponent<Renderer>();
                if (spRend != null && brassMat != null) spRend.sharedMaterial = brassMat;
                var spCol = spindle.GetComponent<Collider>();
                if (spCol != null) DestroySafe(spCol);
            }

            // Sculpted Brass Ball Finial Cap atop bottom newel post
            var newelCap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            newelCap.name = $"{name}_NewelCap_Bottom";
            newelCap.transform.SetParent(flightRoot.transform, false);
            newelCap.transform.position = new Vector3(startX, startY + 1.28f, railZ);
            newelCap.transform.localScale = new Vector3(0.22f, 0.22f, 0.22f);
            if (newelCap.GetComponent<Renderer>() != null && brassMat != null) newelCap.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (newelCap.GetComponent<Collider>() != null) DestroySafe(newelCap.GetComponent<Collider>());

            // Bottom Newel Post
            var newelBottom = GameObject.CreatePrimitive(PrimitiveType.Cube);
            newelBottom.name = $"{name}_Newel_Bottom";
            newelBottom.transform.SetParent(flightRoot.transform);
            newelBottom.transform.position = new Vector3(startX, startY + 0.60f, railZ);
            newelBottom.transform.localScale = new Vector3(0.18f, 1.20f, 0.18f);
            var nbRend = newelBottom.GetComponent<Renderer>();
            if (nbRend != null && brassMat != null) nbRend.sharedMaterial = brassMat;
            var nbCol = newelBottom.GetComponent<Collider>();
            if (nbCol != null) DestroySafe(nbCol);

            // Top Newel Post
            var newelTop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            newelTop.name = $"{name}_Newel_Top";
            newelTop.transform.SetParent(flightRoot.transform);
            newelTop.transform.position = new Vector3(startX + run, startY + rise + 0.60f, railZ);
            newelTop.transform.localScale = new Vector3(0.18f, 1.20f, 0.18f);
            var ntRend = newelTop.GetComponent<Renderer>();
            if (ntRend != null && brassMat != null) ntRend.sharedMaterial = brassMat;
            var ntCol = newelTop.GetComponent<Collider>();
            if (ntCol != null) DestroySafe(ntCol);

            // 5. Silky Smooth Traversable Ramp Collider for CharacterController (slopes up exactly parallel to the stairs)
            var rampGo = new GameObject($"{name}_WalkRamp_Collider");
            rampGo.transform.SetParent(flightRoot.transform);
            rampGo.transform.position = new Vector3(midX, midY + 0.03f, posZ);
            rampGo.transform.rotation = Quaternion.Euler(0f, 0f, rotZ);

            var rampCol = rampGo.AddComponent<BoxCollider>();
            rampCol.size = new Vector3(totalLength + 0.2f, 0.12f, width);
            rampCol.isTrigger = false;

            var r = rampGo.GetComponent<Renderer>();
            if (r != null) DestroySafe(r);

            // 6. Solid Guardrail Safety Colliders preventing player from ever clipping through stair railings (trimmed cleanly inside flight envelope so landings & elevator passage stay wide open)
            var railColGo = new GameObject($"{name}_Railing_Collider");
            railColGo.transform.SetParent(flightRoot.transform);
            railColGo.transform.position = new Vector3(midX, midY + 0.54f, railZ);
            railColGo.transform.rotation = Quaternion.Euler(0f, 0f, rotZ);
            var railCol = railColGo.AddComponent<BoxCollider>();
            railCol.size = new Vector3(Mathf.Max(1.0f, totalLength - 0.95f), 1.05f, 0.14f);
            railCol.isTrigger = false;

            float oppositeRailZ = posZ + (railZ > posZ ? -1f : 1f) * (width * 0.5f + 0.08f);
            float outerShiftX = name.Contains("Floor1_to_2") ? -0.35f : 0f;
            float outerShiftY = name.Contains("Floor1_to_2") ? 0.27f : 0f;
            var outerRailColGo = new GameObject($"{name}_OuterRailing_Collider");
            outerRailColGo.transform.SetParent(flightRoot.transform);
            outerRailColGo.transform.position = new Vector3(midX + outerShiftX, midY + 0.54f + outerShiftY, oppositeRailZ);
            outerRailColGo.transform.rotation = Quaternion.Euler(0f, 0f, rotZ);
            var outerRailCol = outerRailColGo.AddComponent<BoxCollider>();
            outerRailCol.size = new Vector3(Mathf.Max(1.0f, totalLength - 1.40f), 1.05f, 0.12f);
            outerRailCol.isTrigger = false;
        }

        private static void BuildUnderStairEnclosure(Transform parent, float startX, float startY, float posZ,
            float rise, float run, float width, Material woodMat, Material walnutMat, Material brassMat, string name)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            const int slices = 6;
            float sliceW = run / slices;
            for (int i = 0; i < slices; i++)
            {
                float x0 = startX + i * sliceW;
                // Height clamped cleanly under the soffit of this slice's lower edge
                float h = Mathf.Max(0.28f, (i / (float)slices) * rise + 0.18f);
                if (i == 0) continue; // Lowest 1m tuck under step 0..3 stays solid steps already
                float cx = x0 + sliceW * 0.5f;
                var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                panel.name = $"{name}_Panel_{i}";
                panel.transform.SetParent(root.transform, false);
                panel.transform.position = new Vector3(cx, startY + h * 0.5f, posZ);
                panel.transform.localScale = new Vector3(sliceW + 0.02f, h, width + 0.08f);
                if (panel.GetComponent<Renderer>() != null && woodMat != null) panel.GetComponent<Renderer>().sharedMaterial = woodMat;

                var dado = GameObject.CreatePrimitive(PrimitiveType.Cube);
                dado.name = $"{name}_BrassDado_{i}";
                dado.transform.SetParent(root.transform, false);
                dado.transform.position = new Vector3(cx, startY + Mathf.Min(h - 0.08f, 0.96f), posZ + width * 0.5f + 0.055f);
                dado.transform.localScale = new Vector3(sliceW + 0.02f, 0.045f, 0.03f);
                if (dado.GetComponent<Renderer>() != null && brassMat != null) dado.GetComponent<Renderer>().sharedMaterial = brassMat;
                if (dado.GetComponent<Collider>() != null) DestroySafe(dado.GetComponent<Collider>());
            }
            // Also enclose the back-face vertical wall under Landing 1 at X = 11.20
            var endWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            endWall.name = $"{name}_EndWall";
            endWall.transform.SetParent(root.transform, false);
            endWall.transform.position = new Vector3(startX + run + 0.05f, startY + rise * 0.5f - 0.11f, posZ);
            endWall.transform.localScale = new Vector3(0.14f, rise - 0.22f, width + 0.12f);
            if (endWall.GetComponent<Renderer>() != null && walnutMat != null) endWall.GetComponent<Renderer>().sharedMaterial = walnutMat;
        }

        private static void BuildRoomCeilingFixture(Transform parent, Vector3 ceilingPos, Material brassMat, string name)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = ceilingPos;

            var canopy = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            canopy.name = "Fixture_BrassCanopy";
            canopy.transform.SetParent(root.transform, false);
            canopy.transform.localPosition = new Vector3(0f, -0.04f, 0f);
            canopy.transform.localScale = new Vector3(0.32f, 0.04f, 0.32f);
            if (canopy.GetComponent<Renderer>() != null && brassMat != null) canopy.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (canopy.GetComponent<Collider>() != null) DestroySafe(canopy.GetComponent<Collider>());

            var stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stem.name = "Fixture_BrassStem";
            stem.transform.SetParent(root.transform, false);
            stem.transform.localPosition = new Vector3(0f, -0.22f, 0f);
            stem.transform.localScale = new Vector3(0.045f, 0.18f, 0.045f);
            if (stem.GetComponent<Renderer>() != null && brassMat != null) stem.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (stem.GetComponent<Collider>() != null) DestroySafe(stem.GetComponent<Collider>());

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Fixture_BrassRing";
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = new Vector3(0f, -0.36f, 0f);
            ring.transform.localScale = new Vector3(0.58f, 0.025f, 0.58f);
            if (ring.GetComponent<Renderer>() != null && brassMat != null) ring.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (ring.GetComponent<Collider>() != null) DestroySafe(ring.GetComponent<Collider>());

            var bowl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bowl.name = "Fixture_FrostedGlassBowl";
            bowl.transform.SetParent(root.transform, false);
            bowl.transform.localPosition = new Vector3(0f, -0.40f, 0f);
            bowl.transform.localScale = new Vector3(0.50f, 0.18f, 0.50f);
            var bMat = CreateEmissivePBRMaterial("M_CeilingDiffuserGlass", new Color(0.98f, 0.90f, 0.72f), new Color(1.0f, 0.85f, 0.55f) * 1.15f, 0.35f);
            if (bowl.GetComponent<Renderer>() != null)
            {
                bowl.GetComponent<Renderer>().sharedMaterial = bMat;
                bowl.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (bowl.GetComponent<Collider>() != null) DestroySafe(bowl.GetComponent<Collider>());
        }

        private static void BuildHotelMainEntrancePortal(Transform parent, Vector3 pos, Material woodMat, Material brassMat)
        {
            var portal = new GameObject("Hotel_MainEntrance_Doorway");
            portal.transform.SetParent(parent, false);
            portal.transform.position = pos;

            for (int side = -1; side <= 1; side += 2)
            {
                var jamb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                jamb.name = side < 0 ? "Entrance_Jamb_W" : "Entrance_Jamb_E";
                jamb.transform.SetParent(portal.transform, false);
                jamb.transform.localPosition = new Vector3(side * 1.45f, 1.50f, 0f);
                jamb.transform.localScale = new Vector3(0.32f, 3.00f, 0.24f);
                if (jamb.GetComponent<Renderer>() != null && woodMat != null) jamb.GetComponent<Renderer>().sharedMaterial = woodMat;
            }

            var lintel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lintel.name = "Entrance_Lintel";
            lintel.transform.SetParent(portal.transform, false);
            lintel.transform.localPosition = new Vector3(0f, 2.95f, 0f);
            lintel.transform.localScale = new Vector3(3.30f, 0.34f, 0.26f);
            if (lintel.GetComponent<Renderer>() != null && woodMat != null) lintel.GetComponent<Renderer>().sharedMaterial = woodMat;

            var plaque = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plaque.name = "Entrance_BrassCrest";
            plaque.transform.SetParent(portal.transform, false);
            plaque.transform.localPosition = new Vector3(0f, 2.95f, 0.14f);
            plaque.transform.localScale = new Vector3(1.60f, 0.16f, 0.03f);
            if (plaque.GetComponent<Renderer>() != null && brassMat != null) plaque.GetComponent<Renderer>().sharedMaterial = brassMat;

            for (int side = -1; side <= 1; side += 2)
            {
                var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
                leaf.name = side < 0 ? "Entrance_Door_W" : "Entrance_Door_E";
                leaf.transform.SetParent(portal.transform, false);
                leaf.transform.localPosition = new Vector3(side * 0.65f, 1.40f, 0f);
                leaf.transform.localScale = new Vector3(1.26f, 2.75f, 0.10f);
                if (leaf.GetComponent<Renderer>() != null && woodMat != null) leaf.GetComponent<Renderer>().sharedMaterial = woodMat;

                var handle = GameObject.CreatePrimitive(PrimitiveType.Cube);
                handle.name = "Entrance_BrassHandle";
                handle.transform.SetParent(leaf.transform, false);
                handle.transform.localPosition = new Vector3(side < 0 ? 0.38f : -0.38f, -0.05f, 0.70f);
                handle.transform.localScale = new Vector3(0.08f, 0.20f, 0.60f);
                if (handle.GetComponent<Renderer>() != null && brassMat != null) handle.GetComponent<Renderer>().sharedMaterial = brassMat;
            }
        }

        private static void BuildStairLanding(Transform parent, Vector3 center, Vector3 size, Material woodMat, Material walnutMat, Material brassMat, Material marbleMat, string name)
        {
            var landing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            landing.name = name;
            landing.transform.SetParent(parent);
            landing.transform.position = center;
            landing.transform.localScale = size;
            var rend = landing.GetComponent<Renderer>();
            if (rend != null && marbleMat != null) rend.sharedMaterial = marbleMat;

            // Non-overlapping 4-edge Brass Perimeter Molding Strips (eliminates full-area marble/brass Z-fighting!)
            float trimW = 0.045f;
            float trimH = 0.012f;
            float topY = center.y + size.y * 0.5f + trimH * 0.5f;
            string[] edgeNames = { "North", "South", "West", "East" };
            Vector3[] edgePos =
            {
                new Vector3(center.x, topY, center.z + size.z * 0.5f - trimW * 0.5f),
                new Vector3(center.x, topY, center.z - size.z * 0.5f + trimW * 0.5f),
                new Vector3(center.x - size.x * 0.5f + trimW * 0.5f, topY, center.z),
                new Vector3(center.x + size.x * 0.5f - trimW * 0.5f, topY, center.z)
            };
            Vector3[] edgeScale =
            {
                new Vector3(size.x, trimH, trimW),
                new Vector3(size.x, trimH, trimW),
                new Vector3(trimW, trimH, Mathf.Max(0.1f, size.z - trimW * 2f)),
                new Vector3(trimW, trimH, Mathf.Max(0.1f, size.z - trimW * 2f))
            };
            for (int e = 0; e < 4; e++)
            {
                var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strip.name = $"{name}_BrassEdge_{edgeNames[e]}";
                strip.transform.SetParent(parent);
                strip.transform.position = edgePos[e];
                strip.transform.localScale = edgeScale[e];
                var sr = strip.GetComponent<Renderer>();
                if (sr != null && brassMat != null) sr.sharedMaterial = brassMat;
                var sc = strip.GetComponent<Collider>();
                if (sc != null) DestroySafe(sc);
            }
        }

        private static void BuildHotelElevator(Transform parent, Dictionary<string, Material> mats)
        {
            var elevatorRoot = new GameObject("Hotel_ArtDecoElevator");
            elevatorRoot.transform.SetParent(parent);

            Material brassMat = GetMaterial(mats, "BrassGold", new Color(0.86f, 0.68f, 0.28f));
            Material woodMat = GetMaterial(mats, "WoodMahogany", new Color(0.28f, 0.13f, 0.08f));
            Material blackMarbleMat = GetMaterial(mats, "MarbleBlack", new Color(0.08f, 0.08f, 0.09f));
            Material mirrorMat = GetMaterial(mats, "MirrorGlass", new Color(0.90f, 0.92f, 0.95f));
            Material bronzeMat = CreateSolidPBRMaterial("M_ElevatorBronze", new Color(0.22f, 0.16f, 0.10f), 0.78f, 0.58f);
            Material domeGlowMat = CreateEmissivePBRMaterial("M_ElevatorDomeGlow", new Color(0.98f, 0.86f, 0.62f), new Color(0.98f, 0.78f, 0.44f) * 1.35f, 0.68f);
            Material frostedGlassMat = CreateTranslucentGlassMaterial("M_ElevatorDoorGlass", new Color(0.95f, 0.86f, 0.68f, 0.56f), 0.78f);
            Material floorParquetMat = CreateTexturedPBRMaterial("M_ElevatorCabinParquet",
                "Textures/PBR/Tex_ElevFloor_Parquet", "Textures/PBR/Tex_ElevFloor_Parquet_Normal", 0.84f, 0.06f, 0.22f);
            Material dialFaceMat = CreateTexturedPBRMaterial("M_ElevatorDialFace", "Textures/PBR/Tex_ElevDial_Face", null, 0.68f, 0.35f, 0f);
            Material panelHeaderMat = CreateTexturedPBRMaterial("M_ElevatorPanelHeader", "Textures/PBR/Tex_ElevPanel_Header", null, 0.65f, 0.25f, 0f);

            // Load real Blender 4.5.10 LTS Art Deco Elevator FBX Assets
            var cabinPrefab = Resources.Load<GameObject>("Models/Elevator_Cabin_ArtDeco");
            var doorPrefab = Resources.Load<GameObject>("Models/Elevator_DoorPanel_ArtDeco");
            var panelPrefab = Resources.Load<GameObject>("Models/Elevator_ControlPanel_ArtDeco");
            var btnCapPrefab = Resources.Load<GameObject>("Models/Elevator_ButtonCap_ArtDeco");
            var portalPrefab = Resources.Load<GameObject>("Models/Elevator_LandingPortal_ArtDeco");
            var needlePrefab = Resources.Load<GameObject>("Models/Elevator_DialNeedle");
            var callPrefab = Resources.Load<GameObject>("Models/Elevator_CallStation_ArtDeco");

            // Center of elevator shaft opening X:[12.75, 15.35], Z:[-1.35, 1.35] -> X = 14.05, Z = 0.0
            Vector3 elevatorPos = new Vector3(14.05f, 0f, 0f);

            // 1. Vertical Structural Shaft Guide Frame & Steel Cables (4 corner bronze guide columns)
            var shaftRoot = new GameObject("Elevator_Shaft_Frame");
            shaftRoot.transform.SetParent(elevatorRoot.transform);
            shaftRoot.transform.position = elevatorPos;

            float shaftHeight = 19.5f;
            float halfW = 1.26f;
            Vector3[] colOffsets =
            {
                new Vector3(-halfW, shaftHeight * 0.5f, -halfW),
                new Vector3(halfW, shaftHeight * 0.5f, -halfW),
                new Vector3(-halfW, shaftHeight * 0.5f, halfW),
                new Vector3(halfW, shaftHeight * 0.5f, halfW)
            };
            for (int i = 0; i < 4; i++)
            {
                var col = GameObject.CreatePrimitive(PrimitiveType.Cube);
                col.name = $"Shaft_Column_{i}";
                col.transform.SetParent(shaftRoot.transform);
                col.transform.localPosition = colOffsets[i];
                col.transform.localScale = new Vector3(0.14f, shaftHeight, 0.14f);
                var r = col.GetComponent<Renderer>();
                if (r != null && bronzeMat != null) r.sharedMaterial = bronzeMat;
            }
            // Twin overhead traction hoist cables running up the center shaft
            for (int c = -1; c <= 1; c += 2)
            {
                var cable = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cable.name = c < 0 ? "Shaft_HoistCable_S" : "Shaft_HoistCable_N";
                cable.transform.SetParent(shaftRoot.transform);
                cable.transform.localPosition = new Vector3(0.95f, shaftHeight * 0.5f, c * 0.14f);
                cable.transform.localScale = new Vector3(0.028f, shaftHeight * 0.5f, 0.028f);
                if (cable.GetComponent<Renderer>() != null && bronzeMat != null) cable.GetComponent<Renderer>().sharedMaterial = bronzeMat;
                if (cable.GetComponent<Collider>() != null) DestroySafe(cable.GetComponent<Collider>());
            }

            // 2. Elevator Moving Cabin (STRICTLY independent of building floors!)
            var cabinRoot = new GameObject("Elevator_Cabin");
            cabinRoot.transform.SetParent(elevatorRoot.transform);
            cabinRoot.transform.position = elevatorPos;

            var cabinRb = cabinRoot.AddComponent<Rigidbody>();
            cabinRb.isKinematic = true;
            cabinRb.useGravity = false;

            var cabinTrigger = cabinRoot.AddComponent<BoxCollider>();
            cabinTrigger.isTrigger = true;
            cabinTrigger.center = new Vector3(0f, 1.35f, 0f);
            cabinTrigger.size = new Vector3(2.22f, 2.65f, 2.28f);

            var elevatorComp = cabinRoot.AddComponent<HotelElevator>();
            SpawnReverbZone(cabinRoot.transform, new Vector3(0f, 1.35f, 0f), 1.15f, 2.4f,
                room: -700, roomHF: -220, decayTime: 0.36f, reflections: -320, reverb: -460, "Elevator_ReverbZone");

            // 2A. Visual Blender Art Deco Cabin Mesh
            if (cabinPrefab != null)
            {
                var cabinMesh = Object.Instantiate(cabinPrefab, cabinRoot.transform, false);
                cabinMesh.name = "Cabin_BlenderArtDeco";
                cabinMesh.transform.localPosition = Vector3.zero;
                // Rotate 180 deg Y so Blender's right-handed->left-handed X-negated doorway opens WEST (-X)
                // and the solid mahogany back wall + brass mirror frame sit cleanly on EAST (+X)!
                cabinMesh.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                foreach (var mr in cabinMesh.GetComponentsInChildren<MeshRenderer>(true))
                {
                    switch (mr.name)
                    {
                        case "Cabin_FloorDeck": mr.sharedMaterial = floorParquetMat ?? GetMaterial(mats, "FloorCheckerMarble", new Color(0.86f, 0.82f, 0.75f)); break;
                        case "Cabin_MahoganyWalls": mr.sharedMaterial = woodMat; break;
                        case "Cabin_BrassTrim":
                        case "Cabin_Handrails": mr.sharedMaterial = brassMat; break;
                        case "Cabin_Mirror": mr.sharedMaterial = mirrorMat; break;
                        case "Cabin_VaultCeiling": mr.sharedMaterial = bronzeMat; break;
                        case "Cabin_DomeGlass": mr.sharedMaterial = domeGlowMat; break;
                    }
                    mr.shadowCastingMode = mr.name == "Cabin_DomeGlass"
                        ? UnityEngine.Rendering.ShadowCastingMode.Off
                        : UnityEngine.Rendering.ShadowCastingMode.On;
                }
                foreach (var col in cabinMesh.GetComponentsInChildren<Collider>(true)) DestroySafe(col);
                elevatorComp.RegisterCabinVisualMesh(cabinMesh.transform);
            }
            else
            {
                // Minimal fallback slab if asset missing
                var fallbackFloor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fallbackFloor.name = "Cabin_Floor_Slab";
                fallbackFloor.transform.SetParent(cabinRoot.transform, false);
                fallbackFloor.transform.localPosition = new Vector3(0f, -0.06f, 0f);
                fallbackFloor.transform.localScale = new Vector3(2.36f, 0.12f, 2.44f);
                if (fallbackFloor.GetComponent<Renderer>() != null && floorParquetMat != null) fallbackFloor.GetComponent<Renderer>().sharedMaterial = floorParquetMat;
            }

            // 2B. Clean Invisible Solid Structural Colliders for Cabin (top of floor at EXACTLY local Y = 0.000!)
            AddInvisibleBoxCollider(cabinRoot.transform, "Col_CabinFloor", new Vector3(0f, -0.06f, 0f), new Vector3(2.36f, 0.12f, 2.44f));
            AddInvisibleBoxCollider(cabinRoot.transform, "Col_CabinCeiling", new Vector3(0f, 2.74f, 0f), new Vector3(2.36f, 0.14f, 2.44f));
            AddInvisibleBoxCollider(cabinRoot.transform, "Col_CabinWall_North", new Vector3(0f, 1.34f, 1.18f), new Vector3(2.36f, 2.68f, 0.08f));
            AddInvisibleBoxCollider(cabinRoot.transform, "Col_CabinWall_South", new Vector3(0f, 1.34f, -1.18f), new Vector3(2.36f, 2.68f, 0.08f));
            AddInvisibleBoxCollider(cabinRoot.transform, "Col_CabinWall_East", new Vector3(1.14f, 1.34f, 0f), new Vector3(0.08f, 2.68f, 2.44f));
            AddInvisibleBoxCollider(cabinRoot.transform, "Col_CabinJamb_N", new Vector3(-1.14f, 1.34f, 0.98f), new Vector3(0.08f, 2.68f, 0.48f));
            AddInvisibleBoxCollider(cabinRoot.transform, "Col_CabinJamb_S", new Vector3(-1.14f, 1.34f, -0.98f), new Vector3(0.08f, 2.68f, 0.48f));
            AddInvisibleBoxCollider(cabinRoot.transform, "Col_CabinLintel", new Vector3(-1.14f, 2.53f, 0f), new Vector3(0.08f, 0.30f, 1.56f));

            // 2C. Synchronized Cabin Inner Biparting Doors (retract inside West pockets without clipping!)
            var cabinDoorRoot = new GameObject("Cabin_InnerDoors");
            cabinDoorRoot.transform.SetParent(cabinRoot.transform, false);
            cabinDoorRoot.transform.localPosition = new Vector3(-1.10f, 1.19f, 0f);

            var innerBarrierCol = cabinDoorRoot.AddComponent<BoxCollider>();
            innerBarrierCol.center = Vector3.zero;
            innerBarrierCol.size = new Vector3(0.08f, 2.38f, 1.56f);
            innerBarrierCol.isTrigger = true;

            var innerDoorN = InstantiateElevatorDoorLeaf(doorPrefab, cabinDoorRoot.transform, "Cabin_Door_North", new Vector3(0f, 0f, 1.04f), bronzeMat, brassMat, frostedGlassMat);
            var innerDoorS = InstantiateElevatorDoorLeaf(doorPrefab, cabinDoorRoot.transform, "Cabin_Door_South", new Vector3(0f, 0f, -1.04f), bronzeMat, brassMat, frostedGlassMat);
            elevatorComp.RegisterCabinDoors(innerDoorN.transform, innerDoorS.transform, innerBarrierCol);

            // 2D. Warm Overhead Interior Light (calibrated to avoid brass/sconce over-bloom)
            var cabinLightGo = new GameObject("Cabin_CrystalLight");
            cabinLightGo.transform.SetParent(cabinRoot.transform, false);
            cabinLightGo.transform.localPosition = new Vector3(0f, 2.45f, 0f);
            var cLight = cabinLightGo.AddComponent<Light>();
            cLight.type = LightType.Point;
            cLight.color = new Color(1.0f, 0.88f, 0.66f);
            cLight.intensity = 5.5f;
            cLight.range = 8.5f;
            cLight.shadows = LightShadows.None;
            cLight.shadowStrength = 0.68f;

            // 2E. Live Antique Planar Mirror & Dedicated Moving Reflection Probe attached directly to cabin
            cabinRoot.AddComponent<ElevatorCabinMirror>();
            var cabinProbeGo = new GameObject("Elevator_Cabin_Probe");
            cabinProbeGo.transform.SetParent(cabinRoot.transform, false);
            cabinProbeGo.transform.localPosition = new Vector3(0f, 1.45f, 0f);
            var cabinProbe = cabinProbeGo.AddComponent<ReflectionProbe>();
            cabinProbe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            cabinProbe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.OnAwake;
            cabinProbe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            cabinProbe.boxProjection = true;
            cabinProbe.size = new Vector3(3.4f, 3.4f, 3.4f);
            cabinProbe.resolution = 128;
            cabinProbe.intensity = 0.92f;
            cabinProbe.hdr = true;
            cabinProbe.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.SolidColor;
            cabinProbe.backgroundColor = new Color(0.06f, 0.045f, 0.04f);
            cabinProbe.RenderProbe();
            elevatorComp.RegisterCabinProbe(cabinProbe);

            // 3. Inside Cabin Art Deco Control Panel & 4 Illuminated 3D Push Buttons (North wall, facing South into cabin)
            var panelGo = new GameObject("Elevator_ControlPanel");
            panelGo.transform.SetParent(cabinRoot.transform, false);
            panelGo.transform.localPosition = new Vector3(-0.56f, 1.38f, 1.115f);
            panelGo.transform.localRotation = Quaternion.identity;

            if (panelPrefab != null)
            {
                var pMesh = Object.Instantiate(panelPrefab, panelGo.transform, false);
                pMesh.name = "Panel_Housing_Blender";
                foreach (var mr in pMesh.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr.name == "Panel_BrassHousing") mr.sharedMaterial = brassMat;
                    else if (mr.name == "Panel_MarbleFace") mr.sharedMaterial = blackMarbleMat;
                    else if (mr.name == "Panel_HeaderPlaque") mr.sharedMaterial = panelHeaderMat;
                }
                foreach (var c in pMesh.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
            }

            string[] floorNames = { "Grand Lobby", "Guest Suites & Library", "Deluxe Suites & Salon", "Sky Penthouse & Observatory" };
            for (int f = 0; f < 4; f++)
            {
                // Exact alignment with Blender housing bezels (Z = +0.18, +0.02, -0.14, -0.30 -> Unity local Y)
                var btnGo = new GameObject($"Button_Floor_{f}");
                btnGo.transform.SetParent(panelGo.transform, false);
                btnGo.transform.localPosition = new Vector3(0f, 0.18f - f * 0.16f, -0.046f);

                // Generous collider for effortless first-person raycast aiming
                var hitCol = btnGo.AddComponent<BoxCollider>();
                hitCol.center = Vector3.zero;
                hitCol.size = new Vector3(0.14f, 0.14f, 0.08f);

                Material btnMat = CreateTexturedPBRMaterial($"M_ElevBtn_{f}", $"Textures/PBR/Tex_ElevBtn_{f}", null, 0.62f, 0.08f, 0f);
                // Flip horizontally to undo Blender FBX X-mirroring so G, 1, 2, 3 read cleanly left-to-right!
                if (btnMat.HasProperty("_BaseMap")) { btnMat.SetTextureScale("_BaseMap", new Vector2(-1f, 1f)); btnMat.SetTextureOffset("_BaseMap", new Vector2(1f, 0f)); }
                if (btnMat.HasProperty("_MainTex")) { btnMat.SetTextureScale("_MainTex", new Vector2(-1f, 1f)); btnMat.SetTextureOffset("_MainTex", new Vector2(1f, 0f)); }
                Transform capTf = btnGo.transform;
                Renderer capRend = null;

                if (btnCapPrefab != null)
                {
                    var capGo = Object.Instantiate(btnCapPrefab, btnGo.transform, false);
                    capGo.name = $"ButtonCap_Mesh_{f}";
                    capTf = capGo.transform;
                    capRend = capGo.GetComponentInChildren<Renderer>();
                    if (capRend != null) capRend.sharedMaterial = btnMat;
                    foreach (var c in capGo.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                }
                else
                {
                    var fallbackBtn = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    fallbackBtn.transform.SetParent(btnGo.transform, false);
                    fallbackBtn.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    fallbackBtn.transform.localScale = new Vector3(0.09f, 0.015f, 0.09f);
                    capTf = fallbackBtn.transform;
                    capRend = fallbackBtn.GetComponent<Renderer>();
                    if (capRend != null) capRend.sharedMaterial = btnMat;
                    if (fallbackBtn.GetComponent<Collider>() != null) DestroySafe(fallbackBtn.GetComponent<Collider>());
                }

                var btnInteract = btnGo.AddComponent<InteractableElevatorButton>();
                btnInteract.TargetFloor = f;
                btnInteract.FloorDisplayName = floorNames[f];
                btnInteract.IsCallButton = false;
                btnInteract.ConfigureVisuals(capTf, capRend, new Vector3(0f, 0f, 0.012f));
                btnInteract.Elevator = elevatorComp;
            }

            // 4. Outside Call Stations, Architectural Landing Portals, Live Floor Dials & Synchronized Shaft Doors (Floors 0, 1, 2, 3)
            for (int f = 0; f < 4; f++)
            {
                float y = f * 5.0f;

                // 4A. Landing Call Station (facing WEST toward corridor, strictly clear of Portal_Jamb_North X>=12.72)
                var callStationGo = new GameObject($"Elevator_CallStation_Floor_{f}");
                callStationGo.transform.SetParent(elevatorRoot.transform);
                callStationGo.transform.position = new Vector3(12.62f, y + 1.24f, 1.04f);

                var callCol = callStationGo.AddComponent<BoxCollider>();
                callCol.center = new Vector3(0.05f, 0f, 0f);
                callCol.size = new Vector3(0.06f, 0.36f, 0.16f);

                if (callPrefab != null)
                {
                    var csMesh = Object.Instantiate(callPrefab, callStationGo.transform, false);
                    csMesh.name = "CallStation_Housing_Blender";
                    foreach (var mr in csMesh.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (mr.name == "CallStation_BrassPlate") mr.sharedMaterial = brassMat;
                        else if (mr.name == "CallStation_Inlay") mr.sharedMaterial = bronzeMat;
                    }
                    foreach (var c in csMesh.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                }

                Material callBtnMat = CreateTexturedPBRMaterial("M_ElevBtn_Call", "Textures/PBR/Tex_ElevBtn_Call", null, 0.62f, 0.08f, 0f);
                if (callBtnMat.HasProperty("_BaseMap")) { callBtnMat.SetTextureScale("_BaseMap", new Vector2(-1f, 1f)); callBtnMat.SetTextureOffset("_BaseMap", new Vector2(1f, 0f)); }
                if (callBtnMat.HasProperty("_MainTex")) { callBtnMat.SetTextureScale("_MainTex", new Vector2(-1f, 1f)); callBtnMat.SetTextureOffset("_MainTex", new Vector2(1f, 0f)); }
                Transform callCapTf = callStationGo.transform;
                Renderer callCapRend = null;
                if (btnCapPrefab != null)
                {
                    var callCap = Object.Instantiate(btnCapPrefab, callStationGo.transform, false);
                    callCap.name = "CallButton_Cap";
                    callCap.transform.localPosition = new Vector3(-0.036f, 0f, 0f);
                    callCap.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                    callCap.transform.localScale = Vector3.one * 0.88f;
                    callCapTf = callCap.transform;
                    callCapRend = callCap.GetComponentInChildren<Renderer>();
                    if (callCapRend != null) callCapRend.sharedMaterial = callBtnMat;
                    foreach (var c in callCap.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                }

                var callInteract = callStationGo.AddComponent<InteractableElevatorButton>();
                callInteract.TargetFloor = f;
                callInteract.FloorDisplayName = floorNames[f];
                callInteract.IsCallButton = true;
                callInteract.ConfigureVisuals(callCapTf, callCapRend, new Vector3(0.011f, 0f, 0f));
                callInteract.Elevator = elevatorComp;

                // 4B. Architectural Art Deco Landing Portal + Overhead Live Brass Floor Dial
                var portalRoot = new GameObject($"Elevator_LandingPortal_Floor_{f}");
                portalRoot.transform.SetParent(elevatorRoot.transform);
                portalRoot.transform.position = new Vector3(12.75f, y, 0f);

                if (portalPrefab != null)
                {
                    var pMesh = Object.Instantiate(portalPrefab, portalRoot.transform, false);
                    pMesh.name = "LandingPortal_BlenderArtDeco";
                    foreach (var mr in pMesh.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (mr.name == "LandingPortal_BrassArch") mr.sharedMaterial = brassMat;
                        else if (mr.name == "LandingPortal_InnerReveal") mr.sharedMaterial = bronzeMat;
                        else if (mr.name == "LandingPortal_DialFace") mr.sharedMaterial = dialFaceMat;
                    }
                    foreach (var c in pMesh.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                }
                AddInvisibleBoxCollider(portalRoot.transform, "Portal_Jamb_North", new Vector3(0.04f, 1.38f, 0.98f), new Vector3(0.14f, 2.76f, 0.36f));
                AddInvisibleBoxCollider(portalRoot.transform, "Portal_Jamb_South", new Vector3(0.04f, 1.38f, -0.98f), new Vector3(0.14f, 2.76f, 0.36f));
                AddInvisibleBoxCollider(portalRoot.transform, "Portal_Lintel", new Vector3(0f, 2.58f, 0f), new Vector3(0.20f, 0.36f, 2.42f));
                // Flush invisible threshold sill bridge covering X:[12.74, 12.85] (strictly clear of moving cabin edge X=12.87)
                AddInvisibleBoxCollider(portalRoot.transform, "Col_LandingThresholdBridge", new Vector3(0.045f, -0.05f, 0f), new Vector3(0.11f, 0.10f, 1.56f));

                if (needlePrefab != null)
                {
                    var needleGo = Object.Instantiate(needlePrefab, portalRoot.transform, false);
                    needleGo.name = $"FloorDial_Needle_F{f}";
                    needleGo.transform.localPosition = new Vector3(-0.128f, 2.86f, 0f);
                    needleGo.transform.localRotation = Quaternion.Euler(-60f, 0f, 0f);
                    var nRend = needleGo.GetComponentInChildren<Renderer>();
                    if (nRend != null) nRend.sharedMaterial = brassMat;
                    foreach (var c in needleGo.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                    elevatorComp.RegisterFloorDialNeedle(needleGo.transform);
                }

                // 4C. Landing Biparting Shaft Safety Doors (registered under exact legacy test hierarchy path!)
                var gateBarrier = new GameObject($"Elevator_ShaftGateBarrier_Floor_{f}");
                gateBarrier.transform.SetParent(portalRoot.transform, false);
                gateBarrier.transform.localPosition = new Vector3(0.05f, 1.19f, 0f);

                var gateCol = gateBarrier.AddComponent<BoxCollider>();
                gateCol.center = Vector3.zero;
                gateCol.size = new Vector3(0.12f, 2.38f, 1.56f);
                gateCol.isTrigger = (f == 0);

                float startZ = f == 0 ? 1.04f : 0.39f;
                InstantiateElevatorDoorLeaf(doorPrefab, gateBarrier.transform, "Gate_Leaf_North", new Vector3(0f, 0f, startZ), bronzeMat, brassMat, frostedGlassMat);
                InstantiateElevatorDoorLeaf(doorPrefab, gateBarrier.transform, "Gate_Leaf_South", new Vector3(0f, 0f, -startZ), bronzeMat, brassMat, frostedGlassMat);

                elevatorComp.RegisterLandingGate(f, gateBarrier);
            }

            elevatorComp.Initialize(cabinRoot.transform);
        }

        private static GameObject InstantiateElevatorDoorLeaf(GameObject doorPrefab, Transform parent, string name,
            Vector3 localPos, Material bronzeMat, Material brassMat, Material glassMat)
        {
            GameObject leaf;
            if (doorPrefab != null)
            {
                leaf = Object.Instantiate(doorPrefab, parent, false);
                leaf.name = name;
                leaf.transform.localPosition = localPos;
                leaf.transform.localRotation = Quaternion.identity;
                foreach (var mr in leaf.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr.name == "Door_BronzeFrame") mr.sharedMaterial = bronzeMat;
                    else if (mr.name == "Door_BrassFiligree") mr.sharedMaterial = brassMat;
                    else if (mr.name == "Door_FrostedGlass")
                    {
                        mr.sharedMaterial = glassMat;
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
                foreach (var c in leaf.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
            }
            else
            {
                leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
                leaf.name = name;
                leaf.transform.SetParent(parent, false);
                leaf.transform.localPosition = localPos;
                leaf.transform.localScale = new Vector3(0.055f, 2.38f, 0.78f);
                if (leaf.GetComponent<Renderer>() != null && brassMat != null) leaf.GetComponent<Renderer>().sharedMaterial = brassMat;
                if (leaf.GetComponent<Collider>() != null) DestroySafe(leaf.GetComponent<Collider>());
            }
            return leaf;
        }

        private static void AddInvisibleBoxCollider(Transform parent, string name, Vector3 localPos, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var bc = go.AddComponent<BoxCollider>();
            bc.size = size;
            bc.isTrigger = false;
        }

        private static readonly Dictionary<string, Material> _solidMatCache = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Material> _emissiveMatCache = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Material> _texturedMatCache = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Material> _paintingMatCache = new Dictionary<string, Material>();
        private static Texture2D _cachedSoftFlameTex;

        private static Material CreateSolidPBRMaterial(string name, Color color, float metallic, float smoothness)
        {
            string key = $"{name}|{color.r:F2},{color.g:F2},{color.b:F2},{color.a:F2}|{metallic:F2}|{smoothness:F2}";
            if (_solidMatCache.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            _solidMatCache[key] = m;
            return m;
        }

        private static Material CreateEmissivePBRMaterial(string name, Color color, Color emission, float smoothness)
        {
            string key = $"{name}|{color.r:F2},{color.g:F2},{color.b:F2}|{emission.r:F2},{emission.g:F2},{emission.b:F2}|{smoothness:F2}";
            if (_emissiveMatCache.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }
            var m = CreateSolidPBRMaterial(name, color, 0f, smoothness);
            if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission); }
            _emissiveMatCache[key] = m;
            return m;
        }

        private static Material CreateTranslucentGlassMaterial(string name, Color color, float smoothness)
        {
            var m = CreateSolidPBRMaterial(name, color, 0.05f, smoothness);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.renderQueue = 3000;
            return m;
        }

        private static Material CreateTexturedPBRMaterial(string name, string albedoRes, string normalRes, float smoothness, float metallic, float normalScale)
        {
            string key = $"{name}|{albedoRes}|{normalRes}|{smoothness:F2}|{metallic:F2}|{normalScale:F2}";
            if (_texturedMatCache.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            var tex = Resources.Load<Texture2D>(albedoRes);
            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            }
            if (!string.IsNullOrEmpty(normalRes))
            {
                var nrm = Resources.Load<Texture2D>(normalRes);
                if (nrm != null && m.HasProperty("_BumpMap"))
                {
                    m.SetTexture("_BumpMap", nrm);
                    m.EnableKeyword("_NORMALMAP");
                    if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", normalScale);
                }
            }
            _texturedMatCache[key] = m;
            return m;
        }

        private static void BuildMezzanineBalustrade(Transform parent, Vector3 start, Vector3 end,
            Material woodMat, Material brassMat, string name)
        {
            var balustradeRoot = new GameObject(name);
            balustradeRoot.transform.SetParent(parent);

            Vector3 delta = end - start;
            float length = delta.magnitude;
            if (length < 0.2f) return;

            Vector3 dir = delta.normalized;
            Vector3 mid = (start + end) * 0.5f;
            Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);

            // Top Molded Hardwood Handrail (Height = 1.05m)
            var topRail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            topRail.name = "Balustrade_TopRail";
            topRail.transform.SetParent(balustradeRoot.transform);
            topRail.transform.position = new Vector3(mid.x, mid.y + 1.05f, mid.z);
            topRail.transform.rotation = rot;
            topRail.transform.localScale = new Vector3(0.10f, 0.08f, length);
            var trRend = topRail.GetComponent<Renderer>();
            if (trRend != null && woodMat != null) trRend.sharedMaterial = woodMat;
            var trCol = topRail.GetComponent<Collider>();
            if (trCol != null) DestroySafe(trCol);

            // Bottom Hardwood Plinth / Base Rail (Height = 0.06m)
            var baseRail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseRail.name = "Balustrade_BaseRail";
            baseRail.transform.SetParent(balustradeRoot.transform);
            baseRail.transform.position = new Vector3(mid.x, mid.y + 0.06f, mid.z);
            baseRail.transform.rotation = rot;
            baseRail.transform.localScale = new Vector3(0.10f, 0.08f, length);
            var brRend = baseRail.GetComponent<Renderer>();
            if (brRend != null && woodMat != null) brRend.sharedMaterial = woodMat;
            var brCol = baseRail.GetComponent<Collider>();
            if (brCol != null) DestroySafe(brCol);

            // Start Newel Post
            var newelStart = GameObject.CreatePrimitive(PrimitiveType.Cube);
            newelStart.name = "Balustrade_Newel_Start";
            newelStart.transform.SetParent(balustradeRoot.transform);
            newelStart.transform.position = new Vector3(start.x, start.y + 0.55f, start.z);
            newelStart.transform.localScale = new Vector3(0.16f, 1.15f, 0.16f);
            var nsRend = newelStart.GetComponent<Renderer>();
            if (nsRend != null && brassMat != null) nsRend.sharedMaterial = brassMat;
            var nsCol = newelStart.GetComponent<Collider>();
            if (nsCol != null) DestroySafe(nsCol);

            // End Newel Post
            var newelEnd = GameObject.CreatePrimitive(PrimitiveType.Cube);
            newelEnd.name = "Balustrade_Newel_End";
            newelEnd.transform.SetParent(balustradeRoot.transform);
            newelEnd.transform.position = new Vector3(end.x, end.y + 0.55f, end.z);
            newelEnd.transform.localScale = new Vector3(0.16f, 1.15f, 0.16f);
            var neRend = newelEnd.GetComponent<Renderer>();
            if (neRend != null && brassMat != null) neRend.sharedMaterial = brassMat;
            var neCol = newelEnd.GetComponent<Collider>();
            if (neCol != null) DestroySafe(neCol);

            // Decorative Brass Baluster Spindles (Spaced every ~0.28m)
            int numSpindles = Mathf.Max(1, Mathf.RoundToInt(length / 0.28f));
            for (int i = 1; i < numSpindles; i++)
            {
                float t = (float)i / numSpindles;
                Vector3 pos = Vector3.Lerp(start, end, t);
                var spindle = GameObject.CreatePrimitive(PrimitiveType.Cube);
                spindle.name = $"Balustrade_Spindle_{i:D2}";
                spindle.transform.SetParent(balustradeRoot.transform);
                spindle.transform.position = new Vector3(pos.x, pos.y + 0.55f, pos.z);
                spindle.transform.localScale = new Vector3(0.04f, 0.92f, 0.04f);
                var spRend = spindle.GetComponent<Renderer>();
                if (spRend != null && brassMat != null) spRend.sharedMaterial = brassMat;
                var spCol = spindle.GetComponent<Collider>();
                if (spCol != null) DestroySafe(spCol);
            }

            // Invisible Safety Box Collider (Prevents player and NPC falls over edge)
            var colGo = new GameObject("SafetyCollider");
            colGo.transform.SetParent(balustradeRoot.transform);
            colGo.transform.position = new Vector3(mid.x, mid.y + 0.60f, mid.z);
            colGo.transform.rotation = rot;
            var boxCol = colGo.AddComponent<BoxCollider>();
            boxCol.size = new Vector3(0.14f, 1.20f, length);
            boxCol.isTrigger = false;
        }

        private static void BuildBacklitArchitecturalWindow(Transform parent, Vector3 localPos, Quaternion localRot,
            Vector2 windowSize, Material frameMat, Material brassMat, string name)
        {
            var winRoot = new GameObject(name);
            winRoot.transform.SetParent(parent);
            winRoot.transform.localPosition = localPos;
            winRoot.transform.localRotation = localRot;

            float width = windowSize.x;
            float height = windowSize.y;

            // Outer Molded Hardwood Window Frame Casing
            var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frame.name = $"{name}_Frame";
            frame.transform.SetParent(winRoot.transform);
            frame.transform.localPosition = Vector3.zero;
            frame.transform.localScale = new Vector3(width + 0.16f, height + 0.16f, 0.12f);
            var frRend = frame.GetComponent<Renderer>();
            if (frRend != null && frameMat != null) frRend.sharedMaterial = frameMat;
            var frCol = frame.GetComponent<Collider>();
            if (frCol != null) DestroySafe(frCol);

            // Frosted Moonlit Glass Pane (soft illuminated blue-ivory glass instead of dark brown wood)
            var pane = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pane.name = $"{name}_GlassPane";
            pane.transform.SetParent(winRoot.transform);
            pane.transform.localPosition = new Vector3(0f, 0f, 0.055f);
            pane.transform.localScale = new Vector3(width, height, 0.02f);
            var pRend = pane.GetComponent<Renderer>();
            if (pRend != null)
            {
                var glassMat = CreateEmissivePBRMaterial("M_MoonlitWindowGlass", new Color(0.72f, 0.84f, 0.96f, 1f), new Color(0.28f, 0.36f, 0.48f), 0.72f);
                pRend.sharedMaterial = glassMat;
            }
            var pCol = pane.GetComponent<Collider>();
            if (pCol != null) DestroySafe(pCol);

            // Center Horizontal Brass Mullion
            var mullionH = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mullionH.name = $"{name}_Mullion_H";
            mullionH.transform.SetParent(winRoot.transform);
            mullionH.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            mullionH.transform.localScale = new Vector3(width, 0.04f, 0.05f);
            var mhRend = mullionH.GetComponent<Renderer>();
            if (mhRend != null && brassMat != null) mhRend.sharedMaterial = brassMat;
            var mhCol = mullionH.GetComponent<Collider>();
            if (mhCol != null) DestroySafe(mhCol);

            // Vertical Brass Mullions (2 vertical dividers -> 6 panes total)
            for (int i = -1; i <= 1; i += 2)
            {
                var mullionV = GameObject.CreatePrimitive(PrimitiveType.Cube);
                mullionV.name = $"{name}_Mullion_V_{(i < 0 ? "L" : "R")}";
                mullionV.transform.SetParent(winRoot.transform);
                mullionV.transform.localPosition = new Vector3(i * width * 0.25f, 0f, -0.01f);
                mullionV.transform.localScale = new Vector3(0.04f, height, 0.05f);
                var mvRend = mullionV.GetComponent<Renderer>();
                if (mvRend != null && brassMat != null) mvRend.sharedMaterial = brassMat;
                var mvCol = mullionV.GetComponent<Collider>();
                if (mvCol != null) DestroySafe(mvCol);
            }

            // Window Sill Shelf
            var sill = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sill.name = $"{name}_Sill";
            sill.transform.SetParent(winRoot.transform);
            sill.transform.localPosition = new Vector3(0f, -height * 0.5f - 0.04f, -0.04f);
            sill.transform.localScale = new Vector3(width + 0.24f, 0.08f, 0.20f);
            var sillRend = sill.GetComponent<Renderer>();
            if (sillRend != null && frameMat != null) sillRend.sharedMaterial = frameMat;
            var sillCol = sill.GetComponent<Collider>();
            if (sillCol != null) DestroySafe(sillCol);
        }

        private static void BuildDoors(Transform parent, List<RoomDefinition> rooms, Dictionary<string, RoomDefinition> roomMap, Dictionary<string, Material> mats)
        {
            var doorsRoot = new GameObject("Hotel_Doors");
            doorsRoot.transform.SetParent(parent);

            Material mahoganyMat = GetMaterial(mats, "WoodMahogany", new Color(0.35f, 0.18f, 0.12f));
            Material walnutMat = GetMaterial(mats, "WoodWalnut", new Color(0.28f, 0.16f, 0.10f));
            Material brassMat = GetMaterial(mats, "BrassGold", new Color(0.88f, 0.75f, 0.35f));

            var createdDoors = new HashSet<string>();

            foreach (var room in rooms)
            {
                foreach (var conn in room.Connections)
                {
                    if (createdDoors.Contains(conn.ConnectionId)) continue;
                    createdDoors.Add(conn.ConnectionId);

                    var doorRoot = new GameObject($"Door_{conn.ConnectionId}");
                    doorRoot.transform.SetParent(doorsRoot.transform);
                    doorRoot.transform.position = conn.WorldPosition;

                    // Determine which room is the approach corridor / public circulation space
                    // Local -Z faces approach room where plaque and casing are viewed
                    // Local +Z enters destination room where door swings inward
                    bool isApproachFrom = conn.FromRoomId.Contains("corridor") || conn.FromRoomId.Contains("landing") || conn.FromRoomId.Contains("lobby") || conn.FromRoomId.Contains("promenade") || conn.FromRoomId.Contains("foyer");
                    bool isApproachTo = conn.ToRoomId.Contains("corridor") || conn.ToRoomId.Contains("landing") || conn.ToRoomId.Contains("lobby") || conn.ToRoomId.Contains("promenade") || conn.ToRoomId.Contains("foyer");
                    string approachId = isApproachTo && !isApproachFrom ? conn.ToRoomId : conn.FromRoomId;
                    string destId = approachId == conn.FromRoomId ? conn.ToRoomId : conn.FromRoomId;

                    Quaternion doorRot;
                    RoomDefinition approachRoom = null;
                    if (!roomMap.TryGetValue(approachId, out approachRoom))
                    {
                        roomMap.TryGetValue(conn.FromRoomId, out approachRoom);
                    }

                    if (approachRoom != null)
                    {
                        Vector3 c = approachRoom.Bounds.center;
                        Vector3 s = approachRoom.Bounds.size;
                        float pX = conn.WorldPosition.x;
                        float pZ = conn.WorldPosition.z;

                        float distNorth = Mathf.Abs(pZ - (c.z + s.z * 0.5f));
                        float distSouth = Mathf.Abs(pZ - (c.z - s.z * 0.5f));
                        float distEast = Mathf.Abs(pX - (c.x + s.x * 0.5f));
                        float distWest = Mathf.Abs(pX - (c.x - s.x * 0.5f));

                        float minDist = Mathf.Min(distNorth, Mathf.Min(distSouth, Mathf.Min(distEast, distWest)));

                        if (minDist == distNorth)
                        {
                            // Door sits on North wall: wall normal is +Z (North), wall spans along X axis
                            // Local +Z points North (+Z), local X spans East-West flush with wall
                            doorRot = Quaternion.identity;
                        }
                        else if (minDist == distSouth)
                        {
                            // Door sits on South wall: wall normal is -Z (South), wall spans along X axis
                            // Local +Z points South (-Z), local X spans East-West flush with wall
                            doorRot = Quaternion.Euler(0f, 180f, 0f);
                        }
                        else if (minDist == distEast)
                        {
                            // Door sits on East wall: wall normal is +X (East), wall spans along Z axis
                            // Local +Z points East (+X), local X spans North-South flush with wall
                            doorRot = Quaternion.Euler(0f, 90f, 0f);
                        }
                        else
                        {
                            // Door sits on West wall: wall normal is -X (West), wall spans along Z axis
                            // Local +Z points West (-X), local X spans North-South flush with wall
                            doorRot = Quaternion.Euler(0f, 270f, 0f);
                        }
                    }
                    else if (conn.DoorOrientationEuler != Vector3.zero)
                    {
                        doorRot = Quaternion.Euler(conn.DoorOrientationEuler);
                    }
                    else
                    {
                        doorRot = Quaternion.identity;
                    }
                    doorRoot.transform.rotation = doorRot;

                    bool isArchway = conn.DoorDisplayName.Contains("Archway");
                    if (isArchway)
                    {
                        if (conn.DoorDisplayName.Contains("Grand Staircase") || conn.ConnectionId.Contains("staircase"))
                        {
                            // Grand Staircase is an open 4-story architectural atrium with continuous steps;
                            // Skip visual casing so wooden pillars never slice through Flight 0 steps!
                            continue;
                        }

                        // Open Archway: permanent architectural pilasters and lintel header with zero door leaf
                        var archCasing = new GameObject("Archway_Casing");
                        archCasing.transform.SetParent(doorRoot.transform, false);
                        archCasing.transform.localPosition = Vector3.zero;
                        archCasing.transform.localRotation = Quaternion.identity;

                        bool isStairArch = conn.DoorDisplayName.Contains("Grand Staircase");
                        bool isCorridorArch = conn.ConnectionId == "conn_lobby_corridor";
                        float pillarHeight = isStairArch ? 4.5f : 2.8f;
                        float pillarCenterY = pillarHeight * 0.5f;
                        float lintelY = isStairArch ? 4.625f : 2.7f;
                        float trimY = isStairArch ? 4.775f : 2.84f;
                        float archColOffset = isCorridorArch ? 1.15f : 1.6f;
                        float archLintelW = isCorridorArch ? 2.45f : 3.5f;
                        float archTrimW = isCorridorArch ? 2.50f : 3.55f;

                        // Left decorative column
                        var leftCol = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        leftCol.name = "Arch_Pillar_Left";
                        leftCol.transform.SetParent(archCasing.transform, false);
                        leftCol.transform.localPosition = new Vector3(-archColOffset, pillarCenterY, 0f);
                        leftCol.transform.localRotation = Quaternion.identity;
                        leftCol.transform.localScale = new Vector3(0.3f, pillarHeight, 0.45f);
                        var lRend = leftCol.GetComponent<Renderer>();
                        if (lRend != null && mahoganyMat != null) lRend.sharedMaterial = mahoganyMat;

                        // Right decorative column
                        var rightCol = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        rightCol.name = "Arch_Pillar_Right";
                        rightCol.transform.SetParent(archCasing.transform, false);
                        rightCol.transform.localPosition = new Vector3(archColOffset, pillarCenterY, 0f);
                        rightCol.transform.localRotation = Quaternion.identity;
                        rightCol.transform.localScale = new Vector3(0.3f, pillarHeight, 0.45f);
                        var rRend = rightCol.GetComponent<Renderer>();
                        if (rRend != null && mahoganyMat != null) rRend.sharedMaterial = mahoganyMat;

                        // Overhead Arch Header
                        var topArch = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        topArch.name = "Arch_Lintel_Beam";
                        topArch.transform.SetParent(archCasing.transform, false);
                        topArch.transform.localPosition = new Vector3(0f, lintelY, 0f);
                        topArch.transform.localRotation = Quaternion.identity;
                        topArch.transform.localScale = new Vector3(archLintelW, 0.25f, 0.45f);
                        var tRend = topArch.GetComponent<Renderer>();
                        if (tRend != null && mahoganyMat != null) tRend.sharedMaterial = mahoganyMat;

                        // Brass architrave inlay
                        var archTrim = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        archTrim.name = "Arch_Brass_Inlay";
                        archTrim.transform.SetParent(archCasing.transform, false);
                        archTrim.transform.localPosition = new Vector3(0f, trimY, 0f);
                        archTrim.transform.localRotation = Quaternion.identity;
                        archTrim.transform.localScale = new Vector3(archTrimW, 0.05f, 0.47f);
                        var trimRend = archTrim.GetComponent<Renderer>();
                        if (trimRend != null && brassMat != null) trimRend.sharedMaterial = brassMat;
                        var atCol = archTrim.GetComponent<Collider>();
                        if (atCol != null) DestroySafe(atCol);

                        continue;
                    }

                    bool isDoubleDoor = conn.DoorDisplayName.Contains("Double") || conn.DoorDisplayName.Contains("French");
                    float frameWidth = isDoubleDoor ? 3.4f : 2.2f;
                    float jambX = isDoubleDoor ? 1.525f : 0.925f;
                    float clearWidth = isDoubleDoor ? 2.70f : 1.50f;

                    // 1. Stationary Door Casing (Frames wall opening permanently with authentic jambs, header, sill, and plaque)
                    var doorCasing = new GameObject("Door_Casing");
                    doorCasing.transform.SetParent(doorRoot.transform, false);
                    doorCasing.transform.localPosition = Vector3.zero;
                    doorCasing.transform.localRotation = Quaternion.identity;

                    // Left Jamb Post
                    var jambLeft = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    jambLeft.name = "Casing_Jamb_Left";
                    jambLeft.transform.SetParent(doorCasing.transform, false);
                    jambLeft.transform.localPosition = new Vector3(-jambX, 1.375f, 0f);
                    jambLeft.transform.localRotation = Quaternion.identity;
                    jambLeft.transform.localScale = new Vector3(0.35f, 2.75f, 0.44f);
                    var jLCol = jambLeft.GetComponent<BoxCollider>();
                    if (jLCol != null) jLCol.isTrigger = false;
                    var jLRend = jambLeft.GetComponent<Renderer>();
                    if (jLRend != null) jLRend.sharedMaterial = mahoganyMat;

                    // Right Jamb Post
                    var jambRight = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    jambRight.name = "Casing_Jamb_Right";
                    jambRight.transform.SetParent(doorCasing.transform, false);
                    jambRight.transform.localPosition = new Vector3(jambX, 1.375f, 0f);
                    jambRight.transform.localRotation = Quaternion.identity;
                    jambRight.transform.localScale = new Vector3(0.35f, 2.75f, 0.44f);
                    var jRCol = jambRight.GetComponent<BoxCollider>();
                    if (jRCol != null) jRCol.isTrigger = false;
                    var jRRend = jambRight.GetComponent<Renderer>();
                    if (jRRend != null) jRRend.sharedMaterial = mahoganyMat;

                    // Inner Brass Reveal Trims
                    float revealX = isDoubleDoor ? 1.35f : 0.75f;
                    var revealL = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    revealL.name = "Casing_Reveal_Left";
                    revealL.transform.SetParent(doorCasing.transform, false);
                    revealL.transform.localPosition = new Vector3(-revealX, 1.375f, 0f);
                    revealL.transform.localRotation = Quaternion.identity;
                    revealL.transform.localScale = new Vector3(0.04f, 2.75f, 0.46f);
                    var rLRend = revealL.GetComponent<Renderer>();
                    if (rLRend != null) rLRend.sharedMaterial = brassMat;
                    var rlCol = revealL.GetComponent<Collider>();
                    if (rlCol != null) DestroySafe(rlCol);

                    var revealR = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    revealR.name = "Casing_Reveal_Right";
                    revealR.transform.SetParent(doorCasing.transform, false);
                    revealR.transform.localPosition = new Vector3(revealX, 1.375f, 0f);
                    revealR.transform.localRotation = Quaternion.identity;
                    revealR.transform.localScale = new Vector3(0.04f, 2.75f, 0.46f);
                    var rRRend = revealR.GetComponent<Renderer>();
                    if (rRRend != null) rRRend.sharedMaterial = brassMat;
                    var rrCol = revealR.GetComponent<Collider>();
                    if (rrCol != null) DestroySafe(rrCol);

                    // Overhead Lintel Header Beam
                    var lintelHead = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    lintelHead.name = "Casing_Lintel_Header";
                    lintelHead.transform.SetParent(doorCasing.transform, false);
                    lintelHead.transform.localPosition = new Vector3(0f, 2.65f, 0f);
                    lintelHead.transform.localRotation = Quaternion.identity;
                    lintelHead.transform.localScale = new Vector3(frameWidth + 0.05f, 0.28f, 0.46f);
                    var lCol = lintelHead.GetComponent<BoxCollider>();
                    if (lCol != null) lCol.isTrigger = false;
                    var lhRend = lintelHead.GetComponent<Renderer>();
                    if (lhRend != null) lhRend.sharedMaterial = mahoganyMat;

                    // Stepped Cornice Crown
                    var crownCornice = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    crownCornice.name = "Casing_Crown_Cornice";
                    crownCornice.transform.SetParent(doorCasing.transform, false);
                    crownCornice.transform.localPosition = new Vector3(0f, 2.82f, 0f);
                    crownCornice.transform.localRotation = Quaternion.identity;
                    crownCornice.transform.localScale = new Vector3(frameWidth + 0.15f, 0.10f, 0.50f);
                    var crRend = crownCornice.GetComponent<Renderer>();
                    if (crRend != null) crRend.sharedMaterial = walnutMat;
                    var ccCol = crownCornice.GetComponent<Collider>();
                    if (ccCol != null) DestroySafe(ccCol);

                    // Polished Brass Floor Sill Threshold (Collider stripped to guarantee smooth zero-snag player foot navigation)
                    var threshold = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    threshold.name = "Casing_Threshold";
                    threshold.transform.SetParent(doorCasing.transform, false);
                    threshold.transform.localPosition = new Vector3(0f, 0.02f, 0f);
                    threshold.transform.localRotation = Quaternion.identity;
                    threshold.transform.localScale = new Vector3(clearWidth, 0.04f, 0.40f);
                    var thRend = threshold.GetComponent<Renderer>();
                    if (thRend != null) thRend.sharedMaterial = brassMat;
                    var thCol = threshold.GetComponent<Collider>();
                    if (thCol != null) DestroySafe(thCol);

                    // Polished Brass Identification Plaque (Faces corridor / approach room at local -Z)
                    var plaque = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    plaque.name = "Casing_Suite_Plaque";
                    plaque.transform.SetParent(doorCasing.transform, false);
                    plaque.transform.localPosition = new Vector3(0f, 2.62f, -0.235f);
                    plaque.transform.localRotation = Quaternion.identity;
                    plaque.transform.localScale = new Vector3(isDoubleDoor ? 0.65f : 0.50f, 0.12f, 0.02f);
                    var plqRend = plaque.GetComponent<Renderer>();
                    if (plqRend != null) plqRend.sharedMaterial = brassMat;
                    var plCol = plaque.GetComponent<Collider>();
                    if (plCol != null) DestroySafe(plCol);

                    // Door Leaves & Hinges
                    float openAngle = -90f;
                    Transform hingeL = null;
                    Transform hingeR = null;

                    if (isDoubleDoor)
                    {
                        // Double French Doors: Two mirrored leaves meeting at center x = 0
                        float leafW = clearWidth * 0.50f;
                        float hingeX = leafW;

                        // Left Hinge & Leaf
                        var hLGo = new GameObject("Hinge_Left");
                        hLGo.transform.SetParent(doorRoot.transform, false);
                        hLGo.transform.localPosition = new Vector3(-hingeX, 0f, 0f);
                        hLGo.transform.localRotation = Quaternion.identity;
                        hingeL = hLGo.transform;

                        BuildDoorLeafMesh(hLGo.transform, new Vector3(leafW * 0.5f, 1.25f, 0f), new Vector3(leafW, 2.50f, 0.08f),
                            walnutMat, mahoganyMat, brassMat, isRightSide: false);

                        // Right Hinge & Leaf
                        var hRGo = new GameObject("Hinge_Right");
                        hRGo.transform.SetParent(doorRoot.transform, false);
                        hRGo.transform.localPosition = new Vector3(hingeX, 0f, 0f);
                        hRGo.transform.localRotation = Quaternion.identity;
                        hingeR = hRGo.transform;

                        BuildDoorLeafMesh(hRGo.transform, new Vector3(-leafW * 0.5f, 1.25f, 0f), new Vector3(leafW, 2.50f, 0.08f),
                            walnutMat, mahoganyMat, brassMat, isRightSide: true);
                    }
                    else
                    {
                        // Single Door Leaf
                        var hingeGo = new GameObject("Hinge");
                        hingeGo.transform.SetParent(doorRoot.transform, false);
                        hingeGo.transform.localPosition = new Vector3(-0.73f, 0f, 0f);
                        hingeGo.transform.localRotation = Quaternion.identity;
                        hingeL = hingeGo.transform;

                        BuildDoorLeafMesh(hingeGo.transform, new Vector3(0.73f, 1.25f, 0f), new Vector3(1.46f, 2.50f, 0.08f),
                            walnutMat, mahoganyMat, brassMat, isRightSide: false);
                    }

                    // All doors start flush closed inside their frames
                    hingeL.localRotation = Quaternion.identity;
                    if (hingeR != null) hingeR.localRotation = Quaternion.identity;

                    // InteractableDoor component
                    var doorComp = doorRoot.AddComponent<InteractableDoor>();
                    doorComp.DoorHingeTransform = hingeL;
                    doorComp.DoorHingeRightTransform = hingeR;
                    doorComp.OpenAngle = openAngle;
                    doorComp.DoorDisplayName = conn.DoorDisplayName;
                    doorComp.DoorIdProp = conn.RequiredKeyId != null ? $"door_{conn.ConnectionId}" : $"door_unlocked_{conn.ConnectionId}";
                    doorComp.RequiredKeyId = conn.RequiredKeyId ?? string.Empty;
                    doorComp.LockStateProp = conn.RequiresKey ? DoorLockState.Locked : DoorLockState.Unlocked;
                    doorComp.OpenStateProp = DoorOpenState.Closed;

                    // Ensure doorRoot rotation is strictly preserved
                    doorRoot.transform.rotation = doorRot;

#if UNITY_EDITOR
                    var soDoor = new SerializedObject(doorComp);
                    soDoor.FindProperty("doorHingeTransform").objectReferenceValue = hingeL;
                    if (hingeR != null) soDoor.FindProperty("doorHingeRightTransform").objectReferenceValue = hingeR;
                    soDoor.FindProperty("doorId").stringValue = conn.RequiredKeyId != null ? $"door_{conn.ConnectionId}" : $"door_unlocked_{conn.ConnectionId}";
                    soDoor.FindProperty("doorDisplayName").stringValue = conn.DoorDisplayName;
                    soDoor.FindProperty("requiredKeyId").stringValue = conn.RequiredKeyId ?? string.Empty;
                    soDoor.FindProperty("lockState").enumValueIndex = conn.RequiresKey ? (int)DoorLockState.Locked : (int)DoorLockState.Unlocked;
                    soDoor.FindProperty("openState").enumValueIndex = (int)DoorOpenState.Closed;
                    soDoor.FindProperty("openAngle").floatValue = openAngle;
                    soDoor.ApplyModifiedPropertiesWithoutUndo();
#endif
                }
            }
        }

        private static void BuildDoorLeafMesh(Transform hingeParent, Vector3 localPos, Vector3 leafSize,
            Material woodMat, Material panelMat, Material brassMat, bool isRightSide)
        {
            var doorLeafPrefab = Resources.Load<GameObject>("Models/Prop_ArtDeco_DoorLeaf");
            if (doorLeafPrefab != null)
            {
                var doorLeaf = new GameObject("Door_Leaf");
                doorLeaf.transform.SetParent(hingeParent, false);
                doorLeaf.transform.localPosition = localPos;
                doorLeaf.transform.localRotation = Quaternion.identity;
                doorLeaf.transform.localScale = leafSize;

                // Clean unit BoxCollider strictly matching leaf slab bounds
                var leafCol = doorLeaf.AddComponent<BoxCollider>();
                leafCol.center = Vector3.zero;
                leafCol.size = Vector3.one;
                leafCol.isTrigger = false;

                var visual = Object.Instantiate(doorLeafPrefab, doorLeaf.transform, false);
                visual.name = "Door_Leaf_BlenderArtDeco";
                visual.transform.localPosition = Vector3.zero;
                // Prop_ArtDeco_DoorLeaf.fbx was authored in Blender with Door_BrassHardware at +X (+0.38), so Unity's
                // left-handed FBX importer (bakeAxisConversion: 0) imports the handle at local -X (-0.38).
                // - isRightSide == false (single doors & left double leaves, hinge at -X, latch edge at +X):
                //   rotate 180 deg around Y so the handle sits at +0.38 (latch edge, opposite the -X hinge).
                // - isRightSide == true (right double leaves, hinge at +X, center meeting edge at -X):
                //   keep identity rotation so the handle sits at -0.38 (meeting edge, opposite the +X hinge).
                visual.transform.localRotation = isRightSide ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
                visual.transform.localScale = Vector3.one;

                var subRenderers = visual.GetComponentsInChildren<MeshRenderer>(true);
                foreach (var mr in subRenderers)
                {
                    if (mr.name == "Door_WoodFrame" && woodMat != null) mr.sharedMaterial = woodMat;
                    else if (mr.name == "Door_InsetPanels" && panelMat != null) mr.sharedMaterial = panelMat;
                    else if ((mr.name == "Door_BrassKickplate" || mr.name == "Door_BrassHardware") && brassMat != null) mr.sharedMaterial = brassMat;
                }
                foreach (var c in visual.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                // Reparent leaf mesh parts directly under Door_Leaf so DoorLeaves_DecorativePanels_FitStrictlyInsideDoorSlab audits every panel!
                foreach (var mr in subRenderers)
                {
                    mr.transform.SetParent(doorLeaf.transform, true);
                }
                DestroySafe(visual);
                return;
            }

            var fallbackLeaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fallbackLeaf.name = "Door_Leaf";
            fallbackLeaf.transform.SetParent(hingeParent, false);
            fallbackLeaf.transform.localPosition = localPos;
            fallbackLeaf.transform.localRotation = Quaternion.identity;
            fallbackLeaf.transform.localScale = leafSize;
            var leafRend = fallbackLeaf.GetComponent<Renderer>();
            if (leafRend != null && woodMat != null) leafRend.sharedMaterial = woodMat;
            var fbCol = fallbackLeaf.GetComponent<BoxCollider>();
            if (fbCol == null) fbCol = fallbackLeaf.AddComponent<BoxCollider>();
            fbCol.center = Vector3.zero;
            fbCol.size = Vector3.one;
            fbCol.isTrigger = false;
        }

        private static void BuildRoomFurniture(Transform parent, List<RoomDefinition> rooms, Dictionary<string, Material> mats, TomorrowsCrime.Procedural.Core.SeededRandom rng)
        {
            var furnitureRoot = new GameObject("Hotel_SolidFurniture");
            furnitureRoot.transform.SetParent(parent);

            Material mahoganyMat = GetMaterial(mats, "WoodMahogany", new Color(0.35f, 0.18f, 0.12f));
            Material walnutMat = GetMaterial(mats, "WoodWalnut", new Color(0.28f, 0.16f, 0.10f));
            Material greenFeltMat = GetMaterial(mats, "GreenFelt", new Color(0.12f, 0.45f, 0.22f));
            Material velvetGoldMat = GetMaterial(mats, "VelvetGold", new Color(0.85f, 0.70f, 0.25f));
            Material velvetEmeraldMat = GetMaterial(mats, "VelvetEmerald", new Color(0.12f, 0.40f, 0.22f));
            Material marbleIvoryMat = GetMaterial(mats, "MarbleIvory", new Color(0.92f, 0.90f, 0.85f));
            Material marbleBlackMat = GetMaterial(mats, "MarbleBlack", new Color(0.15f, 0.15f, 0.18f));
            Material brassMat = GetMaterial(mats, "BrassGold", new Color(0.88f, 0.75f, 0.35f));
            Material whiteMat = GetMaterial(mats, "ShirtWhite", Color.white);

#if UNITY_EDITOR
            var deskObjPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Models/HotelLobby_ReceptionDesk.obj");
#else
            GameObject deskObjPrefab = null;
#endif

            foreach (var room in rooms)
            {
                float y = room.FloorIndex * 5.0f;

                switch (room.Type)
                {
                    case RoomType.Lobby:
                        BuildLobbyFurnishings(furnitureRoot.transform, new Vector3(0f, y, 0f), mats);
                        break;

                    case RoomType.Reception:
                        // Grounded Mahogany & Black Marble Front Reception Counter at Z = 8.6m (Staff stands behind at Z = 10.6m)
                        var deskRoot = new GameObject("Reception_Desk_Compound");
                        deskRoot.transform.SetParent(furnitureRoot.transform);
                        deskRoot.transform.position = new Vector3(0f, y, 8.6f);

                        var counterBody = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        counterBody.name = "Reception_Counter_Body";
                        counterBody.transform.SetParent(deskRoot.transform, false);
                        counterBody.transform.localPosition = new Vector3(0f, 0.50f, 0f);
                        counterBody.transform.localScale = new Vector3(5.2f, 1.00f, 1.10f);
                        if (counterBody.GetComponent<Renderer>() != null && mahoganyMat != null) counterBody.GetComponent<Renderer>().sharedMaterial = mahoganyMat;

                        var counterTop = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        counterTop.name = "Reception_Counter_MarbleTop";
                        counterTop.transform.SetParent(deskRoot.transform, false);
                        counterTop.transform.localPosition = new Vector3(0f, 1.04f, 0f);
                        counterTop.transform.localScale = new Vector3(5.4f, 0.08f, 1.25f);
                        if (counterTop.GetComponent<Renderer>() != null && marbleBlackMat != null) counterTop.GetComponent<Renderer>().sharedMaterial = marbleBlackMat;

                        // Brass trim ribs along front face
                        for (int r = -5; r <= 5; r++)
                        {
                            var rib = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            rib.name = $"Counter_BrassRib_{r}";
                            rib.transform.SetParent(deskRoot.transform, false);
                            rib.transform.localPosition = new Vector3(r * 0.44f, 0.50f, -0.56f);
                            rib.transform.localScale = new Vector3(0.05f, 0.90f, 0.04f);
                            if (rib.GetComponent<Renderer>() != null && brassMat != null) rib.GetComponent<Renderer>().sharedMaterial = brassMat;
                            var rc = rib.GetComponent<Collider>();
                            if (rc != null) DestroySafe(rc);
                        }

                        var counterCol = deskRoot.AddComponent<BoxCollider>();
                        counterCol.center = new Vector3(0f, 0.54f, 0f);
                        counterCol.size = new Vector3(5.4f, 1.08f, 1.25f);
                        counterCol.isTrigger = false;

                        // Rear Key Cubbies & Staff Lockers Unit flush against North back wall at world Z = 13.6m (parented to deskRoot for compound collision audit)
                        BuildSolidStorageUnit(deskRoot.transform, new Vector3(0f, y, 13.6f), new Vector3(4.0f, 2.4f, 0.4f), walnutMat, "Reception_Lockers_Unit");

                        // Switchboard console and executive safe against North back wall corners (wide open staff area)
                        BuildSolidStorageUnit(furnitureRoot.transform, new Vector3(-5.2f, y, 13.5f), new Vector3(1.4f, 1.8f, 0.6f), walnutMat, "Reception_Switchboard");
                        BuildSolidStorageUnit(furnitureRoot.transform, new Vector3(5.2f, y, 13.5f), new Vector3(1.2f, 1.4f, 0.8f), marbleBlackMat, "Reception_ExecutiveSafe");

                        // Wall full of World Time-Zone Clocks behind the counter on the North wall
                        BuildReceptionWorldClockWall(furnitureRoot.transform, new Vector3(0f, y + 3.05f, 13.84f), mahoganyMat, brassMat, whiteMat);

                        // Interactive 1928 Art Deco Brass Reception Service Bell on the marble counter
                        BuildReceptionServiceBell(deskRoot.transform, new Vector3(1.15f, 1.085f, -0.26f), brassMat, marbleBlackMat);
                        break;

                    case RoomType.UpperLanding:
                    case RoomType.Floor2Promenade:
                    case RoomType.Floor3SkyFoyer:
                        // Grounded Console Table against North walkway wall under hallway tabletop anchors
                        BuildSolidTable(furnitureRoot.transform, new Vector3(4.0f, y, 2.55f),
                            new Vector3(1.8f, 0.85f, 0.70f), walnutMat, $"{room.RoomId}_HallConsoleTable");
                        break;

                    case RoomType.DiningRoom:
                        BuildDiningFurnishings(furnitureRoot.transform, new Vector3(-15f, y, 0f), mats);
                        break;

                    case RoomType.Kitchen:
                        BuildCommercialHotelKitchen(furnitureRoot.transform, new Vector3(-15f, y, 10f), mats);
                        break;

                    case RoomType.BarLounge:
                        BuildBarFurnishings(furnitureRoot.transform, new Vector3(-3f, y, -10f), mats);
                        break;

                    case RoomType.Conservatory:
                        BuildSolidStorageUnit(furnitureRoot.transform, new Vector3(-19f, y, -11f), new Vector3(2.0f, 1.0f, 1.0f), marbleIvoryMat, "Conservatory_StonePlanter");
                        BuildSolidStorageUnit(furnitureRoot.transform, new Vector3(-13f, y, -11f), new Vector3(2.2f, 0.85f, 0.8f), walnutMat, "Conservatory_GardenBench");
                        BuildSolidTable(furnitureRoot.transform, new Vector3(-16f, y, -10f), new Vector3(1.4f, 0.75f, 1.4f), brassMat, "Conservatory_BistroTable");
                        BuildDetailedChair(furnitureRoot.transform, new Vector3(-16f, y, -9.1f), Quaternion.Euler(0f, 180f, 0f), walnutMat, greenFeltMat, "Conservatory_BistroChair_N");
                        BuildDetailedChair(furnitureRoot.transform, new Vector3(-16f, y, -10.9f), Quaternion.Euler(0f, 0f, 0f), walnutMat, greenFeltMat, "Conservatory_BistroChair_S");
                        break;

                    case RoomType.StaffOffice:
                        BuildStaffOfficeFurnishings(furnitureRoot.transform, new Vector3(21f, y, 4f), mats);
                        break;

                    case RoomType.UtilityRoom:
                        BuildUtilityRoomFurnishings(furnitureRoot.transform, new Vector3(21f, y, -4f), mats);
                        break;

                    case RoomType.LuggageStorage:
                        BuildSolidStorageUnit(furnitureRoot.transform, new Vector3(6f, y, -14f), new Vector3(3.2f, 2.0f, 0.8f), mahoganyMat, "Luggage_StorageRack");
                        BuildBellhopLuggageCart(furnitureRoot.transform, new Vector3(4.5f, y, -10f), brassMat, walnutMat, "Luggage_TrolleyCart");
                        break;

                    case RoomType.Library:
                        // Bookshelves flush along North and South walls
                        BuildSolidStorageUnit(furnitureRoot.transform, new Vector3(-11f, y, 6.4f), new Vector3(10.0f, 3.6f, 0.7f), mahoganyMat, "Library_Bookshelf_North");
                        BuildSolidStorageUnit(furnitureRoot.transform, new Vector3(-11f, y, -6.4f), new Vector3(10.0f, 3.6f, 0.7f), mahoganyMat, "Library_Bookshelf_South");
                        // Central study reading desk & chairs
                        BuildSolidTable(furnitureRoot.transform, new Vector3(-11f, y, 0f), new Vector3(3.2f, 0.85f, 1.6f), walnutMat, "Library_StudyReadingDesk");
                        BuildDetailedChair(furnitureRoot.transform, new Vector3(-11f, y, 1.2f), Quaternion.Euler(0f, 180f, 0f), walnutMat, greenFeltMat, "Library_ReadingChair_N");
                        BuildDetailedChair(furnitureRoot.transform, new Vector3(-11f, y, -1.2f), Quaternion.Euler(0f, 0f, 0f), walnutMat, greenFeltMat, "Library_ReadingChair_S");
                        // Terrestrial globe in NW corner
                        BuildFloorGlobe(furnitureRoot.transform, new Vector3(-16.5f, y, 4.5f), brassMat, "Library_TerrestrialGlobe");
                        // Faux backlit architectural windows on West exterior wall
                        BuildBacklitArchitecturalWindow(furnitureRoot.transform, new Vector3(-17.9f, y + 2.2f, 3.5f), Quaternion.Euler(0f, 90f, 0f), new Vector2(2.4f, 1.8f), mahoganyMat, brassMat, "Library_Window_West_N");
                        BuildBacklitArchitecturalWindow(furnitureRoot.transform, new Vector3(-17.9f, y + 2.2f, -3.5f), Quaternion.Euler(0f, 90f, 0f), new Vector2(2.4f, 1.8f), mahoganyMat, brassMat, "Library_Window_West_S");
                        break;

                    case RoomType.CardRoom:
                        // Poker table centered in West half with 4 surrounding chairs
                        BuildSolidTable(furnitureRoot.transform, new Vector3(-14f, y, 10.5f), new Vector3(2.2f, 0.82f, 2.2f), greenFeltMat, "CardRoom_GameTable");
                        BuildDetailedChair(furnitureRoot.transform, new Vector3(-14f, y, 11.8f), Quaternion.Euler(0f, 180f, 0f), walnutMat, velvetEmeraldMat, "CardRoom_GameChair_N");
                        BuildDetailedChair(furnitureRoot.transform, new Vector3(-14f, y, 9.2f), Quaternion.Euler(0f, 0f, 0f), walnutMat, velvetEmeraldMat, "CardRoom_GameChair_S");
                        BuildDetailedChair(furnitureRoot.transform, new Vector3(-15.3f, y, 10.5f), Quaternion.Euler(0f, 90f, 0f), walnutMat, velvetEmeraldMat, "CardRoom_GameChair_W");
                        BuildDetailedChair(furnitureRoot.transform, new Vector3(-12.7f, y, 10.5f), Quaternion.Euler(0f, -90f, 0f), walnutMat, velvetEmeraldMat, "CardRoom_GameChair_E");

                        // Chess table centered in East half with 2 chairs
                        BuildSolidTable(furnitureRoot.transform, new Vector3(-8f, y, 10.5f), new Vector3(1.4f, 0.80f, 1.4f), walnutMat, "CardRoom_ChessTable");
                        BuildDetailedChair(furnitureRoot.transform, new Vector3(-8f, y, 11.5f), Quaternion.Euler(0f, 180f, 0f), walnutMat, velvetGoldMat, "CardRoom_ChessChair_N");
                        BuildDetailedChair(furnitureRoot.transform, new Vector3(-8f, y, 9.5f), Quaternion.Euler(0f, 0f, 0f), walnutMat, velvetGoldMat, "CardRoom_ChessChair_S");

                        // Humidor Credenza flush in SW corner against West wall
                        BuildSolidStorageUnit(furnitureRoot.transform, new Vector3(-17.3f, y, 8.5f), new Vector3(0.6f, 1.5f, 1.8f), mahoganyMat, "CardRoom_HumidorCredenza");
                        // Faux backlit architectural windows on North exterior wall
                        BuildBacklitArchitecturalWindow(furnitureRoot.transform, new Vector3(-14f, y + 2.2f, 13.9f), Quaternion.Euler(0f, 180f, 0f), new Vector2(2.4f, 1.8f), walnutMat, brassMat, "CardRoom_Window_N1");
                        BuildBacklitArchitecturalWindow(furnitureRoot.transform, new Vector3(-8f, y + 2.2f, 13.9f), Quaternion.Euler(0f, 180f, 0f), new Vector2(2.4f, 1.8f), walnutMat, brassMat, "CardRoom_Window_N2");
                        break;

                    case RoomType.MusicSalon:
                        // Richly Dressed 1928 Art Deco Concert Music Salon (South double door at X=-11, Z=+7 kept 100% clear!)
                        {
                            Material velvetEmerald = GetMaterial(mats, "VelvetEmerald", new Color(0.11f, 0.36f, 0.22f));
                            Material carpetBurgundy = GetMaterial(mats, "CarpetBurgundy", new Color(0.48f, 0.11f, 0.16f));
                            Material carpetSapphire = GetMaterial(mats, "CarpetSapphire", new Color(0.12f, 0.20f, 0.38f));

                            // Plush Art Deco salon area carpet under the concert grand piano stage
                            BuildArtDecoAreaRug(furnitureRoot.transform, new Vector3(-7.6f, y, 10.6f), new Vector2(5.2f, 4.5f), carpetSapphire, brassMat, "MusicSalon_StageRug");

                            // AAA Blender Concert Grand Piano angled dramatically toward the listening salon
                            BuildSolidPiano(furnitureRoot.transform, new Vector3(-7.3f, y, 10.8f), mats, Quaternion.Euler(0f, -32f, 0f));

                            // Brass concert sheet-music stand beside piano
                            BuildConcertMusicStand(furnitureRoot.transform, new Vector3(-9.5f, y, 12.4f), Quaternion.Euler(0f, -40f, 0f), brassMat, walnutMat, "MusicSalon_SheetMusicStand");

                            // AAA Blender Vintage Brass-Horn Gramophone in NW corner facing salon
                            BuildVintageGramophone(furnitureRoot.transform, new Vector3(-16.5f, y, 12.9f), mahoganyMat, brassMat, "MusicSalon_Gramophone", Quaternion.Euler(0f, 135f, 0f));

                            // West Concert Listening Lounge: Tufted Emerald Chesterfield Sofa, Tea Table with Candelabra, & Velvet Armchairs
                            BuildChesterfieldSofa(furnitureRoot.transform, new Vector3(-15.4f, y, 10.5f), Quaternion.Euler(0f, 90f, 0f), velvetEmerald, velvetGoldMat, walnutMat, brassMat, "MusicSalon_ListeningSofa");
                            BuildClubSideTableWithDecanter(furnitureRoot.transform, new Vector3(-13.7f, y, 10.5f), mahoganyMat, brassMat, carpetBurgundy, "MusicSalon_TeaTable", includeBankerLamp: true);
                            BuildDetailedChair(furnitureRoot.transform, new Vector3(-13.6f, y, 12.2f), Quaternion.Euler(0f, 142f, 0f), walnutMat, velvetGoldMat, "MusicSalon_AudienceChair_N");
                            BuildDetailedChair(furnitureRoot.transform, new Vector3(-13.6f, y, 8.8f), Quaternion.Euler(0f, 38f, 0f), walnutMat, velvetGoldMat, "MusicSalon_AudienceChair_S");

                            // Sheet music & vinyl credenza flush against West-South wall
                            BuildSolidStorageUnit(furnitureRoot.transform, new Vector3(-17.35f, y, 8.4f), new Vector3(0.6f, 1.85f, 2.0f), walnutMat, "MusicSalon_MusicCabinet");

                            // Grandfather Clock on East-South wall & Twin Potted Kentia Palms framing the concert stage
                            BuildGrandfatherClock(furnitureRoot.transform, new Vector3(-4.65f, y, 8.4f), walnutMat, brassMat, GetMaterial(mats, "ShirtWhite", Color.white), "MusicSalon_GrandfatherClock", Quaternion.Euler(0f, -90f, 0f));
                            BuildPottedKentiaPalm(furnitureRoot.transform, new Vector3(-4.9f, y, 13.1f), brassMat, velvetEmerald, "MusicSalon_Palm_NE");
                            BuildPottedKentiaPalm(furnitureRoot.transform, new Vector3(-17.1f, y, 11.4f), brassMat, velvetEmerald, "MusicSalon_Palm_W");

                            // Tiered Art Deco Brass Chandelier + Warm Framed Wall Paintings & Brass Sconces
                            BuildArtDecoChandelier(furnitureRoot.transform, new Vector3(-11.0f, y + 3.68f, 10.5f), brassMat, "MusicSalon_Chandelier");
                            BuildFramedWallPainting(furnitureRoot.transform, new Vector3(-4.26f, y + 2.35f, 10.8f), Quaternion.Euler(0f, -90f, 0f),
                                new Vector2(2.2f, 1.47f), "Art/Paintings/Art_Lobby_Painting_01", walnutMat, brassMat, "MusicSalon_Painting_East");
                            BuildFramedWallPainting(furnitureRoot.transform, new Vector3(-6.6f, y + 2.35f, 7.26f), Quaternion.Euler(0f, 180f, 0f),
                                new Vector2(1.9f, 1.30f), "Art/Paintings/Art_Lobby_Painting_02", walnutMat, brassMat, "MusicSalon_Painting_SouthEast");
                            BuildArtDecoWallSconce(furnitureRoot.transform, new Vector3(-17.78f, y + 2.25f, 10.5f), Quaternion.Euler(0f, 90f, 0f), brassMat, "MusicSalon_Sconce_W");
                            BuildArtDecoWallSconce(furnitureRoot.transform, new Vector3(-4.22f, y + 2.25f, 12.5f), Quaternion.Euler(0f, -90f, 0f), brassMat, "MusicSalon_Sconce_NE");

                            // Faux backlit architectural windows on North exterior wall
                            BuildBacklitArchitecturalWindow(furnitureRoot.transform, new Vector3(-14f, y + 2.2f, 13.9f), Quaternion.Euler(0f, 180f, 0f), new Vector2(2.4f, 1.8f), walnutMat, brassMat, "MusicSalon_Window_N1");
                            BuildBacklitArchitecturalWindow(furnitureRoot.transform, new Vector3(-8f, y + 2.2f, 13.9f), Quaternion.Euler(0f, 180f, 0f), new Vector2(2.4f, 1.8f), walnutMat, brassMat, "MusicSalon_Window_N2");
                        }
                        break;

                    case RoomType.BilliardsRoom:
                        // Richly Dressed 1928 Art Deco Gentlemen's Billiards Club (East archway (-4,0), North (-11,+7), South (-11,-7) kept 100% clear!)
                        {
                            Material velvetEmerald = GetMaterial(mats, "VelvetEmerald", new Color(0.11f, 0.36f, 0.22f));
                            Material carpetBurgundy = GetMaterial(mats, "CarpetBurgundy", new Color(0.48f, 0.11f, 0.16f));

                            // Plush bordered wool area rug beneath the tournament billiards table
                            BuildArtDecoAreaRug(furnitureRoot.transform, new Vector3(-11f, y, 0f), new Vector2(5.2f, 6.8f), carpetBurgundy, brassMat, "Billiards_CenterRug");

                            // AAA Blender Billiards Table (with pockets, diamond sights, racked balls & resting cues) + Overhead 3-Shade Emerald Lamp
                            BuildSolidBilliardsTable(furnitureRoot.transform, new Vector3(-11f, y, 0f), mats);

                            // Sculpted Wall-Mounted Billiards Cue Rack & Brass Bead Scoreboard against West wall
                            BuildBilliardsCueRackAndScoreboard(furnitureRoot.transform, new Vector3(-17.68f, y, 0f), mahoganyMat, brassMat, walnutMat, "Billiards_CueRack");

                            // NW Spectator Corner: Emerald Chesterfield Sofa + Cocktail Table with Decanter & Banker's Lamp + Kentia Palm
                            BuildChesterfieldSofa(furnitureRoot.transform, new Vector3(-15.0f, y, 5.85f), Quaternion.Euler(0f, 180f, 0f), velvetEmerald, velvetGoldMat, walnutMat, brassMat, "Billiards_SpectatorSofa_NW");
                            BuildClubSideTableWithDecanter(furnitureRoot.transform, new Vector3(-15.0f, y, 4.45f), mahoganyMat, brassMat, carpetBurgundy, "Billiards_CocktailTable_NW", includeBankerLamp: true);
                            BuildPottedKentiaPalm(furnitureRoot.transform, new Vector3(-17.15f, y, 6.05f), brassMat, velvetEmerald, "Billiards_Palm_NW");

                            // SW Spectator Corner: Burgundy Chesterfield Sofa + Cocktail Table + Kentia Palm
                            BuildChesterfieldSofa(furnitureRoot.transform, new Vector3(-15.0f, y, -5.85f), Quaternion.identity, carpetBurgundy, velvetGoldMat, walnutMat, brassMat, "Billiards_SpectatorSofa_SW");
                            BuildClubSideTableWithDecanter(furnitureRoot.transform, new Vector3(-15.0f, y, -4.45f), mahoganyMat, brassMat, velvetEmerald, "Billiards_CocktailTable_SW", includeBankerLamp: true);
                            BuildPottedKentiaPalm(furnitureRoot.transform, new Vector3(-17.15f, y, -6.05f), brassMat, velvetEmerald, "Billiards_Palm_SW");

                            // NE Private Club Spirits Bar & Upholstered Brass Barstools (well clear of North door & East archway!)
                            BuildSolidStorageUnit(furnitureRoot.transform, new Vector3(-6.5f, y, 6.15f), new Vector3(2.8f, 1.12f, 0.82f), mahoganyMat, "Billiards_ClubBar");
                            BuildBarStool(furnitureRoot.transform, new Vector3(-7.2f, y, 5.05f), walnutMat, brassMat, velvetGoldMat, "Billiards_BarStool_1");
                            BuildBarStool(furnitureRoot.transform, new Vector3(-5.8f, y, 5.05f), walnutMat, brassMat, velvetGoldMat, "Billiards_BarStool_2");
                            BuildFramedWallPainting(furnitureRoot.transform, new Vector3(-6.5f, y + 2.38f, 6.74f), Quaternion.identity,
                                new Vector2(2.1f, 1.40f), "Art/Paintings/Art_Lobby_Painting_02", walnutMat, brassMat, "Billiards_Painting_NE");

                            // SE Club Lounge Corner: Brass Floor Globe, Club Armchairs, Side Table & Framed Art
                            BuildFloorGlobe(furnitureRoot.transform, new Vector3(-4.85f, y, -5.75f), brassMat, "Billiards_FloorGlobe");
                            BuildDetailedChair(furnitureRoot.transform, new Vector3(-5.8f, y, -4.45f), Quaternion.Euler(0f, -45f, 0f), walnutMat, velvetGoldMat, "Billiards_ClubChair_SE1");
                            BuildDetailedChair(furnitureRoot.transform, new Vector3(-7.6f, y, -5.45f), Quaternion.Euler(0f, 35f, 0f), walnutMat, velvetEmerald, "Billiards_ClubChair_SE2");
                            BuildClubSideTableWithDecanter(furnitureRoot.transform, new Vector3(-6.75f, y, -4.95f), walnutMat, brassMat, carpetBurgundy, "Billiards_SideTable_SE", includeBankerLamp: false);
                            BuildFramedWallPainting(furnitureRoot.transform, new Vector3(-6.5f, y + 2.38f, -6.74f), Quaternion.Euler(0f, 180f, 0f),
                                new Vector2(2.1f, 1.40f), "Art/Paintings/Art_Lobby_Painting_01", walnutMat, brassMat, "Billiards_Painting_SE");

                            // Warm Brass Art Deco Wall Sconces flanking the East Grand Archway
                            BuildArtDecoWallSconce(furnitureRoot.transform, new Vector3(-4.22f, y + 2.28f, 2.75f), Quaternion.Euler(0f, -90f, 0f), brassMat, "Billiards_Sconce_EN");
                            BuildArtDecoWallSconce(furnitureRoot.transform, new Vector3(-4.22f, y + 2.28f, -2.75f), Quaternion.Euler(0f, -90f, 0f), brassMat, "Billiards_Sconce_ES");

                            // Faux backlit architectural windows on West exterior wall
                            BuildBacklitArchitecturalWindow(furnitureRoot.transform, new Vector3(-17.9f, y + 2.2f, 3.5f), Quaternion.Euler(0f, 90f, 0f), new Vector2(2.4f, 1.8f), mahoganyMat, brassMat, "Billiards_Window_W1");
                            BuildBacklitArchitecturalWindow(furnitureRoot.transform, new Vector3(-17.9f, y + 2.2f, -3.5f), Quaternion.Euler(0f, 90f, 0f), new Vector2(2.4f, 1.8f), mahoganyMat, brassMat, "Billiards_Window_W2");
                        }
                        break;

                    case RoomType.CigarLounge:
                        // Fireplace centered on South exterior wall
                        BuildSolidFireplace(furnitureRoot.transform, new Vector3(-11f, y, -13.5f), mats, "CigarLounge_Fireplace");
                        // Central conversation coffee table and 4 armchairs
                        BuildSolidTable(furnitureRoot.transform, new Vector3(-11f, y, -10.5f), new Vector3(2.2f, 0.55f, 1.4f), mahoganyMat, "CigarLounge_CoffeeTable");
                        BuildDetailedChair(furnitureRoot.transform, new Vector3(-11f, y, -9.2f), Quaternion.Euler(0f, 180f, 0f), walnutMat, velvetGoldMat, "CigarLounge_Armchair_N");
                        BuildDetailedChair(furnitureRoot.transform, new Vector3(-11f, y, -11.8f), Quaternion.Euler(0f, 0f, 0f), walnutMat, velvetGoldMat, "CigarLounge_Armchair_S");
                        BuildDetailedChair(furnitureRoot.transform, new Vector3(-12.6f, y, -10.5f), Quaternion.Euler(0f, 90f, 0f), walnutMat, velvetGoldMat, "CigarLounge_Armchair_W");
                        BuildDetailedChair(furnitureRoot.transform, new Vector3(-9.4f, y, -10.5f), Quaternion.Euler(0f, -90f, 0f), walnutMat, velvetGoldMat, "CigarLounge_Armchair_E");
                        // Humidor cabinet flush against West wall in SW corner (facing East into room)
                        BuildSolidStorageUnit(furnitureRoot.transform, new Vector3(-17.5f, y, -12.5f), new Vector3(1.8f, 2.4f, 0.65f), walnutMat, "CigarLounge_HumidorCabinet", Quaternion.Euler(0f, 90f, 0f));
                        // Cognac bar flush against West wall in NW corner (facing East into room)
                        BuildSolidStorageUnit(furnitureRoot.transform, new Vector3(-17.5f, y, -8.5f), new Vector3(1.8f, 1.6f, 0.65f), walnutMat, "CigarLounge_CognacBar", Quaternion.Euler(0f, 90f, 0f));
                        // Faux backlit architectural windows on South exterior wall
                        BuildBacklitArchitecturalWindow(furnitureRoot.transform, new Vector3(-14.5f, y + 2.2f, -13.9f), Quaternion.Euler(0f, 0f, 0f), new Vector2(2.4f, 1.8f), walnutMat, brassMat, "CigarLounge_Window_S1");
                        BuildBacklitArchitecturalWindow(furnitureRoot.transform, new Vector3(-7.5f, y + 2.2f, -13.9f), Quaternion.Euler(0f, 0f, 0f), new Vector2(2.4f, 1.8f), walnutMat, brassMat, "CigarLounge_Window_S2");
                        break;

                    case RoomType.CrownPenthouse:
                        // Grand fireplace flush against West exterior wall
                        BuildSolidFireplace(furnitureRoot.transform, new Vector3(-17.4f, y, 0f), mats, "Penthouse_GrandFireplace", Quaternion.Euler(0f, 90f, 0f));
                        // Private penthouse bar in NE corner with 2 barstools
                        BuildSolidStorageUnit(furnitureRoot.transform, new Vector3(-7.5f, y, 4.5f), new Vector3(3.2f, 1.15f, 1.0f), walnutMat, "Penthouse_PrivateBar");
                        BuildBarStool(furnitureRoot.transform, new Vector3(-8.2f, y, 3.5f), walnutMat, brassMat, velvetGoldMat, "Penthouse_BarStool_1");
                        BuildBarStool(furnitureRoot.transform, new Vector3(-6.8f, y, 3.5f), walnutMat, brassMat, velvetGoldMat, "Penthouse_BarStool_2");
                        // Central luxury lounge seating with velvet sofa, coffee table, and armchairs
                        BuildSolidTable(furnitureRoot.transform, new Vector3(-13.5f, y, 0f), new Vector3(2.4f, 0.50f, 1.4f), mahoganyMat, "Penthouse_LoungeTable");
                        BuildSolidStorageUnit(furnitureRoot.transform, new Vector3(-13.5f, y, 1.5f), new Vector3(2.8f, 0.85f, 0.9f), velvetGoldMat, "Penthouse_VelvetSofa");
                        BuildDetailedChair(furnitureRoot.transform, new Vector3(-15.5f, y, 0f), Quaternion.Euler(0f, 90f, 0f), walnutMat, velvetGoldMat, "Penthouse_Armchair_W");
                        BuildDetailedChair(furnitureRoot.transform, new Vector3(-11.5f, y, 0f), Quaternion.Euler(0f, -90f, 0f), walnutMat, velvetGoldMat, "Penthouse_Armchair_E");
                        // Faux backlit architectural windows on West exterior wall
                        BuildBacklitArchitecturalWindow(furnitureRoot.transform, new Vector3(-17.9f, y + 2.2f, 4.0f), Quaternion.Euler(0f, 90f, 0f), new Vector2(2.6f, 2.0f), mahoganyMat, brassMat, "Penthouse_Window_W1");
                        BuildBacklitArchitecturalWindow(furnitureRoot.transform, new Vector3(-17.9f, y + 2.2f, -4.0f), Quaternion.Euler(0f, 90f, 0f), new Vector2(2.6f, 2.0f), mahoganyMat, brassMat, "Penthouse_Window_W2");
                        break;

                    case RoomType.Observatory:
                        // Brass Refracting Telescope on solid equatorial tripod facing North sky window
                        BuildAstronomicalTelescope(furnitureRoot.transform, new Vector3(1f, y, 8.2f), brassMat, mahoganyMat, "Observatory_Telescope");
                        // Star chart desk & astronomer chair along West wall
                        BuildSolidTable(furnitureRoot.transform, new Vector3(-2.6f, y, 6.8f), new Vector3(1.8f, 0.85f, 1.0f), walnutMat, "Observatory_StarChartDesk");
                        BuildDetailedChair(furnitureRoot.transform, new Vector3(-2.6f, y, 7.6f), Quaternion.Euler(0f, 180f, 0f), walnutMat, greenFeltMat, "Observatory_AstronomerChair");
                        // Astronomy bookcase flush against East wall
                        BuildSolidStorageUnit(furnitureRoot.transform, new Vector3(5.4f, y, 6.8f), new Vector3(0.6f, 2.4f, 2.8f), mahoganyMat, "Observatory_StarArchive");
                        // Armillary globe in NE corner
                        BuildFloorGlobe(furnitureRoot.transform, new Vector3(4.2f, y, 9.5f), brassMat, "Observatory_ArmillaryGlobe");
                        // Panoramic observation skylight windows on North & East walls
                        BuildBacklitArchitecturalWindow(furnitureRoot.transform, new Vector3(1.0f, y + 2.2f, 10.9f), Quaternion.Euler(0f, 180f, 0f), new Vector2(3.6f, 2.2f), walnutMat, brassMat, "Observatory_SkyWindow_N");
                        BuildBacklitArchitecturalWindow(furnitureRoot.transform, new Vector3(-3.9f, y + 2.2f, 7.0f), Quaternion.Euler(0f, 90f, 0f), new Vector2(2.6f, 1.8f), walnutMat, brassMat, "Observatory_SkyWindow_W");
                        break;

                    case RoomType.Solarium:
                        // Central carved stone fountain
                        BuildSolidStorageUnit(furnitureRoot.transform, new Vector3(1f, y, -7f), new Vector3(2.2f, 1.2f, 2.2f), marbleIvoryMat, "Solarium_StoneFountain");
                        // Sun loungers & bistro table along East side
                        BuildSolidTable(furnitureRoot.transform, new Vector3(3.5f, y, -7f), new Vector3(1.2f, 0.70f, 1.0f), brassMat, "Solarium_LoungerTable");
                        BuildSunLounger(furnitureRoot.transform, new Vector3(3.5f, y, -5.6f), Quaternion.Euler(0f, 180f, 0f), walnutMat, velvetEmeraldMat, "Solarium_SunLounger_1");
                        BuildSunLounger(furnitureRoot.transform, new Vector3(3.5f, y, -8.4f), Quaternion.Euler(0f, 0f, 0f), walnutMat, velvetEmeraldMat, "Solarium_SunLounger_2");
                        // Stone planters in corners
                        BuildSolidStorageUnit(furnitureRoot.transform, new Vector3(-2.8f, y, -10f), new Vector3(1.2f, 1.0f, 1.2f), marbleIvoryMat, "Solarium_Planter_SW");
                        BuildSolidStorageUnit(furnitureRoot.transform, new Vector3(-2.8f, y, -4f), new Vector3(1.2f, 1.0f, 1.2f), marbleIvoryMat, "Solarium_Planter_NW");
                        // Faux terrace windows along South wall
                        BuildBacklitArchitecturalWindow(furnitureRoot.transform, new Vector3(-1.5f, y + 2.2f, -10.9f), Quaternion.Euler(0f, 0f, 0f), new Vector2(2.4f, 1.8f), marbleIvoryMat, brassMat, "Solarium_Window_S1");
                        BuildBacklitArchitecturalWindow(furnitureRoot.transform, new Vector3(3.5f, y + 2.2f, -10.9f), Quaternion.Euler(0f, 0f, 0f), new Vector2(2.4f, 1.8f), marbleIvoryMat, brassMat, "Solarium_Window_S2");
                        break;

                    case RoomType.PresidentialBedroom:
                    case RoomType.GuestRoom101:
                    case RoomType.GuestRoom102:
                    case RoomType.GuestRoom103:
                    case RoomType.GuestRoom104:
                    case RoomType.GuestRoom105:
                    case RoomType.GuestRoom201:
                    case RoomType.GuestRoom202:
                    case RoomType.GuestRoom203:
                    case RoomType.GuestRoom204:
                    case RoomType.GuestRoom205:
                    case RoomType.VIPSuite301:
                    case RoomType.VIPSuite302:
                        // Meaningful pseudorandom suite with King Canopy, Twin Beds (2 beds), Queen Vanity, or Executive layout
                        BuildLuxurySuiteWithEnSuiteShower(furnitureRoot.transform, room, mats, rng);
                        break;

                    case RoomType.PresidentialStudy:
                        // Executive partner desk centered in room
                        BuildSolidTable(furnitureRoot.transform, new Vector3(-11f, y, -10.5f), new Vector3(2.8f, 0.85f, 1.5f), walnutMat, "Presidential_StudyDesk");
                        BuildDetailedChair(furnitureRoot.transform, new Vector3(-11f, y, -9.4f), Quaternion.Euler(0f, 180f, 0f), walnutMat, greenFeltMat, "Presidential_ExecutiveChair");
                        BuildDetailedChair(furnitureRoot.transform, new Vector3(-12.4f, y, -11.8f), Quaternion.Euler(0f, 20f, 0f), walnutMat, velvetGoldMat, "Presidential_VisitorChair_L");
                        BuildDetailedChair(furnitureRoot.transform, new Vector3(-9.6f, y, -11.8f), Quaternion.Euler(0f, -20f, 0f), walnutMat, velvetGoldMat, "Presidential_VisitorChair_R");
                        // Heavy floor safe in SW corner against West wall
                        BuildSolidStorageUnit(furnitureRoot.transform, new Vector3(-17.2f, y, -12.5f), new Vector3(1.1f, 1.6f, 1.1f), marbleBlackMat, "Presidential_FloorSafe");
                        // Bookcase in NW corner against West wall
                        BuildSolidStorageUnit(furnitureRoot.transform, new Vector3(-17.2f, y, -8.5f), new Vector3(0.6f, 2.4f, 2.0f), walnutMat, "Presidential_Bookcase");
                        // Terrestrial globe near east corner
                        BuildFloorGlobe(furnitureRoot.transform, new Vector3(-6.5f, y, -12.0f), brassMat, "Presidential_Globe");
                        // Faux backlit windows on South exterior wall
                        BuildBacklitArchitecturalWindow(furnitureRoot.transform, new Vector3(-14.5f, y + 2.2f, -13.9f), Quaternion.Euler(0f, 0f, 0f), new Vector2(2.4f, 1.8f), walnutMat, brassMat, "Presidential_Window_S1");
                        BuildBacklitArchitecturalWindow(furnitureRoot.transform, new Vector3(-7.5f, y + 2.2f, -13.9f), Quaternion.Euler(0f, 0f, 0f), new Vector2(2.4f, 1.8f), walnutMat, brassMat, "Presidential_Window_S2");
                        break;

                    case RoomType.HousekeepingStorage:
                    case RoomType.LinenStorage:
                    case RoomType.ServiceAnnexFloor2:
                        // Shelves placed flush against SOUTH back wall (clear of North corridor entrance doorways!)
                        BuildSolidStorageUnit(furnitureRoot.transform,
                            new Vector3(room.Bounds.center.x, y, room.Bounds.center.z - room.Bounds.size.z * 0.38f),
                            new Vector3(2.4f, 2.4f, 0.7f), walnutMat, $"{room.RoomId}_Shelves");
                        BuildBellhopLuggageCart(furnitureRoot.transform,
                            new Vector3(room.Bounds.center.x - room.Bounds.size.x * 0.32f, y, room.Bounds.center.z),
                            brassMat, walnutMat, $"{room.RoomId}_LinenCart");
                        break;
                }
            }
        }

        /// <summary>
        /// Furnishes an authentic, pseudorandom luxury guest suite featuring either:
        /// 0: King Canopy Suite (Single King-size four-poster bed + writing desk + armoire + en-suite shower)
        /// 1: Twin Luxury Suite (2 separate twin beds side-by-side + center lamp + luggage trunks + armoire + en-suite shower)
        /// 2: Queen Vanity Suite (Queen bed + full tripartite dressing vanity table & mirror + armoire + en-suite shower)
        /// 3: Executive Diplomatic Suite (King bed + partner desk with banker lamp, typewriter & phone + globe + en-suite shower)
        /// </summary>
        private static void BuildLuxurySuiteWithEnSuiteShower(Transform parent, RoomDefinition room, Dictionary<string, Material> mats, TomorrowsCrime.Procedural.Core.SeededRandom rng)
        {
            var suiteRoot = new GameObject($"Suite_{room.RoomId}_Furnishings");
            suiteRoot.transform.SetParent(parent);

            float yFloor = room.FloorIndex * 5.0f;
            Vector3 center = room.Bounds.center;
            Vector3 size = room.Bounds.size;

            Material mahoganyMat = GetMaterial(mats, "WoodMahogany", new Color(0.35f, 0.18f, 0.12f));
            Material walnutMat = GetMaterial(mats, "WoodWalnut", new Color(0.28f, 0.16f, 0.10f));
            Material velvetGoldMat = GetMaterial(mats, "VelvetGold", new Color(0.85f, 0.70f, 0.25f));
            Material velvetEmeraldMat = GetMaterial(mats, "VelvetEmerald", new Color(0.12f, 0.40f, 0.22f));
            Material carpetBurgundyMat = GetMaterial(mats, "CarpetBurgundy", new Color(0.55f, 0.12f, 0.16f));
            Material carpetSapphireMat = GetMaterial(mats, "CarpetSapphire", new Color(0.12f, 0.20f, 0.42f));
            Material whiteMat = GetMaterial(mats, "ShirtWhite", Color.white);
            Material brassMat = GetMaterial(mats, "BrassGold", new Color(0.88f, 0.75f, 0.35f));
            Material greenFeltMat = GetMaterial(mats, "GreenFelt", new Color(0.12f, 0.45f, 0.22f));
            Material marbleIvoryMat = GetMaterial(mats, "MarbleIvory", new Color(0.92f, 0.90f, 0.85f));

            Material[] duvetPalette = { velvetGoldMat, carpetBurgundyMat, carpetSapphireMat, velvetEmeraldMat };
            Material duvetMat = (rng != null) ? rng.NextItem(duvetPalette) : velvetGoldMat;

            // Determine suite bed configuration:
            // 0 = King Canopy Suite (Single King bed with 4-poster canopy, bench, armoire, desk)
            // 1 = Twin Beds Suite (2 distinct single beds, center nightstand, twin luggage benches, armoire)
            // 2 = Queen Vanity Suite (Queen bed, dressing vanity unit with mirror, stool, perfume)
            // 3 = Executive Diplomatic Suite (King bed, large partner desk with banker lamp, typewriter, globe)
            int layoutType;
            if (room.RoomId == "room_guest_104" || room.RoomId == "room_guest_201" || room.RoomId == "room_guest_204" || room.RoomId == "room_vip_302")
            {
                // Guaranteed 2 Beds for these twin suites
                layoutType = 1;
            }
            else if (room.RoomId == "room_guest_101")
            {
                // Lord Harrington: Executive King Canopy with writing desk
                layoutType = 0;
            }
            else if (room.RoomId == "room_guest_102")
            {
                // Madame Valerie (Crime Scene): Opulent King Canopy with luxury vanity
                layoutType = 2;
            }
            else if (room.RoomId == "room_guest_103")
            {
                // Dr. Sterling: Executive Medical Study Suite
                layoutType = 3;
            }
            else if (room.RoomId == "room_guest_105")
            {
                // Inspector Cross: Detective Suite with typewriter & desk
                layoutType = 3;
            }
            else
            {
                layoutType = (rng != null) ? rng.NextInt(0, 4) : Mathf.Abs(room.RoomId.GetHashCode()) % 4;
            }

            if (size.x >= 12f)
            {
                // Wide Suite Layout (14m or 16m wide): Bedroom on East with headboard flush against North wall, En-Suite Bathroom on West
                Vector3 bedCenter = new Vector3(center.x + 2.5f, yFloor, center.z + size.z * 0.5f - 1.45f);

                if (layoutType == 1)
                {
                    // 2 TWIN BEDS!
                    BuildTwinLuxuryBeds(suiteRoot.transform, bedCenter, yFloor, mahoganyMat, duvetMat, whiteMat, brassMat, walnutMat, room.RoomId, isWide: true);
                }
                else if (layoutType == 2)
                {
                    // Queen Bed with Luxury Dressing Vanity Unit
                    BuildLuxuryFourPosterBed(suiteRoot.transform, bedCenter, yFloor, mahoganyMat, duvetMat, whiteMat, brassMat, $"{room.RoomId}_Bed");
                    BuildDressingVanityUnit(suiteRoot.transform, new Vector3(center.x + 5.5f, yFloor, center.z - size.z * 0.15f), walnutMat, brassMat, marbleIvoryMat, velvetEmeraldMat, $"{room.RoomId}_Vanity");
                }
                else if (layoutType == 3)
                {
                    // Executive Diplomatic Suite with Partner Desk, Typewriter, Banker Lamp & Globe
                    BuildLuxuryFourPosterBed(suiteRoot.transform, bedCenter, yFloor, mahoganyMat, duvetMat, whiteMat, brassMat, $"{room.RoomId}_Bed");
                    BuildExecutivePartnerDeskUnit(suiteRoot.transform, new Vector3(center.x + 5.2f, yFloor, center.z - size.z * 0.15f), walnutMat, greenFeltMat, brassMat, $"{room.RoomId}_Desk");
                    BuildFloorGlobe(suiteRoot.transform, new Vector3(center.x + 5.8f, yFloor, center.z + size.z * 0.38f), brassMat, $"{room.RoomId}_Globe");
                }
                else
                {
                    // Grand King Canopy Suite
                    BuildLuxuryFourPosterBed(suiteRoot.transform, bedCenter, yFloor, mahoganyMat, duvetMat, whiteMat, brassMat, $"{room.RoomId}_Bed");
                    BuildSolidTable(suiteRoot.transform, new Vector3(center.x + 5.5f, yFloor, center.z - size.z * 0.15f), new Vector3(2.0f, 0.85f, 1.1f), walnutMat, $"{room.RoomId}_WritingDesk");
                    BuildDetailedChair(suiteRoot.transform, new Vector3(center.x + 5.5f, yFloor, center.z - size.z * 0.15f + 0.70f), Quaternion.Euler(0f, 180f, 0f), walnutMat, duvetMat, $"{room.RoomId}_DeskChair");
                }

                // Wardrobe Armoire flush against corner wall
                BuildSolidStorageUnit(suiteRoot.transform, new Vector3(center.x + size.x * 0.42f, yFloor, center.z - size.z * 0.35f),
                    new Vector3(1.6f, 2.3f, 0.65f), walnutMat, $"{room.RoomId}_Armoire");

                // En-Suite Luxury Bathroom Zone anchored flush against North-West walls
                float wallWest = center.x - size.x * 0.5f + 0.20f;
                float wallNorth = center.z + size.z * 0.5f - 0.20f;
                Vector3 showerPos = new Vector3(wallWest + 0.72f, yFloor, wallNorth - 0.72f);
                Vector3 vanityPos = new Vector3(wallWest + 2.05f, yFloor, wallNorth - 0.28f);
                Vector3 toiletPos = new Vector3(wallWest + 0.36f, yFloor, wallNorth - 2.15f);
                Vector3 towelPos = new Vector3(wallWest + 2.95f, yFloor, wallNorth - 0.30f);

                BuildEnSuiteBathroom(suiteRoot.transform, showerPos, vanityPos, toiletPos, towelPos, yFloor, mats, room.RoomId);
            }
            else
            {
                // Compact Suite Layout (8m x 8m or 10m x 8m)
                // South-wing suites (Room 103, Room 203, VIP 302) have their entrance doorway on the NORTH wall (Z = -3),
                // so mirror beds, nightstands, and en-suite bathroom onto the SOUTH exterior wall to keep the doorway 100% clear!
                bool southWingNorthDoor = room.RoomId == "room_guest_103" || room.RoomId == "room_guest_203" || room.RoomId == "room_vip_302";

                if (southWingNorthDoor)
                {
                    Vector3 bedCenter = new Vector3(center.x + 1.85f, yFloor, center.z - size.z * 0.5f + 1.45f);
                    Quaternion southWallRot = Quaternion.Euler(0f, 180f, 0f);

                    if (layoutType == 1)
                    {
                        BuildTwinLuxuryBeds(suiteRoot.transform, bedCenter, yFloor, mahoganyMat, duvetMat, whiteMat, brassMat, walnutMat, room.RoomId, isWide: false, bedRot: southWallRot);
                    }
                    else if (layoutType == 2)
                    {
                        BuildLuxuryFourPosterBed(suiteRoot.transform, bedCenter, yFloor, mahoganyMat, duvetMat, whiteMat, brassMat, $"{room.RoomId}_Bed", southWallRot);
                        BuildDressingVanityUnit(suiteRoot.transform, new Vector3(center.x - size.x * 0.5f + 0.42f, yFloor, center.z + 0.55f), walnutMat, brassMat, marbleIvoryMat, velvetEmeraldMat, $"{room.RoomId}_Vanity", Quaternion.Euler(0f, -90f, 0f));
                    }
                    else if (layoutType == 3)
                    {
                        BuildLuxuryFourPosterBed(suiteRoot.transform, bedCenter, yFloor, mahoganyMat, duvetMat, whiteMat, brassMat, $"{room.RoomId}_Bed", southWallRot);
                        BuildExecutivePartnerDeskUnit(suiteRoot.transform, new Vector3(center.x - size.x * 0.5f + 0.72f, yFloor, center.z + 0.55f), walnutMat, greenFeltMat, brassMat, $"{room.RoomId}_Desk", Quaternion.Euler(0f, -90f, 0f));
                    }
                    else
                    {
                        BuildLuxuryFourPosterBed(suiteRoot.transform, bedCenter, yFloor, mahoganyMat, duvetMat, whiteMat, brassMat, $"{room.RoomId}_Bed", southWallRot);
                    }

                    // Grounded nightstand against South wall & writing desk / armoire clear of BOTH North door and VIP 302 East door!
                    BuildSolidTable(suiteRoot.transform, new Vector3(center.x + 3.85f, yFloor, center.z - size.z * 0.5f + 0.70f),
                        new Vector3(0.70f, 0.68f, 0.65f), walnutMat, $"{room.RoomId}_Nightstand");
                    BuildSolidTable(suiteRoot.transform, new Vector3(center.x + 3.60f, yFloor, center.z + 2.30f),
                        new Vector3(1.10f, 0.85f, 1.35f), mahoganyMat, $"{room.RoomId}_WritingDesk");
                    BuildSolidStorageUnit(suiteRoot.transform, new Vector3(center.x - 3.9f, yFloor, center.z + 2.4f),
                        new Vector3(1.3f, 2.3f, 0.60f), walnutMat, $"{room.RoomId}_Armoire");

                    // En-Suite Bathroom anchored cleanly in South-West corner (100% clear of North doorway!)
                    float wallWestS = center.x - size.x * 0.5f + 0.20f;
                    float wallSouth = center.z - size.z * 0.5f + 0.20f;
                    Vector3 showerPosS = new Vector3(wallWestS + 0.72f, yFloor, wallSouth + 0.72f);
                    Vector3 vanityPosS = new Vector3(wallWestS + 2.05f, yFloor, wallSouth + 0.34f);
                    Vector3 toiletPosS = new Vector3(wallWestS + 0.36f, yFloor, wallSouth + 2.15f);
                    Vector3 towelPosS = new Vector3(wallWestS + 2.95f, yFloor, wallSouth + 0.34f);

                    BuildEnSuiteBathroom(suiteRoot.transform, showerPosS, vanityPosS, toiletPosS, towelPosS, yFloor, mats, room.RoomId);
                }
                else
                {
                    Vector3 bedCenter = new Vector3(center.x + 1.85f, yFloor, center.z + size.z * 0.5f - 1.45f);

                    if (layoutType == 1)
                    {
                        BuildTwinLuxuryBeds(suiteRoot.transform, bedCenter, yFloor, mahoganyMat, duvetMat, whiteMat, brassMat, walnutMat, room.RoomId, isWide: false);
                    }
                    else if (layoutType == 2)
                    {
                        BuildLuxuryFourPosterBed(suiteRoot.transform, bedCenter, yFloor, mahoganyMat, duvetMat, whiteMat, brassMat, $"{room.RoomId}_Bed");
                        BuildDressingVanityUnit(suiteRoot.transform, new Vector3(center.x - size.x * 0.5f + 0.42f, yFloor, center.z - 1.55f), walnutMat, brassMat, marbleIvoryMat, velvetEmeraldMat, $"{room.RoomId}_Vanity", Quaternion.Euler(0f, -90f, 0f));
                    }
                    else if (layoutType == 3)
                    {
                        BuildLuxuryFourPosterBed(suiteRoot.transform, bedCenter, yFloor, mahoganyMat, duvetMat, whiteMat, brassMat, $"{room.RoomId}_Bed");
                        BuildExecutivePartnerDeskUnit(suiteRoot.transform, new Vector3(center.x - size.x * 0.5f + 0.72f, yFloor, center.z - 1.55f), walnutMat, greenFeltMat, brassMat, $"{room.RoomId}_Desk", Quaternion.Euler(0f, -90f, 0f));
                    }
                    else
                    {
                        BuildLuxuryFourPosterBed(suiteRoot.transform, bedCenter, yFloor, mahoganyMat, duvetMat, whiteMat, brassMat, $"{room.RoomId}_Bed");
                    }

                    // Grounded Bedside Nightstand & Writing Desk matching room anchors so props never float
                    BuildSolidTable(suiteRoot.transform, new Vector3(center.x + 3.85f, yFloor, center.z + size.z * 0.5f - 0.70f),
                        new Vector3(0.70f, 0.68f, 0.65f), walnutMat, $"{room.RoomId}_Nightstand");
                    BuildSolidTable(suiteRoot.transform, new Vector3(center.x + 3.70f, yFloor, center.z - 1.20f),
                        new Vector3(0.95f, 0.85f, 1.50f), mahoganyMat, $"{room.RoomId}_WritingDesk");

                    // Wardrobe Armoire flush against corner wall
                    BuildSolidStorageUnit(suiteRoot.transform, new Vector3(center.x + 3.8f, yFloor, center.z - 3.2f),
                        new Vector3(1.3f, 2.3f, 0.60f), walnutMat, $"{room.RoomId}_Armoire");

                    // En-Suite Bathroom Zone anchored flush against North-West corner walls (no floating fixtures)
                    float wallWest = center.x - size.x * 0.5f + 0.20f;
                    float wallNorth = center.z + size.z * 0.5f - 0.20f;
                    Vector3 showerPos = new Vector3(wallWest + 0.72f, yFloor, wallNorth - 0.72f);
                    Vector3 vanityPos = new Vector3(wallWest + 2.05f, yFloor, wallNorth - 0.28f);
                    Vector3 toiletPos = new Vector3(wallWest + 0.36f, yFloor, wallNorth - 2.15f);
                    Vector3 towelPos = new Vector3(wallWest + 2.95f, yFloor, wallNorth - 0.30f);

                    BuildEnSuiteBathroom(suiteRoot.transform, showerPos, vanityPos, toiletPos, towelPos, yFloor, mats, room.RoomId);
                }
            }

            // Faux Backlit Architectural Window on exterior wall
            bool isNorth = center.z > 0;
            float winZ = isNorth ? (center.z + size.z * 0.5f - 0.10f) : (center.z - size.z * 0.5f + 0.10f);
            Quaternion winRot = isNorth ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            BuildBacklitArchitecturalWindow(suiteRoot.transform, new Vector3(center.x, yFloor + 2.2f, winZ), winRot,
                new Vector2(2.4f, 1.8f), walnutMat, brassMat, $"{room.RoomId}_Window");
        }

        /// <summary>
        /// Builds an authentic luxury en-suite hotel bathroom featuring:
        /// 1. Tiled Walk-In Shower Stall with rain showerhead, brass riser pipe, and glass enclosure.
        /// 2. Porcelain Vanity Console Sink with brass faucets and wall mirror.
        /// 3. Porcelain Water Closet (Toilet).
        /// 4. Brass Wall Towel Rail with plush white towels.
        /// </summary>
        private static void BuildEnSuiteBathroom(Transform parent, Vector3 showerPos, Vector3 vanityPos, Vector3 toiletPos, Vector3 towelPos,
            float yFloor, Dictionary<string, Material> mats, string suiteName)
        {
            var bathRoot = new GameObject($"{suiteName}_EnSuite_Bathroom");
            bathRoot.transform.SetParent(parent);

            Material slateMat = GetMaterial(mats, "FloorSlate", new Color(0.18f, 0.20f, 0.22f));
            Material whiteMat = GetMaterial(mats, "ShirtWhite", Color.white);
            Material brassMat = GetMaterial(mats, "BrassGold", new Color(0.88f, 0.75f, 0.35f));
            Material marbleIvoryMat = GetMaterial(mats, "MarbleIvory", new Color(0.92f, 0.90f, 0.85f));
            Material mahoganyMat = GetMaterial(mats, "WoodMahogany", new Color(0.35f, 0.18f, 0.12f));

            // 1. Walk-In Corner Tiled Shower Stall (Flush against North-West corner walls)
            var showerRoot = new GameObject($"{suiteName}_ShowerStall");
            showerRoot.transform.SetParent(bathRoot.transform);
            showerRoot.transform.position = showerPos;

            // Slate Shower Tray Base with Curb
            var tray = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tray.name = "Shower_TrayBase";
            tray.transform.SetParent(showerRoot.transform);
            tray.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            tray.transform.localScale = new Vector3(1.44f, 0.12f, 1.44f);
            if (tray.GetComponent<Renderer>() != null) tray.GetComponent<Renderer>().sharedMaterial = slateMat;

            // Brass Floor Drain
            var drain = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            drain.name = "Shower_Drain";
            drain.transform.SetParent(showerRoot.transform);
            drain.transform.localPosition = new Vector3(0f, 0.125f, 0f);
            drain.transform.localScale = new Vector3(0.18f, 0.01f, 0.18f);
            if (drain.GetComponent<Renderer>() != null) drain.GetComponent<Renderer>().sharedMaterial = brassMat;

            // Marble Tiled Back Walls (West & North corner alcove)
            var tileBackW = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tileBackW.name = "Shower_TileWall_West";
            tileBackW.transform.SetParent(showerRoot.transform);
            tileBackW.transform.localPosition = new Vector3(-0.69f, 1.18f, 0f);
            tileBackW.transform.localScale = new Vector3(0.06f, 2.20f, 1.44f);
            if (tileBackW.GetComponent<Renderer>() != null) tileBackW.GetComponent<Renderer>().sharedMaterial = marbleIvoryMat;

            var tileBackN = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tileBackN.name = "Shower_TileWall_North";
            tileBackN.transform.SetParent(showerRoot.transform);
            tileBackN.transform.localPosition = new Vector3(0f, 1.18f, 0.69f);
            tileBackN.transform.localScale = new Vector3(1.44f, 2.20f, 0.06f);
            if (tileBackN.GetComponent<Renderer>() != null) tileBackN.GetComponent<Renderer>().sharedMaterial = marbleIvoryMat;

            // Brass-Framed East Enclosure Partition (with brass frame & header bar, open walk-in entry on South)
            var eastPartition = GameObject.CreatePrimitive(PrimitiveType.Cube);
            eastPartition.name = "Shower_EastPartition";
            eastPartition.transform.SetParent(showerRoot.transform);
            eastPartition.transform.localPosition = new Vector3(0.69f, 1.15f, 0.15f);
            eastPartition.transform.localScale = new Vector3(0.04f, 2.15f, 1.10f);
            if (eastPartition.GetComponent<Renderer>() != null) eastPartition.GetComponent<Renderer>().sharedMaterial = marbleIvoryMat;

            var brassPost = GameObject.CreatePrimitive(PrimitiveType.Cube);
            brassPost.name = "Shower_BrassCornerPost";
            brassPost.transform.SetParent(showerRoot.transform);
            brassPost.transform.localPosition = new Vector3(0.69f, 1.18f, -0.40f);
            brassPost.transform.localScale = new Vector3(0.07f, 2.20f, 0.07f);
            if (brassPost.GetComponent<Renderer>() != null) brassPost.GetComponent<Renderer>().sharedMaterial = brassMat;

            var brassHeader = GameObject.CreatePrimitive(PrimitiveType.Cube);
            brassHeader.name = "Shower_BrassTopBar";
            brassHeader.transform.SetParent(showerRoot.transform);
            brassHeader.transform.localPosition = new Vector3(0f, 2.25f, -0.40f);
            brassHeader.transform.localScale = new Vector3(1.44f, 0.06f, 0.06f);
            if (brassHeader.GetComponent<Renderer>() != null) brassHeader.GetComponent<Renderer>().sharedMaterial = brassMat;

            // Wall-Mounted Brass Shower Riser, Mixer Valve & Rain Showerhead (mounted to North tiled wall)
            var riser = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            riser.name = "Shower_RiserPipe";
            riser.transform.SetParent(showerRoot.transform);
            riser.transform.localPosition = new Vector3(0f, 1.45f, 0.62f);
            riser.transform.localScale = new Vector3(0.04f, 0.65f, 0.04f);
            if (riser.GetComponent<Renderer>() != null) riser.GetComponent<Renderer>().sharedMaterial = brassMat;

            var arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arm.name = "Shower_OverheadArm";
            arm.transform.SetParent(showerRoot.transform);
            arm.transform.localPosition = new Vector3(0f, 2.10f, 0.42f);
            arm.transform.localScale = new Vector3(0.04f, 0.04f, 0.44f);
            if (arm.GetComponent<Renderer>() != null) arm.GetComponent<Renderer>().sharedMaterial = brassMat;

            var head = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            head.name = "Rain_Showerhead";
            head.transform.SetParent(showerRoot.transform);
            head.transform.localPosition = new Vector3(0f, 2.04f, 0.22f);
            head.transform.localScale = new Vector3(0.28f, 0.03f, 0.28f);
            if (head.GetComponent<Renderer>() != null) head.GetComponent<Renderer>().sharedMaterial = brassMat;

            // Solid Shower Box Collider
            var sCol = showerRoot.AddComponent<BoxCollider>();
            sCol.center = new Vector3(0f, 1.1f, 0f);
            sCol.size = new Vector3(1.44f, 2.2f, 1.44f);
            sCol.isTrigger = false;

            // 2. Mahogany & Marble Vanity Console Sink & Wall-Mounted Framed Mirror (Flush against North wall)
            var vanityRoot = new GameObject($"{suiteName}_VanityUnit");
            vanityRoot.transform.SetParent(bathRoot.transform);
            vanityRoot.transform.position = vanityPos;

            var cabinet = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cabinet.name = "Vanity_Cabinet";
            cabinet.transform.SetParent(vanityRoot.transform);
            cabinet.transform.localPosition = new Vector3(0f, 0.40f, 0f);
            cabinet.transform.localScale = new Vector3(0.90f, 0.80f, 0.52f);
            if (cabinet.GetComponent<Renderer>() != null) cabinet.GetComponent<Renderer>().sharedMaterial = mahoganyMat;

            var counter = GameObject.CreatePrimitive(PrimitiveType.Cube);
            counter.name = "Vanity_MarbleCounter";
            counter.transform.SetParent(vanityRoot.transform);
            counter.transform.localPosition = new Vector3(0f, 0.83f, 0f);
            counter.transform.localScale = new Vector3(0.96f, 0.06f, 0.56f);
            if (counter.GetComponent<Renderer>() != null) counter.GetComponent<Renderer>().sharedMaterial = marbleIvoryMat;

            var basin = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            basin.name = "Vanity_Basin";
            basin.transform.SetParent(vanityRoot.transform);
            basin.transform.localPosition = new Vector3(0f, 0.88f, -0.04f);
            basin.transform.localScale = new Vector3(0.44f, 0.045f, 0.34f);
            if (basin.GetComponent<Renderer>() != null) basin.GetComponent<Renderer>().sharedMaterial = whiteMat;

            var spout = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            spout.name = "Brass_Faucet";
            spout.transform.SetParent(vanityRoot.transform);
            spout.transform.localPosition = new Vector3(0f, 0.94f, 0.16f);
            spout.transform.localScale = new Vector3(0.04f, 0.10f, 0.04f);
            if (spout.GetComponent<Renderer>() != null) spout.GetComponent<Renderer>().sharedMaterial = brassMat;

            // Framed Mirror mounted flush onto the North wall (no floating!)
            var mirrorFrame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mirrorFrame.name = "Vanity_FramedMirror";
            mirrorFrame.transform.SetParent(vanityRoot.transform);
            mirrorFrame.transform.localPosition = new Vector3(0f, 1.55f, 0.25f);
            mirrorFrame.transform.localScale = new Vector3(0.82f, 1.05f, 0.04f);
            if (mirrorFrame.GetComponent<Renderer>() != null) mirrorFrame.GetComponent<Renderer>().sharedMaterial = mahoganyMat;

            var mirrorGlass = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mirrorGlass.name = "Vanity_MirrorGlass";
            mirrorGlass.transform.SetParent(mirrorFrame.transform);
            mirrorGlass.transform.localPosition = new Vector3(0f, 0f, -0.35f);
            mirrorGlass.transform.localScale = new Vector3(0.88f, 0.90f, 0.5f);
            if (mirrorGlass.GetComponent<Renderer>() != null) mirrorGlass.GetComponent<Renderer>().sharedMaterial = marbleIvoryMat;

            var vCol = vanityRoot.AddComponent<BoxCollider>();
            vCol.center = new Vector3(0f, 0.45f, 0f);
            vCol.size = new Vector3(0.96f, 0.90f, 0.56f);
            vCol.isTrigger = false;

            // 3. Porcelain Toilet (Flush against West wall, facing East)
            var toiletRoot = new GameObject($"{suiteName}_PorcelainToilet");
            toiletRoot.transform.SetParent(bathRoot.transform);
            toiletRoot.transform.position = toiletPos;
            toiletRoot.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            var bowl = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bowl.name = "Toilet_Bowl";
            bowl.transform.SetParent(toiletRoot.transform);
            bowl.transform.localPosition = new Vector3(0f, 0.22f, 0.06f);
            bowl.transform.localScale = new Vector3(0.42f, 0.44f, 0.54f);
            if (bowl.GetComponent<Renderer>() != null) bowl.GetComponent<Renderer>().sharedMaterial = whiteMat;

            var tank = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tank.name = "Toilet_CisternTank";
            tank.transform.SetParent(toiletRoot.transform);
            tank.transform.localPosition = new Vector3(0f, 0.62f, -0.22f);
            tank.transform.localScale = new Vector3(0.46f, 0.44f, 0.20f);
            if (tank.GetComponent<Renderer>() != null) tank.GetComponent<Renderer>().sharedMaterial = whiteMat;

            var tCol = toiletRoot.AddComponent<BoxCollider>();
            tCol.center = new Vector3(0f, 0.45f, 0f);
            tCol.size = new Vector3(0.48f, 0.9f, 0.65f);
            tCol.isTrigger = false;

            // 4. Grounded Freestanding Brass Towel Valet Stand (with solid floor base, zero floating!)
            var towelRoot = new GameObject($"{suiteName}_TowelValetStand");
            towelRoot.transform.SetParent(bathRoot.transform);
            towelRoot.transform.position = towelPos;

            var standBase = GameObject.CreatePrimitive(PrimitiveType.Cube);
            standBase.name = "TowelStand_MarbleBase";
            standBase.transform.SetParent(towelRoot.transform);
            standBase.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            standBase.transform.localScale = new Vector3(0.62f, 0.06f, 0.30f);
            if (standBase.GetComponent<Renderer>() != null) standBase.GetComponent<Renderer>().sharedMaterial = marbleIvoryMat;

            var uprightL = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            uprightL.name = "TowelStand_PostL";
            uprightL.transform.SetParent(towelRoot.transform);
            uprightL.transform.localPosition = new Vector3(-0.26f, 0.54f, 0f);
            uprightL.transform.localScale = new Vector3(0.035f, 0.50f, 0.035f);
            if (uprightL.GetComponent<Renderer>() != null) uprightL.GetComponent<Renderer>().sharedMaterial = brassMat;

            var uprightR = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            uprightR.name = "TowelStand_PostR";
            uprightR.transform.SetParent(towelRoot.transform);
            uprightR.transform.localPosition = new Vector3(0.26f, 0.54f, 0f);
            uprightR.transform.localScale = new Vector3(0.035f, 0.50f, 0.035f);
            if (uprightR.GetComponent<Renderer>() != null) uprightR.GetComponent<Renderer>().sharedMaterial = brassMat;

            var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rail.name = "Brass_Rail";
            rail.transform.SetParent(towelRoot.transform);
            rail.transform.localPosition = new Vector3(0f, 1.04f, 0f);
            rail.transform.localScale = new Vector3(0.60f, 0.04f, 0.05f);
            if (rail.GetComponent<Renderer>() != null) rail.GetComponent<Renderer>().sharedMaterial = brassMat;

            var towel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            towel.name = "Folded_PlushTowels";
            towel.transform.SetParent(towelRoot.transform);
            towel.transform.localPosition = new Vector3(0f, 0.88f, 0f);
            towel.transform.localScale = new Vector3(0.46f, 0.30f, 0.10f);
            if (towel.GetComponent<Renderer>() != null) towel.GetComponent<Renderer>().sharedMaterial = whiteMat;

            var twCol = towelRoot.AddComponent<BoxCollider>();
            twCol.center = new Vector3(0f, 0.55f, 0f);
            twCol.size = new Vector3(0.62f, 1.10f, 0.30f);
            twCol.isTrigger = false;
        }

        /// <summary>
        /// Builds a majestic 4-poster mahogany luxury bed with plush mattress, quilted velvet duvet,
        /// fluffy pillows, carved footboard, bedposts with brass finials, twin bedside nightstands, and warm bedside lamps.
        /// </summary>
        private static Material _cachedLinenMat;
        private static Material _cachedDuvetEmeraldMat;
        private static Material _cachedDuvetBurgundyMat;
        private static Material _cachedPleatedShadeMat;
        private static Material _cachedNightstandMarbleMat;

        private static Material MakeTexturedLitMat(string name, string albedoPath, string normalPath,
            Color baseColor, float smoothness, float metallic, float normalScale, Vector2 tiling, Color? emission = null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { name = name };
            var tex = Resources.Load<Texture2D>(albedoPath);
            var nrm = !string.IsNullOrEmpty(normalPath) ? Resources.Load<Texture2D>(normalPath) : null;
            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            }
            if (nrm != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", nrm);
                m.EnableKeyword("_NORMALMAP");
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseColor);
            SetTiling(m, tiling);
            SetPBR(m, smoothness, metallic, normalScale);
            if (emission.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                if (tex != null && m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", tex);
            }
            return m;
        }

        private static void BuildLuxuryFourPosterBed(Transform parent, Vector3 bedCenter, float yFloor,
            Material frameMat, Material duvetMat, Material sheetMat, Material brassMat, string name, Quaternion bedRot = default)
        {
            var bedRoot = new GameObject(name);
            bedRoot.transform.SetParent(parent);
            bedRoot.transform.position = bedCenter;
            if (bedRot != default) bedRoot.transform.rotation = bedRot;

            // Solid Bed Box Collider (unchanged dimensions for collision & audit parity)
            var col = bedRoot.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.70f, 0f);
            col.size = new Vector3(2.2f, 1.4f, 2.4f);
            col.isTrigger = false;

            // Try loading real Blender 4.5 LTS sculpted four-poster bed FBX!
            var bedPrefab = Resources.Load<GameObject>("Models/Bed_LuxuryFourPoster");
            if (bedPrefab != null)
            {
                _cachedLinenMat ??= MakeTexturedLitMat("M_Bed_EgyptianLinen",
                    "Textures/PBR/Tex_Linen_Percale", "Textures/PBR/Tex_Linen_Percale_Normal",
                    Color.white, 0.12f, 0.0f, 0.35f, new Vector2(2f, 2f));
                _cachedDuvetEmeraldMat ??= MakeTexturedLitMat("M_Bed_VelvetEmerald",
                    "Textures/PBR/Tex_Duvet_VelvetEmerald", "Textures/PBR/Tex_Duvet_VelvetEmerald_Normal",
                    Color.white, 0.16f, 0.0f, 0.55f, new Vector2(2f, 2f));
                _cachedDuvetBurgundyMat ??= MakeTexturedLitMat("M_Bed_VelvetBurgundy",
                    "Textures/PBR/Tex_Duvet_VelvetBurgundy", "Textures/PBR/Tex_Duvet_VelvetBurgundy_Normal",
                    Color.white, 0.16f, 0.0f, 0.55f, new Vector2(2f, 2f));

                bool useBurgundy = (Mathf.Abs(name.GetHashCode()) % 2) == 1;
                Material chosenDuvet = useBurgundy ? _cachedDuvetBurgundyMat : _cachedDuvetEmeraldMat;

                var inst = Object.Instantiate(bedPrefab, bedRoot.transform, false);
                inst.name = "Bed_BlenderMesh";
                inst.transform.localPosition = Vector3.zero;
                // Rotate 180 deg Y so headboard hugs +Z wall and pillows/duvet/footboard open into room (-Z)
                inst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

                foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    switch (mr.name)
                    {
                        case "Bed_Frame":
                            if (frameMat != null) mr.sharedMaterial = frameMat;
                            break;
                        case "Bed_BrassTrim":
                            if (brassMat != null) mr.sharedMaterial = brassMat;
                            break;
                        case "Bed_HeadboardPanel":
                        case "Bed_Duvet":
                            mr.sharedMaterial = chosenDuvet;
                            break;
                        case "Bed_Mattress":
                        case "Bed_SheetCuff":
                        case "Bed_Pillows":
                            mr.sharedMaterial = _cachedLinenMat;
                            break;
                    }
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }

                // Ensure direct "Headboard" child exists for unit-test & inspector hierarchy parity
                var hbAnchor = new GameObject("Headboard");
                hbAnchor.transform.SetParent(bedRoot.transform, false);
                hbAnchor.transform.localPosition = new Vector3(0f, 0.90f, 1.04f);

                // Twin sculpted Art Deco nightstands with pleated silk lamps
                BuildNightstandWithLamp(bedRoot.transform, new Vector3(-1.55f, 0f, 0.72f), frameMat, brassMat, _cachedLinenMat, "Nightstand_L");
                BuildNightstandWithLamp(bedRoot.transform, new Vector3(1.55f, 0f, 0.72f), frameMat, brassMat, _cachedLinenMat, "Nightstand_R");
                return;
            }

            // Wooden Bed Base Frame (fallback only if FBX missing)
            var bedFrame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bedFrame.name = "Bed_Base_Frame";
            bedFrame.transform.SetParent(bedRoot.transform);
            bedFrame.transform.localPosition = new Vector3(0f, 0.20f, 0f);
            bedFrame.transform.localScale = new Vector3(2.05f, 0.20f, 2.25f);
            if (bedFrame.GetComponent<Renderer>() != null && frameMat != null) bedFrame.GetComponent<Renderer>().sharedMaterial = frameMat;

            // Mattress
            var mattress = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mattress.name = "Mattress";
            mattress.transform.SetParent(bedRoot.transform);
            mattress.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            mattress.transform.localScale = new Vector3(1.95f, 0.40f, 2.15f);
            var mRend = mattress.GetComponent<Renderer>();
            if (mRend != null && sheetMat != null) mRend.sharedMaterial = sheetMat;

            // Quilted Duvet Runner
            var duvet = GameObject.CreatePrimitive(PrimitiveType.Cube);
            duvet.name = "Duvet_Runner";
            duvet.transform.SetParent(bedRoot.transform);
            duvet.transform.localPosition = new Vector3(0f, 0.50f, -0.45f);
            duvet.transform.localScale = new Vector3(1.98f, 0.35f, 1.10f);
            var dRend = duvet.GetComponent<Renderer>();
            if (dRend != null && duvetMat != null) dRend.sharedMaterial = duvetMat;

            // Two White Linen Pillows propped against Headboard
            for (int i = 0; i < 2; i++)
            {
                var pillow = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pillow.name = $"Pillow_{i}";
                pillow.transform.SetParent(bedRoot.transform);
                pillow.transform.localPosition = new Vector3(i == 0 ? -0.52f : 0.52f, 0.68f, 0.75f);
                pillow.transform.localRotation = Quaternion.Euler(20f, 0f, 0f);
                pillow.transform.localScale = new Vector3(0.65f, 0.15f, 0.40f);
                if (pillow.GetComponent<Renderer>() != null && sheetMat != null) pillow.GetComponent<Renderer>().sharedMaterial = sheetMat;
            }

            // Carved Mahogany Headboard
            var headboard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            headboard.name = "Headboard";
            headboard.transform.SetParent(bedRoot.transform);
            headboard.transform.localPosition = new Vector3(0f, 0.85f, 1.05f);
            headboard.transform.localScale = new Vector3(2.15f, 1.10f, 0.14f);
            var hRend = headboard.GetComponent<Renderer>();
            if (hRend != null && frameMat != null) hRend.sharedMaterial = frameMat;

            // Carved Mahogany Footboard
            var footboard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            footboard.name = "Footboard";
            footboard.transform.SetParent(bedRoot.transform);
            footboard.transform.localPosition = new Vector3(0f, 0.45f, -1.05f);
            footboard.transform.localScale = new Vector3(2.15f, 0.50f, 0.14f);
            if (footboard.GetComponent<Renderer>() != null && frameMat != null) footboard.GetComponent<Renderer>().sharedMaterial = frameMat;

            // 4 Turned Corner Bedposts with Brass Finials
            Vector3[] postPositions = {
                new Vector3(-1.05f, 0.95f, 1.10f),
                new Vector3(1.05f, 0.95f, 1.10f),
                new Vector3(-1.05f, 0.95f, -1.10f),
                new Vector3(1.05f, 0.95f, -1.10f)
            };
            for (int i = 0; i < 4; i++)
            {
                var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                post.name = $"Bedpost_{i}";
                post.transform.SetParent(bedRoot.transform);
                post.transform.localPosition = postPositions[i];
                post.transform.localScale = new Vector3(0.08f, 0.95f, 0.08f);
                var pRend = post.GetComponent<Renderer>();
                if (pRend != null && frameMat != null) pRend.sharedMaterial = frameMat;

                var finial = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                finial.name = $"Finial_{i}";
                finial.transform.SetParent(post.transform);
                finial.transform.localPosition = new Vector3(0f, 1.02f, 0f);
                finial.transform.localScale = new Vector3(1.5f, 0.14f, 1.5f);
                if (finial.GetComponent<Renderer>() != null && brassMat != null) finial.GetComponent<Renderer>().sharedMaterial = brassMat;
            }

            // Twin Bedside Nightstands with Glowing Lamps
            BuildNightstandWithLamp(bedRoot.transform, new Vector3(-1.55f, 0f, 0.70f), frameMat, brassMat, sheetMat, "Nightstand_L");
            BuildNightstandWithLamp(bedRoot.transform, new Vector3(1.55f, 0f, 0.70f), frameMat, brassMat, sheetMat, "Nightstand_R");
        }

        private static GameObject BuildDetailedChair(Transform parent, Vector3 localPos, Quaternion localRot, Material woodMat, Material fabricMat, string name)
        {
            // Sculpted luxury 1928 Art Deco Wingback Velvet Armchair (replaces flat boxy OBJ mesh!)
            var chairGo = new GameObject(name);
            chairGo.transform.SetParent(parent, false);
            chairGo.transform.localPosition = localPos;
            chairGo.transform.localRotation = localRot;

            var rootCol = chairGo.AddComponent<BoxCollider>();
            rootCol.center = new Vector3(0f, 0.52f, 0f);
            rootCol.size = new Vector3(0.86f, 1.04f, 0.86f);
            rootCol.isTrigger = false;

            var brassFootMat = GetSharedChairBrassMaterial();

            var armchairPrefab = Resources.Load<GameObject>("Models/Prop_DiningChair_ArtDeco_AAA")
                              ?? Resources.Load<GameObject>("Models/Prop_ArtDeco_Armchair");
            if (armchairPrefab != null)
            {
                var visual = Object.Instantiate(armchairPrefab, chairGo.transform, false);
                visual.name = "Chair_BlenderArtDeco";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                bool isAAA = armchairPrefab.name.Contains("DiningChair_ArtDeco_AAA");
                visual.transform.localScale = isAAA ? new Vector3(1.10f, 1.06f, 1.10f) : new Vector3(1.06f, 1.08f, 1.06f);
                foreach (var mr in visual.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if ((mr.name == "Chair_WoodFrame" || mr.name == "Chair_Wood") && woodMat != null) mr.sharedMaterial = woodMat;
                    else if ((mr.name == "Chair_BrassTrim" || mr.name == "Chair_Brass") && brassFootMat != null) mr.sharedMaterial = brassFootMat;
                    else if ((mr.name == "Chair_Upholstery" || mr.name == "Chair_Fabric") && fabricMat != null) mr.sharedMaterial = fabricMat;
                }
                foreach (var c in visual.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                var seatComp = chairGo.AddComponent<InteractableSeat>();
                seatComp.Configure("Art Deco Velvet Armchair", new Vector3(0f, 0.46f, 0.08f), new Vector3(0f, 0f, 0.92f), 0.78f, 105f, 0f);
                return chairGo;
            }

            // 1. Four Tapered Turned Walnut Legs with Antique Brass Ferrule Feet
            Vector3[] legOffsets = {
                new Vector3(-0.30f, 0.19f, -0.28f),
                new Vector3(0.30f, 0.19f, -0.28f),
                new Vector3(-0.30f, 0.19f, 0.28f),
                new Vector3(0.30f, 0.19f, 0.28f)
            };
            for (int i = 0; i < 4; i++)
            {
                var leg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                leg.name = $"Leg_{i}";
                leg.transform.SetParent(chairGo.transform, false);
                leg.transform.localPosition = legOffsets[i];
                leg.transform.localScale = new Vector3(0.055f, 0.19f, 0.055f);
                if (woodMat != null) leg.GetComponent<Renderer>().sharedMaterial = woodMat;
                if (leg.GetComponent<Collider>() != null) DestroySafe(leg.GetComponent<Collider>());

                var foot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                foot.name = $"BrassFoot_{i}";
                foot.transform.SetParent(chairGo.transform, false);
                foot.transform.localPosition = new Vector3(legOffsets[i].x, 0.04f, legOffsets[i].z);
                foot.transform.localScale = new Vector3(0.062f, 0.04f, 0.062f);
                foot.GetComponent<Renderer>().sharedMaterial = brassFootMat;
                if (foot.GetComponent<Collider>() != null) DestroySafe(foot.GetComponent<Collider>());
            }

            // 2. Carved Walnut Base Frame Apron
            var apron = GameObject.CreatePrimitive(PrimitiveType.Cube);
            apron.name = "Chair_WoodApron";
            apron.transform.SetParent(chairGo.transform, false);
            apron.transform.localPosition = new Vector3(0f, 0.36f, 0f);
            apron.transform.localScale = new Vector3(0.72f, 0.09f, 0.68f);
            if (woodMat != null) apron.GetComponent<Renderer>().sharedMaterial = woodMat;
            if (apron.GetComponent<Collider>() != null) DestroySafe(apron.GetComponent<Collider>());

            // 3. Plush Rounded Velvet Seat Cushion (two-layer silhouette)
            var seat = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seat.name = "Seat_Base";
            seat.transform.SetParent(chairGo.transform, false);
            seat.transform.localPosition = new Vector3(0f, 0.44f, 0f);
            seat.transform.localScale = new Vector3(0.68f, 0.10f, 0.64f);
            if (fabricMat != null) seat.GetComponent<Renderer>().sharedMaterial = fabricMat;
            if (seat.GetComponent<Collider>() != null) DestroySafe(seat.GetComponent<Collider>());

            var cushion = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cushion.name = "Seat_PlushCushion";
            cushion.transform.SetParent(chairGo.transform, false);
            cushion.transform.localPosition = new Vector3(0f, 0.49f, -0.02f);
            cushion.transform.localScale = new Vector3(0.66f, 0.13f, 0.62f);
            if (fabricMat != null) cushion.GetComponent<Renderer>().sharedMaterial = fabricMat;
            if (cushion.GetComponent<Collider>() != null) DestroySafe(cushion.GetComponent<Collider>());

            // 4. Reclined Tufted Backrest with Curved Top Crest & Brass Trim Rail (Local +Z = FORWARD facing table/hearth!)
            var backPivot = new GameObject("Backrest_Pivot");
            backPivot.transform.SetParent(chairGo.transform, false);
            backPivot.transform.localPosition = new Vector3(0f, 0.46f, -0.25f);
            backPivot.transform.localRotation = Quaternion.Euler(-10f, 0f, 0f);

            var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
            back.name = "Backrest";
            back.transform.SetParent(backPivot.transform, false);
            back.transform.localPosition = new Vector3(0f, 0.36f, 0f);
            back.transform.localScale = new Vector3(0.66f, 0.64f, 0.12f);
            if (fabricMat != null) back.GetComponent<Renderer>().sharedMaterial = fabricMat;
            if (back.GetComponent<Collider>() != null) DestroySafe(back.GetComponent<Collider>());

            var crest = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            crest.name = "Backrest_Crest";
            crest.transform.SetParent(backPivot.transform, false);
            crest.transform.localPosition = new Vector3(0f, 0.68f, 0f);
            crest.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            crest.transform.localScale = new Vector3(0.14f, 0.33f, 0.14f);
            if (fabricMat != null) crest.GetComponent<Renderer>().sharedMaterial = fabricMat;
            if (crest.GetComponent<Collider>() != null) DestroySafe(crest.GetComponent<Collider>());

            var trim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            trim.name = "Backrest_BrassTrim";
            trim.transform.SetParent(backPivot.transform, false);
            trim.transform.localPosition = new Vector3(0f, 0.56f, -0.065f);
            trim.transform.localScale = new Vector3(0.64f, 0.025f, 0.02f);
            trim.GetComponent<Renderer>().sharedMaterial = brassFootMat;
            if (trim.GetComponent<Collider>() != null) DestroySafe(trim.GetComponent<Collider>());

            for (int side = -1; side <= 1; side += 2)
            {
                var wing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wing.name = side < 0 ? "Wing_L" : "Wing_R";
                wing.transform.SetParent(backPivot.transform, false);
                wing.transform.localPosition = new Vector3(side * 0.34f, 0.42f, 0.09f);
                wing.transform.localRotation = Quaternion.Euler(0f, side * 18f, 0f);
                wing.transform.localScale = new Vector3(0.08f, 0.46f, 0.24f);
                if (fabricMat != null) wing.GetComponent<Renderer>().sharedMaterial = fabricMat;
                if (wing.GetComponent<Collider>() != null) DestroySafe(wing.GetComponent<Collider>());

                var armBase = GameObject.CreatePrimitive(PrimitiveType.Cube);
                armBase.name = side < 0 ? "ArmBase_L" : "ArmBase_R";
                armBase.transform.SetParent(chairGo.transform, false);
                armBase.transform.localPosition = new Vector3(side * 0.34f, 0.54f, -0.02f);
                armBase.transform.localScale = new Vector3(0.10f, 0.24f, 0.58f);
                if (fabricMat != null) armBase.GetComponent<Renderer>().sharedMaterial = fabricMat;
                if (armBase.GetComponent<Collider>() != null) DestroySafe(armBase.GetComponent<Collider>());

                var armRoll = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                armRoll.name = side < 0 ? "ArmRoll_L" : "ArmRoll_R";
                armRoll.transform.SetParent(chairGo.transform, false);
                armRoll.transform.localPosition = new Vector3(side * 0.34f, 0.67f, 0.01f);
                armRoll.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                armRoll.transform.localScale = new Vector3(0.135f, 0.32f, 0.135f);
                if (fabricMat != null) armRoll.GetComponent<Renderer>().sharedMaterial = fabricMat;
                if (armRoll.GetComponent<Collider>() != null) DestroySafe(armRoll.GetComponent<Collider>());

                var knuckle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                knuckle.name = side < 0 ? "ArmWoodCap_L" : "ArmWoodCap_R";
                knuckle.transform.SetParent(chairGo.transform, false);
                knuckle.transform.localPosition = new Vector3(side * 0.34f, 0.67f, 0.32f);
                knuckle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                knuckle.transform.localScale = new Vector3(0.11f, 0.025f, 0.11f);
                if (woodMat != null) knuckle.GetComponent<Renderer>().sharedMaterial = woodMat;
                if (knuckle.GetComponent<Collider>() != null) DestroySafe(knuckle.GetComponent<Collider>());
            }

            for (int row = 0; row < 2; row++)
            {
                for (int col = -1; col <= 1; col++)
                {
                    var tuft = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    tuft.name = $"Tuft_{row}_{col}";
                    tuft.transform.SetParent(backPivot.transform, false);
                    tuft.transform.localPosition = new Vector3(col * 0.16f, 0.28f + row * 0.20f, 0.062f);
                    tuft.transform.localScale = new Vector3(0.032f, 0.032f, 0.024f);
                    tuft.GetComponent<Renderer>().sharedMaterial = brassFootMat;
                    if (tuft.GetComponent<Collider>() != null) DestroySafe(tuft.GetComponent<Collider>());
                }
            }

            var fallbackSeat = chairGo.AddComponent<InteractableSeat>();
            fallbackSeat.Configure("Art Deco Velvet Armchair", new Vector3(0f, 0.46f, 0.08f), new Vector3(0f, 0f, 0.92f), 0.78f, 105f, 0f);

            return chairGo;
        }

        private static void BuildNightstandWithLamp(Transform parent, Vector3 localPos, Material woodMat, Material brassMat, Material shadeMat, string name)
        {
            var standGo = new GameObject(name);
            standGo.transform.SetParent(parent, false);
            standGo.transform.localPosition = localPos;

            var col = standGo.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.34f, 0f);
            col.size = new Vector3(0.58f, 0.68f, 0.50f);
            col.isTrigger = false;

            var nsPrefab = Resources.Load<GameObject>("Models/Nightstand_ArtDeco");
            if (nsPrefab != null)
            {
                _cachedPleatedShadeMat ??= MakeTexturedLitMat("M_Lamp_PleatedSilk",
                    "Textures/PBR/Tex_LampShade_PleatedSilk", "Textures/PBR/Tex_LampShade_PleatedSilk_Normal",
                    Color.white, 0.18f, 0.0f, 0.65f, Vector2.one, new Color(0.95f, 0.70f, 0.38f) * 0.65f);
                _cachedNightstandMarbleMat ??= MakeTexturedLitMat("M_Nightstand_IvoryMarble",
                    "Textures/PBR/Tex_Linen_Percale", null,
                    new Color(0.90f, 0.87f, 0.82f), 0.88f, 0.02f, 0.0f, Vector2.one);

                var inst = Object.Instantiate(nsPrefab, standGo.transform, false);
                inst.name = "Nightstand_BlenderMesh";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;

                foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    switch (mr.name)
                    {
                        case "Nightstand_Wood":
                            if (woodMat != null) mr.sharedMaterial = woodMat;
                            break;
                        case "Nightstand_MarbleTop":
                            mr.sharedMaterial = _cachedNightstandMarbleMat;
                            break;
                        case "Nightstand_BrassAndLampBase":
                            if (brassMat != null) mr.sharedMaterial = brassMat;
                            break;
                        case "Lamp_PleatedShade":
                            mr.sharedMaterial = _cachedPleatedShadeMat;
                            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            break;
                    }
                }

                // Soft warm honey-amber bedside glow (eliminates blown-out white wall hotspot!)
                var nsLightGo = new GameObject("Bedside_Light");
                nsLightGo.transform.SetParent(standGo.transform, false);
                nsLightGo.transform.localPosition = new Vector3(0f, 1.02f, 0f);
                var nsLight = nsLightGo.AddComponent<Light>();
                nsLight.type = LightType.Point;
                nsLight.color = new Color(1.0f, 0.78f, 0.48f);
                nsLight.intensity = 3.2f;
                nsLight.range = 4.6f;
                nsLight.shadows = LightShadows.None;
                return;
            }

            var table = GameObject.CreatePrimitive(PrimitiveType.Cube);
            table.name = "Table";
            table.transform.SetParent(standGo.transform);
            table.transform.localPosition = new Vector3(0f, 0.32f, 0f);
            table.transform.localScale = new Vector3(0.55f, 0.65f, 0.50f);
            var tRend = table.GetComponent<Renderer>();
            if (tRend != null) tRend.sharedMaterial = woodMat;

            // Lamp Base
            var baseGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            baseGo.name = "Lamp_Base";
            baseGo.transform.SetParent(standGo.transform);
            baseGo.transform.localPosition = new Vector3(0f, 0.70f, 0f);
            baseGo.transform.localScale = new Vector3(0.14f, 0.08f, 0.14f);
            var bRend = baseGo.GetComponent<Renderer>();
            if (bRend != null) bRend.sharedMaterial = brassMat;

            // Lamp Shade
            var shade = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shade.name = "Lamp_Shade";
            shade.transform.SetParent(standGo.transform);
            shade.transform.localPosition = new Vector3(0f, 0.88f, 0f);
            shade.transform.localScale = new Vector3(0.25f, 0.18f, 0.25f);
            var sRend = shade.GetComponent<Renderer>();
            if (sRend != null) sRend.sharedMaterial = shadeMat;

            // Warm Bedside Glow Light
            var lightGo = new GameObject("Bedside_Light");
            lightGo.transform.SetParent(standGo.transform);
            lightGo.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.88f, 0.68f);
            l.intensity = 4.8f;
            l.range = 4.8f;
        }

        private static void BuildTwinLuxuryBeds(Transform parent, Vector3 center, float yFloor, Material woodMat, Material duvetMat, Material sheetMat, Material brassMat, Material walnutMat, string suiteName, bool isWide, Quaternion bedRot = default)
        {
            var twinsRoot = new GameObject($"{suiteName}_TwinBeds_Set");
            twinsRoot.transform.SetParent(parent);
            twinsRoot.transform.position = center;
            if (bedRot != default) twinsRoot.transform.rotation = bedRot;

            float bedSpacing = isWide ? 1.55f : 1.35f;

            // Bed 1 (Left / West)
            BuildSingleTwinBed(twinsRoot.transform, new Vector3(-bedSpacing, 0f, 0f), woodMat, duvetMat, sheetMat, brassMat, $"{suiteName}_TwinBed_A");
            // Bed 2 (Right / East)
            BuildSingleTwinBed(twinsRoot.transform, new Vector3(bedSpacing, 0f, 0f), woodMat, duvetMat, sheetMat, brassMat, $"{suiteName}_TwinBed_B");

            // Shared Central Nightstand with Lamp
            BuildNightstandWithLamp(twinsRoot.transform, new Vector3(0f, 0f, 0.65f), walnutMat, brassMat, sheetMat, $"{suiteName}_CenterNightstand");

            // Twin Footboard Luggage Benches with Leather Suitcases
            BuildLuggageBenchWithSuitcase(twinsRoot.transform, new Vector3(-bedSpacing, 0f, -1.35f), walnutMat, brassMat, $"{suiteName}_LuggageBench_A");
            BuildLuggageBenchWithSuitcase(twinsRoot.transform, new Vector3(bedSpacing, 0f, -1.35f), walnutMat, brassMat, $"{suiteName}_LuggageBench_B");
        }

        private static void BuildSingleTwinBed(Transform parent, Vector3 localPos, Material frameMat, Material duvetMat, Material sheetMat, Material brassMat, string name)
        {
            var bedRoot = new GameObject(name);
            bedRoot.transform.SetParent(parent);
            bedRoot.transform.localPosition = localPos;

            var col = bedRoot.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.45f, 0f);
            col.size = new Vector3(1.25f, 0.9f, 2.1f);
            col.isTrigger = false;

            // Mattress
            var mattress = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mattress.name = "Twin_Mattress";
            mattress.transform.SetParent(bedRoot.transform);
            mattress.transform.localPosition = new Vector3(0f, 0.42f, 0f);
            mattress.transform.localScale = new Vector3(1.15f, 0.35f, 2.0f);
            var mRend = mattress.GetComponent<Renderer>();
            if (mRend != null) mRend.sharedMaterial = sheetMat;

            // Duvet
            var duvet = GameObject.CreatePrimitive(PrimitiveType.Cube);
            duvet.name = "Twin_Duvet";
            duvet.transform.SetParent(bedRoot.transform);
            duvet.transform.localPosition = new Vector3(0f, 0.48f, -0.4f);
            duvet.transform.localScale = new Vector3(1.18f, 0.30f, 1.05f);
            var dRend = duvet.GetComponent<Renderer>();
            if (dRend != null) dRend.sharedMaterial = duvetMat;

            // Headboard
            var headboard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            headboard.name = "Twin_Headboard";
            headboard.transform.SetParent(bedRoot.transform);
            headboard.transform.localPosition = new Vector3(0f, 0.75f, 0.98f);
            headboard.transform.localScale = new Vector3(1.25f, 0.95f, 0.12f);
            var hRend = headboard.GetComponent<Renderer>();
            if (hRend != null) hRend.sharedMaterial = frameMat;
        }

        private static void BuildLuggageBenchWithSuitcase(Transform parent, Vector3 localPos, Material woodMat, Material brassMat, string name)
        {
            var benchRoot = new GameObject(name);
            benchRoot.transform.SetParent(parent);
            benchRoot.transform.localPosition = localPos;

            // Wooden Bench
            var bench = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bench.name = "Bench_Frame";
            bench.transform.SetParent(benchRoot.transform);
            bench.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            bench.transform.localScale = new Vector3(0.95f, 0.44f, 0.45f);
            var bRend = bench.GetComponent<Renderer>();
            if (bRend != null) bRend.sharedMaterial = woodMat;

            var col = benchRoot.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.35f, 0f);
            col.size = new Vector3(0.95f, 0.7f, 0.45f);
            col.isTrigger = false;

            // Leather Luggage Trunk resting on bench
            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            trunk.name = "Leather_Trunk";
            trunk.transform.SetParent(benchRoot.transform);
            trunk.transform.localPosition = new Vector3(0f, 0.54f, 0f);
            trunk.transform.localScale = new Vector3(0.70f, 0.26f, 0.38f);
            var tRend = trunk.GetComponent<Renderer>();
            if (tRend != null) tRend.sharedMaterial = woodMat;

            // Brass latches
            var latch = GameObject.CreatePrimitive(PrimitiveType.Cube);
            latch.name = "Trunk_Latch";
            latch.transform.SetParent(benchRoot.transform);
            latch.transform.localPosition = new Vector3(0f, 0.54f, 0.195f);
            latch.transform.localScale = new Vector3(0.12f, 0.08f, 0.02f);
            var lRend = latch.GetComponent<Renderer>();
            if (lRend != null) lRend.sharedMaterial = brassMat;
        }

        private static void BuildDressingVanityUnit(Transform parent, Vector3 position, Material woodMat, Material brassMat, Material mirrorMat, Material velvetMat, string name, Quaternion? rotation = null)
        {
            var vanityRoot = new GameObject(name);
            vanityRoot.transform.SetParent(parent);
            vanityRoot.transform.position = position;
            if (rotation.HasValue) vanityRoot.transform.rotation = rotation.Value;

            var col = vanityRoot.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.85f, 0f);
            col.size = new Vector3(1.6f, 1.7f, 0.7f);
            col.isTrigger = false;

            // Vanity Table Base with Drawers
            var table = GameObject.CreatePrimitive(PrimitiveType.Cube);
            table.name = "Vanity_Table";
            table.transform.SetParent(vanityRoot.transform);
            table.transform.localPosition = new Vector3(0f, 0.40f, 0f);
            table.transform.localScale = new Vector3(1.5f, 0.76f, 0.65f);
            var tRend = table.GetComponent<Renderer>();
            if (tRend != null) tRend.sharedMaterial = woodMat;

            // Center Large Mirror
            var centerMirror = GameObject.CreatePrimitive(PrimitiveType.Cube);
            centerMirror.name = "Center_Mirror";
            centerMirror.transform.SetParent(vanityRoot.transform);
            centerMirror.transform.localPosition = new Vector3(0f, 1.25f, 0.26f);
            centerMirror.transform.localScale = new Vector3(0.75f, 0.88f, 0.04f);
            var cmRend = centerMirror.GetComponent<Renderer>();
            if (cmRend != null) cmRend.sharedMaterial = mirrorMat;

            // Left Wing Mirror
            var leftMirror = GameObject.CreatePrimitive(PrimitiveType.Cube);
            leftMirror.name = "Wing_Mirror_L";
            leftMirror.transform.SetParent(vanityRoot.transform);
            leftMirror.transform.localPosition = new Vector3(-0.48f, 1.20f, 0.23f);
            leftMirror.transform.localRotation = Quaternion.Euler(0f, 25f, 0f);
            leftMirror.transform.localScale = new Vector3(0.32f, 0.75f, 0.03f);
            var lmiRend = leftMirror.GetComponent<Renderer>();
            if (lmiRend != null) lmiRend.sharedMaterial = mirrorMat;

            // Right Wing Mirror
            var rightMirror = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rightMirror.name = "Wing_Mirror_R";
            rightMirror.transform.SetParent(vanityRoot.transform);
            rightMirror.transform.localPosition = new Vector3(0.48f, 1.20f, 0.23f);
            rightMirror.transform.localRotation = Quaternion.Euler(0f, -25f, 0f);
            rightMirror.transform.localScale = new Vector3(0.32f, 0.75f, 0.03f);
            var rmiRend = rightMirror.GetComponent<Renderer>();
            if (rmiRend != null) rmiRend.sharedMaterial = mirrorMat;

            // Round Velvet Vanity Stool
            var stool = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stool.name = "Vanity_Stool";
            stool.transform.SetParent(vanityRoot.transform);
            stool.transform.localPosition = new Vector3(0f, 0.24f, -0.60f);
            stool.transform.localScale = new Vector3(0.44f, 0.24f, 0.44f);
            var sRend = stool.GetComponent<Renderer>();
            if (sRend != null) sRend.sharedMaterial = velvetMat;
        }

        private static void BuildExecutivePartnerDeskUnit(Transform parent, Vector3 position, Material woodMat, Material blotterMat, Material brassMat, string name, Quaternion? rotation = null)
        {
            var deskRoot = new GameObject(name);
            deskRoot.transform.SetParent(parent);
            deskRoot.transform.position = position;
            if (rotation.HasValue) deskRoot.transform.rotation = rotation.Value;

            var col = deskRoot.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.55f, 0f);
            col.size = new Vector3(1.9f, 1.1f, 1.2f);
            col.isTrigger = false;

            // Solid Walnut Partner Desk Top & Pedestals
            var deskTop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deskTop.name = "Desk_Top";
            deskTop.transform.SetParent(deskRoot.transform);
            deskTop.transform.localPosition = new Vector3(0f, 0.75f, 0f);
            deskTop.transform.localScale = new Vector3(1.85f, 0.12f, 1.05f);
            var dtRend = deskTop.GetComponent<Renderer>();
            if (dtRend != null) dtRend.sharedMaterial = woodMat;

            // Left Pedestal
            var pedL = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pedL.name = "Pedestal_L";
            pedL.transform.SetParent(deskRoot.transform);
            pedL.transform.localPosition = new Vector3(-0.65f, 0.35f, 0f);
            pedL.transform.localScale = new Vector3(0.48f, 0.70f, 0.95f);
            var plRend = pedL.GetComponent<Renderer>();
            if (plRend != null) plRend.sharedMaterial = woodMat;

            // Right Pedestal
            var pedR = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pedR.name = "Pedestal_R";
            pedR.transform.SetParent(deskRoot.transform);
            pedR.transform.localPosition = new Vector3(0.65f, 0.35f, 0f);
            pedR.transform.localScale = new Vector3(0.48f, 0.70f, 0.95f);
            var prRend = pedR.GetComponent<Renderer>();
            if (prRend != null) prRend.sharedMaterial = woodMat;

            // Green Leather Desk Blotter
            var blotter = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blotter.name = "Leather_Blotter";
            blotter.transform.SetParent(deskRoot.transform);
            blotter.transform.localPosition = new Vector3(0f, 0.815f, 0f);
            blotter.transform.localScale = new Vector3(0.85f, 0.015f, 0.55f);
            var bRend = blotter.GetComponent<Renderer>();
            if (bRend != null) bRend.sharedMaterial = blotterMat;

            // Banker Lamp with Brass Stem, Emerald Glass Shade & Warm Soft Tungsten Glow (fixes ugly green blob in Screenshot 9!)
            var lampBase = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            lampBase.name = "BankerLamp_Base";
            lampBase.transform.SetParent(deskRoot.transform);
            lampBase.transform.localPosition = new Vector3(0.55f, 0.84f, 0.25f);
            lampBase.transform.localScale = new Vector3(0.14f, 0.03f, 0.14f);
            var lbRend = lampBase.GetComponent<Renderer>();
            if (lbRend != null) lbRend.sharedMaterial = brassMat;

            var lampStem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            lampStem.name = "BankerLamp_Stem";
            lampStem.transform.SetParent(deskRoot.transform);
            lampStem.transform.localPosition = new Vector3(0.55f, 0.96f, 0.25f);
            lampStem.transform.localScale = new Vector3(0.025f, 0.11f, 0.025f);
            if (lampStem.GetComponent<Renderer>() != null) lampStem.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (lampStem.GetComponent<Collider>() != null) DestroySafe(lampStem.GetComponent<Collider>());

            var lampShade = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            lampShade.name = "BankerLamp_EmeraldShade";
            lampShade.transform.SetParent(deskRoot.transform);
            lampShade.transform.localPosition = new Vector3(0.55f, 1.07f, 0.25f);
            lampShade.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            lampShade.transform.localScale = new Vector3(0.12f, 0.13f, 0.11f);
            var lsRend = lampShade.GetComponent<Renderer>();
            if (lsRend != null) lsRend.sharedMaterial = blotterMat;

            var lightGo = new GameObject("BankerLamp_Glow");
            lightGo.transform.SetParent(deskRoot.transform);
            lightGo.transform.localPosition = new Vector3(0.55f, 1.00f, 0.25f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.86f, 0.60f);
            l.intensity = 2.0f;
            l.range = 3.5f;
            l.shadows = LightShadows.None;

            // Interactive Banker's Lamp Switch
            var lampInteractGo = new GameObject("BankerLamp_Switch");
            lampInteractGo.transform.SetParent(deskRoot.transform, false);
            lampInteractGo.transform.localPosition = new Vector3(0.55f, 0.98f, 0.25f);
            var lampCol = lampInteractGo.AddComponent<BoxCollider>();
            lampCol.size = new Vector3(0.32f, 0.36f, 0.32f);
            lampCol.isTrigger = true;
            var lampComp = lampInteractGo.AddComponent<InteractableLamp>();
            lampComp.Configure("Emerald Banker's Lamp", l, lsRend, true);

            // Interactive Sliding Executive Desk Drawer on Right Pedestal
            var drawerRoot = new GameObject("Executive_Desk_Drawer");
            drawerRoot.transform.SetParent(deskRoot.transform, false);
            drawerRoot.transform.localPosition = new Vector3(0.65f, 0.56f, -0.49f);
            var drawerFace = GameObject.CreatePrimitive(PrimitiveType.Cube);
            drawerFace.name = "Drawer_Front";
            drawerFace.transform.SetParent(drawerRoot.transform, false);
            drawerFace.transform.localScale = new Vector3(0.42f, 0.18f, 0.04f);
            if (drawerFace.GetComponent<Renderer>() != null) drawerFace.GetComponent<Renderer>().sharedMaterial = woodMat;
            if (drawerFace.GetComponent<Collider>() != null) DestroySafe(drawerFace.GetComponent<Collider>());

            var drawerPull = GameObject.CreatePrimitive(PrimitiveType.Cube);
            drawerPull.name = "Drawer_BrassHandle";
            drawerPull.transform.SetParent(drawerRoot.transform, false);
            drawerPull.transform.localPosition = new Vector3(0f, 0f, -0.032f);
            drawerPull.transform.localScale = new Vector3(0.14f, 0.024f, 0.028f);
            if (drawerPull.GetComponent<Renderer>() != null) drawerPull.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (drawerPull.GetComponent<Collider>() != null) DestroySafe(drawerPull.GetComponent<Collider>());

            var drawerCol = drawerRoot.AddComponent<BoxCollider>();
            drawerCol.size = new Vector3(0.46f, 0.24f, 0.14f);
            drawerCol.isTrigger = true;
            var drawerComp = drawerRoot.AddComponent<InteractableDrawer>();
            drawerComp.Configure("Executive Desk Drawer", drawerRoot.transform, new Vector3(0f, 0f, -0.32f),
                "Fountain pens, hotel stationery, and faint traces of wax seal residue.");

            // Executive Chair behind desk
            BuildDetailedChair(deskRoot.transform, new Vector3(0f, 0f, 0.65f), Quaternion.identity, woodMat, blotterMat, "Executive_Chair");
        }

        private static void BuildReceptionServiceBell(Transform parent, Vector3 localPos, Material brassMat, Material baseMat)
        {
            var bellRoot = new GameObject("Reception_ServiceBell");
            bellRoot.transform.SetParent(parent, false);
            bellRoot.transform.localPosition = localPos;

            var plinth = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plinth.name = "Bell_Base";
            plinth.transform.SetParent(bellRoot.transform, false);
            plinth.transform.localPosition = new Vector3(0f, 0.012f, 0f);
            plinth.transform.localScale = new Vector3(0.14f, 0.012f, 0.14f);
            if (baseMat != null) plinth.GetComponent<Renderer>().sharedMaterial = baseMat;
            if (plinth.GetComponent<Collider>() != null) DestroySafe(plinth.GetComponent<Collider>());

            var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "Bell_Dome";
            dome.transform.SetParent(bellRoot.transform, false);
            dome.transform.localPosition = new Vector3(0f, 0.036f, 0f);
            dome.transform.localScale = new Vector3(0.125f, 0.075f, 0.125f);
            if (brassMat != null) dome.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (dome.GetComponent<Collider>() != null) DestroySafe(dome.GetComponent<Collider>());

            var plunger = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plunger.name = "Bell_Plunger";
            plunger.transform.SetParent(bellRoot.transform, false);
            plunger.transform.localPosition = new Vector3(0f, 0.086f, 0f);
            plunger.transform.localScale = new Vector3(0.032f, 0.018f, 0.032f);
            if (brassMat != null) plunger.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (plunger.GetComponent<Collider>() != null) DestroySafe(plunger.GetComponent<Collider>());

            var clickCol = bellRoot.AddComponent<BoxCollider>();
            clickCol.center = new Vector3(0f, 0.06f, 0f);
            clickCol.size = new Vector3(0.22f, 0.18f, 0.22f);
            clickCol.isTrigger = true;

            var bellComp = bellRoot.AddComponent<InteractableServiceBell>();
            bellComp.Configure(plunger.transform);
        }

        private static void BuildFloorGlobe(Transform parent, Vector3 position, Material brassMat, string name)
        {
            var globeRoot = new GameObject(name);
            globeRoot.transform.SetParent(parent);
            globeRoot.transform.position = position;

            var col = globeRoot.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.65f, 0f);
            col.size = new Vector3(0.7f, 1.3f, 0.7f);
            col.isTrigger = false;

            // Brass Tripod Stand Base
            var stand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stand.name = "Stand_Column";
            stand.transform.SetParent(globeRoot.transform);
            stand.transform.localPosition = new Vector3(0f, 0.40f, 0f);
            stand.transform.localScale = new Vector3(0.12f, 0.40f, 0.12f);
            var sRend = stand.GetComponent<Renderer>();
            if (sRend != null) sRend.sharedMaterial = brassMat;

            // Gimbal Ring
            var gimbal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            gimbal.name = "Gimbal_Ring";
            gimbal.transform.SetParent(globeRoot.transform);
            gimbal.transform.localPosition = new Vector3(0f, 0.88f, 0f);
            gimbal.transform.localScale = new Vector3(0.58f, 0.04f, 0.58f);
            var gRend = gimbal.GetComponent<Renderer>();
            if (gRend != null) gRend.sharedMaterial = brassMat;

            // Terrestrial Sphere
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "Globe_Sphere";
            sphere.transform.SetParent(globeRoot.transform);
            sphere.transform.localPosition = new Vector3(0f, 0.88f, 0f);
            sphere.transform.localScale = new Vector3(0.48f, 0.48f, 0.48f);
            var spRend = sphere.GetComponent<Renderer>();
            if (spRend != null) spRend.sharedMaterial = brassMat;
        }

        private static void BuildBellhopLuggageCart(Transform parent, Vector3 position, Material brassMat, Material trunkMat, string name)
        {
            var cartRoot = new GameObject(name);
            cartRoot.transform.SetParent(parent);
            cartRoot.transform.position = position;

            var col = cartRoot.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.95f, 0f);
            col.size = new Vector3(1.2f, 1.9f, 1.8f);
            col.isTrigger = false;

            // Tubular Brass Platform
            var platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
            platform.name = "Cart_Platform";
            platform.transform.SetParent(cartRoot.transform);
            platform.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            platform.transform.localScale = new Vector3(1.05f, 0.12f, 1.65f);
            var pfRend = platform.GetComponent<Renderer>();
            if (pfRend != null) pfRend.sharedMaterial = brassMat;

            // Overhead Brass Arch Frame & Vertical Support Uprights
            var archTop = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            archTop.name = "Brass_Arch_Hanger";
            archTop.transform.SetParent(cartRoot.transform);
            archTop.transform.localPosition = new Vector3(0f, 1.75f, 0f);
            archTop.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            archTop.transform.localScale = new Vector3(0.06f, 0.5f, 0.06f);
            var atRend = archTop.GetComponent<Renderer>();
            if (atRend != null) atRend.sharedMaterial = brassMat;

            var postL = GameObject.CreatePrimitive(PrimitiveType.Cube);
            postL.name = "Cart_Upright_Left";
            postL.transform.SetParent(cartRoot.transform);
            postL.transform.localPosition = new Vector3(-0.48f, 0.98f, 0f);
            postL.transform.localScale = new Vector3(0.05f, 1.50f, 0.05f);
            if (postL.GetComponent<Renderer>() != null && brassMat != null) postL.GetComponent<Renderer>().sharedMaterial = brassMat;
            var plCol = postL.GetComponent<Collider>();
            if (plCol != null) DestroySafe(plCol);

            var postR = GameObject.CreatePrimitive(PrimitiveType.Cube);
            postR.name = "Cart_Upright_Right";
            postR.transform.SetParent(cartRoot.transform);
            postR.transform.localPosition = new Vector3(0.48f, 0.98f, 0f);
            postR.transform.localScale = new Vector3(0.05f, 1.50f, 0.05f);
            if (postR.GetComponent<Renderer>() != null && brassMat != null) postR.GetComponent<Renderer>().sharedMaterial = brassMat;
            var prCol = postR.GetComponent<Collider>();
            if (prCol != null) DestroySafe(prCol);

            // Stacked Luggage Trunks (3 vintage leather trunks)
            var trunk1 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            trunk1.name = "Steamer_Trunk_Large";
            trunk1.transform.SetParent(cartRoot.transform);
            trunk1.transform.localPosition = new Vector3(0f, 0.52f, 0.15f);
            trunk1.transform.localScale = new Vector3(0.85f, 0.45f, 0.95f);
            var t1Rend = trunk1.GetComponent<Renderer>();
            if (t1Rend != null) t1Rend.sharedMaterial = trunkMat;

            var trunk2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            trunk2.name = "Steamer_Trunk_Medium";
            trunk2.transform.SetParent(cartRoot.transform);
            trunk2.transform.localPosition = new Vector3(0.05f, 0.88f, 0.12f);
            trunk2.transform.localScale = new Vector3(0.75f, 0.32f, 0.80f);
            var t2Rend = trunk2.GetComponent<Renderer>();
            if (t2Rend != null) t2Rend.sharedMaterial = trunkMat;

            var suitcase = GameObject.CreatePrimitive(PrimitiveType.Cube);
            suitcase.name = "Leather_Valise";
            suitcase.transform.SetParent(cartRoot.transform);
            suitcase.transform.localPosition = new Vector3(-0.02f, 1.15f, 0.10f);
            suitcase.transform.localScale = new Vector3(0.55f, 0.22f, 0.50f);
            var sRend = suitcase.GetComponent<Renderer>();
            if (sRend != null) sRend.sharedMaterial = brassMat;
        }

        private static void BuildGrandfatherClock(Transform parent, Vector3 position, Material woodMat, Material brassMat, Material faceMat, string name, Quaternion rotation = default)
        {
            var clockRoot = new GameObject(name);
            clockRoot.transform.SetParent(parent);
            clockRoot.transform.position = position;
            if (rotation != default) clockRoot.transform.rotation = rotation;

            var col = clockRoot.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.4f, 0f);
            col.size = new Vector3(0.85f, 2.8f, 0.65f);
            col.isTrigger = false;

            // Stepped Plinth Base
            var plinth = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plinth.name = "Clock_Plinth";
            plinth.transform.SetParent(clockRoot.transform, false);
            plinth.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            plinth.transform.localScale = new Vector3(0.85f, 0.30f, 0.65f);
            if (plinth.GetComponent<Renderer>() != null && woodMat != null) plinth.GetComponent<Renderer>().sharedMaterial = woodMat;
            var plCol = plinth.GetComponent<Collider>();
            if (plCol != null) DestroySafe(plCol);

            // Tall Mahogany Clock Waist & Trunk
            var clockCase = GameObject.CreatePrimitive(PrimitiveType.Cube);
            clockCase.name = "Clock_Case";
            clockCase.transform.SetParent(clockRoot.transform, false);
            clockCase.transform.localPosition = new Vector3(0f, 1.45f, 0f);
            clockCase.transform.localScale = new Vector3(0.70f, 2.30f, 0.50f);
            var cRend = clockCase.GetComponent<Renderer>();
            if (cRend != null && woodMat != null) cRend.sharedMaterial = woodMat;
            var ccCol = clockCase.GetComponent<Collider>();
            if (ccCol != null) DestroySafe(ccCol);

            // Stepped Crown Pediment Bonnet
            var bonnet = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bonnet.name = "Clock_Bonnet";
            bonnet.transform.SetParent(clockRoot.transform, false);
            bonnet.transform.localPosition = new Vector3(0f, 2.70f, 0f);
            bonnet.transform.localScale = new Vector3(0.82f, 0.22f, 0.60f);
            if (bonnet.GetComponent<Renderer>() != null && woodMat != null) bonnet.GetComponent<Renderer>().sharedMaterial = woodMat;
            var bCol = bonnet.GetComponent<Collider>();
            if (bCol != null) DestroySafe(bCol);

            // Brass Finial on top
            var finial = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            finial.name = "Clock_Brass_Finial";
            finial.transform.SetParent(clockRoot.transform, false);
            finial.transform.localPosition = new Vector3(0f, 2.88f, 0f);
            finial.transform.localScale = new Vector3(0.12f, 0.14f, 0.12f);
            if (finial.GetComponent<Renderer>() != null && brassMat != null) finial.GetComponent<Renderer>().sharedMaterial = brassMat;
            var fCol = finial.GetComponent<Collider>();
            if (fCol != null) DestroySafe(fCol);

            // Clock Face Dial with custom Art Deco Roman numeral texture + gentle warm illumination + brass hands
            var dialTex = Resources.Load<Texture2D>("UI/Sprites/UI_PocketWatch_Dial");
            Material gfDialMat = faceMat;
            if (dialTex != null)
            {
                if (!_texturedMatCache.TryGetValue("M_GrandfatherClockDial", out gfDialMat) || gfDialMat == null)
                {
                    Shader gfSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                    gfDialMat = new Material(gfSh) { name = "M_GrandfatherClockDial" };
                    if (gfDialMat.HasProperty("_BaseMap")) gfDialMat.SetTexture("_BaseMap", dialTex);
                    if (gfDialMat.HasProperty("_MainTex")) gfDialMat.SetTexture("_MainTex", dialTex);
                    if (gfDialMat.HasProperty("_BaseColor")) gfDialMat.SetColor("_BaseColor", new Color(0.96f, 0.91f, 0.80f));
                    if (gfDialMat.HasProperty("_Smoothness")) gfDialMat.SetFloat("_Smoothness", 0.55f);
                    if (gfDialMat.HasProperty("_EmissionMap"))
                    {
                        gfDialMat.EnableKeyword("_EMISSION");
                        gfDialMat.SetTexture("_EmissionMap", dialTex);
                        gfDialMat.SetColor("_EmissionColor", new Color(0.45f, 0.35f, 0.18f));
                    }
                    _texturedMatCache["M_GrandfatherClockDial"] = gfDialMat;
                }
            }
            var face = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            face.name = "Clock_Dial";
            face.transform.SetParent(clockRoot.transform, false);
            face.transform.localPosition = new Vector3(0f, 2.22f, 0.268f);
            face.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            face.transform.localScale = new Vector3(0.44f, 0.018f, 0.44f);
            var fRend = face.GetComponent<Renderer>();
            if (fRend != null && gfDialMat != null) fRend.sharedMaterial = gfDialMat;
            var fcCol = face.GetComponent<Collider>();
            if (fcCol != null) DestroySafe(fcCol);

            var gfHand = GameObject.CreatePrimitive(PrimitiveType.Cube);
            gfHand.name = "Clock_HourHand";
            gfHand.transform.SetParent(clockRoot.transform, false);
            gfHand.transform.localPosition = new Vector3(0f, 2.22f, 0.285f);
            gfHand.transform.localRotation = Quaternion.Euler(0f, 0f, 35f);
            gfHand.transform.localScale = new Vector3(0.018f, 0.14f, 0.008f);
            if (gfHand.GetComponent<Renderer>() != null && brassMat != null) gfHand.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (gfHand.GetComponent<Collider>() != null) DestroySafe(gfHand.GetComponent<Collider>());

            // Brass Bezel Ring around Dial
            var bezel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bezel.name = "Clock_Dial_Bezel";
            bezel.transform.SetParent(clockRoot.transform, false);
            bezel.transform.localPosition = new Vector3(0f, 2.22f, 0.256f);
            bezel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            bezel.transform.localScale = new Vector3(0.49f, 0.018f, 0.49f);
            if (bezel.GetComponent<Renderer>() != null && brassMat != null) bezel.GetComponent<Renderer>().sharedMaterial = brassMat;
            var bzCol = bezel.GetComponent<Collider>();
            if (bzCol != null) DestroySafe(bzCol);

            // Framed dark waist recess & visible swinging Brass Pendulum (outside Clock_Case face at z=+0.25!)
            var recess = GameObject.CreatePrimitive(PrimitiveType.Cube);
            recess.name = "Clock_PendulumRecess";
            recess.transform.SetParent(clockRoot.transform, false);
            recess.transform.localPosition = new Vector3(0f, 1.32f, 0.252f);
            recess.transform.localScale = new Vector3(0.38f, 0.96f, 0.015f);
            var recMat = CreateSolidPBRMaterial("M_ClockRecess", new Color(0.05f, 0.04f, 0.03f), 0f, 0.85f);
            recess.GetComponent<Renderer>().sharedMaterial = recMat;
            if (recess.GetComponent<Collider>() != null) DestroySafe(recess.GetComponent<Collider>());

            var pendPivot = new GameObject("Clock_PendulumPivot");
            pendPivot.transform.SetParent(clockRoot.transform, false);
            pendPivot.transform.localPosition = new Vector3(0f, 1.76f, 0.278f);

            var pendRod = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pendRod.name = "Clock_PendulumRod";
            pendRod.transform.SetParent(pendPivot.transform, false);
            pendRod.transform.localPosition = new Vector3(0f, -0.32f, 0f);
            pendRod.transform.localScale = new Vector3(0.02f, 0.32f, 0.02f);
            if (pendRod.GetComponent<Renderer>() != null && brassMat != null) pendRod.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (pendRod.GetComponent<Collider>() != null) DestroySafe(pendRod.GetComponent<Collider>());

            var pendulum = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pendulum.name = "Clock_Pendulum";
            pendulum.transform.SetParent(pendPivot.transform, false);
            pendulum.transform.localPosition = new Vector3(0f, -0.64f, 0f);
            pendulum.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            pendulum.transform.localScale = new Vector3(0.20f, 0.018f, 0.20f);
            var pRend = pendulum.GetComponent<Renderer>();
            if (pRend != null && brassMat != null) pRend.sharedMaterial = brassMat;
            var pdCol = pendulum.GetComponent<Collider>();
            if (pdCol != null) DestroySafe(pdCol);
            pendPivot.AddComponent<ClockPendulumSwing>();
        }

        private static void BuildVintageGramophone(Transform parent, Vector3 position, Material woodMat, Material brassMat, string name, Quaternion rotation = default)
        {
            var gramRoot = new GameObject(name);
            gramRoot.transform.SetParent(parent);
            gramRoot.transform.position = position;
            gramRoot.transform.rotation = rotation == default ? Quaternion.identity : rotation;

            var col = gramRoot.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.72f, 0f);
            col.size = new Vector3(0.72f, 1.45f, 0.72f);
            col.isTrigger = false;

            var gramPrefab = Resources.Load<GameObject>("Models/Prop_Gramophone_AAA");
            if (gramPrefab != null)
            {
                Material vinylMat = CreateSolidPBRMaterial("M_GramophoneVinyl", new Color(0.06f, 0.06f, 0.07f), 0.12f, 0.78f);
                var meshGo = Object.Instantiate(gramPrefab, gramRoot.transform, false);
                meshGo.name = "Gramophone_BlenderAAA";
                foreach (var mr in meshGo.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr.name == "Gramophone_MahoganyCabinet") mr.sharedMaterial = woodMat;
                    else if (mr.name == "Gramophone_BrassHorn") mr.sharedMaterial = brassMat;
                    else if (mr.name == "Gramophone_VinylPlatter") mr.sharedMaterial = vinylMat;
                }
                foreach (var c in meshGo.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                return;
            }

            // Fallback primitive gramophone
            var cabinet = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cabinet.name = "Gramophone_Cabinet";
            cabinet.transform.SetParent(gramRoot.transform, false);
            cabinet.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            cabinet.transform.localScale = new Vector3(0.75f, 0.70f, 0.75f);
            var cRend = cabinet.GetComponent<Renderer>();
            if (cRend != null) cRend.sharedMaterial = woodMat;
            if (cabinet.GetComponent<Collider>() != null) DestroySafe(cabinet.GetComponent<Collider>());

            var platter = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            platter.name = "Vinyl_Platter";
            platter.transform.SetParent(gramRoot.transform, false);
            platter.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            platter.transform.localScale = new Vector3(0.48f, 0.02f, 0.48f);
            var pRend = platter.GetComponent<Renderer>();
            if (pRend != null) pRend.sharedMaterial = woodMat;
            if (platter.GetComponent<Collider>() != null) DestroySafe(platter.GetComponent<Collider>());

            var horn = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            horn.name = "Brass_Horn";
            horn.transform.SetParent(gramRoot.transform, false);
            horn.transform.localPosition = new Vector3(0.12f, 1.05f, -0.08f);
            horn.transform.localRotation = Quaternion.Euler(35f, 25f, 0f);
            horn.transform.localScale = new Vector3(0.42f, 0.35f, 0.42f);
            var hRend = horn.GetComponent<Renderer>();
            if (hRend != null) hRend.sharedMaterial = brassMat;
            if (horn.GetComponent<Collider>() != null) DestroySafe(horn.GetComponent<Collider>());
        }

        /// <summary>
        /// Builds a full commercial hotel kitchen featuring:
        /// 1. Heavy 6-burner commercial range & ovens with overhead extraction hood.
        /// 2. Central butcher-block prep island with cutting boards and cutlery.
        /// 3. Double-basin scullery wash sink with high-arch pre-rinse faucet.
        /// 4. 4-tier industrial pantry storage shelving.
        /// </summary>
        private static void BuildCommercialHotelKitchen(Transform parent, Vector3 center, Dictionary<string, Material> mats)
        {
            var kitchenRoot = new GameObject("Kitchen_Commercial_Compound");
            kitchenRoot.transform.SetParent(parent);
            kitchenRoot.transform.position = center;

            Material slateMat = GetMaterial(mats, "FloorSlate", new Color(0.18f, 0.20f, 0.22f));
            Material marbleIvoryMat = GetMaterial(mats, "MarbleIvory", new Color(0.92f, 0.90f, 0.85f));
            Material walnutMat = GetMaterial(mats, "WoodWalnut", new Color(0.28f, 0.16f, 0.10f));
            Material mahoganyMat = GetMaterial(mats, "WoodMahogany", new Color(0.35f, 0.18f, 0.12f));
            Material brassMat = GetMaterial(mats, "BrassGold", new Color(0.88f, 0.75f, 0.35f));
            Material whiteMat = GetMaterial(mats, "ShirtWhite", Color.white);

            // 1. Commercial 6-Burner Range against West wall (X = center.x - 5.5m = -20.5m)
            var rangeRoot = new GameObject("Kitchen_CommercialStove");
            rangeRoot.transform.SetParent(kitchenRoot.transform);
            rangeRoot.transform.localPosition = new Vector3(-5.2f, 0f, 0f);

            var rangeBody = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rangeBody.name = "Stove_OvenBody";
            rangeBody.transform.SetParent(rangeRoot.transform);
            rangeBody.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            rangeBody.transform.localScale = new Vector3(1.6f, 1.1f, 3.2f);
            var rbRend = rangeBody.GetComponent<Renderer>();
            if (rbRend != null) rbRend.sharedMaterial = slateMat;

            // 6 Cast-Iron Burner Grates
            for (int bz = -1; bz <= 1; bz++)
            {
                for (int bx = 0; bx <= 1; bx++)
                {
                    var burner = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    burner.name = $"Burner_{bx}_{bz}";
                    burner.transform.SetParent(rangeRoot.transform);
                    burner.transform.localPosition = new Vector3(-0.35f + bx * 0.7f, 1.12f, bz * 0.9f);
                    burner.transform.localScale = new Vector3(0.40f, 0.02f, 0.40f);
                    var bRend = burner.GetComponent<Renderer>();
                    if (bRend != null) bRend.sharedMaterial = slateMat;
                }
            }

            // Overhead Commercial Extractor Hood Canopy
            var hood = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hood.name = "Extractor_Hood";
            hood.transform.SetParent(rangeRoot.transform);
            hood.transform.localPosition = new Vector3(0f, 2.7f, 0f);
            hood.transform.localScale = new Vector3(1.8f, 0.6f, 3.4f);
            var hRend = hood.GetComponent<Renderer>();
            if (hRend != null) hRend.sharedMaterial = slateMat;

            var rCol = rangeRoot.AddComponent<BoxCollider>();
            rCol.center = new Vector3(0f, 0.55f, 0f);
            rCol.size = new Vector3(1.6f, 1.1f, 3.2f);
            rCol.isTrigger = false;

            // 2. Central Butcher-Block Prep Island (center at X=0, Z=0)
            var islandRoot = new GameObject("Kitchen_ButcherBlock_Island");
            islandRoot.transform.SetParent(kitchenRoot.transform);
            islandRoot.transform.localPosition = new Vector3(0f, 0f, 0f);

            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = "ButcherBlock_Top";
            block.transform.SetParent(islandRoot.transform);
            block.transform.localPosition = new Vector3(0f, 0.88f, 0f);
            block.transform.localScale = new Vector3(1.4f, 0.20f, 2.6f);
            var blRend = block.GetComponent<Renderer>();
            if (blRend != null) blRend.sharedMaterial = walnutMat;

            // 4 Table Legs
            for (int lx = -1; lx <= 1; lx += 2)
            {
                for (int lz = -1; lz <= 1; lz += 2)
                {
                    var leg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    leg.name = $"Island_Leg_{lx}_{lz}";
                    leg.transform.SetParent(islandRoot.transform);
                    leg.transform.localPosition = new Vector3(lx * 0.58f, 0.39f, lz * 1.15f);
                    leg.transform.localScale = new Vector3(0.12f, 0.78f, 0.12f);
                    var lRend = leg.GetComponent<Renderer>();
                    if (lRend != null) lRend.sharedMaterial = slateMat;
                }
            }

            var iCol = islandRoot.AddComponent<BoxCollider>();
            iCol.center = new Vector3(0f, 0.48f, 0f);
            iCol.size = new Vector3(1.4f, 0.95f, 2.6f);
            iCol.isTrigger = false;

            // 3. Scullery Double-Basin Wash Sink against North wall (Z = +2.8m)
            var sinkRoot = new GameObject("Kitchen_SculleryDoubleSink");
            sinkRoot.transform.SetParent(kitchenRoot.transform);
            sinkRoot.transform.localPosition = new Vector3(3.5f, 0f, 2.6f);

            var sinkBody = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sinkBody.name = "Sink_Body";
            sinkBody.transform.SetParent(sinkRoot.transform);
            sinkBody.transform.localPosition = new Vector3(0f, 0.50f, 0f);
            sinkBody.transform.localScale = new Vector3(2.4f, 1.0f, 0.85f);
            var sRend = sinkBody.GetComponent<Renderer>();
            if (sRend != null) sRend.sharedMaterial = marbleIvoryMat;

            // Commercial Pre-Rinse Faucet
            var faucet = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            faucet.name = "Sink_CommercialFaucet";
            faucet.transform.SetParent(sinkRoot.transform);
            faucet.transform.localPosition = new Vector3(0f, 1.25f, 0.25f);
            faucet.transform.localScale = new Vector3(0.05f, 0.30f, 0.05f);
            var fRend = faucet.GetComponent<Renderer>();
            if (fRend != null) fRend.sharedMaterial = brassMat;

            var skCol = sinkRoot.AddComponent<BoxCollider>();
            skCol.center = new Vector3(0f, 0.50f, 0f);
            skCol.size = new Vector3(2.4f, 1.0f, 0.85f);
            skCol.isTrigger = false;

            // 4. Walk-In Industrial Pantry Shelving against North-West corner
            BuildSolidStorageUnit(kitchenRoot.transform, center + new Vector3(-1.5f, 0f, 2.8f),
                new Vector3(2.6f, 2.4f, 0.70f), mahoganyMat, "Kitchen_PantryShelvingUnit");
        }

        private static void BuildStaffOfficeFurnishings(Transform parent, Vector3 center, Dictionary<string, Material> mats)
        {
            var officeRoot = new GameObject("StaffOffice_Furnishings");
            officeRoot.transform.SetParent(parent);
            officeRoot.transform.position = center;

            Material mahoganyMat = GetMaterial(mats, "WoodMahogany", new Color(0.35f, 0.18f, 0.12f));
            Material walnutMat = GetMaterial(mats, "WoodWalnut", new Color(0.28f, 0.16f, 0.10f));
            Material marbleBlackMat = GetMaterial(mats, "MarbleBlack", new Color(0.15f, 0.15f, 0.18f));
            Material greenFeltMat = GetMaterial(mats, "GreenFelt", new Color(0.12f, 0.45f, 0.22f));
            Material brassMat = GetMaterial(mats, "BrassGold", new Color(0.88f, 0.75f, 0.35f));

            // Executive Desk: Center at (0.5m, 0m, 1.0m) -> World (21.5m, 0m, 5.0m)
            var desk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            desk.name = "Office_ExecutiveDesk";
            desk.transform.SetParent(officeRoot.transform);
            desk.transform.localPosition = new Vector3(0.5f, 0.42f, 1.0f);
            desk.transform.localScale = new Vector3(2.4f, 0.85f, 1.4f);
            var dRend = desk.GetComponent<Renderer>();
            if (dRend != null) dRend.sharedMaterial = mahoganyMat;

            // Green Leather Blotter Inlay
            var blotter = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blotter.name = "Desk_LeatherBlotter";
            blotter.transform.SetParent(officeRoot.transform);
            blotter.transform.localPosition = new Vector3(0.5f, 0.86f, 1.0f);
            blotter.transform.localScale = new Vector3(1.2f, 0.02f, 0.8f);
            var blRend = blotter.GetComponent<Renderer>();
            if (blRend != null) blRend.sharedMaterial = greenFeltMat;

            // Manager's Chair (Behind Desk at Z = 2.5m -> World Z = 6.5m)
            BuildDetailedChair(officeRoot.transform, new Vector3(0.5f, 0f, 2.5f), Quaternion.Euler(0f, 180f, 0f), walnutMat, greenFeltMat, "Manager_ExecutiveChair");

            // Solid Desk Collider
            var dCol = desk.GetComponent<BoxCollider>();
            if (dCol == null) dCol = desk.AddComponent<BoxCollider>();
            dCol.isTrigger = false;

            // Heavy Steel Bank Floor Safe in Corner
            var safe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            safe.name = "Office_FloorSafe";
            safe.transform.SetParent(officeRoot.transform);
            safe.transform.localPosition = new Vector3(3.8f, 0.70f, -2.0f);
            safe.transform.localScale = new Vector3(1.1f, 1.4f, 0.9f);
            var sRend = safe.GetComponent<Renderer>();
            if (sRend != null) sRend.sharedMaterial = marbleBlackMat;

            var safeCol = safe.GetComponent<BoxCollider>();
            if (safeCol == null) safeCol = safe.AddComponent<BoxCollider>();
            safeCol.isTrigger = false;

            // Tall Filing Cabinet against East Wall
            BuildSolidStorageUnit(officeRoot.transform, center + new Vector3(3.8f, 0f, 2.0f),
                new Vector3(1.2f, 2.2f, 0.65f), walnutMat, "Office_FilingCabinet");
        }

        private static void BuildUtilityRoomFurnishings(Transform parent, Vector3 center, Dictionary<string, Material> mats)
        {
            var utilRoot = new GameObject("UtilityRoom_Furnishings");
            utilRoot.transform.SetParent(parent);
            utilRoot.transform.position = center;

            Material slateMat = GetMaterial(mats, "FloorSlate", new Color(0.18f, 0.20f, 0.22f));
            Material walnutMat = GetMaterial(mats, "WoodWalnut", new Color(0.28f, 0.16f, 0.10f));
            Material brassMat = GetMaterial(mats, "BrassGold", new Color(0.88f, 0.75f, 0.35f));

            // Industrial Steam Boiler at (3.0m, 0m, 0m) -> World (24.0m, 0m, -4.0m)
            var boiler = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            boiler.name = "Utility_SteamBoiler";
            boiler.transform.SetParent(utilRoot.transform);
            boiler.transform.localPosition = new Vector3(3.0f, 1.25f, 0f);
            boiler.transform.localScale = new Vector3(1.8f, 1.25f, 1.8f);
            var bRend = boiler.GetComponent<Renderer>();
            if (bRend != null) bRend.sharedMaterial = slateMat;

            var bCol = boiler.GetComponent<BoxCollider>();
            if (bCol == null) bCol = boiler.AddComponent<BoxCollider>();
            bCol.center = Vector3.zero;
            bCol.size = new Vector3(2.0f, 2.5f, 2.0f);
            bCol.isTrigger = false;

            // Electrical Breaker Distribution Panel on Wall
            var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = "Utility_BreakerPanel";
            panel.transform.SetParent(utilRoot.transform);
            panel.transform.localPosition = new Vector3(-1.0f, 1.6f, 3.6f);
            panel.transform.localScale = new Vector3(1.2f, 1.4f, 0.25f);
            var pRend = panel.GetComponent<Renderer>();
            if (pRend != null) pRend.sharedMaterial = slateMat;

            // Maintenance Workbench with Tool Rack
            BuildSolidTable(utilRoot.transform, center + new Vector3(-1.0f, 0f, -2.8f),
                new Vector3(2.4f, 0.95f, 1.2f), walnutMat, "Utility_Workbench");
        }

        private static void BuildLobbyFurnishings(Transform parent, Vector3 center, Dictionary<string, Material> mats)
        {
            var lobbyRoot = new GameObject("Lobby_Furnishings");
            lobbyRoot.transform.SetParent(parent);
            lobbyRoot.transform.position = center;

            Material blackMarble = GetMaterial(mats, "MarbleBlack", new Color(0.15f, 0.15f, 0.18f));
            Material walnutMat = GetMaterial(mats, "WoodWalnut", new Color(0.28f, 0.16f, 0.10f));
            Material velvetEmerald = GetMaterial(mats, "VelvetEmerald", new Color(0.12f, 0.40f, 0.22f));
            Material carpetBurgundy = GetMaterial(mats, "CarpetBurgundy", new Color(0.55f, 0.12f, 0.18f));
            Material brassMat = GetMaterial(mats, "BrassGold", new Color(0.88f, 0.75f, 0.35f));
            Material whiteMat = GetMaterial(mats, "ShirtWhite", Color.white);

            // Grand Art Deco Center Table (World 0, 0, 0)
            BuildSolidTable(lobbyRoot.transform, center, new Vector3(2.2f, 0.85f, 2.2f), blackMarble, "Lobby_CenterMarbleTable");
            BuildDetailedChair(lobbyRoot.transform, center + new Vector3(0f, 0f, 1.6f), Quaternion.Euler(0f, 180f, 0f), walnutMat, velvetEmerald, "Lobby_CenterChair_N");
            BuildDetailedChair(lobbyRoot.transform, center + new Vector3(0f, 0f, -1.6f), Quaternion.Euler(0f, 0f, 0f), walnutMat, velvetEmerald, "Lobby_CenterChair_S");
            BuildDetailedChair(lobbyRoot.transform, center + new Vector3(-1.6f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), walnutMat, velvetEmerald, "Lobby_CenterChair_W");
            BuildDetailedChair(lobbyRoot.transform, center + new Vector3(1.6f, 0f, 0f), Quaternion.Euler(0f, -90f, 0f), walnutMat, velvetEmerald, "Lobby_CenterChair_E");

            // Display Console Table (World 0, 0, 3) for display anchor
            BuildSolidTable(lobbyRoot.transform, center + new Vector3(0f, 0f, 3.0f), new Vector3(2.0f, 0.85f, 0.8f), walnutMat, "Lobby_DisplayConsoleTable");

            // West Lounge: Sculpted Chesterfield Tufted Velvet Sofas & Coffee Table at World (-4.8m, 0m, -2.5m)
            BuildSolidTable(lobbyRoot.transform, center + new Vector3(-4.8f, 0f, -2.5f),
                new Vector3(1.6f, 0.50f, 0.9f), walnutMat, "Lobby_WestLounge_CoffeeTable");
            BuildChesterfieldSofa(lobbyRoot.transform, center + new Vector3(-4.8f, 0f, -3.8f),
                Quaternion.identity, velvetEmerald, carpetBurgundy, walnutMat, brassMat, "Lobby_WestLounge_SofaSouth");
            BuildChesterfieldSofa(lobbyRoot.transform, center + new Vector3(-4.8f, 0f, -1.2f),
                Quaternion.Euler(0f, 180f, 0f), velvetEmerald, carpetBurgundy, walnutMat, brassMat, "Lobby_WestLounge_SofaNorth");

            // North-East Wall Lounge: Carved Marble Fireplace (flush on solid North-East wall, 100% clear of East Wing Doorway at X=8,Z=2.8!)
            BuildSolidFireplace(lobbyRoot.transform, center + new Vector3(4.8f, 0f, 5.45f), mats, "Lobby_GrandFireplace", Quaternion.Euler(0f, 180f, 0f));
            BuildDetailedChair(lobbyRoot.transform, center + new Vector3(3.6f, 0f, 3.55f),
                Quaternion.Euler(0f, 25f, 0f), walnutMat, carpetBurgundy, "Lobby_WingbackChair_South");
            BuildDetailedChair(lobbyRoot.transform, center + new Vector3(6.0f, 0f, 3.55f),
                Quaternion.Euler(0f, -25f, 0f), walnutMat, carpetBurgundy, "Lobby_WingbackChair_North");

            // Grandfather Clock placed flush against solid West-South wall corner, facing East into Grand Lobby
            BuildGrandfatherClock(lobbyRoot.transform, center + new Vector3(-7.6f, 0f, -4.5f), walnutMat, brassMat, whiteMat, "Lobby_GrandfatherClock", Quaternion.Euler(0f, 90f, 0f));

            // Bellhop Luggage Trolley Cart parked neatly against solid South-East corner (2.1m clear of Luggage Room door at X=5,Z=-6!)
            BuildBellhopLuggageCart(lobbyRoot.transform, center + new Vector3(7.10f, 0f, -4.60f), brassMat, walnutMat, "Lobby_LuggageTrolley");

            // Framed Art Deco Oil Paintings on solid North-West and West Lobby walls (clear of fireplace overmantel mirror!)
            BuildFramedWallPainting(lobbyRoot.transform, center + new Vector3(-4.8f, 2.35f, 5.74f), Quaternion.identity,
                new Vector2(2.2f, 1.47f), "Art/Paintings/Art_Lobby_Painting_01", walnutMat, brassMat, "Lobby_Painting_Exterior");
            BuildFramedWallPainting(lobbyRoot.transform, center + new Vector3(-7.75f, 2.35f, 3.5f), Quaternion.Euler(0f, 90f, 0f),
                new Vector2(2.2f, 1.47f), "Art/Paintings/Art_Lobby_Painting_02", walnutMat, brassMat, "Lobby_Painting_StillLife");

            // Grand Tiered Art Deco Brass Chandelier overhead in the Grand Lobby
            BuildArtDecoChandelier(lobbyRoot.transform, center + new Vector3(0f, 3.62f, 0f), brassMat, "Lobby_GrandChandelier");

            // Brass trim tray & twin warm Art Deco candlesticks flanking the center table (leaves center clear for keycard)
            var rimTray = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rimTray.name = "Lobby_TableBrassRim";
            rimTray.transform.SetParent(lobbyRoot.transform, false);
            rimTray.transform.localPosition = new Vector3(0f, 0.828f, 0f);
            rimTray.transform.localScale = new Vector3(2.26f, 0.032f, 2.26f);
            if (rimTray.GetComponent<Renderer>() != null && brassMat != null) rimTray.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (rimTray.GetComponent<Collider>() != null) DestroySafe(rimTray.GetComponent<Collider>());

            // Twin slender beeswax taper candlesticks with warm sculpted teardrop flames
            Shader cSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var waxMat = new Material(cSh) { name = "M_BeeswaxCandle" };
            if (waxMat.HasProperty("_BaseColor")) waxMat.SetColor("_BaseColor", new Color(0.96f, 0.91f, 0.78f));
            if (waxMat.HasProperty("_Smoothness")) waxMat.SetFloat("_Smoothness", 0.35f);
            var flameMat = new Material(cSh) { name = "M_CandleFlameWarm" };
            Color flameGlow = new Color(1.0f, 0.68f, 0.22f);
            if (flameMat.HasProperty("_BaseColor")) flameMat.SetColor("_BaseColor", flameGlow);
            if (flameMat.HasProperty("_EmissionColor")) { flameMat.EnableKeyword("_EMISSION"); flameMat.SetColor("_EmissionColor", flameGlow * 4.5f); }

            for (int side = -1; side <= 1; side += 2)
            {
                var saucer = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                saucer.name = $"Lobby_CandleHolder_{side}";
                saucer.transform.SetParent(lobbyRoot.transform, false);
                saucer.transform.localPosition = new Vector3(side * 0.72f, 0.875f, 3.0f);
                saucer.transform.localScale = new Vector3(0.14f, 0.025f, 0.14f);
                if (saucer.GetComponent<Renderer>() != null && brassMat != null) saucer.GetComponent<Renderer>().sharedMaterial = brassMat;
                if (saucer.GetComponent<Collider>() != null) DestroySafe(saucer.GetComponent<Collider>());

                var cBase = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cBase.name = $"Lobby_Candlestick_{side}";
                cBase.transform.SetParent(lobbyRoot.transform, false);
                cBase.transform.localPosition = new Vector3(side * 0.72f, 0.99f, 3.0f);
                cBase.transform.localScale = new Vector3(0.036f, 0.11f, 0.036f);
                cBase.GetComponent<Renderer>().sharedMaterial = waxMat;
                if (cBase.GetComponent<Collider>() != null) DestroySafe(cBase.GetComponent<Collider>());

                var flame = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                flame.name = $"Lobby_CandleFlame_{side}";
                flame.transform.SetParent(lobbyRoot.transform, false);
                flame.transform.localPosition = new Vector3(side * 0.72f, 1.135f, 3.0f);
                flame.transform.localScale = new Vector3(0.022f, 0.036f, 0.022f);
                if (flame.GetComponent<Collider>() != null) DestroySafe(flame.GetComponent<Collider>());
                flame.GetComponent<Renderer>().sharedMaterial = flameMat;

                var cLightGo = new GameObject($"Lobby_CandleLight_{side}");
                cLightGo.transform.SetParent(lobbyRoot.transform, false);
                cLightGo.transform.localPosition = new Vector3(side * 0.72f, 1.18f, 3.0f);
                var cLt = cLightGo.AddComponent<Light>();
                cLt.type = LightType.Point;
                cLt.color = new Color(1.0f, 0.70f, 0.32f);
                cLt.intensity = 1.6f;
                cLt.range = 3.4f;
                cLt.shadows = LightShadows.None;
            }

            // Realistic Tabletop Dressing on Center Marble Table (corners clear of center keycard!)
            BuildLobbyTabletopDressing(lobbyRoot.transform, brassMat, carpetBurgundy, walnutMat);

            // Twin Sculpted Potted Kentia Palms in fluted brass urns in lobby corners
            BuildPottedKentiaPalm(lobbyRoot.transform, new Vector3(-6.8f, 0f, 4.9f), brassMat, velvetEmerald, "Lobby_Palm_NW");
            BuildPottedKentiaPalm(lobbyRoot.transform, new Vector3(6.8f, 0f, 4.9f), brassMat, velvetEmerald, "Lobby_Palm_NE");
        }

        private static void BuildLobbyTabletopDressing(Transform parent, Material brassMat, Material bookMat, Material woodMat)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var glassMat = new Material(sh) { name = "M_AmberCrystal" };
            if (glassMat.HasProperty("_BaseColor")) glassMat.SetColor("_BaseColor", new Color(0.85f, 0.62f, 0.25f));
            if (glassMat.HasProperty("_Smoothness")) glassMat.SetFloat("_Smoothness", 0.94f);
            if (glassMat.HasProperty("_Metallic")) glassMat.SetFloat("_Metallic", 0.15f);

            // 1. Crystal Whiskey Decanter + Two Tumblers on NE corner of table
            var tray = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tray.name = "Table_DecanterTray";
            tray.transform.SetParent(parent, false);
            tray.transform.localPosition = new Vector3(0.68f, 0.86f, 0.62f);
            tray.transform.localScale = new Vector3(0.46f, 0.015f, 0.36f);
            if (tray.GetComponent<Renderer>() != null && brassMat != null) tray.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (tray.GetComponent<Collider>() != null) DestroySafe(tray.GetComponent<Collider>());

            var decBody = GameObject.CreatePrimitive(PrimitiveType.Cube);
            decBody.name = "Table_Decanter";
            decBody.transform.SetParent(parent, false);
            decBody.transform.localPosition = new Vector3(0.64f, 0.98f, 0.62f);
            decBody.transform.localScale = new Vector3(0.11f, 0.21f, 0.11f);
            decBody.GetComponent<Renderer>().sharedMaterial = glassMat;
            if (decBody.GetComponent<Collider>() != null) DestroySafe(decBody.GetComponent<Collider>());

            var decStopper = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            decStopper.name = "Table_DecanterStopper";
            decStopper.transform.SetParent(parent, false);
            decStopper.transform.localPosition = new Vector3(0.64f, 1.12f, 0.62f);
            decStopper.transform.localScale = new Vector3(0.06f, 0.07f, 0.06f);
            if (decStopper.GetComponent<Renderer>() != null && brassMat != null) decStopper.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (decStopper.GetComponent<Collider>() != null) DestroySafe(decStopper.GetComponent<Collider>());

            for (int g = 0; g < 2; g++)
            {
                var glass = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                glass.name = $"Table_Tumbler_{g}";
                glass.transform.SetParent(parent, false);
                glass.transform.localPosition = new Vector3(0.79f, 0.91f, 0.56f + g * 0.12f);
                glass.transform.localScale = new Vector3(0.065f, 0.045f, 0.065f);
                glass.GetComponent<Renderer>().sharedMaterial = glassMat;
                if (glass.GetComponent<Collider>() != null) DestroySafe(glass.GetComponent<Collider>());
            }

            // 2. Stacked Leather-Bound Vintage Books on SW corner of table
            var b1 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b1.name = "Table_Book_Bottom";
            b1.transform.SetParent(parent, false);
            b1.transform.localPosition = new Vector3(-0.68f, 0.875f, -0.60f);
            b1.transform.localRotation = Quaternion.Euler(0f, 16f, 0f);
            b1.transform.localScale = new Vector3(0.30f, 0.045f, 0.22f);
            if (b1.GetComponent<Renderer>() != null && bookMat != null) b1.GetComponent<Renderer>().sharedMaterial = bookMat;
            if (b1.GetComponent<Collider>() != null) DestroySafe(b1.GetComponent<Collider>());

            var b2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b2.name = "Table_Book_Top";
            b2.transform.SetParent(parent, false);
            b2.transform.localPosition = new Vector3(-0.66f, 0.915f, -0.59f);
            b2.transform.localRotation = Quaternion.Euler(0f, -8f, 0f);
            b2.transform.localScale = new Vector3(0.26f, 0.038f, 0.19f);
            if (b2.GetComponent<Renderer>() != null && woodMat != null) b2.GetComponent<Renderer>().sharedMaterial = woodMat;
            if (b2.GetComponent<Collider>() != null) DestroySafe(b2.GetComponent<Collider>());
        }

        private static void BuildPottedKentiaPalm(Transform parent, Vector3 localPos, Material brassMat, Material leafMat, string name)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.9f, 0f);
            col.size = new Vector3(0.6f, 1.8f, 0.6f);

            var palmPrefab = Resources.Load<GameObject>("Models/Prop_KentiaPalm_AAA");
            if (palmPrefab != null)
            {
                var pInst = Object.Instantiate(palmPrefab, root.transform, false);
                pInst.name = "Palm_BlenderAAA";
                pInst.transform.localPosition = Vector3.zero;
                pInst.transform.localRotation = Quaternion.identity;
                Material soilMat = CreateSolidPBRMaterial("M_PalmSoil", new Color(0.11f, 0.08f, 0.06f), 0f, 0.06f);
                Material richLeafMat = CreateSolidPBRMaterial("M_PalmFoliageAAA", new Color(0.10f, 0.30f, 0.14f), 0f, 0.28f);
                foreach (var mr in pInst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr.name == "Palm_Urn" && brassMat != null) mr.sharedMaterial = brassMat;
                    else if (mr.name == "Palm_Soil") mr.sharedMaterial = soilMat;
                    else if (mr.name == "Palm_Foliage") mr.sharedMaterial = richLeafMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
                foreach (var c in pInst.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                return;
            }

            var urn = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            urn.name = "Palm_BrassUrn";
            urn.transform.SetParent(root.transform, false);
            urn.transform.localPosition = new Vector3(0f, 0.34f, 0f);
            urn.transform.localScale = new Vector3(0.42f, 0.34f, 0.42f);
            if (urn.GetComponent<Renderer>() != null && brassMat != null) urn.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (urn.GetComponent<Collider>() != null) DestroySafe(urn.GetComponent<Collider>());

            // Arched layered emerald palm fronds
            for (int tier = 0; tier < 2; tier++)
            {
                int frondCount = tier == 0 ? 7 : 5;
                float pitch = tier == 0 ? 48f : 26f;
                float len = tier == 0 ? 0.56f : 0.44f;
                for (int i = 0; i < frondCount; i++)
                {
                    float yaw = (i / (float)frondCount) * 360f + tier * 24f;
                    var pivot = new GameObject($"FrondPivot_{tier}_{i}");
                    pivot.transform.SetParent(root.transform, false);
                    pivot.transform.localPosition = new Vector3(0f, 0.68f + tier * 0.22f, 0f);
                    pivot.transform.localRotation = Quaternion.Euler(pitch, yaw, 0f);

                    var leaf = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    leaf.name = "Palm_Frond";
                    leaf.transform.SetParent(pivot.transform, false);
                    leaf.transform.localPosition = new Vector3(0f, len * 0.72f, 0f);
                    leaf.transform.localScale = new Vector3(0.14f, len, 0.03f);
                    if (leaf.GetComponent<Renderer>() != null && leafMat != null) leaf.GetComponent<Renderer>().sharedMaterial = leafMat;
                    if (leaf.GetComponent<Collider>() != null) DestroySafe(leaf.GetComponent<Collider>());
                }
            }
        }

        private static void BuildArtDecoChandelier(Transform parent, Vector3 localPos, Material brassMat, string name)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            Color amber = new Color(1.0f, 0.72f, 0.34f);
            var shadeMat = CreateEmissivePBRMaterial("M_ChandelierAmberShade", amber, amber * 1.15f, 0.68f);

            var chandPrefab = Resources.Load<GameObject>("Models/Prop_Chandelier_ArtDeco_AAA");
            if (chandPrefab != null)
            {
                var cInst = Object.Instantiate(chandPrefab, root.transform, false);
                cInst.name = "Chandelier_BlenderAAA";
                cInst.transform.localPosition = Vector3.zero;
                cInst.transform.localRotation = Quaternion.identity;
                var crystalMat = CreateEmissivePBRMaterial("M_ChandelierCrystal", new Color(0.96f, 0.92f, 0.84f), amber * 0.42f, 0.96f);
                if (crystalMat.HasProperty("_Metallic")) crystalMat.SetFloat("_Metallic", 0.18f);
                foreach (var mr in cInst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr.name == "Chand_Brass" && brassMat != null) mr.sharedMaterial = brassMat;
                    else if (mr.name == "Chand_Glass") mr.sharedMaterial = shadeMat;
                    else if (mr.name == "Chand_Crystal") mr.sharedMaterial = crystalMat;
                    mr.shadowCastingMode = mr.name == "Chand_Brass"
                        ? UnityEngine.Rendering.ShadowCastingMode.On
                        : UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                foreach (var c in cInst.GetComponentsInChildren<Collider>(true)) DestroySafe(c);

                var heroLtGo = new GameObject("Chandelier_HeroLight");
                heroLtGo.transform.SetParent(root.transform, false);
                heroLtGo.transform.localPosition = new Vector3(0f, -0.35f, 0f);
                heroLtGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var hLight = heroLtGo.AddComponent<Light>();
                hLight.type = LightType.Spot;
                hLight.spotAngle = 156f;
                hLight.innerSpotAngle = 92f;
                hLight.color = new Color(1.0f, 0.85f, 0.60f);
                hLight.intensity = 15.0f;
                hLight.range = 17.0f;
                hLight.shadows = name.Contains("Lobby") ? LightShadows.Soft : LightShadows.None;
                hLight.shadowStrength = 0.78f;
                return;
            }

            // Ceiling Brass Canopy Rosette
            var canopy = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            canopy.name = "Chandelier_Canopy";
            canopy.transform.SetParent(root.transform, false);
            canopy.transform.localPosition = new Vector3(0f, 0.86f, 0f);
            canopy.transform.localScale = new Vector3(0.42f, 0.04f, 0.42f);
            if (canopy.GetComponent<Renderer>() != null && brassMat != null) canopy.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (canopy.GetComponent<Collider>() != null) DestroySafe(canopy.GetComponent<Collider>());

            // Ornate Central Suspension Stem & Hub Collar
            var rod = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rod.name = "Chandelier_Rod";
            rod.transform.SetParent(root.transform, false);
            rod.transform.localPosition = new Vector3(0f, 0.36f, 0f);
            rod.transform.localScale = new Vector3(0.05f, 0.50f, 0.05f);
            if (rod.GetComponent<Renderer>() != null && brassMat != null) rod.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (rod.GetComponent<Collider>() != null) DestroySafe(rod.GetComponent<Collider>());

            var hub = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            hub.name = "Chandelier_Hub";
            hub.transform.SetParent(root.transform, false);
            hub.transform.localPosition = new Vector3(0f, -0.10f, 0f);
            hub.transform.localScale = new Vector3(0.28f, 0.22f, 0.28f);
            if (hub.GetComponent<Renderer>() != null && brassMat != null) hub.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (hub.GetComponent<Collider>() != null) DestroySafe(hub.GetComponent<Collider>());

            // Two delicate HOLLOW brass filigree ring tiers (zero ugly thick solid dark disc undersides!)
            float[] radii = { 0.92f, 0.54f };
            float[] yOff = { 0.02f, -0.26f };
            int[] counts = { 8, 6 };
            int ringSegs = 16;
            for (int t = 0; t < radii.Length; t++)
            {
                float r = radii[t];
                float segLen = 2f * Mathf.PI * r / ringSegs * 1.06f;
                for (int s = 0; s < ringSegs; s++)
                {
                    float a = (s / (float)ringSegs) * Mathf.PI * 2f;
                    var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    seg.name = $"Chandelier_Ring_{t}_{s}";
                    seg.transform.SetParent(root.transform, false);
                    seg.transform.localPosition = new Vector3(Mathf.Cos(a) * r, yOff[t], Mathf.Sin(a) * r);
                    seg.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
                    seg.transform.localScale = new Vector3(0.035f, 0.055f, segLen);
                    if (seg.GetComponent<Renderer>() != null && brassMat != null) seg.GetComponent<Renderer>().sharedMaterial = brassMat;
                    if (seg.GetComponent<Collider>() != null) DestroySafe(seg.GetComponent<Collider>());
                }

                for (int i = 0; i < counts[t]; i++)
                {
                    float a = (i / (float)counts[t]) * Mathf.PI * 2f;
                    Vector3 rimPos = new Vector3(Mathf.Cos(a) * r, yOff[t], Mathf.Sin(a) * r);

                    // Radial brass spoke arm connecting hub to ring
                    var spoke = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    spoke.name = $"Chandelier_Spoke_{t}_{i}";
                    spoke.transform.SetParent(root.transform, false);
                    spoke.transform.localPosition = rimPos * 0.5f;
                    spoke.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
                    spoke.transform.localScale = new Vector3(r, 0.022f, 0.022f);
                    if (spoke.GetComponent<Renderer>() != null && brassMat != null) spoke.GetComponent<Renderer>().sharedMaterial = brassMat;
                    if (spoke.GetComponent<Collider>() != null) DestroySafe(spoke.GetComponent<Collider>());

                    // Brass sconce cup holding warm frosted amber glass tulip shade
                    var cup = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    cup.name = $"Chandelier_Cup_{t}_{i}";
                    cup.transform.SetParent(root.transform, false);
                    cup.transform.localPosition = rimPos + new Vector3(0f, 0.045f, 0f);
                    cup.transform.localScale = new Vector3(0.085f, 0.025f, 0.085f);
                    if (cup.GetComponent<Renderer>() != null && brassMat != null) cup.GetComponent<Renderer>().sharedMaterial = brassMat;
                    if (cup.GetComponent<Collider>() != null) DestroySafe(cup.GetComponent<Collider>());

                    var globe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    globe.name = $"Chandelier_Shade_{t}_{i}";
                    globe.transform.SetParent(root.transform, false);
                    globe.transform.localPosition = rimPos + new Vector3(0f, 0.145f, 0f);
                    globe.transform.localScale = new Vector3(0.115f, 0.095f, 0.115f);
                    globe.GetComponent<Renderer>().sharedMaterial = shadeMat;
                    if (globe.GetComponent<Collider>() != null) DestroySafe(globe.GetComponent<Collider>());
                }
            }

            // Faceted glowing crystal bottom drop
            var finial = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            finial.name = "Chandelier_Finial";
            finial.transform.SetParent(root.transform, false);
            finial.transform.localPosition = new Vector3(0f, -0.44f, 0f);
            finial.transform.localScale = new Vector3(0.20f, 0.24f, 0.20f);
            finial.GetComponent<Renderer>().sharedMaterial = shadeMat;
            if (finial.GetComponent<Collider>() != null) DestroySafe(finial.GetComponent<Collider>());

            // Warm hero chandelier light casting soft dramatic shadows across the marble table & wingbacks
            var cLightGo = new GameObject("Chandelier_HeroLight");
            cLightGo.transform.SetParent(root.transform, false);
            cLightGo.transform.localPosition = new Vector3(0f, -0.35f, 0f);
            cLightGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var heroLight = cLightGo.AddComponent<Light>();
            heroLight.type = LightType.Spot;
            heroLight.spotAngle = 156f;
            heroLight.innerSpotAngle = 92f;
            heroLight.color = new Color(1.0f, 0.85f, 0.60f);
            heroLight.intensity = 14.0f;
            heroLight.range = 16.0f;
            heroLight.shadows = name.Contains("Lobby") ? LightShadows.Soft : LightShadows.None;
            heroLight.shadowStrength = 0.78f;
        }

        private static void BuildFramedWallPainting(Transform parent, Vector3 localPos, Quaternion localRot,
            Vector2 canvasSize, string resourcePath, Material frameMat, Material brassMat, string name)
        {
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return;

            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = localRot;

            // Outer walnut frame backing
            float border = 0.12f;
            var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frame.name = "Painting_Frame";
            frame.transform.SetParent(root.transform, false);
            frame.transform.localPosition = new Vector3(0f, 0f, 0.04f);
            frame.transform.localScale = new Vector3(canvasSize.x + border * 2f, canvasSize.y + border * 2f, 0.06f);
            if (frame.GetComponent<Renderer>() != null && frameMat != null) frame.GetComponent<Renderer>().sharedMaterial = frameMat;
            var fCol = frame.GetComponent<Collider>();
            if (fCol != null) DestroySafe(fCol);

            // Inner brass fillet rim
            float inner = 0.04f;
            var rim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rim.name = "Painting_BrassRim";
            rim.transform.SetParent(root.transform, false);
            rim.transform.localPosition = new Vector3(0f, 0f, 0.015f);
            rim.transform.localScale = new Vector3(canvasSize.x + inner * 2f, canvasSize.y + inner * 2f, 0.03f);
            if (rim.GetComponent<Renderer>() != null && brassMat != null) rim.GetComponent<Renderer>().sharedMaterial = brassMat;
            var rCol = rim.GetComponent<Collider>();
            if (rCol != null) DestroySafe(rCol);

            // Front canvas quad (faces -Z into the room)
            var canvas = GameObject.CreatePrimitive(PrimitiveType.Quad);
            canvas.name = "Painting_Canvas";
            canvas.transform.SetParent(root.transform, false);
            canvas.transform.localPosition = new Vector3(0f, 0f, -0.005f);
            canvas.transform.localScale = new Vector3(canvasSize.x, canvasSize.y, 1f);
            var cCol = canvas.GetComponent<Collider>();
            if (cCol != null) DestroySafe(cCol);

            var rend = canvas.GetComponent<Renderer>();
            if (rend != null)
            {
                string artKey = tex != null ? tex.name : name;
                if (!_paintingMatCache.TryGetValue(artKey, out var artMat) || artMat == null)
                {
                    Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                    artMat = new Material(shader) { name = $"M_Painting_{artKey}" };
                    if (artMat.HasProperty("_BaseMap")) artMat.SetTexture("_BaseMap", tex);
                    if (artMat.HasProperty("_MainTex")) artMat.SetTexture("_MainTex", tex);
                    if (artMat.HasProperty("_BaseColor")) artMat.SetColor("_BaseColor", Color.white);
                    if (artMat.HasProperty("_Smoothness")) artMat.SetFloat("_Smoothness", 0.25f);
                    // Subtle self-lit museum canvas sheen so artwork reads vividly in moody twilight
                    if (artMat.HasProperty("_EmissionMap")) artMat.SetTexture("_EmissionMap", tex);
                    if (artMat.HasProperty("_EmissionColor")) { artMat.EnableKeyword("_EMISSION"); artMat.SetColor("_EmissionColor", Color.white * 0.28f); }
                    _paintingMatCache[artKey] = artMat;
                }
                rend.sharedMaterial = artMat;
            }

            // Sculpted Brass Gallery Picture Light mounted above the frame
            var hood = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            hood.name = "Painting_GalleryLightHood";
            hood.transform.SetParent(root.transform, false);
            hood.transform.localPosition = new Vector3(0f, canvasSize.y * 0.5f + 0.16f, -0.18f);
            hood.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            hood.transform.localScale = new Vector3(0.08f, 0.36f, 0.08f);
            if (hood.GetComponent<Renderer>() != null && brassMat != null) hood.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (hood.GetComponent<Collider>() != null) DestroySafe(hood.GetComponent<Collider>());

            var pLightGo = new GameObject("Painting_GalleryLight");
            pLightGo.transform.SetParent(root.transform, false);
            pLightGo.transform.localPosition = new Vector3(0f, canvasSize.y * 0.5f + 0.06f, -0.45f);
            var pLight = pLightGo.AddComponent<Light>();
            pLight.type = LightType.Point;
            pLight.color = new Color(1.0f, 0.90f, 0.72f);
            pLight.intensity = 6.5f;
            pLight.range = 5.0f;
        }

        private static void BuildDiningFurnishings(Transform parent, Vector3 center, Dictionary<string, Material> mats)
        {
            Material mahoganyMat = GetMaterial(mats, "WoodMahogany", new Color(0.35f, 0.18f, 0.12f));
            Material walnutMat = GetMaterial(mats, "WoodWalnut", new Color(0.28f, 0.16f, 0.10f));

            // North Dining Table - Sized to 2.6m x 1.8m, leaving wide 2.5m clear walking corridor to Kitchen Door at Z=6.0m
            BuildSolidTable(parent, center + new Vector3(-1.0f, 0f, 2.3f), new Vector3(1.8f, 0.85f, 2.6f), mahoganyMat, "Dining_BanquetTable_North");
            BuildDetailedChair(parent, center + new Vector3(-2.2f, 0f, 2.3f), Quaternion.Euler(0f, 90f, 0f), walnutMat, mahoganyMat, "Dining_Chair_North_W");
            BuildDetailedChair(parent, center + new Vector3(0.2f, 0f, 2.3f), Quaternion.Euler(0f, -90f, 0f), walnutMat, mahoganyMat, "Dining_Chair_North_E");
            BuildDetailedChair(parent, center + new Vector3(-1.0f, 0f, 3.8f), Quaternion.Euler(0f, 180f, 0f), walnutMat, mahoganyMat, "Dining_Chair_North_N");
            BuildDetailedChair(parent, center + new Vector3(-1.0f, 0f, 0.8f), Quaternion.Euler(0f, 0f, 0f), walnutMat, mahoganyMat, "Dining_Chair_North_S");

            // South Dining Table - Sized to 2.6m x 1.8m, leaving wide 2.5m clear walking corridor to Conservatory Door at Z=-6.0m
            BuildSolidTable(parent, center + new Vector3(-1.0f, 0f, -2.3f), new Vector3(1.8f, 0.85f, 2.6f), mahoganyMat, "Dining_BanquetTable_South");
            BuildDetailedChair(parent, center + new Vector3(-2.2f, 0f, -2.3f), Quaternion.Euler(0f, 90f, 0f), walnutMat, mahoganyMat, "Dining_Chair_South_W");
            BuildDetailedChair(parent, center + new Vector3(0.2f, 0f, -2.3f), Quaternion.Euler(0f, -90f, 0f), walnutMat, mahoganyMat, "Dining_Chair_South_E");
            BuildDetailedChair(parent, center + new Vector3(-1.0f, 0f, -0.8f), Quaternion.Euler(0f, 180f, 0f), walnutMat, mahoganyMat, "Dining_Chair_South_N");
            BuildDetailedChair(parent, center + new Vector3(-1.0f, 0f, -3.8f), Quaternion.Euler(0f, 0f, 0f), walnutMat, mahoganyMat, "Dining_Chair_South_S");

            // Sideboard Cabinet flush against West Wall
            BuildSolidStorageUnit(parent, center + new Vector3(-6.2f, 0f, 0f), new Vector3(1.0f, 1.6f, 3.2f), walnutMat, "Dining_SideboardCabinet");

            // Rolling Champagne / Dessert Trolley parked in North-East service corner (Clear of lobby doorway!)
            BuildSolidStorageUnit(parent, center + new Vector3(4.5f, 0f, 4.2f), new Vector3(1.0f, 0.9f, 1.6f), mahoganyMat, "Dining_DessertTrolley");
        }

        private static void BuildBarFurnishings(Transform parent, Vector3 center, Dictionary<string, Material> mats)
        {
            Material mahoganyMat = GetMaterial(mats, "WoodMahogany", new Color(0.35f, 0.18f, 0.12f));
            Material walnutMat = GetMaterial(mats, "WoodWalnut", new Color(0.28f, 0.16f, 0.10f));
            Material brassMat = GetMaterial(mats, "BrassGold", new Color(0.88f, 0.75f, 0.35f));

            // Main Bar Counter
            BuildSolidStorageUnit(parent, center + new Vector3(-1.5f, 0f, -3.5f), new Vector3(5.2f, 1.15f, 1.2f), mahoganyMat, "Bar_ServiceCounter");

            // 3 Art Deco Bar Stools in Front of Service Counter
            BuildBarStool(parent, center + new Vector3(-3.0f, 0f, -2.4f), walnutMat, brassMat, mahoganyMat, "Bar_BarStool_1");
            BuildBarStool(parent, center + new Vector3(-1.5f, 0f, -2.4f), walnutMat, brassMat, mahoganyMat, "Bar_BarStool_2");
            BuildBarStool(parent, center + new Vector3(0.0f, 0f, -2.4f), walnutMat, brassMat, mahoganyMat, "Bar_BarStool_3");

            // Back-Bar Liquor Shelf Unit
            BuildSolidStorageUnit(parent, center + new Vector3(-1.5f, 0f, -5.5f), new Vector3(5.0f, 2.4f, 0.6f), walnutMat, "Bar_BackShelves");

            // Cocktail Tables with Armchairs
            BuildSolidTable(parent, center + new Vector3(-3.0f, 0f, 0f), new Vector3(1.4f, 0.75f, 1.4f), walnutMat, "Bar_LoungeTable_A");
            BuildDetailedChair(parent, center + new Vector3(-3.0f, 0f, 1.1f), Quaternion.Euler(0f, 180f, 0f), walnutMat, mahoganyMat, "Bar_LoungeChair_A1");
            BuildDetailedChair(parent, center + new Vector3(-3.0f, 0f, -1.1f), Quaternion.Euler(0f, 0f, 0f), walnutMat, mahoganyMat, "Bar_LoungeChair_A2");

            BuildSolidTable(parent, center + new Vector3(1.0f, 0f, 0f), new Vector3(1.4f, 0.75f, 1.4f), walnutMat, "Bar_LoungeTable_B");
            BuildDetailedChair(parent, center + new Vector3(1.0f, 0f, 1.1f), Quaternion.Euler(0f, 180f, 0f), walnutMat, mahoganyMat, "Bar_LoungeChair_B1");
            BuildDetailedChair(parent, center + new Vector3(1.0f, 0f, -1.1f), Quaternion.Euler(0f, 0f, 0f), walnutMat, mahoganyMat, "Bar_LoungeChair_B2");

            // Vintage Brass Gramophone on Credenza
            BuildVintageGramophone(parent, center + new Vector3(-5.5f, 0f, 2.0f), walnutMat, brassMat, "Bar_VintageGramophone");
        }

        private static Material GetMaterial(Dictionary<string, Material> mats, string key, Color fallbackColor)
        {
            if (mats != null && mats.TryGetValue(key, out var mat) && mat != null)
            {
                return mat;
            }
            var fallback = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"))
            {
                name = $"Mat_Fallback_{key}",
                color = fallbackColor
            };
            return fallback;
        }

        private static void BuildSolidBed(Transform parent, Vector3 position, Vector3 size, Material frameMat, Material sheetMat, string name)
        {
            var bedRoot = new GameObject(name);
            bedRoot.transform.SetParent(parent);
            bedRoot.transform.position = position;

            // Solid Master Collider
            var col = bedRoot.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, size.y * 0.35f, 0f);
            col.size = new Vector3(size.x, size.y * 0.7f, size.z);
            col.isTrigger = false;

            var bedPrefab = Resources.Load<GameObject>("Models/Prop_ArtDeco_Bed");
            if (bedPrefab != null)
            {
                var visual = Object.Instantiate(bedPrefab, bedRoot.transform, false);
                visual.name = "Bed_BlenderArtDeco";
                // Match requested room bed footprint cleanly (FBX authored at 1.88 x 1.45 x 2.15)
                visual.transform.localScale = new Vector3(size.x / 1.88f, 1.0f, size.z / 2.15f);
                // Rotate 180 deg Y so FBX Headboard (at Blender +Y -> Unity -Z) sits at +Z matching legacy contract!
                visual.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                Material brassMat = GetSharedChairBrassMaterial();
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                var duvetMat = new Material(sh) { name = "M_BedDuvet_Burgundy" };
                if (duvetMat.HasProperty("_BaseColor")) duvetMat.SetColor("_BaseColor", new Color(0.42f, 0.11f, 0.14f));
                if (duvetMat.HasProperty("_Smoothness")) duvetMat.SetFloat("_Smoothness", 0.16f);

                Transform hbTf = null;
                foreach (var mr in visual.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr.name == "Headboard") { mr.sharedMaterial = frameMat; hbTf = mr.transform; }
                    else if (mr.name == "Bed_Frame" && frameMat != null) mr.sharedMaterial = frameMat;
                    else if (mr.name == "Bed_BrassInlay") mr.sharedMaterial = brassMat;
                    else if ((mr.name == "Bed_Mattress" || mr.name == "Bed_Pillows") && sheetMat != null) mr.sharedMaterial = sheetMat;
                    else if (mr.name == "Bed_Duvet") mr.sharedMaterial = duvetMat;
                }
                // Preserve exact top-level child test path: <Bed>/Headboard
                if (hbTf != null && hbTf.parent != bedRoot.transform)
                {
                    hbTf.SetParent(bedRoot.transform, true);
                }
                foreach (var c in visual.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                return;
            }

            // Fallback primitive bed if asset missing
            var bedFrame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bedFrame.name = "Bed_Base_Frame";
            bedFrame.transform.SetParent(bedRoot.transform);
            bedFrame.transform.localPosition = new Vector3(0f, 0.20f, 0f);
            bedFrame.transform.localScale = new Vector3(size.x, 0.18f, size.z);
            if (bedFrame.GetComponent<Renderer>() != null && frameMat != null) bedFrame.GetComponent<Renderer>().sharedMaterial = frameMat;
            if (bedFrame.GetComponent<Collider>() != null) DestroySafe(bedFrame.GetComponent<Collider>());

            var headboard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            headboard.name = "Headboard";
            headboard.transform.SetParent(bedRoot.transform);
            headboard.transform.localPosition = new Vector3(0f, size.y * 0.55f, size.z * 0.46f);
            headboard.transform.localScale = new Vector3(size.x * 1.02f, size.y * 0.85f, 0.12f);
            if (headboard.GetComponent<Renderer>() != null && frameMat != null) headboard.GetComponent<Renderer>().sharedMaterial = frameMat;
            if (headboard.GetComponent<Collider>() != null) DestroySafe(headboard.GetComponent<Collider>());
        }

        private static void BuildSolidPiano(Transform parent, Vector3 position, Dictionary<string, Material> mats, Quaternion rotation = default)
        {
            Material walnutMat = GetMaterial(mats, "WoodWalnut", new Color(0.28f, 0.16f, 0.10f));
            Material whiteMat = GetMaterial(mats, "ShirtWhite", Color.white);
            Material blackMat = GetMaterial(mats, "MarbleBlack", new Color(0.12f, 0.12f, 0.14f));
            Material brassMat = GetMaterial(mats, "BrassGold", new Color(0.88f, 0.75f, 0.35f));

            var pianoRoot = new GameObject("MusicSalon_GrandPiano");
            pianoRoot.transform.SetParent(parent);
            pianoRoot.transform.position = position;
            pianoRoot.transform.rotation = rotation == default ? Quaternion.identity : rotation;

            var col = pianoRoot.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.75f, 0f);
            col.size = new Vector3(1.95f, 1.50f, 2.65f);
            col.isTrigger = false;

            var pianoPrefab = Resources.Load<GameObject>("Models/Prop_GrandPiano_AAA");
            if (pianoPrefab != null)
            {
                Material ebonyLacquer = CreateSolidPBRMaterial("M_GrandPianoEbony", new Color(0.035f, 0.035f, 0.042f), 0.10f, 0.90f);
                Material ivoryKeysMat = CreateSolidPBRMaterial("M_GrandPianoIvory", new Color(0.95f, 0.93f, 0.87f), 0.0f, 0.65f);
                Material benchVelvet = CreateSolidPBRMaterial("M_GrandPianoBenchVelvet", new Color(0.44f, 0.08f, 0.12f), 0.0f, 0.20f);
                Material spruceBoard = CreateSolidPBRMaterial("M_GrandPianoSpruce", new Color(0.68f, 0.46f, 0.22f), 0.0f, 0.48f);

                var meshGo = Object.Instantiate(pianoPrefab, pianoRoot.transform, false);
                meshGo.name = "GrandPiano_BlenderAAA";
                foreach (var mr in meshGo.GetComponentsInChildren<MeshRenderer>(true))
                {
                    switch (mr.name)
                    {
                        case "GrandPiano_EbonyBody": mr.sharedMaterial = ebonyLacquer; break;
                        case "GrandPiano_GoldHarp": mr.sharedMaterial = brassMat; break;
                        case "GrandPiano_IvoryKeys": mr.sharedMaterial = ivoryKeysMat; break;
                        case "GrandPiano_VelvetBench": mr.sharedMaterial = benchVelvet; break;
                        case "GrandPiano_Soundboard": mr.sharedMaterial = spruceBoard; break;
                    }
                }
                foreach (var c in meshGo.GetComponentsInChildren<Collider>(true)) DestroySafe(c);

                // Warm overhead concert highlight accenting the open gold harp & ivory keyboard
                var stageLightGo = new GameObject("GrandPiano_ConcertSpotlight");
                stageLightGo.transform.SetParent(pianoRoot.transform, false);
                stageLightGo.transform.localPosition = new Vector3(0f, 3.15f, -0.35f);
                var sLight = stageLightGo.AddComponent<Light>();
                sLight.type = LightType.Point;
                sLight.color = new Color(1.0f, 0.90f, 0.72f);
                sLight.intensity = 9.5f;
                sLight.range = 8.5f;
                sLight.shadows = LightShadows.None;
                return;
            }

            // Fallback primitive grand piano
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Piano_Body";
            body.transform.SetParent(pianoRoot.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.75f, 0.15f);
            body.transform.localScale = new Vector3(2.2f, 0.35f, 2.1f);
            if (body.GetComponent<Renderer>() != null && blackMat != null) body.GetComponent<Renderer>().sharedMaterial = blackMat;
            if (body.GetComponent<Collider>() != null) DestroySafe(body.GetComponent<Collider>());

            var keys = GameObject.CreatePrimitive(PrimitiveType.Cube);
            keys.name = "Piano_Keys";
            keys.transform.SetParent(pianoRoot.transform, false);
            keys.transform.localPosition = new Vector3(0f, 0.72f, -0.98f);
            keys.transform.localScale = new Vector3(1.75f, 0.08f, 0.35f);
            if (keys.GetComponent<Renderer>() != null && whiteMat != null) keys.GetComponent<Renderer>().sharedMaterial = whiteMat;
            if (keys.GetComponent<Collider>() != null) DestroySafe(keys.GetComponent<Collider>());

            var bench = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bench.name = "Piano_Bench";
            bench.transform.SetParent(pianoRoot.transform, false);
            bench.transform.localPosition = new Vector3(0f, 0.46f, -1.65f);
            bench.transform.localScale = new Vector3(1.10f, 0.14f, 0.45f);
            if (bench.GetComponent<Renderer>() != null && walnutMat != null) bench.GetComponent<Renderer>().sharedMaterial = walnutMat;
            if (bench.GetComponent<Collider>() != null) DestroySafe(bench.GetComponent<Collider>());
        }

        private static void BuildSolidBilliardsTable(Transform parent, Vector3 position, Dictionary<string, Material> mats)
        {
            Material woodMat = GetMaterial(mats, "WoodMahogany", new Color(0.35f, 0.18f, 0.12f));
            Material feltMat = GetMaterial(mats, "GreenFelt", new Color(0.10f, 0.42f, 0.21f));
            Material brassMat = GetMaterial(mats, "BrassGold", new Color(0.88f, 0.75f, 0.35f));

            var tableRoot = new GameObject("Billiards_SlateTable");
            tableRoot.transform.SetParent(parent);
            tableRoot.transform.position = position;

            // Solid Master Collider matching the sculpted tournament table footprint
            var col = tableRoot.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.45f, 0f);
            col.size = new Vector3(2.55f, 0.90f, 4.30f);
            col.isTrigger = false;

            var tablePrefab = Resources.Load<GameObject>("Models/Prop_BilliardsTable_AAA");
            if (tablePrefab != null)
            {
                Material leatherMat = CreateSolidPBRMaterial("M_BilliardsPocketLeather", new Color(0.11f, 0.06f, 0.04f), 0.05f, 0.36f);
                Material ivoryBallMat = CreateSolidPBRMaterial("M_BilliardsBallIvory", new Color(0.95f, 0.93f, 0.87f), 0.0f, 0.92f);
                Material redBallMat = CreateSolidPBRMaterial("M_BilliardsBallRed", new Color(0.76f, 0.08f, 0.09f), 0.0f, 0.92f);
                Material yelBallMat = CreateSolidPBRMaterial("M_BilliardsBallYellow", new Color(0.90f, 0.68f, 0.09f), 0.0f, 0.92f);
                Material bluBallMat = CreateSolidPBRMaterial("M_BilliardsBallBlue", new Color(0.08f, 0.24f, 0.68f), 0.0f, 0.92f);
                Material blkBallMat = CreateSolidPBRMaterial("M_BilliardsBallEight", new Color(0.05f, 0.05f, 0.06f), 0.0f, 0.94f);
                Material cueWoodMat = CreateSolidPBRMaterial("M_BilliardsCueAsh", new Color(0.66f, 0.48f, 0.28f), 0.0f, 0.56f);

                var meshGo = Object.Instantiate(tablePrefab, tableRoot.transform, false);
                meshGo.name = "BilliardsTable_BlenderAAA";
                foreach (var mr in meshGo.GetComponentsInChildren<MeshRenderer>(true))
                {
                    switch (mr.name)
                    {
                        case "Billiards_MahoganyFrame": mr.sharedMaterial = woodMat; break;
                        case "Billiards_EmeraldFelt": mr.sharedMaterial = feltMat; break;
                        case "Billiards_BrassHardware": mr.sharedMaterial = brassMat; break;
                        case "Billiards_LeatherPockets": mr.sharedMaterial = leatherMat; break;
                        case "Billiards_IvoryAndCueBall": mr.sharedMaterial = ivoryBallMat; break;
                        case "Billiards_Balls_Red": mr.sharedMaterial = redBallMat; break;
                        case "Billiards_Balls_Yellow": mr.sharedMaterial = yelBallMat; break;
                        case "Billiards_Balls_Blue": mr.sharedMaterial = bluBallMat; break;
                        case "Billiards_Ball_Eight": mr.sharedMaterial = blkBallMat; break;
                        case "Billiards_Cues": mr.sharedMaterial = cueWoodMat; break;
                    }
                }
                foreach (var c in meshGo.GetComponentsInChildren<Collider>(true)) DestroySafe(c);

                // Matching AAA 3-Shade Emerald Stained-Glass Art Deco Billiards Pendant Lamp suspended directly above the table
                var lampPrefab = Resources.Load<GameObject>("Models/Prop_BilliardsLamp_AAA");
                if (lampPrefab != null)
                {
                    var lampGo = Object.Instantiate(lampPrefab, tableRoot.transform, false);
                    lampGo.name = "Billiards_EmeraldPendantLamp";
                    lampGo.transform.localPosition = new Vector3(0f, 4.46f, 0f);
                    Material shadeMat = CreateEmissivePBRMaterial("M_BilliardsEmeraldGlass",
                        new Color(0.10f, 0.52f, 0.30f), new Color(0.18f, 0.68f, 0.38f) * 0.72f, 0.80f);
                    Material bulbMat = CreateEmissivePBRMaterial("M_BilliardsWarmBulb",
                        new Color(1.0f, 0.92f, 0.72f), new Color(1.0f, 0.86f, 0.56f) * 2.1f, 0.65f);
                    foreach (var mr in lampGo.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (mr.name == "BilliardsLamp_BrassFrame") mr.sharedMaterial = brassMat;
                        else if (mr.name == "BilliardsLamp_EmeraldShades")
                        {
                            mr.sharedMaterial = shadeMat;
                            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        }
                        else if (mr.name == "BilliardsLamp_WarmBulbs")
                        {
                            mr.sharedMaterial = bulbMat;
                            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        }
                    }
                    foreach (var c in lampGo.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                }

                // Twin focused warm billiards pools illuminating the green cloth & billiard balls dramatically
                for (int i = -1; i <= 1; i += 2)
                {
                    var lGo = new GameObject($"Billiards_TableLight_{(i < 0 ? "S" : "N")}");
                    lGo.transform.SetParent(tableRoot.transform, false);
                    lGo.transform.localPosition = new Vector3(0f, 2.55f, i * 0.95f);
                    var lt = lGo.AddComponent<Light>();
                    lt.type = LightType.Point;
                    lt.color = new Color(1.0f, 0.90f, 0.70f);
                    lt.intensity = 10.5f;
                    lt.range = 9.5f;
                    lt.shadows = LightShadows.None;
                }
                return;
            }

            // Fallback primitive billiards table
            var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frame.name = "Table_CushionRails";
            frame.transform.SetParent(tableRoot.transform, false);
            frame.transform.localPosition = new Vector3(0f, 0.78f, 0f);
            frame.transform.localScale = new Vector3(2.6f, 0.18f, 4.4f);
            if (frame.GetComponent<Renderer>() != null && woodMat != null) frame.GetComponent<Renderer>().sharedMaterial = woodMat;
            if (frame.GetComponent<Collider>() != null) DestroySafe(frame.GetComponent<Collider>());

            var bed = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bed.name = "GreenFelt_Bed";
            bed.transform.SetParent(tableRoot.transform, false);
            bed.transform.localPosition = new Vector3(0f, 0.855f, 0f);
            bed.transform.localScale = new Vector3(2.26f, 0.08f, 4.06f);
            if (bed.GetComponent<Renderer>() != null && feltMat != null) bed.GetComponent<Renderer>().sharedMaterial = feltMat;
            if (bed.GetComponent<Collider>() != null) DestroySafe(bed.GetComponent<Collider>());
        }

        private static void BuildArtDecoAreaRug(Transform parent, Vector3 worldPos, Vector2 size, Material carpetMat, Material brassMat, string name)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(worldPos.x, worldPos.y + 0.008f, worldPos.z);

            var field = GameObject.CreatePrimitive(PrimitiveType.Cube);
            field.name = "Rug_WoolField";
            field.transform.SetParent(root.transform, false);
            field.transform.localScale = new Vector3(size.x, 0.012f, size.y);
            if (field.GetComponent<Renderer>() != null && carpetMat != null) field.GetComponent<Renderer>().sharedMaterial = carpetMat;
            if (field.GetComponent<Collider>() != null) DestroySafe(field.GetComponent<Collider>());

            // Non-overlapping thin gold woven border strips inset 0.18m inside perimeter
            float stripW = 0.06f;
            float insetX = size.x * 0.5f - 0.22f;
            float insetZ = size.y * 0.5f - 0.22f;
            Vector3[] pos =
            {
                new Vector3(0f, 0.007f, insetZ), new Vector3(0f, 0.007f, -insetZ),
                new Vector3(insetX, 0.007f, 0f), new Vector3(-insetX, 0.007f, 0f)
            };
            Vector3[] scl =
            {
                new Vector3(insetX * 2f + stripW, 0.004f, stripW), new Vector3(insetX * 2f + stripW, 0.004f, stripW),
                new Vector3(stripW, 0.004f, insetZ * 2f - stripW), new Vector3(stripW, 0.004f, insetZ * 2f - stripW)
            };
            for (int i = 0; i < 4; i++)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.name = $"Rug_GoldTrim_{i}";
                b.transform.SetParent(root.transform, false);
                b.transform.localPosition = pos[i];
                b.transform.localScale = scl[i];
                if (b.GetComponent<Renderer>() != null && brassMat != null) b.GetComponent<Renderer>().sharedMaterial = brassMat;
                if (b.GetComponent<Collider>() != null) DestroySafe(b.GetComponent<Collider>());
            }
        }

        private static void BuildBilliardsCueRackAndScoreboard(Transform parent, Vector3 worldPos, Material woodMat, Material brassMat, Material walnutMat, string name)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0.14f, 1.05f, 0f);
            col.size = new Vector3(0.32f, 2.10f, 2.40f);
            col.isTrigger = false;

            // Fluted mahogany backplate flush against West wall
            var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
            back.name = "CueRack_Backplate";
            back.transform.SetParent(root.transform, false);
            back.transform.localPosition = new Vector3(0.04f, 1.15f, 0f);
            back.transform.localScale = new Vector3(0.08f, 1.95f, 2.30f);
            if (back.GetComponent<Renderer>() != null && woodMat != null) back.GetComponent<Renderer>().sharedMaterial = woodMat;
            if (back.GetComponent<Collider>() != null) DestroySafe(back.GetComponent<Collider>());

            // Lower chalk & ball display shelf + upper brass clip rail
            var shelf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shelf.name = "CueRack_BaseShelf";
            shelf.transform.SetParent(root.transform, false);
            shelf.transform.localPosition = new Vector3(0.16f, 0.24f, 0f);
            shelf.transform.localScale = new Vector3(0.26f, 0.08f, 2.24f);
            if (shelf.GetComponent<Renderer>() != null && walnutMat != null) shelf.GetComponent<Renderer>().sharedMaterial = walnutMat;
            if (shelf.GetComponent<Collider>() != null) DestroySafe(shelf.GetComponent<Collider>());

            var clipBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            clipBar.name = "CueRack_BrassRail";
            clipBar.transform.SetParent(root.transform, false);
            clipBar.transform.localPosition = new Vector3(0.13f, 1.56f, 0f);
            clipBar.transform.localScale = new Vector3(0.12f, 0.06f, 2.16f);
            if (clipBar.GetComponent<Renderer>() != null && brassMat != null) clipBar.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (clipBar.GetComponent<Collider>() != null) DestroySafe(clipBar.GetComponent<Collider>());

            // 6 Standing Ash/Mahogany Pool Cues
            Material cueMat = CreateSolidPBRMaterial("M_RackCueWood", new Color(0.68f, 0.50f, 0.30f), 0.0f, 0.55f);
            for (int i = 0; i < 6; i++)
            {
                float cz = -0.88f + i * 0.352f;
                var cue = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cue.name = $"CueRack_Cue_{i}";
                cue.transform.SetParent(root.transform, false);
                cue.transform.localPosition = new Vector3(0.15f, 1.00f, cz);
                cue.transform.localScale = new Vector3(0.028f, 0.72f, 0.028f);
                if (cue.GetComponent<Renderer>() != null) cue.GetComponent<Renderer>().sharedMaterial = cueMat;
                if (cue.GetComponent<Collider>() != null) DestroySafe(cue.GetComponent<Collider>());
            }

            // Overhead Brass Bead Abacus Scoreboard Rail
            var scoreBar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            scoreBar.name = "CueRack_ScoreboardRod";
            scoreBar.transform.SetParent(root.transform, false);
            scoreBar.transform.localPosition = new Vector3(0.14f, 1.94f, 0f);
            scoreBar.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            scoreBar.transform.localScale = new Vector3(0.022f, 0.95f, 0.022f);
            if (scoreBar.GetComponent<Renderer>() != null && brassMat != null) scoreBar.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (scoreBar.GetComponent<Collider>() != null) DestroySafe(scoreBar.GetComponent<Collider>());
        }

        private static void BuildClubSideTableWithDecanter(Transform parent, Vector3 worldPos, Material woodMat, Material brassMat, Material accentMat, string name, bool includeBankerLamp)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.34f, 0f);
            col.size = new Vector3(0.86f, 0.68f, 0.86f);
            col.isTrigger = false;

            // Round beveled club tabletop + brass rim + turned pedestal
            var top = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            top.name = "SideTable_Top";
            top.transform.SetParent(root.transform, false);
            top.transform.localPosition = new Vector3(0f, 0.64f, 0f);
            top.transform.localScale = new Vector3(0.84f, 0.035f, 0.84f);
            if (top.GetComponent<Renderer>() != null && woodMat != null) top.GetComponent<Renderer>().sharedMaterial = woodMat;
            if (top.GetComponent<Collider>() != null) DestroySafe(top.GetComponent<Collider>());

            var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = "SideTable_BrassRim";
            rim.transform.SetParent(root.transform, false);
            rim.transform.localPosition = new Vector3(0f, 0.635f, 0f);
            rim.transform.localScale = new Vector3(0.87f, 0.020f, 0.87f);
            if (rim.GetComponent<Renderer>() != null && brassMat != null) rim.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (rim.GetComponent<Collider>() != null) DestroySafe(rim.GetComponent<Collider>());

            var ped = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ped.name = "SideTable_Pedestal";
            ped.transform.SetParent(root.transform, false);
            ped.transform.localPosition = new Vector3(0f, 0.32f, 0f);
            ped.transform.localScale = new Vector3(0.14f, 0.31f, 0.14f);
            if (ped.GetComponent<Renderer>() != null && woodMat != null) ped.GetComponent<Renderer>().sharedMaterial = woodMat;
            if (ped.GetComponent<Collider>() != null) DestroySafe(ped.GetComponent<Collider>());

            var foot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            foot.name = "SideTable_BaseFoot";
            foot.transform.SetParent(root.transform, false);
            foot.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            foot.transform.localScale = new Vector3(0.48f, 0.03f, 0.48f);
            if (foot.GetComponent<Renderer>() != null && brassMat != null) foot.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (foot.GetComponent<Collider>() != null) DestroySafe(foot.GetComponent<Collider>());

            // Amber crystal whiskey decanter + tumbler on brass coaster tray
            Material amberGlass = CreateSolidPBRMaterial("M_AmberCrystalDecanter", new Color(0.62f, 0.30f, 0.06f), 0.08f, 0.90f);
            var decanter = GameObject.CreatePrimitive(PrimitiveType.Cube);
            decanter.name = "Table_WhiskeyDecanter";
            decanter.transform.SetParent(root.transform, false);
            decanter.transform.localPosition = new Vector3(-0.14f, 0.77f, 0.06f);
            decanter.transform.localScale = new Vector3(0.11f, 0.19f, 0.11f);
            if (decanter.GetComponent<Renderer>() != null) decanter.GetComponent<Renderer>().sharedMaterial = amberGlass;
            if (decanter.GetComponent<Collider>() != null) DestroySafe(decanter.GetComponent<Collider>());

            var stopper = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            stopper.name = "Table_DecanterStopper";
            stopper.transform.SetParent(root.transform, false);
            stopper.transform.localPosition = new Vector3(-0.14f, 0.90f, 0.06f);
            stopper.transform.localScale = new Vector3(0.055f, 0.055f, 0.055f);
            if (stopper.GetComponent<Renderer>() != null && brassMat != null) stopper.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (stopper.GetComponent<Collider>() != null) DestroySafe(stopper.GetComponent<Collider>());

            if (includeBankerLamp)
            {
                var stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stem.name = "TableLamp_Stem";
                stem.transform.SetParent(root.transform, false);
                stem.transform.localPosition = new Vector3(0.14f, 0.84f, -0.06f);
                stem.transform.localScale = new Vector3(0.04f, 0.17f, 0.04f);
                if (stem.GetComponent<Renderer>() != null && brassMat != null) stem.GetComponent<Renderer>().sharedMaterial = brassMat;
                if (stem.GetComponent<Collider>() != null) DestroySafe(stem.GetComponent<Collider>());

                var shade = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                shade.name = "TableLamp_Shade";
                shade.transform.SetParent(root.transform, false);
                shade.transform.localPosition = new Vector3(0.14f, 1.04f, -0.06f);
                shade.transform.localScale = new Vector3(0.28f, 0.11f, 0.28f);
                Material shadeGlow = CreateEmissivePBRMaterial("M_ClubLampGlow", new Color(0.98f, 0.86f, 0.62f), new Color(1.0f, 0.82f, 0.48f) * 1.1f, 0.45f);
                if (shade.GetComponent<Renderer>() != null)
                {
                    shade.GetComponent<Renderer>().sharedMaterial = shadeGlow;
                    shade.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                if (shade.GetComponent<Collider>() != null) DestroySafe(shade.GetComponent<Collider>());

                var ltGo = new GameObject("TableLamp_PointLight");
                ltGo.transform.SetParent(root.transform, false);
                ltGo.transform.localPosition = new Vector3(0.14f, 1.08f, -0.06f);
                var lt = ltGo.AddComponent<Light>();
                lt.type = LightType.Point;
                lt.color = new Color(1.0f, 0.84f, 0.56f);
                lt.intensity = 4.2f;
                lt.range = 6.0f;
                lt.shadows = LightShadows.None;
            }
        }

        private static void BuildConcertMusicStand(Transform parent, Vector3 worldPos, Quaternion rot, Material brassMat, Material woodMat, string name)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            root.transform.rotation = rot;

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.65f, 0f);
            col.size = new Vector3(0.55f, 1.30f, 0.45f);
            col.isTrigger = false;

            var baseDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            baseDisc.name = "Stand_Base";
            baseDisc.transform.SetParent(root.transform, false);
            baseDisc.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            baseDisc.transform.localScale = new Vector3(0.38f, 0.03f, 0.38f);
            if (baseDisc.GetComponent<Renderer>() != null && brassMat != null) baseDisc.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (baseDisc.GetComponent<Collider>() != null) DestroySafe(baseDisc.GetComponent<Collider>());

            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "Stand_Pole";
            pole.transform.SetParent(root.transform, false);
            pole.transform.localPosition = new Vector3(0f, 0.58f, 0f);
            pole.transform.localScale = new Vector3(0.035f, 0.55f, 0.035f);
            if (pole.GetComponent<Renderer>() != null && brassMat != null) pole.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (pole.GetComponent<Collider>() != null) DestroySafe(pole.GetComponent<Collider>());

            var desk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            desk.name = "Stand_Desk";
            desk.transform.SetParent(root.transform, false);
            desk.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            desk.transform.localRotation = Quaternion.Euler(28f, 0f, 0f);
            desk.transform.localScale = new Vector3(0.50f, 0.34f, 0.025f);
            if (desk.GetComponent<Renderer>() != null && woodMat != null) desk.GetComponent<Renderer>().sharedMaterial = woodMat;
            if (desk.GetComponent<Collider>() != null) DestroySafe(desk.GetComponent<Collider>());

            var sheet = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sheet.name = "Stand_SheetMusic";
            sheet.transform.SetParent(desk.transform, false);
            sheet.transform.localPosition = new Vector3(0f, 0.02f, -0.75f);
            sheet.transform.localScale = new Vector3(0.84f, 0.84f, 0.40f);
            Material paperMat = CreateSolidPBRMaterial("M_SheetMusicPaper", new Color(0.95f, 0.92f, 0.84f), 0f, 0.25f);
            if (sheet.GetComponent<Renderer>() != null) sheet.GetComponent<Renderer>().sharedMaterial = paperMat;
            if (sheet.GetComponent<Collider>() != null) DestroySafe(sheet.GetComponent<Collider>());
        }

        private static void BuildArtDecoWallSconce(Transform parent, Vector3 worldPos, Quaternion rot, Material brassMat, string name)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            root.transform.rotation = rot;

            var sconcePrefab = Resources.Load<GameObject>("Models/Prop_WallSconce_ArtDeco_AAA");
            if (sconcePrefab != null)
            {
                var sInst = Object.Instantiate(sconcePrefab, root.transform, false);
                sInst.name = "Sconce_BlenderAAA";
                sInst.transform.localPosition = Vector3.zero;
                sInst.transform.localRotation = Quaternion.identity;
                Material gMat = CreateEmissivePBRMaterial("M_WallSconceGlass", new Color(1.0f, 0.90f, 0.68f), new Color(1.0f, 0.84f, 0.52f) * 1.35f, 0.45f);
                foreach (var mr in sInst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr.name == "Sconce_Brass" && brassMat != null) mr.sharedMaterial = brassMat;
                    else if (mr.name == "Sconce_Glass")
                    {
                        mr.sharedMaterial = gMat;
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
                foreach (var c in sInst.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
            }
            else
            {
                var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plate.name = "Sconce_Backplate";
                plate.transform.SetParent(root.transform, false);
                plate.transform.localScale = new Vector3(0.14f, 0.38f, 0.03f);
                if (plate.GetComponent<Renderer>() != null && brassMat != null) plate.GetComponent<Renderer>().sharedMaterial = brassMat;
                if (plate.GetComponent<Collider>() != null) DestroySafe(plate.GetComponent<Collider>());

                var globe = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                globe.name = "Sconce_FrostedGlobe";
                globe.transform.SetParent(root.transform, false);
                globe.transform.localPosition = new Vector3(0f, 0.12f, 0.11f);
                globe.transform.localScale = new Vector3(0.16f, 0.22f, 0.16f);
                Material glowMat = CreateEmissivePBRMaterial("M_WallSconceGlass", new Color(1.0f, 0.90f, 0.68f), new Color(1.0f, 0.84f, 0.52f) * 1.35f, 0.45f);
                if (globe.GetComponent<Renderer>() != null)
                {
                    globe.GetComponent<Renderer>().sharedMaterial = glowMat;
                    globe.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                if (globe.GetComponent<Collider>() != null) DestroySafe(globe.GetComponent<Collider>());
            }

            var ltGo = new GameObject("Sconce_WarmLight");
            ltGo.transform.SetParent(root.transform, false);
            ltGo.transform.localPosition = new Vector3(0f, 0.12f, 0.32f);
            var lt = ltGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.0f, 0.86f, 0.60f);
            lt.intensity = 5.2f;
            lt.range = 7.5f;
            lt.shadows = LightShadows.None;
        }

        private static void BuildChesterfieldSofa(Transform parent, Vector3 localPos, Quaternion localRot,
            Material fabricMat, Material pillowMat, Material woodMat, Material brassMat, string name)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = localRot;

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.44f, 0f);
            col.size = new Vector3(2.40f, 0.88f, 0.88f);
            col.isTrigger = false;

            var sofaPrefab = Resources.Load<GameObject>("Models/Prop_Chesterfield_Sofa");
            if (sofaPrefab != null)
            {
                var visual = Object.Instantiate(sofaPrefab, root.transform, false);
                visual.name = "Sofa_BlenderChesterfield";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                foreach (var mr in visual.GetComponentsInChildren<MeshRenderer>(true))
                {
                    switch (mr.name)
                    {
                        case "Sofa_Upholstery":
                        case "Sofa_Cushions":
                            if (fabricMat != null) mr.sharedMaterial = fabricMat;
                            break;
                        case "Sofa_WoodFrame":
                            if (woodMat != null) mr.sharedMaterial = woodMat;
                            break;
                        case "Sofa_BrassTrim":
                            if (brassMat != null) mr.sharedMaterial = brassMat;
                            break;
                        case "Sofa_Pillows":
                            if (pillowMat != null) mr.sharedMaterial = pillowMat;
                            break;
                    }
                }
                foreach (var c in visual.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                var sofaSeat = root.AddComponent<InteractableSeat>();
                sofaSeat.Configure("Tufted Chesterfield Sofa", new Vector3(0f, 0.44f, 0.12f), new Vector3(0f, 0f, 1.02f), 0.78f, 105f, 0.70f);
                return;
            }

            // Fallback primitive sofa if asset missing
            var apron = GameObject.CreatePrimitive(PrimitiveType.Cube);
            apron.name = "Sofa_WoodApron";
            apron.transform.SetParent(root.transform, false);
            apron.transform.localPosition = new Vector3(0f, 0.24f, 0f);
            apron.transform.localScale = new Vector3(2.28f, 0.12f, 0.78f);
            if (woodMat != null) apron.GetComponent<Renderer>().sharedMaterial = woodMat;
            if (apron.GetComponent<Collider>() != null) DestroySafe(apron.GetComponent<Collider>());

            var fallbackSofaSeat = root.AddComponent<InteractableSeat>();
            fallbackSofaSeat.Configure("Tufted Chesterfield Sofa", new Vector3(0f, 0.44f, 0.12f), new Vector3(0f, 0f, 1.02f), 0.78f, 105f, 0.70f);
        }

        private static void BuildSolidFireplace(Transform parent, Vector3 position, Dictionary<string, Material> mats, string name, Quaternion rotation = default)
        {
            Material marbleMat = GetMaterial(mats, "MarbleBlack", new Color(0.12f, 0.12f, 0.14f));
            Material walnutMat = GetMaterial(mats, "WoodWalnut", new Color(0.28f, 0.16f, 0.10f));
            Material brassMat = GetMaterial(mats, "BrassGold", new Color(0.86f, 0.71f, 0.30f));
            Material mirrorMat = GetMaterial(mats, "MirrorGlass", new Color(0.88f, 0.90f, 0.94f));

            var fireRoot = new GameObject(name);
            fireRoot.transform.SetParent(parent, false);
            fireRoot.transform.position = position;
            if (rotation != default) fireRoot.transform.rotation = rotation;

            var col = fireRoot.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.15f, 0f);
            col.size = new Vector3(2.8f, 2.3f, 0.8f);
            col.isTrigger = false;

            // 1. Stepped Polished Black Marble Hearth Slab (projects forward toward +Z)
            var hearth = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hearth.name = "Fireplace_Hearth";
            hearth.transform.SetParent(fireRoot.transform, false);
            hearth.transform.localPosition = new Vector3(0f, 0.07f, 0.22f);
            hearth.transform.localScale = new Vector3(2.90f, 0.14f, 1.12f);
            if (hearth.GetComponent<Renderer>() != null) hearth.GetComponent<Renderer>().sharedMaterial = marbleMat;
            if (hearth.GetComponent<Collider>() != null) DestroySafe(hearth.GetComponent<Collider>());

            // 2. Dark Firebox Backing & Flanking Fluted Marble/Walnut Pilasters
            var backPanel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backPanel.name = "Fireplace_Back";
            backPanel.transform.SetParent(fireRoot.transform, false);
            backPanel.transform.localPosition = new Vector3(0f, 0.80f, -0.26f);
            backPanel.transform.localScale = new Vector3(2.50f, 1.48f, 0.18f);
            var sootMat = CreateSolidPBRMaterial("M_FireplaceSoot", new Color(0.06f, 0.05f, 0.05f), 0f, 0.08f);
            backPanel.GetComponent<Renderer>().sharedMaterial = sootMat;
            if (backPanel.GetComponent<Collider>() != null) DestroySafe(backPanel.GetComponent<Collider>());

            for (int side = -1; side <= 1; side += 2)
            {
                var pilaster = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pilaster.name = $"Fireplace_Pilaster_{side}";
                pilaster.transform.SetParent(fireRoot.transform, false);
                pilaster.transform.localPosition = new Vector3(side * 1.00f, 0.80f, 0f);
                pilaster.transform.localScale = new Vector3(0.56f, 1.46f, 0.62f);
                pilaster.GetComponent<Renderer>().sharedMaterial = marbleMat;
                if (pilaster.GetComponent<Collider>() != null) DestroySafe(pilaster.GetComponent<Collider>());

                var inlay = GameObject.CreatePrimitive(PrimitiveType.Cube);
                inlay.name = $"Fireplace_BrassInlay_{side}";
                inlay.transform.SetParent(fireRoot.transform, false);
                inlay.transform.localPosition = new Vector3(side * 1.00f, 0.80f, 0.315f);
                inlay.transform.localScale = new Vector3(0.10f, 1.24f, 0.025f);
                inlay.GetComponent<Renderer>().sharedMaterial = brassMat;
                if (inlay.GetComponent<Collider>() != null) DestroySafe(inlay.GetComponent<Collider>());
            }

            // 3. Stepped Art Deco Mantel Frieze & Cornice Shelf
            var frieze = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frieze.name = "Fireplace_Frieze";
            frieze.transform.SetParent(fireRoot.transform, false);
            frieze.transform.localPosition = new Vector3(0f, 1.38f, 0f);
            frieze.transform.localScale = new Vector3(2.60f, 0.34f, 0.64f);
            frieze.GetComponent<Renderer>().sharedMaterial = marbleMat;
            if (frieze.GetComponent<Collider>() != null) DestroySafe(frieze.GetComponent<Collider>());

            var shelf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shelf.name = "Fireplace_MantelShelf";
            shelf.transform.SetParent(fireRoot.transform, false);
            shelf.transform.localPosition = new Vector3(0f, 1.59f, 0.08f);
            shelf.transform.localScale = new Vector3(2.90f, 0.10f, 0.82f);
            shelf.GetComponent<Renderer>().sharedMaterial = walnutMat;
            if (shelf.GetComponent<Collider>() != null) DestroySafe(shelf.GetComponent<Collider>());

            var shelfTrim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shelfTrim.name = "Fireplace_ShelfBrassTrim";
            shelfTrim.transform.SetParent(fireRoot.transform, false);
            shelfTrim.transform.localPosition = new Vector3(0f, 1.54f, 0.46f);
            shelfTrim.transform.localScale = new Vector3(2.88f, 0.035f, 0.04f);
            shelfTrim.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (shelfTrim.GetComponent<Collider>() != null) DestroySafe(shelfTrim.GetComponent<Collider>());

            // 4. Overmantel Brass-Framed Beveled Mirror
            var mirrorFrame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mirrorFrame.name = "Fireplace_MirrorFrame";
            mirrorFrame.transform.SetParent(fireRoot.transform, false);
            mirrorFrame.transform.localPosition = new Vector3(0f, 2.38f, -0.06f);
            mirrorFrame.transform.localScale = new Vector3(2.16f, 1.48f, 0.12f);
            mirrorFrame.GetComponent<Renderer>().sharedMaterial = walnutMat;
            if (mirrorFrame.GetComponent<Collider>() != null) DestroySafe(mirrorFrame.GetComponent<Collider>());

            var mirrorBrass = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mirrorBrass.name = "Fireplace_MirrorBrass";
            mirrorBrass.transform.SetParent(fireRoot.transform, false);
            mirrorBrass.transform.localPosition = new Vector3(0f, 2.38f, 0.005f);
            mirrorBrass.transform.localScale = new Vector3(2.02f, 1.34f, 0.03f);
            mirrorBrass.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (mirrorBrass.GetComponent<Collider>() != null) DestroySafe(mirrorBrass.GetComponent<Collider>());

            var mirrorPane = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mirrorPane.name = "Fireplace_MirrorPane";
            mirrorPane.transform.SetParent(fireRoot.transform, false);
            mirrorPane.transform.localPosition = new Vector3(0f, 2.38f, 0.025f);
            mirrorPane.transform.localScale = new Vector3(1.88f, 1.20f, 0.02f);
            mirrorPane.GetComponent<Renderer>().sharedMaterial = mirrorMat;
            if (mirrorPane.GetComponent<Collider>() != null) DestroySafe(mirrorPane.GetComponent<Collider>());

            // 5. Recessed Glowing Hearth: Charred Logs, Brass Fender Grate & Layered Flames
            var emberBed = GameObject.CreatePrimitive(PrimitiveType.Cube);
            emberBed.name = "Fireplace_Embers";
            emberBed.transform.SetParent(fireRoot.transform, false);
            emberBed.transform.localPosition = new Vector3(0f, 0.18f, 0.02f);
            emberBed.transform.localScale = new Vector3(1.10f, 0.08f, 0.42f);
            var emberMat = CreateEmissivePBRMaterial("M_GlowingEmbers", new Color(1.0f, 0.28f, 0.04f), new Color(1.0f, 0.28f, 0.04f) * 3.8f, 0.25f);
            emberBed.GetComponent<Renderer>().sharedMaterial = emberMat;
            if (emberBed.GetComponent<Collider>() != null) DestroySafe(emberBed.GetComponent<Collider>());

            for (int logIdx = -1; logIdx <= 1; logIdx++)
            {
                var log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                log.name = $"Fireplace_Log_{logIdx}";
                log.transform.SetParent(fireRoot.transform, false);
                log.transform.localPosition = new Vector3(logIdx * 0.18f, 0.28f + (logIdx == 0 ? 0.08f : 0f), 0.02f);
                log.transform.localRotation = Quaternion.Euler(0f, logIdx * 24f, 82f);
                log.transform.localScale = new Vector3(0.13f, 0.40f, 0.13f);
                log.GetComponent<Renderer>().sharedMaterial = sootMat;
                if (log.GetComponent<Collider>() != null) DestroySafe(log.GetComponent<Collider>());
            }

            // Brass hearth fender bar
            var fender = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fender.name = "Fireplace_BrassFender";
            fender.transform.SetParent(fireRoot.transform, false);
            fender.transform.localPosition = new Vector3(0f, 0.24f, 0.34f);
            fender.transform.localScale = new Vector3(1.42f, 0.04f, 0.04f);
            fender.GetComponent<Renderer>().sharedMaterial = brassMat;
            if (fender.GetComponent<Collider>() != null) DestroySafe(fender.GetComponent<Collider>());

            // Subtle rising warm ember sparks & translucent hearth smoke wisps
            AtmosphericVFX.CreateFireplaceEmbersAndSmoke(fireRoot.transform, new Vector3(0f, 0.34f, 0.04f));

            // Three-tier REAL flickering fire & rising warm ember ParticleSystem (eliminates white pill capsules!)
            var fireFxGo = new GameObject("Fireplace_LiveFireFX");
            fireFxGo.transform.SetParent(fireRoot.transform, false);
            fireFxGo.transform.localPosition = new Vector3(0f, 0.30f, 0.04f);
            fireFxGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = fireFxGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.32f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.72f, 0.20f, 0.92f), new Color(1.0f, 0.28f, 0.04f, 0.85f));
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.gravityModifier = -0.18f;
            var emission = ps.emission;
            emission.rateOverTime = 38f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.52f, 0.16f, 0.05f);
            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] {
                    new GradientColorKey(new Color(1.0f, 0.86f, 0.36f), 0.0f),
                    new GradientColorKey(new Color(1.0f, 0.42f, 0.08f), 0.45f),
                    new GradientColorKey(new Color(0.55f, 0.10f, 0.02f), 1.0f)
                },
                new[] {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(0.90f, 0.18f),
                    new GradientAlphaKey(0.0f, 1.0f)
                }
            );
            colOverLife.color = grad;
            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.35f, 1.0f),
                new Keyframe(1f, 0.08f)));
            var psr = fireFxGo.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                if (!_texturedMatCache.TryGetValue("M_FireplaceParticle", out var pMat) || pMat == null)
                {
                    // Use Additive Soft Particle shader with explicit URP transparent keywords so flames are silky & never square!
                    Shader pSh = Shader.Find("Particles/Standard Unlit")
                              ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                              ?? Shader.Find("Legacy Shaders/Particles/Additive");
                    pMat = new Material(pSh) { name = "M_FireplaceParticle" };
                    if (pMat.HasProperty("_BaseColor")) pMat.SetColor("_BaseColor", new Color(1.0f, 0.72f, 0.25f, 1f));
                    if (pMat.HasProperty("_Color")) pMat.SetColor("_Color", new Color(1.0f, 0.72f, 0.25f, 1f));
                    if (pMat.HasProperty("_TintColor")) pMat.SetColor("_TintColor", new Color(1.0f, 0.68f, 0.22f, 0.85f));
                    if (_cachedSoftFlameTex == null)
                    {
                        int texSz = 64;
                        _cachedSoftFlameTex = new Texture2D(texSz, texSz, TextureFormat.RGBA32, false);
                        _cachedSoftFlameTex.wrapMode = TextureWrapMode.Clamp;
                        for (int py = 0; py < texSz; py++)
                        {
                            for (int px = 0; px < texSz; px++)
                            {
                                float dx = (px / (float)(texSz - 1)) * 2f - 1f;
                                float dy = (py / (float)(texSz - 1)) * 2f - 1f;
                                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                                float a = Mathf.Clamp01(1f - dist);
                                a = a * a * a;
                                _cachedSoftFlameTex.SetPixel(px, py, new Color(1f, 0.9f, 0.6f, a));
                            }
                        }
                        _cachedSoftFlameTex.Apply();
                    }
                    if (pMat.HasProperty("_BaseMap")) pMat.SetTexture("_BaseMap", _cachedSoftFlameTex);
                    if (pMat.HasProperty("_MainTex")) pMat.SetTexture("_MainTex", _cachedSoftFlameTex);
                    if (pMat.HasProperty("_Mode")) pMat.SetFloat("_Mode", 4f); // Additive on Standard Unlit
                    if (pMat.HasProperty("_Surface")) pMat.SetFloat("_Surface", 1f);
                    if (pMat.HasProperty("_Blend")) pMat.SetFloat("_Blend", 2f);
                    pMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    pMat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                    pMat.SetOverrideTag("RenderType", "Transparent");
                    pMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    pMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                    pMat.SetInt("_ZWrite", 0);
                    pMat.renderQueue = 3000;
                    _texturedMatCache["M_FireplaceParticle"] = pMat;
                }
                psr.sharedMaterial = pMat;
                psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            ps.Play();

            // Subtle warm ember glow bed inside the logs
            var emberGlow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            emberGlow.name = "Fireplace_EmberCore";
            emberGlow.transform.SetParent(fireRoot.transform, false);
            emberGlow.transform.localPosition = new Vector3(0f, 0.25f, 0.04f);
            emberGlow.transform.localScale = new Vector3(0.46f, 0.14f, 0.20f);
            var fireCoreMat = CreateEmissivePBRMaterial("M_FireplaceCore", new Color(1.0f, 0.36f, 0.06f), new Color(1.0f, 0.36f, 0.06f) * 2.2f, 0.25f);
            emberGlow.GetComponent<Renderer>().sharedMaterial = fireCoreMat;
            if (emberGlow.GetComponent<Collider>() != null) DestroySafe(emberGlow.GetComponent<Collider>());

            var fLightGo = new GameObject("Fireplace_WarmLight");
            fLightGo.transform.SetParent(fireRoot.transform, false);
            fLightGo.transform.localPosition = new Vector3(0f, 0.56f, 0.45f);
            var fLight = fLightGo.AddComponent<Light>();
            fLight.type = LightType.Point;
            fLight.color = new Color(1.0f, 0.54f, 0.18f);
            fLight.intensity = 6.5f;
            fLight.range = 8.0f;
            fLight.shadows = LightShadows.None;
            fireRoot.AddComponent<FireplaceFlicker>().Init(fLight);

            // Twin Mantel Candlesticks
            for (int side = -1; side <= 1; side += 2)
            {
                var mHolder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                mHolder.name = $"Fireplace_MantelCandle_{side}";
                mHolder.transform.SetParent(fireRoot.transform, false);
                mHolder.transform.localPosition = new Vector3(side * 1.12f, 1.76f, 0.14f);
                mHolder.transform.localScale = new Vector3(0.08f, 0.12f, 0.08f);
                mHolder.GetComponent<Renderer>().sharedMaterial = brassMat;
                if (mHolder.GetComponent<Collider>() != null) DestroySafe(mHolder.GetComponent<Collider>());
            }
        }

        private static void BuildSolidTable(Transform parent, Vector3 position, Vector3 size, Material mat, string name)
        {
            var tableRoot = new GameObject(name);
            tableRoot.transform.SetParent(parent);
            tableRoot.transform.position = position;

            // Solid Master Collider matching table bounding box for physics & character collision
            var col = tableRoot.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, size.y * 0.5f, 0f);
            col.size = size;
            col.isTrigger = false;

            // 1. Tabletop Surface Slab (Thickness: 0.05m at the very top)
            var top = GameObject.CreatePrimitive(PrimitiveType.Cube);
            top.name = "Tabletop";
            top.transform.SetParent(tableRoot.transform);
            top.transform.localPosition = new Vector3(0f, size.y - 0.025f, 0f);
            top.transform.localScale = new Vector3(size.x, 0.05f, size.z);
            var tRend = top.GetComponent<Renderer>();
            if (tRend != null && mat != null) tRend.sharedMaterial = mat;
            var tCol = top.GetComponent<Collider>();
            if (tCol != null) DestroySafe(tCol);

            // 2. Beveled Apron Skirt
            float apronH = 0.07f;
            var apron = GameObject.CreatePrimitive(PrimitiveType.Cube);
            apron.name = "Table_Apron";
            apron.transform.SetParent(tableRoot.transform);
            apron.transform.localPosition = new Vector3(0f, size.y - 0.05f - apronH * 0.5f, 0f);
            apron.transform.localScale = new Vector3(Mathf.Max(0.1f, size.x - 0.12f), apronH, Mathf.Max(0.1f, size.z - 0.12f));
            var aRend = apron.GetComponent<Renderer>();
            if (aRend != null && mat != null) aRend.sharedMaterial = mat;
            var aCol = apron.GetComponent<Collider>();
            if (aCol != null) DestroySafe(aCol);

            // 3. Four Turned / Tapered Legs with Brass Ferrule Feet
            float legH = size.y - 0.05f;
            float legThick = Mathf.Min(0.08f, Mathf.Min(size.x, size.z) * 0.12f);
            float legInsetX = size.x * 0.5f - legThick * 0.9f;
            float legInsetZ = size.z * 0.5f - legThick * 0.9f;
            Vector3[] legPos = {
                new Vector3(-legInsetX, legH * 0.5f, -legInsetZ),
                new Vector3(legInsetX, legH * 0.5f, -legInsetZ),
                new Vector3(-legInsetX, legH * 0.5f, legInsetZ),
                new Vector3(legInsetX, legH * 0.5f, legInsetZ)
            };

            for (int i = 0; i < 4; i++)
            {
                var leg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                leg.name = $"Table_Leg_{i}";
                leg.transform.SetParent(tableRoot.transform);
                leg.transform.localPosition = legPos[i];
                leg.transform.localScale = new Vector3(legThick, legH * 0.5f, legThick);
                var lRend = leg.GetComponent<Renderer>();
                if (lRend != null && mat != null) lRend.sharedMaterial = mat;
                var lCol = leg.GetComponent<Collider>();
                if (lCol != null) DestroySafe(lCol);

                // Brass foot tip
                var foot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                foot.name = $"Table_Foot_{i}";
                foot.transform.SetParent(tableRoot.transform);
                foot.transform.localPosition = new Vector3(legPos[i].x, 0.03f, legPos[i].z);
                foot.transform.localScale = new Vector3(legThick * 1.15f, 0.03f, legThick * 1.15f);
                var fRend = foot.GetComponent<Renderer>();
                if (fRend != null && mat != null) fRend.sharedMaterial = mat;
                var fCol = foot.GetComponent<Collider>();
                if (fCol != null) DestroySafe(fCol);
            }
        }

        private static void BuildSolidStorageUnit(Transform parent, Vector3 position, Vector3 size, Material mat, string name, Quaternion rotation = default)
        {
            var unitRoot = new GameObject(name);
            unitRoot.transform.SetParent(parent);
            unitRoot.transform.position = position;
            if (rotation != default) unitRoot.transform.rotation = rotation;

            // Solid Master Collider matching storage bounding box
            var col = unitRoot.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, size.y * 0.5f, 0f);
            col.size = size;
            col.isTrigger = false;

            bool isBookshelf = name.Contains("Book") || name.Contains("Shelf") || name.Contains("Rack");
            bool isPlanter = name.Contains("Planter");
            bool isBench = name.Contains("Bench");
            bool isFountain = name.Contains("Fountain");
            bool isSofa = name.Contains("Sofa");

            if (isSofa)
            {
                // Art Deco Plush Upholstered Sofa
                var basePlinth = GameObject.CreatePrimitive(PrimitiveType.Cube);
                basePlinth.name = "Sofa_Base";
                basePlinth.transform.SetParent(unitRoot.transform);
                basePlinth.transform.localPosition = new Vector3(0f, 0.10f, 0f);
                basePlinth.transform.localScale = new Vector3(size.x, 0.20f, size.z);
                if (basePlinth.GetComponent<Renderer>() != null && mat != null) basePlinth.GetComponent<Renderer>().sharedMaterial = mat;
                var bpCol = basePlinth.GetComponent<Collider>();
                if (bpCol != null) DestroySafe(bpCol);

                var seat = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seat.name = "Sofa_SeatCushion";
                seat.transform.SetParent(unitRoot.transform);
                seat.transform.localPosition = new Vector3(0f, 0.32f, 0.04f);
                seat.transform.localScale = new Vector3(size.x * 0.88f, 0.24f, size.z * 0.82f);
                if (seat.GetComponent<Renderer>() != null && mat != null) seat.GetComponent<Renderer>().sharedMaterial = mat;
                var sCol = seat.GetComponent<Collider>();
                if (sCol != null) DestroySafe(sCol);

                var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
                back.name = "Sofa_Backrest";
                back.transform.SetParent(unitRoot.transform);
                back.transform.localPosition = new Vector3(0f, size.y * 0.62f, -size.z * 0.38f);
                back.transform.localScale = new Vector3(size.x, size.y * 0.60f, size.z * 0.24f);
                if (back.GetComponent<Renderer>() != null && mat != null) back.GetComponent<Renderer>().sharedMaterial = mat;
                var bCol = back.GetComponent<Collider>();
                if (bCol != null) DestroySafe(bCol);

                float armWidth = size.x * 0.12f;
                var armL = GameObject.CreatePrimitive(PrimitiveType.Cube);
                armL.name = "Sofa_Arm_L";
                armL.transform.SetParent(unitRoot.transform);
                armL.transform.localPosition = new Vector3(-size.x * 0.5f + armWidth * 0.5f, size.y * 0.42f, 0f);
                armL.transform.localScale = new Vector3(armWidth, size.y * 0.50f, size.z);
                if (armL.GetComponent<Renderer>() != null && mat != null) armL.GetComponent<Renderer>().sharedMaterial = mat;
                var alCol = armL.GetComponent<Collider>();
                if (alCol != null) DestroySafe(alCol);

                var armR = GameObject.CreatePrimitive(PrimitiveType.Cube);
                armR.name = "Sofa_Arm_R";
                armR.transform.SetParent(unitRoot.transform);
                armR.transform.localPosition = new Vector3(size.x * 0.5f - armWidth * 0.5f, size.y * 0.42f, 0f);
                armR.transform.localScale = new Vector3(armWidth, size.y * 0.50f, size.z);
                if (armR.GetComponent<Renderer>() != null && mat != null) armR.GetComponent<Renderer>().sharedMaterial = mat;
                var arCol = armR.GetComponent<Collider>();
                if (arCol != null) DestroySafe(arCol);
                return;
            }

            if (isPlanter)
            {
                var stone = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stone.name = "Planter_Urn";
                stone.transform.SetParent(unitRoot.transform);
                stone.transform.localPosition = new Vector3(0f, size.y * 0.4f, 0f);
                stone.transform.localScale = new Vector3(size.x, size.y * 0.8f, size.z);
                if (stone.GetComponent<Renderer>() != null && mat != null) stone.GetComponent<Renderer>().sharedMaterial = mat;
                var stCol = stone.GetComponent<Collider>();
                if (stCol != null) DestroySafe(stCol);

                var foliage = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                foliage.name = "Planter_Foliage";
                foliage.transform.SetParent(unitRoot.transform);
                foliage.transform.localPosition = new Vector3(0f, size.y * 0.95f, 0f);
                foliage.transform.localScale = new Vector3(size.x * 1.05f, size.y * 0.55f, size.z * 1.05f);
                var fRend = foliage.GetComponent<Renderer>();
                if (fRend != null && mat != null) fRend.sharedMaterial = mat;
                var folCol = foliage.GetComponent<Collider>();
                if (folCol != null) DestroySafe(folCol);
                return;
            }

            if (isBench)
            {
                float benchH = size.y;
                var seat = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seat.name = "Bench_Seat";
                seat.transform.SetParent(unitRoot.transform);
                seat.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                seat.transform.localScale = new Vector3(size.x, 0.10f, size.z);
                if (seat.GetComponent<Renderer>() != null && mat != null) seat.GetComponent<Renderer>().sharedMaterial = mat;
                var sc = seat.GetComponent<Collider>();
                if (sc != null) DestroySafe(sc);

                var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
                back.name = "Bench_Backrest";
                back.transform.SetParent(unitRoot.transform);
                back.transform.localPosition = new Vector3(0f, 0.45f + (benchH - 0.45f) * 0.5f, -size.z * 0.45f);
                back.transform.localScale = new Vector3(size.x, benchH - 0.45f, 0.10f);
                if (back.GetComponent<Renderer>() != null && mat != null) back.GetComponent<Renderer>().sharedMaterial = mat;
                var bc = back.GetComponent<Collider>();
                if (bc != null) DestroySafe(bc);

                float lx = size.x * 0.45f;
                float lz = size.z * 0.40f;
                Vector3[] bLegs = { new Vector3(-lx, 0.22f, -lz), new Vector3(lx, 0.22f, -lz), new Vector3(-lx, 0.22f, lz), new Vector3(lx, 0.22f, lz) };
                for (int i = 0; i < 4; i++)
                {
                    var leg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    leg.name = $"Bench_Leg_{i}";
                    leg.transform.SetParent(unitRoot.transform);
                    leg.transform.localPosition = bLegs[i];
                    leg.transform.localScale = new Vector3(0.08f, 0.22f, 0.08f);
                    if (leg.GetComponent<Renderer>() != null && mat != null) leg.GetComponent<Renderer>().sharedMaterial = mat;
                    var lc = leg.GetComponent<Collider>();
                    if (lc != null) DestroySafe(lc);
                }
                return;
            }

            if (isFountain)
            {
                var basin = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                basin.name = "Fountain_Basin";
                basin.transform.SetParent(unitRoot.transform);
                basin.transform.localPosition = new Vector3(0f, 0.4f, 0f);
                basin.transform.localScale = new Vector3(size.x, 0.4f, size.z);
                if (basin.GetComponent<Renderer>() != null && mat != null) basin.GetComponent<Renderer>().sharedMaterial = mat;
                var bCol = basin.GetComponent<Collider>();
                if (bCol != null) DestroySafe(bCol);

                var spire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                spire.name = "Fountain_Spire";
                spire.transform.SetParent(unitRoot.transform);
                spire.transform.localPosition = new Vector3(0f, size.y * 0.65f, 0f);
                spire.transform.localScale = new Vector3(0.35f, size.y * 0.35f, 0.35f);
                if (spire.GetComponent<Renderer>() != null && mat != null) spire.GetComponent<Renderer>().sharedMaterial = mat;
                var spCol = spire.GetComponent<Collider>();
                if (spCol != null) DestroySafe(spCol);
                return;
            }

            // Default: Architectural Armoire / Credenza / Wardrobe / Bookshelf
            float plinthH = 0.10f;
            var plinth = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plinth.name = "Unit_Plinth";
            plinth.transform.SetParent(unitRoot.transform);
            plinth.transform.localPosition = new Vector3(0f, plinthH * 0.5f, 0f);
            plinth.transform.localScale = new Vector3(size.x * 0.96f, plinthH, size.z * 0.96f);
            if (plinth.GetComponent<Renderer>() != null && mat != null) plinth.GetComponent<Renderer>().sharedMaterial = mat;
            var pCol = plinth.GetComponent<Collider>();
            if (pCol != null) DestroySafe(pCol);

            float crownH = 0.08f;
            var crown = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crown.name = "Unit_Cornice";
            crown.transform.SetParent(unitRoot.transform);
            crown.transform.localPosition = new Vector3(0f, size.y - crownH * 0.5f, 0f);
            crown.transform.localScale = new Vector3(size.x, crownH, size.z);
            if (crown.GetComponent<Renderer>() != null && mat != null) crown.GetComponent<Renderer>().sharedMaterial = mat;
            var cCol = crown.GetComponent<Collider>();
            if (cCol != null) DestroySafe(cCol);

            float carcassH = size.y - plinthH - crownH;
            var carcass = GameObject.CreatePrimitive(PrimitiveType.Cube);
            carcass.name = "Unit_Carcass";
            carcass.transform.SetParent(unitRoot.transform);
            carcass.transform.localPosition = new Vector3(0f, plinthH + carcassH * 0.5f, 0f);
            carcass.transform.localScale = new Vector3(size.x * 0.94f, carcassH, size.z * 0.94f);
            if (carcass.GetComponent<Renderer>() != null && mat != null) carcass.GetComponent<Renderer>().sharedMaterial = mat;
            var carCol = carcass.GetComponent<Collider>();
            if (carCol != null) DestroySafe(carCol);

            if (isBookshelf)
            {
                int shelfCount = Mathf.Max(2, Mathf.RoundToInt(size.y / 0.7f));
                float shelfSpacing = carcassH / (shelfCount + 1);
                for (int s = 1; s <= shelfCount; s++)
                {
                    var shelf = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    shelf.name = $"Shelf_Divider_{s}";
                    shelf.transform.SetParent(unitRoot.transform);
                    shelf.transform.localPosition = new Vector3(0f, plinthH + s * shelfSpacing, size.z * 0.05f);
                    shelf.transform.localScale = new Vector3(size.x * 0.92f, 0.04f, size.z * 0.92f);
                    if (shelf.GetComponent<Renderer>() != null && mat != null) shelf.GetComponent<Renderer>().sharedMaterial = mat;
                    var shCol = shelf.GetComponent<Collider>();
                    if (shCol != null) DestroySafe(shCol);
                }
            }
            else
            {
                float frontZ = (size.z * 0.94f) * 0.5f + 0.01f;
                float doorW = (size.x * 0.94f) * 0.46f;
                float doorH = carcassH * 0.88f;

                var doorL = GameObject.CreatePrimitive(PrimitiveType.Cube);
                doorL.name = "Door_Panel_L";
                doorL.transform.SetParent(unitRoot.transform);
                doorL.transform.localPosition = new Vector3(-doorW * 0.52f, plinthH + carcassH * 0.5f, frontZ);
                doorL.transform.localScale = new Vector3(doorW, doorH, 0.02f);
                if (doorL.GetComponent<Renderer>() != null && mat != null) doorL.GetComponent<Renderer>().sharedMaterial = mat;
                var dlCol = doorL.GetComponent<Collider>();
                if (dlCol != null) DestroySafe(dlCol);

                var doorR = GameObject.CreatePrimitive(PrimitiveType.Cube);
                doorR.name = "Door_Panel_R";
                doorR.transform.SetParent(unitRoot.transform);
                doorR.transform.localPosition = new Vector3(doorW * 0.52f, plinthH + carcassH * 0.5f, frontZ);
                doorR.transform.localScale = new Vector3(doorW, doorH, 0.02f);
                if (doorR.GetComponent<Renderer>() != null && mat != null) doorR.GetComponent<Renderer>().sharedMaterial = mat;
                var drCol = doorR.GetComponent<Collider>();
                if (drCol != null) DestroySafe(drCol);

                var handleL = GameObject.CreatePrimitive(PrimitiveType.Cube);
                handleL.name = "Pull_Handle_L";
                handleL.transform.SetParent(unitRoot.transform);
                handleL.transform.localPosition = new Vector3(-0.06f, plinthH + carcassH * 0.5f, frontZ + 0.025f);
                handleL.transform.localScale = new Vector3(0.03f, 0.12f, 0.03f);
                if (handleL.GetComponent<Renderer>() != null && mat != null) handleL.GetComponent<Renderer>().sharedMaterial = mat;
                var hlCol = handleL.GetComponent<Collider>();
                if (hlCol != null) DestroySafe(hlCol);

                var handleR = GameObject.CreatePrimitive(PrimitiveType.Cube);
                handleR.name = "Pull_Handle_R";
                handleR.transform.SetParent(unitRoot.transform);
                handleR.transform.localPosition = new Vector3(0.06f, plinthH + carcassH * 0.5f, frontZ + 0.025f);
                handleR.transform.localScale = new Vector3(0.03f, 0.12f, 0.03f);
                if (handleR.GetComponent<Renderer>() != null && mat != null) handleR.GetComponent<Renderer>().sharedMaterial = mat;
                var hrCol = handleR.GetComponent<Collider>();
                if (hrCol != null) DestroySafe(hrCol);

                // Make bedside nightstands, dressers, and vanities physically searchable with sliding drawers
                if (name.Contains("Nightstand") || name.Contains("Dresser") || name.Contains("Vanity"))
                {
                    var drawerGroup = new GameObject("Sliding_Drawer_Panel");
                    drawerGroup.transform.SetParent(unitRoot.transform, false);
                    drawerGroup.transform.localPosition = Vector3.zero;
                    doorL.transform.SetParent(drawerGroup.transform, true);
                    doorR.transform.SetParent(drawerGroup.transform, true);
                    handleL.transform.SetParent(drawerGroup.transform, true);
                    handleR.transform.SetParent(drawerGroup.transform, true);

                    var drawerComp = unitRoot.AddComponent<InteractableDrawer>();
                    string label = name.Contains("Nightstand") ? "Bedside Nightstand" : (name.Contains("Vanity") ? "Vanity Drawer" : "Dresser Drawer");
                    drawerComp.Configure(label, drawerGroup.transform, new Vector3(0f, 0f, 0.26f),
                        "Nothing hidden inside — only folded linen and a faint scent of cedar.");
                }
            }
        }

        private static void BuildBarStool(Transform parent, Vector3 localPos, Material woodMat, Material brassMat, Material cushionMat, string name)
        {
            var stool = new GameObject(name);
            stool.transform.SetParent(parent, false);
            stool.transform.localPosition = localPos;

            var col = stool.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.45f, 0f);
            col.size = new Vector3(0.5f, 0.9f, 0.5f);
            col.isTrigger = false;

            var stoolPrefab = Resources.Load<GameObject>("Models/Prop_BarStool_ArtDeco_AAA");
            if (stoolPrefab != null)
            {
                var sInst = Object.Instantiate(stoolPrefab, stool.transform, false);
                sInst.name = "Stool_BlenderAAA";
                sInst.transform.localPosition = Vector3.zero;
                sInst.transform.localRotation = Quaternion.identity;
                foreach (var mr in sInst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr.name == "Stool_Wood" && woodMat != null) mr.sharedMaterial = woodMat;
                    else if (mr.name == "Stool_Brass" && brassMat != null) mr.sharedMaterial = brassMat;
                    else if (mr.name == "Stool_Leather" && cushionMat != null) mr.sharedMaterial = cushionMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
                foreach (var c in sInst.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                var stoolSeat = stool.AddComponent<InteractableSeat>();
                stoolSeat.Configure("Art Deco Barstool", new Vector3(0f, 0.72f, 0f), new Vector3(0f, 0f, 0.78f), 0.76f, 180f, 0f);
                return;
            }

            float legH = 0.70f;
            Vector3[] stoolLegs = {
                new Vector3(-0.16f, legH * 0.5f, -0.16f),
                new Vector3(0.16f, legH * 0.5f, -0.16f),
                new Vector3(-0.16f, legH * 0.5f, 0.16f),
                new Vector3(0.16f, legH * 0.5f, 0.16f)
            };
            for (int i = 0; i < 4; i++)
            {
                var leg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                leg.name = $"Stool_Leg_{i}";
                leg.transform.SetParent(stool.transform, false);
                leg.transform.localPosition = stoolLegs[i];
                leg.transform.localScale = new Vector3(0.04f, legH * 0.5f, 0.04f);
                if (leg.GetComponent<Renderer>() != null && woodMat != null) leg.GetComponent<Renderer>().sharedMaterial = woodMat;
                var lc = leg.GetComponent<Collider>();
                if (lc != null) DestroySafe(lc);
            }

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Stool_Footring";
            ring.transform.SetParent(stool.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.28f, 0f);
            ring.transform.localScale = new Vector3(0.38f, 0.03f, 0.38f);
            if (ring.GetComponent<Renderer>() != null && brassMat != null) ring.GetComponent<Renderer>().sharedMaterial = brassMat;
            var rc = ring.GetComponent<Collider>();
            if (rc != null) DestroySafe(rc);

            var seat = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            seat.name = "Stool_Seat";
            seat.transform.SetParent(stool.transform, false);
            seat.transform.localPosition = new Vector3(0f, 0.75f, 0f);
            seat.transform.localScale = new Vector3(0.44f, 0.08f, 0.44f);
            if (seat.GetComponent<Renderer>() != null && cushionMat != null) seat.GetComponent<Renderer>().sharedMaterial = cushionMat;
            var sc = seat.GetComponent<Collider>();
            if (sc != null) DestroySafe(sc);

            var fallbackStoolSeat = stool.AddComponent<InteractableSeat>();
            fallbackStoolSeat.Configure("Art Deco Barstool", new Vector3(0f, 0.72f, 0f), new Vector3(0f, 0f, 0.78f), 0.76f, 180f, 0f);
        }

        private static void BuildSunLounger(Transform parent, Vector3 localPos, Quaternion localRot, Material frameMat, Material cushionMat, string name)
        {
            var lounger = new GameObject(name);
            lounger.transform.SetParent(parent, false);
            lounger.transform.localPosition = localPos;
            lounger.transform.localRotation = localRot;

            var col = lounger.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.35f, 0f);
            col.size = new Vector3(0.85f, 0.70f, 2.0f);
            col.isTrigger = false;

            var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frame.name = "Lounger_Frame";
            frame.transform.SetParent(lounger.transform, false);
            frame.transform.localPosition = new Vector3(0f, 0.20f, 0f);
            frame.transform.localScale = new Vector3(0.80f, 0.12f, 1.95f);
            if (frame.GetComponent<Renderer>() != null && frameMat != null) frame.GetComponent<Renderer>().sharedMaterial = frameMat;
            var fc = frame.GetComponent<Collider>();
            if (fc != null) DestroySafe(fc);

            var cushion = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cushion.name = "Lounger_Cushion";
            cushion.transform.SetParent(lounger.transform, false);
            cushion.transform.localPosition = new Vector3(0f, 0.30f, -0.20f);
            cushion.transform.localScale = new Vector3(0.76f, 0.10f, 1.45f);
            if (cushion.GetComponent<Renderer>() != null && cushionMat != null) cushion.GetComponent<Renderer>().sharedMaterial = cushionMat;
            var cc = cushion.GetComponent<Collider>();
            if (cc != null) DestroySafe(cc);

            var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
            back.name = "Lounger_Backrest";
            back.transform.SetParent(lounger.transform, false);
            back.transform.localPosition = new Vector3(0f, 0.50f, 0.68f);
            back.transform.localRotation = Quaternion.Euler(30f, 0f, 0f);
            back.transform.localScale = new Vector3(0.76f, 0.10f, 0.65f);
            if (back.GetComponent<Renderer>() != null && cushionMat != null) back.GetComponent<Renderer>().sharedMaterial = cushionMat;
            var bc = back.GetComponent<Collider>();
            if (bc != null) DestroySafe(bc);

            Vector3[] lLegs = {
                new Vector3(-0.36f, 0.10f, -0.90f),
                new Vector3(0.36f, 0.10f, -0.90f),
                new Vector3(-0.36f, 0.10f, 0.90f),
                new Vector3(0.36f, 0.10f, 0.90f)
            };
            for (int i = 0; i < 4; i++)
            {
                var leg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                leg.name = $"Lounger_Leg_{i}";
                leg.transform.SetParent(lounger.transform, false);
                leg.transform.localPosition = lLegs[i];
                leg.transform.localScale = new Vector3(0.06f, 0.10f, 0.06f);
                if (leg.GetComponent<Renderer>() != null && frameMat != null) leg.GetComponent<Renderer>().sharedMaterial = frameMat;
                var lc = leg.GetComponent<Collider>();
                if (lc != null) DestroySafe(lc);
            }
        }

        private static void BuildReceptionWorldClockWall(Transform parent, Vector3 wallPos, Material woodMat, Material brassMat, Material faceMat)
        {
            var wallRoot = new GameObject("Reception_WorldClockWall");
            wallRoot.transform.SetParent(parent, false);
            wallRoot.transform.position = wallPos;

            // Wide Mahogany Wall Frieze Plaque
            var frieze = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frieze.name = "ClockWall_MahoganyFrieze";
            frieze.transform.SetParent(wallRoot.transform, false);
            frieze.transform.localPosition = Vector3.zero;
            frieze.transform.localScale = new Vector3(6.8f, 1.15f, 0.08f);
            if (frieze.GetComponent<Renderer>() != null && woodMat != null) frieze.GetComponent<Renderer>().sharedMaterial = woodMat;
            var fc = frieze.GetComponent<Collider>();
            if (fc != null) DestroySafe(fc);

            // 5 Ornate World Time-Zone Hotel Clocks (London, Paris, New York, Cairo, Tokyo) using custom Roman dial!
            var dialTex = Resources.Load<Texture2D>("UI/Sprites/UI_PocketWatch_Dial");
            Shader clockSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material dialMat = faceMat;
            if (dialTex != null)
            {
                dialMat = new Material(clockSh) { name = "M_WorldClockDial" };
                if (dialMat.HasProperty("_BaseMap")) dialMat.SetTexture("_BaseMap", dialTex);
                if (dialMat.HasProperty("_MainTex")) dialMat.SetTexture("_MainTex", dialTex);
                if (dialMat.HasProperty("_BaseColor")) dialMat.SetColor("_BaseColor", new Color(0.95f, 0.90f, 0.78f));
                if (dialMat.HasProperty("_Smoothness")) dialMat.SetFloat("_Smoothness", 0.55f);
                if (dialMat.HasProperty("_EmissionMap")) { dialMat.EnableKeyword("_EMISSION"); dialMat.SetTexture("_EmissionMap", dialTex); dialMat.SetColor("_EmissionColor", new Color(0.35f, 0.28f, 0.16f)); }
            }

            float[] xOffsets = { -2.6f, -1.3f, 0f, 1.3f, 2.6f };
            float[] hourAngles = { 120f, 90f, 210f, 60f, 315f };
            for (int i = 0; i < xOffsets.Length; i++)
            {
                var bezel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                bezel.name = $"WorldClock_Bezel_{i}";
                bezel.transform.SetParent(wallRoot.transform, false);
                bezel.transform.localPosition = new Vector3(xOffsets[i], 0.05f, -0.06f);
                bezel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                bezel.transform.localScale = new Vector3(0.74f, 0.04f, 0.74f);
                if (bezel.GetComponent<Renderer>() != null && brassMat != null) bezel.GetComponent<Renderer>().sharedMaterial = brassMat;
                var bc = bezel.GetComponent<Collider>();
                if (bc != null) DestroySafe(bc);

                var dial = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                dial.name = $"WorldClock_Dial_{i}";
                dial.transform.SetParent(wallRoot.transform, false);
                dial.transform.localPosition = new Vector3(xOffsets[i], 0.05f, -0.088f);
                dial.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                dial.transform.localScale = new Vector3(0.62f, 0.015f, 0.62f);
                if (dial.GetComponent<Renderer>() != null && dialMat != null) dial.GetComponent<Renderer>().sharedMaterial = dialMat;
                var dc = dial.GetComponent<Collider>();
                if (dc != null) DestroySafe(dc);

                // Brass hour & minute hands
                var hr = GameObject.CreatePrimitive(PrimitiveType.Cube);
                hr.name = $"WorldClock_HourHand_{i}";
                hr.transform.SetParent(wallRoot.transform, false);
                hr.transform.localPosition = new Vector3(xOffsets[i], 0.05f, -0.105f);
                hr.transform.localRotation = Quaternion.Euler(0f, 0f, hourAngles[i]);
                hr.transform.localScale = new Vector3(0.028f, 0.22f, 0.01f);
                if (hr.GetComponent<Renderer>() != null && brassMat != null) hr.GetComponent<Renderer>().sharedMaterial = brassMat;
                if (hr.GetComponent<Collider>() != null) DestroySafe(hr.GetComponent<Collider>());
            }
        }

        private static void BuildAstronomicalTelescope(Transform parent, Vector3 localPos, Material brassMat, Material woodMat, string name)
        {
            var scope = new GameObject(name);
            scope.transform.SetParent(parent, false);
            scope.transform.localPosition = localPos;

            var col = scope.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.1f, 0f);
            col.size = new Vector3(1.4f, 2.2f, 1.4f);
            col.isTrigger = false;

            Vector3 hubPos = new Vector3(0f, 1.32f, 0f);
            Vector3[] tripodFeet = {
                new Vector3(-0.55f, 0f, -0.32f),
                new Vector3(0.55f, 0f, -0.32f),
                new Vector3(0f, 0f, 0.64f)
            };
            for (int i = 0; i < 3; i++)
            {
                Vector3 foot = tripodFeet[i];
                Vector3 dir = (hubPos - foot);
                float len = dir.magnitude;

                var leg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                leg.name = $"Tripod_Leg_{i}";
                leg.transform.SetParent(scope.transform, false);
                leg.transform.localPosition = (foot + hubPos) * 0.5f;
                leg.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir.normalized);
                leg.transform.localScale = new Vector3(0.065f, len * 0.5f, 0.065f);
                if (leg.GetComponent<Renderer>() != null && woodMat != null) leg.GetComponent<Renderer>().sharedMaterial = woodMat;
                var lc = leg.GetComponent<Collider>();
                if (lc != null) DestroySafe(lc);
            }

            // Brass Spreader Ring connecting legs midway
            var spreader = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            spreader.name = "Tripod_Spreader";
            spreader.transform.SetParent(scope.transform, false);
            spreader.transform.localPosition = new Vector3(0f, 0.58f, 0f);
            spreader.transform.localScale = new Vector3(0.45f, 0.025f, 0.45f);
            if (spreader.GetComponent<Renderer>() != null && brassMat != null) spreader.GetComponent<Renderer>().sharedMaterial = brassMat;
            var sc = spreader.GetComponent<Collider>();
            if (sc != null) DestroySafe(sc);

            var mount = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            mount.name = "Telescope_Mount";
            mount.transform.SetParent(scope.transform, false);
            mount.transform.localPosition = hubPos;
            mount.transform.localScale = new Vector3(0.24f, 0.16f, 0.24f);
            if (mount.GetComponent<Renderer>() != null && brassMat != null) mount.GetComponent<Renderer>().sharedMaterial = brassMat;
            var mc = mount.GetComponent<Collider>();
            if (mc != null) DestroySafe(mc);

            var barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            barrel.name = "Telescope_Barrel";
            barrel.transform.SetParent(scope.transform, false);
            barrel.transform.localPosition = new Vector3(0f, 1.62f, 0.15f);
            barrel.transform.localRotation = Quaternion.Euler(42f, 0f, 0f);
            barrel.transform.localScale = new Vector3(0.18f, 0.95f, 0.18f);
            if (barrel.GetComponent<Renderer>() != null && brassMat != null) barrel.GetComponent<Renderer>().sharedMaterial = brassMat;
            var bc = barrel.GetComponent<Collider>();
            if (bc != null) DestroySafe(bc);

            var lens = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            lens.name = "Telescope_ObjectiveHood";
            lens.transform.SetParent(barrel.transform, false);
            lens.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            lens.transform.localScale = new Vector3(1.25f, 0.22f, 1.25f);
            if (lens.GetComponent<Renderer>() != null && brassMat != null) lens.GetComponent<Renderer>().sharedMaterial = brassMat;
            var lenc = lens.GetComponent<Collider>();
            if (lenc != null) DestroySafe(lenc);
        }

        private static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }
    }

    /// <summary>
    /// Subtle organic warm firelight flicker for hearth fireplaces.
    /// </summary>
    public class FireplaceFlicker : MonoBehaviour
    {
        private Light _light;
        private float _baseIntensity;
        private float _seed;

        public void Init(Light target)
        {
            _light = target;
            _baseIntensity = target != null ? target.intensity : 6.0f;
            _seed = Random.Range(0f, 100f);
        }

        private void Start()
        {
            // Attach subtle 3D spatial crackling hearth audio loop so warmth scales with proximity
            var am = TomorrowsCrime.Audio.AudioManager.Instance;
            if (am != null && am.FireplaceCrackleClip != null)
            {
                TomorrowsCrime.Audio.AudioManager.AttachSpatialAmbientLoop(gameObject, am.FireplaceCrackleClip, 0.32f, 1.4f, 9.0f);
            }
        }

        private void Update()
        {
            if (_light == null) return;
            float n = Mathf.PerlinNoise(_seed, Time.time * 4.5f);
            float n2 = Mathf.PerlinNoise(_seed + 17f, Time.time * 11.0f);
            _light.intensity = _baseIntensity * (0.82f + n * 0.28f + (n2 - 0.5f) * 0.14f);
        }
    }

    /// <summary>
    /// Rhythmic pendulum swing synchronized to a 1-second antique grandfather clock beat.
    /// </summary>
    public class ClockPendulumSwing : MonoBehaviour
    {
        private void Update()
        {
            float angle = Mathf.Sin(Time.time * Mathf.PI) * 9.5f;
            transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    /// <summary>
    /// Throttled per-floor and distance culler for Meridian House lights, particles,
    /// hearth flickers, and clock pendulums. Eliminates rendering 100+ real-time point lights
    /// across unseen floors simultaneously, dramatically boosting GPU frame rate.
    /// </summary>
    public class HotelPerformanceOptimizer : MonoBehaviour
    {
        private struct CulledLight
        {
            public Light Light;
            public Vector3 Position;
            public int Floor;
            public bool IsVerticalHub;
        }

        private struct CulledParticle
        {
            public ParticleSystem System;
            public Vector3 Position;
        }

        private struct CulledBehaviour
        {
            public MonoBehaviour Component;
            public Vector3 Position;
            public int Floor;
        }

        private readonly List<CulledLight> _lights = new List<CulledLight>();
        private readonly List<CulledParticle> _particles = new List<CulledParticle>();
        private readonly List<CulledBehaviour> _behaviours = new List<CulledBehaviour>();

        private Transform _viewerTransform;
        private float _cullTimer;
        private bool _wasWorldSuppressed;
        private const float CullInterval = 0.20f;
        private const float LightSqrRange = 22f * 22f;
        private const float HubLightSqrRange = 15f * 15f;
        private const float ParticleSqrRange = 18f * 18f;
        private const float BehaviourSqrRange = 18f * 18f;

        private void Start()
        {
            if (!Application.isPlaying) return;
            CacheTargets();
            RunCullPass();
        }

        private static int ComputeFloor(float worldY)
        {
            return Mathf.Clamp(Mathf.FloorToInt((worldY + 0.6f) / 5.0f), 0, 3);
        }

        private void CacheTargets()
        {
            _lights.Clear();
            _particles.Clear();
            _behaviours.Clear();

            var allLights = GetComponentsInChildren<Light>(true);
            foreach (var lt in allLights)
            {
                if (lt == null || lt.type == LightType.Directional) continue;
                string nm = lt.gameObject.name;
                bool isHub = nm.Contains("StairLight") || nm.Contains("Cabin_CrystalLight") || nm.Contains("Elevator");
                _lights.Add(new CulledLight
                {
                    Light = lt,
                    Position = lt.transform.position,
                    Floor = ComputeFloor(lt.transform.position.y),
                    IsVerticalHub = isHub
                });
            }

            var allParticles = GetComponentsInChildren<ParticleSystem>(true);
            foreach (var ps in allParticles)
            {
                if (ps == null) continue;
                _particles.Add(new CulledParticle
                {
                    System = ps,
                    Position = ps.transform.position
                });
            }

            foreach (var flick in GetComponentsInChildren<FireplaceFlicker>(true))
            {
                if (flick == null) continue;
                _behaviours.Add(new CulledBehaviour
                {
                    Component = flick,
                    Position = flick.transform.position,
                    Floor = ComputeFloor(flick.transform.position.y)
                });
            }

            foreach (var pend in GetComponentsInChildren<ClockPendulumSwing>(true))
            {
                if (pend == null) continue;
                _behaviours.Add(new CulledBehaviour
                {
                    Component = pend,
                    Position = pend.transform.position,
                    Floor = ComputeFloor(pend.transform.position.y)
                });
            }
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            bool suppressed = TomorrowsCrime.UI.Core.UIManager.IsWorldRenderingSuppressed;
            if (suppressed != _wasWorldSuppressed)
            {
                _wasWorldSuppressed = suppressed;
                _cullTimer = CullInterval;
                RunCullPass();
                return;
            }
            _cullTimer -= Time.unscaledDeltaTime;
            if (_cullTimer > 0f) return;
            _cullTimer = CullInterval;
            RunCullPass();
        }

        private void RunCullPass()
        {
            if (TomorrowsCrime.UI.Core.UIManager.IsWorldRenderingSuppressed)
            {
                _wasWorldSuppressed = true;
                for (int i = 0; i < _lights.Count; i++)
                {
                    if (_lights[i].Light != null && _lights[i].Light.enabled) _lights[i].Light.enabled = false;
                }
                for (int i = 0; i < _particles.Count; i++)
                {
                    if (_particles[i].System != null && _particles[i].System.isPlaying) _particles[i].System.Pause();
                }
                for (int i = 0; i < _behaviours.Count; i++)
                {
                    if (_behaviours[i].Component != null && _behaviours[i].Component.enabled) _behaviours[i].Component.enabled = false;
                }
                return;
            }

            if (_viewerTransform == null)
            {
                var mainCam = Camera.main;
                if (mainCam != null) _viewerTransform = mainCam.transform;
                else
                {
                    var player = GameObject.FindGameObjectWithTag("Player");
                    if (player != null) _viewerTransform = player.transform;
                }
            }
            if (_viewerTransform == null) return;

            Vector3 pPos = _viewerTransform.position;
            int playerFloor = ComputeFloor(pPos.y);

            for (int i = 0; i < _lights.Count; i++)
            {
                var entry = _lights[i];
                if (entry.Light == null) continue;
                float sqrDist = (entry.Position - pPos).sqrMagnitude;
                bool shouldEnable;
                if (entry.IsVerticalHub)
                {
                    // Dynamic lights like the moving elevator cabin recalculate floor live
                    int liveFloor = entry.Light.gameObject.name.Contains("Cabin_CrystalLight")
                        ? ComputeFloor(entry.Light.transform.position.y)
                        : entry.Floor;
                    sqrDist = (entry.Light.transform.position - pPos).sqrMagnitude;
                    shouldEnable = (liveFloor == playerFloor && sqrDist <= LightSqrRange)
                                || (Mathf.Abs(liveFloor - playerFloor) == 1 && sqrDist <= HubLightSqrRange);
                }
                else
                {
                    shouldEnable = entry.Floor == playerFloor && sqrDist <= LightSqrRange;
                }

                if (entry.Light.enabled != shouldEnable)
                {
                    entry.Light.enabled = shouldEnable;
                }
            }

            for (int i = 0; i < _particles.Count; i++)
            {
                var entry = _particles[i];
                if (entry.System == null) continue;
                float dy = Mathf.Abs(entry.Position.y - pPos.y);
                float sqrDist = (entry.Position - pPos).sqrMagnitude;
                bool active = dy <= 4.2f && sqrDist <= ParticleSqrRange;
                if (active)
                {
                    if (!entry.System.isPlaying) entry.System.Play();
                }
                else
                {
                    if (entry.System.isPlaying) entry.System.Pause();
                }
            }

            for (int i = 0; i < _behaviours.Count; i++)
            {
                var entry = _behaviours[i];
                if (entry.Component == null) continue;
                bool active = entry.Floor == playerFloor && (entry.Position - pPos).sqrMagnitude <= BehaviourSqrRange;
                if (entry.Component.enabled != active)
                {
                    entry.Component.enabled = active;
                }
            }
        }
    }
}
