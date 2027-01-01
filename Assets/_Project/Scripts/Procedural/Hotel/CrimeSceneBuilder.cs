using System.Collections.Generic;
using UnityEngine;
using TomorrowsCrime.Core;
using TomorrowsCrime.Investigation;
using TomorrowsCrime.Procedural.Mystery;
using TomorrowsCrime.Procedural.NPCs;
using TomorrowsCrime.World;

namespace TomorrowsCrime.Procedural.Hotel
{
    /// <summary>
    /// Builds the physical murder crime scene in the target room:
    /// - Victim's physical body lying on the floor with inspectable forensic evidence
    /// - Yellow forensic evidence marker cones and perimeter outline
    /// - Method-specific forensic trace (blood/residue/glass)
    /// - Preliminary coroner clipboard with preexisting scene evidence
    /// - Unlocks the crime scene room door so the player and officers can freely enter/exit
    /// </summary>
    public static class CrimeSceneBuilder
    {
        public static GameObject BuildCrimeScene(
            Transform parent,
            MysteryGroundTruth truth,
            NPCProfile victimProfile,
            Dictionary<string, Material> mats)
        {
            if (truth == null) return null;

            Vector3 bodyPos = truth.CrimeSceneBodyPosition;
            var sceneRoot = new GameObject("Hotel_CrimeScene");
            if (parent != null) sceneRoot.transform.SetParent(parent);
            sceneRoot.transform.position = bodyPos;

            Material brassMat = GetMat(mats, "BrassGold", new Color(0.88f, 0.75f, 0.35f));
            Material crimsonMat = GetMat(mats, "TieBurgundy", new Color(0.55f, 0.08f, 0.10f));
            Material paperMat = GetMat(mats, "ShirtWhite", new Color(0.95f, 0.94f, 0.90f));
            Material walnutMat = GetMat(mats, "WoodWalnut", new Color(0.28f, 0.16f, 0.10f));
            Material amberMat = GetMat(mats, "AmberGlow", new Color(0.85f, 0.55f, 0.15f));

            // 1. Victim's Physical Body lying on the floor
            var bodyHolder = new GameObject($"CrimeScene_VictimBody_{truth.VictimId}");
            bodyHolder.transform.SetParent(sceneRoot.transform, false);
            bodyHolder.transform.localPosition = Vector3.zero;

            var bodyCollider = bodyHolder.AddComponent<BoxCollider>();
            bodyCollider.center = new Vector3(0f, 0.22f, 0f);
            bodyCollider.size = new Vector3(0.85f, 0.45f, 1.85f);
            bodyCollider.isTrigger = false;

            if (victimProfile != null)
            {
                var visualPivot = new GameObject("Victim_SupinePivot");
                visualPivot.transform.SetParent(bodyHolder.transform, false);
                // Feet toward -Z, head toward +Z when rotated -90 on X
                visualPivot.transform.localPosition = new Vector3(0f, 0.20f, -0.80f);
                visualPivot.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                var visual = NPCWorldSpawner.CreateDistinctStylizedCharacter(visualPivot.transform, victimProfile, mats);
                // Strip any child colliders so the master BoxCollider handles raycasts cleanly
                foreach (var c in visual.GetComponentsInChildren<Collider>(true))
                {
                    DestroySafe(c);
                }
            }
            else
            {
                var fallbackBody = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fallbackBody.name = "Victim_Silhouette";
                fallbackBody.transform.SetParent(bodyHolder.transform, false);
                fallbackBody.transform.localPosition = new Vector3(0f, 0.18f, 0f);
                fallbackBody.transform.localScale = new Vector3(0.65f, 0.30f, 1.75f);
                var col = fallbackBody.GetComponent<Collider>();
                if (col != null) DestroySafe(col);
            }

            // Inspectable evidence on the Victim's Body
            var bodyEvidence = ScriptableObject.CreateInstance<EvidenceDefinition>();
            bodyEvidence.Initialize(
                id: "evidence_victim_body",
                name: $"Victim Body: {truth.VictimName}",
                shortDesc: $"The body of {truth.VictimName} discovered in {truth.CrimeSceneRoomId}.",
                detailedText: $"Coroner inspection of {truth.VictimName}: Cause of death consistent with {truth.Method}. {truth.CrimeSummary} Estimated time of death: ~{(int)(truth.MurderTimestamp / 60f):D2}:{(int)(truth.MurderTimestamp % 60f):D2} into the evening.",
                cat: "Forensics"
            );
            var bodyInspectable = bodyHolder.AddComponent<InspectableEvidence>();
            bodyInspectable.Definition = bodyEvidence;

            // 2. Method-Specific Organic Forensic Trace Splatter beside the body (flush quad with procedural splatter texture)
            bool isPoison = truth.Method == MurderMethod.PoisonTincture;
            var traceGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            traceGo.name = "CrimeScene_ForensicTrace";
            traceGo.transform.SetParent(sceneRoot.transform, false);
            traceGo.transform.localPosition = new Vector3(0.68f, 0.012f, 0.35f);
            traceGo.transform.localRotation = Quaternion.Euler(90f, 18f, 0f);
            traceGo.transform.localScale = new Vector3(0.88f, 0.74f, 1f);
            var traceRend = traceGo.GetComponent<Renderer>();
            Material splatterMat = CreateOrganicSplatterMaterial(isPoison);
            if (traceRend != null)
            {
                traceRend.sharedMaterial = splatterMat;
                traceRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // Subtle secondary satellite droplet decals close to the main pool (distinct Y offsets prevent Z-fighting)
            Vector3[] satOffsets = { new Vector3(1.06f, 0.011f, 0.56f), new Vector3(0.42f, 0.013f, 0.68f) };
            float[] satYaws = { 118f, -52f };
            float[] satScales = { 0.28f, 0.20f };
            for (int s = 0; s < satOffsets.Length; s++)
            {
                var sat = GameObject.CreatePrimitive(PrimitiveType.Quad);
                sat.name = $"CrimeScene_ForensicSatellite_{s + 1}";
                sat.transform.SetParent(sceneRoot.transform, false);
                sat.transform.localPosition = satOffsets[s];
                sat.transform.localRotation = Quaternion.Euler(90f, satYaws[s], 0f);
                sat.transform.localScale = new Vector3(satScales[s], satScales[s] * 0.88f, 1f);
                var sr = sat.GetComponent<Renderer>();
                if (sr != null) { sr.sharedMaterial = splatterMat; sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
                var sc = sat.GetComponent<Collider>();
                if (sc != null) DestroySafe(sc);
            }
            var traceCol = traceGo.GetComponent<BoxCollider>();
            if (traceCol == null)
            {
                var qCol = traceGo.GetComponent<Collider>();
                if (qCol != null) DestroySafe(qCol);
                var bc = traceGo.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.9f, 0.9f, 0.12f);
                bc.isTrigger = false;
            }

            var traceEvidence = ScriptableObject.CreateInstance<EvidenceDefinition>();
            traceEvidence.Initialize(
                id: "evidence_forensic_trace",
                name: "Forensic Trace Sample",
                shortDesc: "Physical residue collected beside the victim's body.",
                detailedText: $"Forensic Detail: {truth.CrimeSummary} Weapon Match: {truth.WeaponForensicNote}",
                cat: "Forensics"
            );
            var traceInspectable = traceGo.AddComponent<InspectableEvidence>();
            traceInspectable.Definition = traceEvidence;

            // 3. Coroner's Preliminary Clipboard beside the body (Sculpted Blender FBX)
            GameObject clipboardGo;
            var clipPrefab = Resources.Load<GameObject>("Models/Prop_Clipboard_AAA");
            if (clipPrefab != null)
            {
                clipboardGo = Object.Instantiate(clipPrefab, sceneRoot.transform, false);
                clipboardGo.name = "CrimeScene_CoronerClipboard";
                clipboardGo.transform.localPosition = new Vector3(-0.75f, 0.01f, -0.35f);
                clipboardGo.transform.localRotation = Quaternion.Euler(0f, 25f, 0f);
                clipboardGo.transform.localScale = Vector3.one * 1.18f;
                foreach (var r in clipboardGo.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name == "Clip_Paper" && paperMat != null) r.sharedMaterial = paperMat;
                    else if (r.name == "Clip_Brass" && brassMat != null) r.sharedMaterial = brassMat;
                    else if (walnutMat != null) r.sharedMaterial = walnutMat;
                }
                foreach (var c in clipboardGo.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                var cbc = clipboardGo.AddComponent<BoxCollider>();
                cbc.center = new Vector3(0f, 0.02f, 0f);
                cbc.size = new Vector3(0.30f, 0.06f, 0.40f);
            }
            else
            {
                clipboardGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                clipboardGo.name = "CrimeScene_CoronerClipboard";
                clipboardGo.transform.SetParent(sceneRoot.transform, false);
                clipboardGo.transform.localPosition = new Vector3(-0.75f, 0.04f, -0.35f);
                clipboardGo.transform.localRotation = Quaternion.Euler(0f, 25f, 0f);
                clipboardGo.transform.localScale = new Vector3(0.32f, 0.04f, 0.44f);
                if (clipboardGo.GetComponent<Renderer>() != null && walnutMat != null)
                {
                    clipboardGo.GetComponent<Renderer>().sharedMaterial = walnutMat;
                }

                var sheet = GameObject.CreatePrimitive(PrimitiveType.Cube);
                sheet.name = "Clipboard_Paper";
                sheet.transform.SetParent(clipboardGo.transform, false);
                sheet.transform.localPosition = new Vector3(0f, 0.6f, 0f);
                sheet.transform.localScale = new Vector3(0.85f, 0.3f, 0.85f);
                if (sheet.GetComponent<Renderer>() != null && paperMat != null)
                {
                    sheet.GetComponent<Renderer>().sharedMaterial = paperMat;
                }
                var sheetCol = sheet.GetComponent<Collider>();
                if (sheetCol != null) DestroySafe(sheetCol);
            }

            var clipboardEvidence = ScriptableObject.CreateInstance<EvidenceDefinition>();
            clipboardEvidence.Initialize(
                id: "evidence_coroner_briefing",
                name: "Coroner's Preliminary Report",
                shortDesc: $"Preliminary scene notes for {truth.CaseTitle}.",
                detailedText: $"Preliminary Report ({truth.CaseTitle}): Victim {truth.VictimName} found in {truth.CrimeSceneRoomId}. Method: {truth.Method}. Key/Access required for room: {truth.RequiredAccessKeyId}. Officers on scene are conducting perimeter interviews.",
                cat: "Documents"
            );
            var clipboardInspectable = clipboardGo.AddComponent<InspectableEvidence>();
            clipboardInspectable.Definition = clipboardEvidence;

            // 4. Four Numbered Yellow A-Frame Forensic Evidence Tent Markers around perimeter
            Vector3[] markerOffsets =
            {
                new Vector3(-0.98f, 0.0f, 0.98f),
                new Vector3(0.98f, 0.0f, 0.98f),
                new Vector3(-0.98f, 0.0f, -0.98f),
                new Vector3(0.98f, 0.0f, -0.98f)
            };
            float[] markerYaws = { 135f, -135f, 45f, -45f };

            for (int i = 0; i < markerOffsets.Length; i++)
            {
                var tent = new GameObject($"Evidence_Marker_{i + 1}");
                tent.transform.SetParent(sceneRoot.transform, false);
                tent.transform.localPosition = markerOffsets[i];
                tent.transform.localRotation = Quaternion.Euler(0f, markerYaws[i], 0f);
                Material markerMat = CreateNumberedMarkerMaterial(i + 1);

                for (int side = -1; side <= 1; side += 2)
                {
                    var face = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    face.name = side < 0 ? "Tent_Front" : "Tent_Back";
                    face.transform.SetParent(tent.transform, false);
                    face.transform.localPosition = new Vector3(0f, 0.095f, side * 0.036f);
                    face.transform.localRotation = Quaternion.Euler(side * 22f, side < 0 ? 0f : 180f, 0f);
                    face.transform.localScale = new Vector3(0.16f, 0.21f, 1f);
                    var fr = face.GetComponent<Renderer>();
                    if (fr != null) { fr.sharedMaterial = markerMat; fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
                    var fc = face.GetComponent<Collider>();
                    if (fc != null) DestroySafe(fc);
                }
            }

            // 5. True overhead forensic SPOT light (1 shadow face instead of 6 Point cubemap faces -> crisp pool & zero shadow atlas overflow!)
            var lightGo = new GameObject("CrimeScene_Spotlight");
            lightGo.transform.SetParent(sceneRoot.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 3.25f, 0f);
            lightGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var spot = lightGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.spotAngle = 96f;
            spot.innerSpotAngle = 52f;
            spot.color = new Color(1.0f, 0.93f, 0.80f);
            spot.intensity = 16.0f;
            spot.range = 9.0f;
            spot.shadows = LightShadows.Soft;
            spot.shadowStrength = 0.78f;

            Debug.Log($"[CrimeSceneBuilder] Built crime scene for '{truth.CaseTitle}' in '{truth.CrimeSceneRoomId}' at {bodyPos}.");
            return sceneRoot;
        }

        private static Material CreateOrganicSplatterMaterial(bool isPoison)
        {
            string resPrefix = isPoison ? "Textures/PBR/Tex_Poison_Splatter" : "Textures/PBR/Tex_Blood_Splatter";
            Texture2D tex = Resources.Load<Texture2D>(resPrefix);
            Texture2D nrm = Resources.Load<Texture2D>($"{resPrefix}_Normal");

            if (tex == null)
            {
                const int size = 256;
                tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                tex.wrapMode = TextureWrapMode.Clamp;
                var rng = new System.Random(isPoison ? 7711 : 1928);
                var droplets = new Vector3[18];
                for (int d = 0; d < droplets.Length; d++)
                {
                    float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float dist = 0.14f + (float)rng.NextDouble() * 0.58f;
                    droplets[d] = new Vector3(Mathf.Cos(ang) * dist, Mathf.Sin(ang) * dist, 0.03f + (float)rng.NextDouble() * 0.08f);
                }

                Color baseCol = isPoison ? new Color(0.24f, 0.020f, 0.028f) : new Color(0.26f, 0.014f, 0.018f);
                Color edgeCol = isPoison ? new Color(0.09f, 0.008f, 0.012f) : new Color(0.08f, 0.004f, 0.006f);

                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float u = (x / (float)(size - 1)) * 2f - 1f;
                        float v = (y / (float)(size - 1)) * 2f - 1f;
                        float r = Mathf.Sqrt(u * u + v * v);
                        float n = Mathf.PerlinNoise(u * 2.8f + 5.1f, v * 2.8f + 3.7f);
                        float mainAlpha = Mathf.Clamp01((0.50f + (n - 0.5f) * 0.34f - r) * 16f);

                        float dropAlpha = 0f;
                        for (int d = 0; d < droplets.Length; d++)
                        {
                            float du = u - droplets[d].x;
                            float dv = v - droplets[d].y;
                            float dr = Mathf.Sqrt(du * du + dv * dv);
                            float da = Mathf.Clamp01((droplets[d].z - dr) * 30f);
                            if (da > dropAlpha) dropAlpha = da;
                        }

                        float alpha = Mathf.Max(mainAlpha, dropAlpha);
                        Color c = Color.Lerp(edgeCol, baseCol, Mathf.Clamp01(1f - r * 1.15f));
                        c.a = alpha * (isPoison ? 0.84f : 0.94f);
                        tex.SetPixel(x, y, c);
                    }
                }
                tex.Apply();
            }

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(sh) { name = isPoison ? "M_ForensicPoisonSpill" : "M_ForensicBloodSplatter" };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (nrm != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", nrm);
                mat.EnableKeyword("_NORMALMAP");
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 0.45f);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", isPoison ? 0.86f : 0.84f);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3000;
            _cachedForensicMaterials[isPoison ? "poison" : "blood"] = mat;
            return mat;
        }

        private static Material CreateNumberedMarkerMaterial(int number)
        {
            string key = number.ToString();
            if (_cachedMarkerMaterials.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }
            const int w = 64, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color yellow = new Color(0.95f, 0.76f, 0.14f);
            Color ink = new Color(0.08f, 0.08f, 0.09f);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool border = x < 3 || x >= w - 3 || y < 3 || y >= h - 3;
                    tex.SetPixel(x, y, border ? ink : yellow);
                }
            }
            // Crisp 5x7 pixel bitmap digits for 1, 2, 3, 4
            string[] glyph = number switch
            {
                1 => new[] { "..X..", ".XX..", "..X..", "..X..", "..X..", "..X..", ".XXX." },
                2 => new[] { ".XXX.", "X...X", "....X", "..XX.", ".X...", "X....", "XXXXX" },
                3 => new[] { ".XXX.", "X...X", "....X", "..XX.", "....X", "X...X", ".XXX." },
                _ => new[] { "...X.", "..XX.", ".X.X.", "X..X.", "XXXXX", "...X.", "...X." }
            };
            int cell = 5;
            int ox = (w - 5 * cell) / 2;
            int oy = (h - 7 * cell) / 2;
            for (int r = 0; r < 7; r++)
                for (int c = 0; c < 5; c++)
                    if (glyph[6 - r][c] == 'X')
                        for (int dy = 0; dy < cell; dy++)
                            for (int dx = 0; dx < cell; dx++)
                                tex.SetPixel(ox + c * cell + dx, oy + r * cell + dy, ink);
            tex.Apply();

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(sh) { name = $"M_ForensicMarker_{number}" };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.35f);
            _cachedMarkerMaterials[key] = mat;
            return mat;
        }

        /// <summary>
        /// Unlocks and opens the entrance door(s) leading into the active crime scene room so
        /// the player and police officers can enter and exit freely from round start and after any 20-minute reset.
        /// Matches by RequiredKeyId AND by room connections / CrimeSceneRoomId fallback so rooms like
        /// utility (Scenario 4) or Room 101 (Scenarios 3 & 6) are never accidentally left locked.
        /// </summary>
        private static readonly Dictionary<string, Material> _cachedForensicMaterials = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Material> _cachedMarkerMaterials = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Material> _cachedFallbackMats = new Dictionary<string, Material>();

        public static void UnlockCrimeSceneDoor(Transform worldRoot, MysteryGroundTruth truth, List<RoomDefinition> rooms = null)
        {
            if (worldRoot == null || truth == null) return;

            string expectedKeyId = !string.IsNullOrEmpty(truth.RequiredAccessKeyId)
                ? truth.RequiredAccessKeyId.Replace("obj_", "")
                : string.Empty;
            string roomId = truth.CrimeSceneRoomId ?? string.Empty;

            // Collect all doorway connections attached to the crime scene room
            var roomConnections = new List<DoorwayConnection>();
            if (rooms != null && !string.IsNullOrEmpty(roomId))
            {
                foreach (var room in rooms)
                {
                    if (room == null || room.Connections == null) continue;
                    foreach (var conn in room.Connections)
                    {
                        if (conn == null) continue;
                        if (conn.FromRoomId == roomId || conn.ToRoomId == roomId)
                        {
                            roomConnections.Add(conn);
                        }
                    }
                }
            }

            // Fallback token match when rooms list is omitted or connection IDs differ
            string roomToken = roomId switch
            {
                "room_guest_101" => "room101",
                "room_guest_102" => "room102",
                "room_guest_103" => "room103",
                "room_staff_office" => "office",
                "room_utility" => "utility",
                _ => string.Empty
            };
            string roomKeyFallback = roomId switch
            {
                "room_guest_101" => "key_room_101",
                "room_guest_102" => "key_room_102",
                "room_guest_103" => "key_room_103",
                "room_staff_office" => "key_staff_office",
                "room_utility" => "key_utility_room",
                _ => string.Empty
            };

            var doors = worldRoot.GetComponentsInChildren<InteractableDoor>(true);
            foreach (var door in doors)
            {
                if (door == null) continue;
                bool matched = false;

                // 1. Direct key match
                if (!string.IsNullOrEmpty(expectedKeyId) &&
                    (door.RequiredKeyId == expectedKeyId || door.RequiredKeyId == truth.RequiredAccessKeyId))
                {
                    matched = true;
                }

                // 2. Room fallback key / door ID token match
                if (!matched && !string.IsNullOrEmpty(roomKeyFallback) && door.RequiredKeyId == roomKeyFallback)
                {
                    matched = true;
                }
                if (!matched && !string.IsNullOrEmpty(roomToken) && !string.IsNullOrEmpty(door.DoorId) &&
                    door.DoorId.IndexOf(roomToken, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    matched = true;
                }

                // 3. Exact Room doorway connection match (ID or same-floor world XZ proximity)
                if (!matched && roomConnections.Count > 0)
                {
                    foreach (var conn in roomConnections)
                    {
                        if (door.DoorId == $"door_{conn.ConnectionId}" || door.DoorId == $"door_unlocked_{conn.ConnectionId}")
                        {
                            matched = true;
                            break;
                        }
                        if (Mathf.Abs(door.transform.position.y - conn.WorldPosition.y) < 1.5f)
                        {
                            float dx = door.transform.position.x - conn.WorldPosition.x;
                            float dz = door.transform.position.z - conn.WorldPosition.z;
                            if (dx * dx + dz * dz < 0.75f * 0.75f)
                            {
                                matched = true;
                                break;
                            }
                        }
                    }
                }

                if (matched)
                {
                    door.ForceUnlockAndOpenAsCrimeScene();
                }
            }
        }

        /// <summary>
        /// Populates InvestigationKnowledgeService with preexisting baseline facts
        /// and initial police dispatch evidence at the start of the round.
        /// </summary>
        public static void PrepopulateCrimeSceneFacts(MysteryGroundTruth truth)
        {
            if (truth == null) return;
            var knowledge = InvestigationKnowledgeService.Instance;
            if (knowledge == null) return;

            var dispatchDef = ScriptableObject.CreateInstance<EvidenceDefinition>();
            dispatchDef.Initialize(
                id: "evidence_police_dispatch",
                name: $"Police Dispatch: {truth.VictimName}",
                shortDesc: $"Initial dispatch log for '{truth.CaseTitle}' in {truth.CrimeSceneRoomId}.",
                detailedText: $"CASE BRIEFING: {truth.CaseTitle}\n" +
                $"VICTIM: {truth.VictimName}\n" +
                $"LOCATION: {truth.CrimeSceneRoomId}\n" +
                $"PRELIMINARY METHOD: {truth.Method}\n" +
                $"SCENE NOTES: {truth.CrimeSummary}\n" +
                $"OBJECTIVE: Examine the body, question the officers on scene and hotel suspects, and submit your accusation within 20 minutes.",
                cat: "Documents"
            );
            knowledge.DiscoverEvidence(dispatchDef, 1, 0f);

            var bodyFactsDef = ScriptableObject.CreateInstance<EvidenceDefinition>();
            bodyFactsDef.Initialize(
                id: "evidence_initial_forensics",
                name: "Initial Forensics: Time & Access",
                shortDesc: $"Crime occurred around {(int)(truth.MurderTimestamp / 60f):D2}:{(int)(truth.MurderTimestamp % 60f):D2}; room required '{truth.RequiredAccessKeyId}'.",
                detailedText: $"Preliminary forensics confirm {truth.VictimName} was killed in {truth.CrimeSceneRoomId}. " +
                $"Entry required access key '{truth.RequiredAccessKeyId}'. Three police officers are currently securing the scene.",
                cat: "Forensics"
            );
            knowledge.DiscoverEvidence(bodyFactsDef, 1, 0f);

            knowledge.RecordObservation(
                observationId: "obs_crime_scene_arrival",
                description: $"Arrived at {truth.CrimeSceneRoomId}. Victim {truth.VictimName} found deceased ({truth.Method}). Police perimeter established.",
                loopIndex: 1,
                simTime: 0f,
                sourceOrSubject: "Detective Arrival"
            );
        }

        private static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        private static Material GetMat(Dictionary<string, Material> mats, string key, Color fallback)
        {
            if (mats != null && mats.TryGetValue(key, out var mat) && mat != null)
            {
                return mat;
            }
            if (_cachedFallbackMats.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            m.color = fallback;
            _cachedFallbackMats[key] = m;
            return m;
        }
    }
}
