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
                    Object.DestroyImmediate(c);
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
                if (col != null) Object.DestroyImmediate(col);
            }

            // Inspectable evidence on the Victim's Body
            var bodyEvidence = ScriptableObject.CreateInstance<EvidenceDefinition>();
            bodyEvidence.Initialize(
                "evidence_victim_body",
                $"Victim Body: {truth.VictimName}",
                "Forensics",
                $"The body of {truth.VictimName} discovered in {truth.CrimeSceneRoomId}.",
                $"Coroner inspection of {truth.VictimName}: Cause of death consistent with {truth.Method}. {truth.CrimeSummary} Estimated time of death: ~{(int)(truth.MurderTimestamp / 60f):D2}:{(int)(truth.MurderTimestamp % 60f):D2} into the evening."
            );
            var bodyInspectable = bodyHolder.AddComponent<InspectableEvidence>();
            bodyInspectable.Definition = bodyEvidence;

            // 2. Method-Specific Forensic Trace beside the body
            var traceGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            traceGo.name = "CrimeScene_ForensicTrace";
            traceGo.transform.SetParent(sceneRoot.transform, false);
            traceGo.transform.localPosition = new Vector3(0.65f, 0.015f, 0.35f);
            traceGo.transform.localScale = new Vector3(0.55f, 0.015f, 0.55f);
            var traceRend = traceGo.GetComponent<Renderer>();
            if (traceRend != null)
            {
                traceRend.sharedMaterial = truth.Method == MurderMethod.PoisonTincture ? amberMat : crimsonMat;
            }

            var traceEvidence = ScriptableObject.CreateInstance<EvidenceDefinition>();
            traceEvidence.Initialize(
                "evidence_forensic_trace",
                "Forensic Trace Sample",
                "Forensics",
                "Physical residue collected beside the victim's body.",
                $"Forensic Detail: {truth.CrimeSummary} Weapon Match: {truth.WeaponForensicNote}"
            );
            var traceInspectable = traceGo.AddComponent<InspectableEvidence>();
            traceInspectable.Definition = traceEvidence;

            // 3. Coroner's Preliminary Clipboard beside the body
            var clipboardGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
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
            if (sheetCol != null) Object.DestroyImmediate(sheetCol);

            var clipboardEvidence = ScriptableObject.CreateInstance<EvidenceDefinition>();
            clipboardEvidence.Initialize(
                "evidence_coroner_briefing",
                "Coroner's Preliminary Report",
                "Documents",
                $"Preliminary scene notes for {truth.CaseTitle}.",
                $"Preliminary Report ({truth.CaseTitle}): Victim {truth.VictimName} found in {truth.CrimeSceneRoomId}. Method: {truth.Method}. Key/Access required for room: {truth.RequiredAccessKeyId}. Officers on scene are conducting perimeter interviews."
            );
            var clipboardInspectable = clipboardGo.AddComponent<InspectableEvidence>();
            clipboardInspectable.Definition = clipboardEvidence;

            // 4. Four Yellow/Brass Forensic Evidence Marker Cones around perimeter
            Vector3[] markerOffsets =
            {
                new Vector3(-0.95f, 0.12f, 0.95f),
                new Vector3(0.95f, 0.12f, 0.95f),
                new Vector3(-0.95f, 0.12f, -0.95f),
                new Vector3(0.95f, 0.12f, -0.95f)
            };

            for (int i = 0; i < markerOffsets.Length; i++)
            {
                var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                marker.name = $"Evidence_Marker_{i + 1}";
                marker.transform.SetParent(sceneRoot.transform, false);
                marker.transform.localPosition = markerOffsets[i];
                marker.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                marker.transform.localScale = new Vector3(0.16f, 0.24f, 0.16f);
                if (marker.GetComponent<Renderer>() != null && brassMat != null)
                {
                    marker.GetComponent<Renderer>().sharedMaterial = brassMat;
                }
                var mCol = marker.GetComponent<Collider>();
                if (mCol != null) Object.DestroyImmediate(mCol);
            }

            // 5. Overhead soft spotlight illuminating the crime scene
            var lightGo = new GameObject("CrimeScene_Spotlight");
            lightGo.transform.SetParent(sceneRoot.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 3.2f, 0f);
            var spot = lightGo.AddComponent<Light>();
            spot.type = LightType.Point;
            spot.color = new Color(1.0f, 0.92f, 0.78f);
            spot.intensity = 2.6f;
            spot.range = 7.5f;

            Debug.Log($"[CrimeSceneBuilder] Built crime scene for '{truth.CaseTitle}' in '{truth.CrimeSceneRoomId}' at {bodyPos}.");
            return sceneRoot;
        }

        /// <summary>
        /// Unlocks and opens the door leading into the active crime scene room so
        /// the player and police officers can enter and exit freely from round start.
        /// </summary>
        public static void UnlockCrimeSceneDoor(Transform worldRoot, MysteryGroundTruth truth)
        {
            if (worldRoot == null || truth == null || string.IsNullOrEmpty(truth.RequiredAccessKeyId)) return;

            string expectedKeyId = truth.RequiredAccessKeyId.Replace("obj_", "");
            var doors = worldRoot.GetComponentsInChildren<InteractableDoor>(true);
            foreach (var door in doors)
            {
                if (door.RequiredKeyId == expectedKeyId || door.RequiredKeyId == truth.RequiredAccessKeyId)
                {
                    door.LockStateProp = DoorLockState.Unlocked;
                    door.OpenStateProp = DoorOpenState.Open;
                    if (door.DoorHingeTransform != null)
                    {
                        door.DoorHingeTransform.localRotation = Quaternion.Euler(0f, door.OpenAngle, 0f);
                    }
                    if (door.DoorHingeRightTransform != null)
                    {
                        door.DoorHingeRightTransform.localRotation = Quaternion.Euler(0f, -door.OpenAngle, 0f);
                    }
                    if (door.NavObstacle != null)
                    {
                        door.NavObstacle.enabled = false;
                    }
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
                "evidence_police_dispatch",
                $"Police Dispatch: {truth.VictimName}",
                "Documents",
                $"Initial dispatch log for '{truth.CaseTitle}' in {truth.CrimeSceneRoomId}.",
                $"CASE BRIEFING: {truth.CaseTitle}\n" +
                $"VICTIM: {truth.VictimName}\n" +
                $"LOCATION: {truth.CrimeSceneRoomId}\n" +
                $"PRELIMINARY METHOD: {truth.Method}\n" +
                $"SCENE NOTES: {truth.CrimeSummary}\n" +
                $"OBJECTIVE: Examine the body, question the officers on scene and hotel suspects, and submit your accusation within 20 minutes."
            );
            knowledge.DiscoverEvidence(dispatchDef, 1, 0f);

            var bodyFactsDef = ScriptableObject.CreateInstance<EvidenceDefinition>();
            bodyFactsDef.Initialize(
                "evidence_initial_forensics",
                "Initial Forensics: Time & Access",
                "Forensics",
                $"Crime occurred around {(int)(truth.MurderTimestamp / 60f):D2}:{(int)(truth.MurderTimestamp % 60f):D2}; room required '{truth.RequiredAccessKeyId}'.",
                $"Preliminary forensics confirm {truth.VictimName} was killed in {truth.CrimeSceneRoomId}. " +
                $"Entry required access key '{truth.RequiredAccessKeyId}'. Three police officers are currently securing the scene."
            );
            knowledge.DiscoverEvidence(bodyFactsDef, 1, 0f);

            knowledge.RecordObservation(
                "obs_crime_scene_arrival",
                $"Arrived at {truth.CrimeSceneRoomId}. Victim {truth.VictimName} found deceased ({truth.Method}). Police perimeter established.",
                1,
                0f,
                "Detective Arrival"
            );
        }

        private static Material GetMat(Dictionary<string, Material> mats, string key, Color fallback)
        {
            if (mats != null && mats.TryGetValue(key, out var mat) && mat != null)
            {
                return mat;
            }
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            m.color = fallback;
            return m;
        }
    }
}
