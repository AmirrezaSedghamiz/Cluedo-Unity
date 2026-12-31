using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using TomorrowsCrime.NPC;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace TomorrowsCrime.Procedural.NPCs
{
    /// <summary>
    /// Instantiates and populates the procedural NPC roster throughout Meridian House.
    /// Spawns distinct, stylized 3D character models with custom silhouettes, outfits,
    /// headwear, and signature accessories for all 10 roles.
    /// Sets up colliders, interaction controllers, waypoints, and dynamic 5-minute routines.
    /// </summary>
    public static class NPCWorldSpawner
    {
        public static GameObject SpawnRoster(Transform parent, List<NPCProfile> roster, Dictionary<string, Material> mats)
        {
            return SpawnRoster(parent, roster, null, mats);
        }

        public static GameObject SpawnRoster(Transform parent, List<NPCProfile> roster, Dictionary<string, NPCRoutinePlan> routines, Dictionary<string, Material> mats)
        {
            if (roster == null || roster.Count == 0) return null;

            var rosterRoot = new GameObject("Hotel_NPC_Roster");
            if (parent != null) rosterRoot.transform.SetParent(parent);

#if UNITY_EDITOR
            var pierrePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Models/NPC_Concierge_Pierre.obj");
#else
            GameObject pierrePrefab = null;
#endif

            foreach (var profile in roster)
            {
                if (profile.IsVictim)
                {
                    // Victim is represented physically on the floor by CrimeSceneBuilder
                    continue;
                }

                var npcGo = new GameObject($"NPC_{profile.NpcId}_{profile.DisplayName.Replace(" ", "")}");
                npcGo.transform.SetParent(rosterRoot.transform);
                npcGo.transform.position = profile.BaselinePosition;
                npcGo.transform.rotation = Quaternion.Euler(profile.BaselineRotation);

                // Build Distinct 3D Visual Model
                GameObject visual = CreateDistinctStylizedCharacter(npcGo.transform, profile, mats);

                // Physical Capsule Collider for Movement Blocking & Raycasts
                var col = npcGo.AddComponent<CapsuleCollider>();
                col.radius = 0.30f;
                col.height = 1.95f;
                col.center = new Vector3(0f, 0.98f, 0f);
                col.isTrigger = false;

                // NavMesh Navigation Agent
                var agent = npcGo.AddComponent<NavMeshAgent>();
                agent.height = 1.95f;
                agent.radius = 0.30f;
                agent.speed = 3.0f;
                agent.stoppingDistance = 0.8f;

                // NPC Behavior Controller & Dialogue Integration
                var controller = npcGo.AddComponent<NPCController>();

                // Register Waypoint Transforms for Scheduled Routine Activities
                NPCRoutinePlan routinePlan = null;
                if (routines != null && routines.TryGetValue(profile.NpcId, out routinePlan) && routinePlan.Activities.Count > 0)
                {
                    var waypointsRoot = new GameObject("Waypoints");
                    waypointsRoot.transform.SetParent(npcGo.transform);
                    waypointsRoot.transform.localPosition = Vector3.zero;

                    for (int i = 0; i < routinePlan.Activities.Count; i++)
                    {
                        var act = routinePlan.Activities[i];
                        string wpKey = $"{act.ActivityName}_{i}";
                        var wpGo = new GameObject($"WP_{wpKey}");
                        wpGo.transform.SetParent(waypointsRoot.transform);
                        wpGo.transform.position = act.Destination;
                        controller.SetWaypoint(wpKey, wpGo.transform);
                        controller.SetWaypoint(act.ActivityName, wpGo.transform);
                    }
                }

                controller.InitializeFromProfile(profile, routinePlan);

                // Lifelike Procedural Locomotion Animation (Walking, Running, Breathing, Look-At)
                npcGo.AddComponent<NPCProceduralAnimator>();

                // Attach companion follow & [H] field guidance controller to Detective Partner Arthur Finch
                if (profile.Role == NPCRole.DetectiveAssistant)
                {
                    npcGo.AddComponent<DetectiveAssistantCompanion>();
                }
            }

            Debug.Log($"[NPCWorldSpawner] Successfully populated hotel with {roster.Count} distinct, living NPCs with 5-minute routines across all floors.");
            return rosterRoot;
        }

        /// <summary>
        /// Generates a rich, stylized Art Deco 3D character mesh with role-specific proportions,
        /// layered clothing, unique headwear, and signature handheld accessories.
        /// </summary>
        public static GameObject CreateDistinctStylizedCharacter(Transform parent, NPCProfile profile, Dictionary<string, Material> mats)
        {
            var charRoot = new GameObject($"Visual_{profile.DisplayName.Replace(" ", "")}");
            charRoot.transform.SetParent(parent);
            charRoot.transform.localPosition = Vector3.zero;
            charRoot.transform.localRotation = Quaternion.identity;

            // Resolve Palette with high-res 1024x1024 seamless PBR fabrics, hair strands & pebbled calfskin leather
            Material skinMat = GetMat(mats, "SkinRealistic", new Color(0.92f, 0.78f, 0.70f));
            Material eyeWhiteMat = GetMat(mats, "EyeSclera", new Color(0.97f, 0.97f, 0.98f));
            Material pupilMat = GetMat(mats, "EyePupil", new Color(0.02f, 0.02f, 0.02f));
            Material lipMat = GetMat(mats, "LipsRealistic", new Color(0.78f, 0.46f, 0.44f));
            Material suitNavy = GetTexturedNPPMaterial("WoolSuiting_Navy", "Tex_Fabric_WoolSuiting", new Color(0.11f, 0.15f, 0.28f), 0.16f, 0.0f, 0.45f, 3.2f);
            Material shirtWhite = GetTexturedNPPMaterial("CottonPoplin_White", "Tex_Fabric_CottonPoplin", new Color(0.95f, 0.94f, 0.91f), 0.18f, 0.0f, 0.35f, 3.5f);
            Material tieBurgundy = GetTexturedNPPMaterial("SilkVelvet_Burgundy", "Tex_Fabric_SilkVelvet", new Color(0.48f, 0.10f, 0.15f), 0.32f, 0.0f, 0.38f, 2.8f);
            Material trousersCharcoal = GetTexturedNPPMaterial("WoolSuiting_Charcoal", "Tex_Fabric_WoolSuiting", new Color(0.17f, 0.17f, 0.19f), 0.15f, 0.0f, 0.45f, 3.2f);
            Material velvetGold = GetTexturedNPPMaterial("SilkVelvet_Gold", "Tex_Fabric_SilkVelvet", new Color(0.78f, 0.62f, 0.24f), 0.30f, 0.04f, 0.35f, 2.8f);
            Material velvetEmerald = GetTexturedNPPMaterial("SilkVelvet_Emerald", "Tex_Fabric_SilkVelvet", new Color(0.09f, 0.34f, 0.19f), 0.28f, 0.0f, 0.38f, 2.8f);
            Material woodMahogany = GetTexturedNPPMaterial("WoolCoat_Mahogany", "Tex_Fabric_WoolSuiting", new Color(0.32f, 0.16f, 0.11f), 0.16f, 0.0f, 0.46f, 3.0f);
            Material woodWalnut = GetTexturedNPPMaterial("Tweed_Walnut", "Tex_Fabric_HerringboneTweed", new Color(0.31f, 0.21f, 0.14f), 0.14f, 0.0f, 0.52f, 3.4f);
            Material brassGold = GetMat(mats, "BrassGold", new Color(0.88f, 0.75f, 0.35f));
            Material slateBlack = GetTexturedNPPMaterial("WoolSuiting_Black", "Tex_Fabric_WoolSuiting", new Color(0.09f, 0.09f, 0.11f), 0.17f, 0.0f, 0.42f, 3.2f);
            Material leatherBlack = GetTexturedNPPMaterial("Leather_Black", "Tex_Leather_Polished", new Color(0.08f, 0.07f, 0.07f), 0.62f, 0.04f, 0.42f, 4.0f);
            Material leatherBrown = GetTexturedNPPMaterial("Leather_Cognac", "Tex_Leather_Polished", new Color(0.28f, 0.16f, 0.09f), 0.56f, 0.03f, 0.45f, 4.0f);
            Material hairDark = GetTexturedNPPMaterial("Hair_Dark", "Tex_Hair_Strands", new Color(0.09f, 0.065f, 0.05f), 0.20f, 0.02f, 0.65f, 3.6f);
            Material hairWalnut = GetTexturedNPPMaterial("Hair_Auburn", "Tex_Hair_Strands", new Color(0.28f, 0.16f, 0.09f), 0.22f, 0.02f, 0.65f, 3.6f);
            Material hairSilver = GetTexturedNPPMaterial("Hair_Silver", "Tex_Hair_Strands", new Color(0.74f, 0.74f, 0.77f), 0.20f, 0.04f, 0.62f, 3.6f);

            Material irisMat = GetMat(mats, "EyeIrisHazel", new Color(0.42f, 0.28f, 0.14f));
            if (profile.Role == NPCRole.SocietyLady) irisMat = GetMat(mats, "EyeIrisGreen", new Color(0.12f, 0.38f, 0.20f));
            else if (profile.Role == NPCRole.JournalistGuest || profile.Role == NPCRole.DoctorGuest) irisMat = GetMat(mats, "EyeIrisBlue", new Color(0.14f, 0.32f, 0.58f));
            else if (profile.Role == NPCRole.HeadChef || profile.Role == NPCRole.HotelManager) irisMat = GetMat(mats, "EyeIrisBrown", new Color(0.18f, 0.12f, 0.08f));

            Material hairMat = hairDark;
            if (profile.Role == NPCRole.SocietyLady || profile.Role == NPCRole.JournalistGuest) hairMat = hairWalnut;
            else if (profile.Role == NPCRole.DoctorGuest) hairMat = hairSilver;

            bool isFemale = profile.Role == NPCRole.Receptionist || profile.Role == NPCRole.HousekeepingMaid ||
                            profile.Role == NPCRole.SocietyLady || profile.Role == NPCRole.JournalistGuest;

            // Height and Silhouette adjustments
            float heightScale = 1.0f;
            float shoulderWidth = 0.52f;
            float torsoDepth = 0.30f;

            if (profile.Role == NPCRole.HeadChef) { heightScale = 1.05f; shoulderWidth = 0.62f; torsoDepth = 0.38f; }
            else if (profile.Role == NPCRole.MaintenanceEngineer) { heightScale = 1.02f; shoulderWidth = 0.58f; torsoDepth = 0.34f; }
            else if (profile.Role == NPCRole.WealthyGuest) { heightScale = 1.06f; shoulderWidth = 0.54f; }
            else if (isFemale) { heightScale = 0.96f; shoulderWidth = 0.44f; torsoDepth = 0.26f; }

            // 1. Torso & Upper Clothing (Sculpted Blender 4.5.10 LTS tailored garments — zero capsule beans!)
            Material jacketMat = trousersCharcoal;
            if (profile.Role == NPCRole.Receptionist || profile.Role == NPCRole.Concierge || profile.Role == NPCRole.PoliceOfficer) jacketMat = suitNavy;
            else if (profile.Role == NPCRole.HeadChef) jacketMat = shirtWhite;
            else if (profile.Role == NPCRole.HousekeepingMaid) jacketMat = slateBlack;
            else if (profile.Role == NPCRole.MaintenanceEngineer) jacketMat = suitNavy; // Denim
            else if (profile.Role == NPCRole.HotelManager) jacketMat = slateBlack;
            else if (profile.Role == NPCRole.WealthyGuest) jacketMat = woodWalnut; // Tweed
            else if (profile.Role == NPCRole.SocietyLady) jacketMat = tieBurgundy; // Silk gown
            else if (profile.Role == NPCRole.DoctorGuest) jacketMat = woodMahogany; // Wool coat
            else if (profile.Role == NPCRole.DetectiveAssistant)
            {
                // Tailored 1928 Scotland Yard warm brown herringbone tweed coat with real woven PBR normal map
                jacketMat = GetTexturedNPPMaterial("ArthurTweedCoat", "Tex_Fabric_HerringboneTweed", new Color(0.39f, 0.29f, 0.21f), 0.14f, 0.0f, 0.54f, 3.6f);
            }
            else if (profile.Role == NPCRole.JournalistGuest)
            {
                // Muted matte 1930s camel gabardine trench coat with diagonal twill PBR normal map
                jacketMat = GetTexturedNPPMaterial("VivianTrenchGabardine", "Tex_Fabric_Gabardine", new Color(0.60f, 0.47f, 0.32f), 0.14f, 0.0f, 0.48f, 3.8f);
            }

            Material tieMat = (profile.Role == NPCRole.HotelManager || profile.Role == NPCRole.WealthyGuest || profile.Role == NPCRole.Concierge || profile.Role == NPCRole.HeadChef || profile.Role == NPCRole.DetectiveAssistant) ? tieBurgundy : slateBlack;

            string bodyRes = profile.Role switch
            {
                NPCRole.HeadChef => "Models/Body_ChefCoat",
                NPCRole.JournalistGuest => "Models/Body_TrenchCoat_Female",
                NPCRole.SocietyLady => "Models/Body_EveningGown_Female",
                NPCRole.HousekeepingMaid or NPCRole.Receptionist => "Models/Body_BlazerSkirt_Female",
                _ => "Models/Body_SuitCoat_Male"
            };
            var bodyPrefab = Resources.Load<GameObject>(bodyRes);
            GameObject torso;
            bool usedSculptedBody = false;

            if (bodyPrefab != null)
            {
                usedSculptedBody = true;
                torso = new GameObject("Torso");
                torso.transform.SetParent(charRoot.transform, false);
                torso.transform.localPosition = new Vector3(0f, 1.15f * heightScale, 0f);
                torso.transform.localRotation = Quaternion.identity;
                torso.transform.localScale = Vector3.one * heightScale;

                var bodyMesh = Object.Instantiate(bodyPrefab, torso.transform, false);
                bodyMesh.name = "Torso_BlenderTailored";
                foreach (var mr in bodyMesh.GetComponentsInChildren<MeshRenderer>(true))
                {
                    switch (mr.name)
                    {
                        case "Garment_Coat": mr.sharedMaterial = jacketMat; break;
                        case "Garment_Shirt": mr.sharedMaterial = shirtWhite; break;
                        case "Garment_Tie": mr.sharedMaterial = tieMat; break;
                        case "Garment_Belt": mr.sharedMaterial = (profile.Role == NPCRole.JournalistGuest) ? woodWalnut : slateBlack; break;
                        case "Garment_Brass": mr.sharedMaterial = brassGold; break;
                        case "Garment_Buttons": mr.sharedMaterial = slateBlack; break;
                        case "Garment_Apron": mr.sharedMaterial = shirtWhite; break;
                    }
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }

                if (profile.Role == NPCRole.HousekeepingMaid)
                {
                    var apronPrefab = Resources.Load<GameObject>("Models/Body_MaidApron");
                    if (apronPrefab != null)
                    {
                        var apGo = Object.Instantiate(apronPrefab, torso.transform, false);
                        apGo.name = "MaidApron";
                        foreach (var mr in apGo.GetComponentsInChildren<MeshRenderer>(true))
                            mr.sharedMaterial = shirtWhite;
                    }
                }

                // Signature uniform accents flush on sculpted shoulders/chest
                if (profile.Role == NPCRole.Concierge || profile.Role == NPCRole.PoliceOfficer)
                {
                    CreatePart(torso.transform, PrimitiveType.Cube, "Epaulet_L",
                        new Vector3(-0.165f, 0.255f, 0f), new Vector3(0.088f, 0.016f, 0.052f), brassGold)
                        .transform.localRotation = Quaternion.Euler(0f, 0f, 12f);
                    CreatePart(torso.transform, PrimitiveType.Cube, "Epaulet_R",
                        new Vector3(0.165f, 0.255f, 0f), new Vector3(0.088f, 0.016f, 0.052f), brassGold)
                        .transform.localRotation = Quaternion.Euler(0f, 0f, -12f);
                }
            }
            else
            {
                torso = CreatePart(charRoot.transform, PrimitiveType.Capsule, "Torso",
                    new Vector3(0f, 1.15f * heightScale, 0f),
                    new Vector3(shoulderWidth * 0.94f, 0.36f * heightScale, torsoDepth * 1.18f), jacketMat);

                CreatePart(torso.transform, PrimitiveType.Sphere, "Shoulder_L",
                    new Vector3(-0.36f, 0.56f, 0f), new Vector3(0.32f, 0.28f, 0.62f), jacketMat);
                CreatePart(torso.transform, PrimitiveType.Sphere, "Shoulder_R",
                    new Vector3(0.36f, 0.56f, 0f), new Vector3(0.32f, 0.28f, 0.62f), jacketMat);

                var belt = CreatePart(torso.transform, PrimitiveType.Cylinder, "WaistBelt",
                    new Vector3(0f, -0.52f, 0f), new Vector3(0.92f, 0.08f, 0.88f), slateBlack);
                CreatePart(belt.transform, PrimitiveType.Cube, "BeltBuckle",
                    new Vector3(0f, 0f, 0.52f), new Vector3(0.18f, 1.25f, 0.14f), brassGold);

                if (profile.Role != NPCRole.SocietyLady && profile.Role != NPCRole.HeadChef)
                {
                    CreatePart(torso.transform, PrimitiveType.Capsule, "ShirtV",
                        new Vector3(0f, 0.40f, 0.40f), new Vector3(0.22f, 0.28f, 0.14f), shirtWhite);
                    CreatePart(torso.transform, PrimitiveType.Capsule, "Lapel_L",
                        new Vector3(-0.14f, 0.38f, 0.46f), new Vector3(0.11f, 0.36f, 0.10f), jacketMat)
                        .transform.localRotation = Quaternion.Euler(0f, 0f, 14f);
                    CreatePart(torso.transform, PrimitiveType.Capsule, "Lapel_R",
                        new Vector3(0.14f, 0.38f, 0.46f), new Vector3(0.11f, 0.36f, 0.10f), jacketMat)
                        .transform.localRotation = Quaternion.Euler(0f, 0f, -14f);
                    CreatePart(torso.transform, PrimitiveType.Capsule, "Necktie",
                        new Vector3(0f, 0.32f, 0.50f), new Vector3(0.08f, 0.28f, 0.08f), tieMat);
                }
            }

            // 2. Real Sculpted Blender 4.5 LTS Anatomical Human Head Archetypes (3 distinct skulls, layered eyes + corneas, blinkable lids, baked PBR skin!)
            GameObject head;
            string headArchetype = GetHeadArchetypeForRole(profile.Role);
            var sculptedHeadPrefab = Resources.Load<GameObject>($"Models/Character_Head_{headArchetype}")
                                  ?? Resources.Load<GameObject>("Models/Character_Head_Sculpted");
            bool usedSculptedHead = false;
            if (sculptedHeadPrefab != null)
            {
                usedSculptedHead = true;
                head = new GameObject("Head");
                head.transform.SetParent(charRoot.transform, false);
                head.transform.localPosition = new Vector3(0f, 1.630f * heightScale, 0.010f);

                // Smooth anatomical skin throat connector seated cleanly inside the open shirt collar
                // so extreme head turns/nods can NEVER reveal a floating gap between neck and torso
                var collarBridge = CreatePart(charRoot.transform, PrimitiveType.Cylinder, "Neck_CollarConnector",
                    new Vector3(0f, 1.465f * heightScale, 0.008f),
                    new Vector3(isFemale ? 0.092f : 0.106f, 0.095f * heightScale, isFemale ? 0.092f : 0.104f),
                    skinMat);
                if (collarBridge.GetComponent<Collider>() != null) DestroySafe(collarBridge.GetComponent<Collider>());

                var headMesh = Object.Instantiate(sculptedHeadPrefab, head.transform, false);
                headMesh.name = "Head_BlenderSculpt";
                float hs = isFemale ? 1.18f : 1.24f;
                headMesh.transform.localPosition = Vector3.zero;
                headMesh.transform.localScale = new Vector3(hs, hs, hs);

                string skinVariant = GetSkinVariantForRole(profile.Role);
                Material sculptFace = GetArchetypeFaceMaterial(headArchetype, skinVariant);
                Material sculptEye = GetSculptedEyeMaterial(profile.Role);
                Material corneaMat = GetCorneaMaterial();
                Material lashMat = GetLashMaterial();
                Material mouthInteriorMat = GetMouthInteriorMaterial();
                Material teethMat = GetTeethMaterial();

                // IMPORTANT: Use Renderer (not MeshRenderer!) because Head_SculptedMesh has 9 facial BlendShapes
                // and Unity imports it as a SkinnedMeshRenderer!
                foreach (var rend in headMesh.GetComponentsInChildren<Renderer>(true))
                {
                    string n = rend.name;
                    if (rend is SkinnedMeshRenderer smr)
                    {
                        smr.updateWhenOffscreen = false;
                    }

                    if (n == "Head_SculptedMesh" || n == "Head_Neck" || n == "Head_Eyelids"
                        || n.StartsWith("Eyelid_Upper_") || n.StartsWith("Eyelid_Lower_"))
                    {
                        rend.sharedMaterial = sculptFace;
                        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    }
                    else if (n == "Head_MouthInterior")
                    {
                        rend.sharedMaterial = mouthInteriorMat;
                        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                    else if (n == "Head_UpperTeeth")
                    {
                        rend.sharedMaterial = teethMat;
                        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                    else if (n == "Head_Eyeballs" || n == "Eye_L" || n == "Eye_R")
                    {
                        rend.sharedMaterial = sculptEye;
                        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                    else if (n.StartsWith("Cornea_"))
                    {
                        rend.sharedMaterial = corneaMat;
                        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                    else if (n.StartsWith("Eyelash_"))
                    {
                        rend.sharedMaterial = lashMat;
                        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                    else if (n == "Head_Eyebrows" || n.StartsWith("Eyebrow_") || n == "Head_HairCap")
                    {
                        if (hairMat != null) rend.sharedMaterial = hairMat;
                        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    }
                }

                // Role-specific sculpted 1920s Hair FBX
                string hairRes = GetHairResourceForRole(profile.Role);
                var hairPrefab = !string.IsNullOrEmpty(hairRes) ? Resources.Load<GameObject>(hairRes) : null;
                if (hairPrefab != null)
                {
                    var hairGo = Object.Instantiate(hairPrefab, head.transform, false);
                    hairGo.name = "Hair_Sculpted";
                    hairGo.transform.localPosition = Vector3.zero;
                    hairGo.transform.localScale = new Vector3(hs, hs, hs);
                    foreach (var mr in hairGo.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (hairMat != null) mr.sharedMaterial = hairMat;
                    }
                }

                // Role-authentic sculpted Blender mustache FBX (zero raw capsule mustache!)
                if (profile.Role == NPCRole.Concierge || profile.Role == NPCRole.HeadChef || profile.Role == NPCRole.DoctorGuest || profile.Role == NPCRole.WealthyGuest)
                {
                    string stacheRes = (profile.Role == NPCRole.HeadChef || profile.Role == NPCRole.WealthyGuest)
                        ? "Models/FacialHair_Mustache_Handlebar"
                        : "Models/FacialHair_Mustache_Trim";
                    var stachePrefab = Resources.Load<GameObject>(stacheRes);
                    if (stachePrefab != null)
                    {
                        var stGo = Object.Instantiate(stachePrefab, head.transform, false);
                        stGo.name = "Sculpted_Mustache";
                        stGo.transform.localPosition = Vector3.zero;
                        stGo.transform.localScale = new Vector3(hs, hs, hs);
                        foreach (var mr in stGo.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            if (hairMat != null) mr.sharedMaterial = hairMat;
                        }
                    }
                    else
                    {
                        var st = CreatePart(head.transform, PrimitiveType.Capsule, "Sculpted_Mustache",
                            new Vector3(0f, -0.044f * hs, 0.105f * hs),
                            new Vector3(0.014f, profile.Role == NPCRole.HeadChef ? 0.042f : 0.034f, 0.014f), hairMat);
                        st.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    }
                }
            }
            else
            {
                CreatePart(charRoot.transform, PrimitiveType.Cylinder, "Neck",
                    new Vector3(0f, 1.49f * heightScale, 0f),
                    new Vector3(0.115f, 0.095f * heightScale, 0.115f), skinMat);

                head = CreatePart(charRoot.transform, PrimitiveType.Sphere, "Head",
                    new Vector3(0f, 1.66f * heightScale, 0f),
                    new Vector3(isFemale ? 0.255f : 0.275f, 0.32f, 0.275f), skinMat);

                BuildRealisticFace(head, profile.Role, isFemale, skinMat, hairMat, eyeWhiteMat, pupilMat, irisMat, lipMat, brassGold);
            }

            // 3. Lower Body (Sculpted Blender Trousers / Skirt Legs + Welted Oxford Shoes — preserving LeftLeg/Shoe_L & RightLeg/Shoe_R contracts!)
            bool skirted = (profile.Role == NPCRole.SocietyLady || profile.Role == NPCRole.HousekeepingMaid || profile.Role == NPCRole.Receptionist || profile.Role == NPCRole.JournalistGuest);
            string legRes = skirted ? "Models/Limb_Leg_Skirt" : "Models/Limb_Leg_Trouser";
            var legPrefab = Resources.Load<GameObject>(legRes);
            Material pantsMat = (profile.Role == NPCRole.HeadChef) ? slateBlack : (skirted ? slateBlack : jacketMat);
            float legSpread = skirted ? 0.095f : (0.105f * (shoulderWidth / 0.52f));

            if (usedSculptedBody && legPrefab != null)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    bool isLeft = side < 0;
                    var legGo = new GameObject(isLeft ? "LeftLeg" : "RightLeg");
                    legGo.transform.SetParent(charRoot.transform, false);
                    legGo.transform.localPosition = new Vector3(side * legSpread, 0.45f * heightScale, 0f);
                    legGo.transform.localScale = Vector3.one * heightScale;

                    var lMesh = Object.Instantiate(legPrefab, legGo.transform, false);
                    lMesh.name = isLeft ? "LegMesh_L" : "LegMesh_R";
                    foreach (var mr in lMesh.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (mr.name == "Leg_Garment") mr.sharedMaterial = pantsMat;
                        else if (mr.name == "Shoe_Leather") mr.sharedMaterial = (profile.Role == NPCRole.JournalistGuest) ? leatherBrown : leatherBlack;
                        else if (mr.name == "Shoe_Sole") mr.sharedMaterial = leatherBlack;
                    }
                    // Preserve exact NUnit test contract child path: LeftLeg/Shoe_L & RightLeg/Shoe_R
                    var shoeAnchor = new GameObject(isLeft ? "Shoe_L" : "Shoe_R");
                    shoeAnchor.transform.SetParent(legGo.transform, false);
                    shoeAnchor.transform.localPosition = new Vector3(0f, -0.41f, 0.05f);
                }
            }
            else if (profile.Role == NPCRole.SocietyLady)
            {
                CreatePart(charRoot.transform, PrimitiveType.Cylinder, "GownSkirt",
                    new Vector3(0f, 0.48f * heightScale, 0f), new Vector3(0.50f, 0.42f * heightScale, 0.46f), jacketMat);
                var leftLeg = CreatePart(charRoot.transform, PrimitiveType.Cylinder, "LeftLeg",
                    new Vector3(-0.11f, 0.16f * heightScale, 0f), new Vector3(0.115f, 0.16f * heightScale, 0.125f), slateBlack);
                var rightLeg = CreatePart(charRoot.transform, PrimitiveType.Cylinder, "RightLeg",
                    new Vector3(0.11f, 0.16f * heightScale, 0f), new Vector3(0.115f, 0.16f * heightScale, 0.125f), slateBlack);
                BuildEveningPumpShoe(leftLeg.transform, true, slateBlack, woodWalnut);
                BuildEveningPumpShoe(rightLeg.transform, false, slateBlack, woodWalnut);
            }
            else
            {
                var leftLeg = CreatePart(charRoot.transform, PrimitiveType.Cylinder, "LeftLeg",
                    new Vector3(-0.12f * (shoulderWidth / 0.52f), 0.45f * heightScale, 0f), new Vector3(0.165f, 0.425f * heightScale, 0.185f), pantsMat);
                var rightLeg = CreatePart(charRoot.transform, PrimitiveType.Cylinder, "RightLeg",
                    new Vector3(0.12f * (shoulderWidth / 0.52f), 0.45f * heightScale, 0f), new Vector3(0.165f, 0.425f * heightScale, 0.185f), pantsMat);
                BuildWeltedOxfordShoe(leftLeg.transform, true, slateBlack, woodWalnut);
                BuildWeltedOxfordShoe(rightLeg.transform, false, slateBlack, woodWalnut);
            }

            // 4. Sculpted Tailored Arms seated smoothly inside sloped coat shoulders (preserving Arm_L/Hand_L & Arm_R/Hand_R contracts!)
            var armPrefabL = Resources.Load<GameObject>("Models/Limb_Arm_Tailored_L");
            var armPrefabR = Resources.Load<GameObject>("Models/Limb_Arm_Tailored_R");
            GameObject leftHand, rightHand;
            if (usedSculptedBody && armPrefabL != null && armPrefabR != null)
            {
                float armX = isFemale ? 0.158f : (profile.Role == NPCRole.HeadChef ? 0.208f : 0.184f);
                var leftArm = new GameObject("Arm_L");
                leftArm.transform.SetParent(charRoot.transform, false);
                leftArm.transform.localPosition = new Vector3(-armX, 1.12f * heightScale, 0f);
                leftArm.transform.localScale = Vector3.one * heightScale;
                var amL = Object.Instantiate(armPrefabL, leftArm.transform, false);
                amL.name = "ArmMesh_L";
                foreach (var mr in amL.GetComponentsInChildren<MeshRenderer>(true))
                    mr.sharedMaterial = mr.name == "Arm_Sleeve" ? jacketMat : (mr.name == "Arm_Cuff" ? shirtWhite : skinMat);
                leftHand = new GameObject("Hand_L");
                leftHand.transform.SetParent(leftArm.transform, false);
                leftHand.transform.localPosition = new Vector3(0f, -0.30f, 0.056f);

                var rightArm = new GameObject("Arm_R");
                rightArm.transform.SetParent(charRoot.transform, false);
                rightArm.transform.localPosition = new Vector3(armX, 1.12f * heightScale, 0f);
                rightArm.transform.localScale = Vector3.one * heightScale;
                var amR = Object.Instantiate(armPrefabR, rightArm.transform, false);
                amR.name = "ArmMesh_R";
                foreach (var mr in amR.GetComponentsInChildren<MeshRenderer>(true))
                    mr.sharedMaterial = mr.name == "Arm_Sleeve" ? jacketMat : (mr.name == "Arm_Cuff" ? shirtWhite : skinMat);
                rightHand = new GameObject("Hand_R");
                rightHand.transform.SetParent(rightArm.transform, false);
                rightHand.transform.localPosition = new Vector3(0f, -0.30f, 0.056f);
            }
            else
            {
                float armSpacing = shoulderWidth * 0.45f;
                var leftArm = CreatePart(charRoot.transform, PrimitiveType.Capsule, "Arm_L",
                    new Vector3(-armSpacing, 1.13f * heightScale, 0f), new Vector3(0.130f, 0.295f * heightScale, 0.140f), jacketMat);
                leftArm.transform.localRotation = Quaternion.Euler(0f, 0f, 3f);
                var rightArm = CreatePart(charRoot.transform, PrimitiveType.Capsule, "Arm_R",
                    new Vector3(armSpacing, 1.13f * heightScale, 0f), new Vector3(0.130f, 0.295f * heightScale, 0.140f), jacketMat);
                rightArm.transform.localRotation = Quaternion.Euler(0f, 0f, -3f);
                leftHand = BuildArticulatedHand(leftArm.transform, true, skinMat, shirtWhite);
                rightHand = BuildArticulatedHand(rightArm.transform, false, skinMat, shirtWhite);
            }

            // 5. Distinct Headwear, Accessories & Signature Handheld Props Per Role
            BuildRoleHeadwearAndProps(charRoot, head, rightHand, profile.Role, heightScale, mats, usedSculptedHead);

            // Clean up child primitive colliders (the root CapsuleCollider handles physics)
            foreach (var c in charRoot.GetComponentsInChildren<Collider>())
            {
                DestroySafe(c);
            }

            // Subtle living breathing idle animation (never moves feet or root collider)
            var breather = charRoot.AddComponent<NPCIdleBreathing>();
            breather.Init(torso.transform, head.transform, Mathf.Abs(profile.NpcId.GetHashCode() % 100) * 0.06f);

            return charRoot;
        }

        private static void BuildRoleHeadwearAndProps(GameObject charRoot, GameObject head, GameObject rightHand,
            NPCRole role, float heightScale, Dictionary<string, Material> mats, bool sculptedHead = false)
        {
            Material shirtWhite = GetMat(mats, "ShirtWhite", Color.white);
            Material brassGold = GetMat(mats, "BrassGold", new Color(0.88f, 0.75f, 0.35f));
            Material woodMahogany = GetMat(mats, "WoodMahogany", new Color(0.35f, 0.18f, 0.12f));
            Material slateBlack = GetMat(mats, "FloorSlate", new Color(0.10f, 0.10f, 0.12f));
            Material tieBurgundy = GetMat(mats, "TieBurgundy", new Color(0.55f, 0.12f, 0.16f));
            Material velvetGold = GetMat(mats, "VelvetGold", new Color(0.85f, 0.70f, 0.25f));
            Material woodWalnut = GetMat(mats, "WoodWalnut", new Color(0.28f, 0.16f, 0.10f));
            Material suitNavy = GetMat(mats, "UniformNavy", new Color(0.12f, 0.16f, 0.28f));
            // Scale factor converts legacy normalized-sphere headwear units to real-meter Blender head units
            float hU = sculptedHead ? 0.27f : 1.0f;

            switch (role)
            {
                case NPCRole.Concierge:
                    // Real Blender 4.5 LTS sculpted Concierge Kepi Hat with gold braid & curved visor!
                    var kepiPrefab = Resources.Load<GameObject>("Models/Hat_Concierge_Kepi");
                    if (kepiPrefab != null && sculptedHead)
                    {
                        var kepiGo = Object.Instantiate(kepiPrefab, head.transform, false);
                        kepiGo.name = "Concierge_Kepi";
                        kepiGo.transform.localPosition = new Vector3(0f, 0.095f, -0.005f);
                        kepiGo.transform.localRotation = Quaternion.Euler(-4f, 0f, 0f);
                        kepiGo.transform.localScale = Vector3.one * 1.24f;
                        foreach (var mr in kepiGo.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            if (mr.name == "Hat_Kepi_Crown") mr.sharedMaterial = suitNavy;
                            else if (mr.name == "Hat_Kepi_Braid") mr.sharedMaterial = brassGold;
                            else if (mr.name == "Hat_Kepi_Visor") mr.sharedMaterial = slateBlack;
                        }
                    }
                    else
                    {
                        var kepi = CreatePart(head.transform, PrimitiveType.Cylinder, "Concierge_Kepi",
                            new Vector3(0f, 0.44f * hU, 0f), new Vector3(0.95f * hU, 0.22f * hU, 0.95f * hU), suitNavy);
                        CreatePart(kepi.transform, PrimitiveType.Cylinder, "Kepi_GoldBraid",
                            new Vector3(0f, 0.15f, 0f), new Vector3(1.02f, 0.06f, 1.02f), brassGold);
                        CreatePart(kepi.transform, PrimitiveType.Cube, "Kepi_Visor",
                            new Vector3(0f, -0.1f, 0.52f), new Vector3(0.70f, 0.04f, 0.32f), slateBlack);
                    }

                    // Handheld Signature: Master Brass Keyring with skeleton keys
                    var keyring = CreatePart(rightHand.transform, PrimitiveType.Cylinder, "Keyring_Loop",
                        new Vector3(0.08f, -0.05f, 0.12f), new Vector3(0.14f, 0.03f, 0.14f), brassGold);
                    keyring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    CreatePart(keyring.transform, PrimitiveType.Cube, "Key_Stem1",
                        new Vector3(0f, 0.14f, 0f), new Vector3(0.03f, 0.20f, 0.03f), brassGold);
                    CreatePart(keyring.transform, PrimitiveType.Cube, "Key_Stem2",
                        new Vector3(0.08f, 0.12f, 0f), new Vector3(0.03f, 0.18f, 0.03f), brassGold);
                    break;

                case NPCRole.PoliceOfficer:
                    // Real Blender 4.5 LTS sculpted 1930s Metropolitan Police Peaked Cap!
                    var capPrefab = Resources.Load<GameObject>("Models/Police_PeakedCap");
                    if (capPrefab != null && sculptedHead)
                    {
                        var capGo = Object.Instantiate(capPrefab, head.transform, false);
                        capGo.name = "Police_Cap";
                        capGo.transform.localPosition = new Vector3(0f, 0.088f, -0.008f);
                        capGo.transform.localRotation = Quaternion.Euler(-6f, 0f, 0f);
                        capGo.transform.localScale = new Vector3(1.24f, 1.24f, 1.24f);
                        foreach (var mr in capGo.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            if (mr.name == "PoliceCap_Crown") mr.sharedMaterial = suitNavy;
                            else if (mr.name == "PoliceCap_Visor") mr.sharedMaterial = slateBlack;
                            else if (mr.name == "PoliceCap_BrassCrest") mr.sharedMaterial = brassGold;
                        }
                    }
                    else
                    {
                        var policeCap = CreatePart(head.transform, PrimitiveType.Cylinder, "Police_Cap",
                            new Vector3(0f, 0.46f * hU, 0f), new Vector3(1.00f * hU, 0.22f * hU, 1.00f * hU), suitNavy);
                        CreatePart(policeCap.transform, PrimitiveType.Cube, "Police_Cap_Visor",
                            new Vector3(0f, -0.15f, 0.52f), new Vector3(0.74f, 0.05f, 0.34f), slateBlack);
                        CreatePart(policeCap.transform, PrimitiveType.Cube, "Police_Cap_Crest",
                            new Vector3(0f, 0.15f, 0.48f), new Vector3(0.18f, 0.22f, 0.06f), brassGold);
                    }

                    // Tailored brass Police Badge flush on left chest
                    CreatePart(charRoot.transform, PrimitiveType.Cylinder, "Police_Chest_Badge",
                        new Vector3(-0.12f, 1.24f * heightScale, 0.145f), new Vector3(0.068f, 0.014f, 0.068f), brassGold)
                        .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                    // Handheld Signature: Police Casebook
                    var casebook = CreatePart(rightHand.transform, PrimitiveType.Cube, "Police_Casebook",
                        new Vector3(0f, -0.04f, 0.16f), new Vector3(0.18f, 0.04f, 0.24f), slateBlack);
                    CreatePart(casebook.transform, PrimitiveType.Cube, "Casebook_Pages",
                        new Vector3(0f, 0.4f, 0f), new Vector3(0.85f, 0.5f, 0.85f), shirtWhite);
                    break;

                case NPCRole.DetectiveAssistant:
                    // Sculpted 1928 Detective Trilby Fedora Hat + Leather Field Notebook + Brass Lapel Pin
                    var brim = CreatePart(head.transform, PrimitiveType.Cylinder, "Detective_Trilby_Brim",
                        new Vector3(0f, 0.36f * hU, 0f), new Vector3(1.18f * hU, 0.03f * hU, 1.24f * hU), woodWalnut);
                    var crown = CreatePart(head.transform, PrimitiveType.Cylinder, "Detective_Trilby_Crown",
                        new Vector3(0f, 0.49f * hU, -0.02f * hU), new Vector3(0.82f * hU, 0.16f * hU, 0.90f * hU), woodWalnut);
                    CreatePart(crown.transform, PrimitiveType.Cylinder, "Trilby_Band",
                        new Vector3(0f, -0.62f, 0f), new Vector3(1.03f, 0.18f, 1.03f), tieBurgundy);

                    CreatePart(charRoot.transform, PrimitiveType.Cylinder, "Detective_Lapel_Pin",
                        new Vector3(-0.11f, 1.25f * heightScale, 0.145f), new Vector3(0.042f, 0.012f, 0.042f), brassGold)
                        .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                    var notebook = CreatePart(rightHand.transform, PrimitiveType.Cube, "Arthur_Notebook",
                        new Vector3(0f, -0.04f, 0.16f), new Vector3(0.17f, 0.035f, 0.23f), woodMahogany);
                    CreatePart(notebook.transform, PrimitiveType.Cube, "Arthur_Notebook_Pages",
                        new Vector3(0f, 0.45f, 0f), new Vector3(0.86f, 0.45f, 0.86f), shirtWhite);
                    break;

                case NPCRole.HeadChef:
                    // Sculpted Blender pleated Chef's Toque Blanche (preserving Head/Toque_Band contract!)
                    var toquePrefab = Resources.Load<GameObject>("Models/Hat_Chef_Toque");
                    if (toquePrefab != null && sculptedHead)
                    {
                        var toqueGo = Object.Instantiate(toquePrefab, head.transform, false);
                        toqueGo.name = "Toque_Band";
                        toqueGo.transform.localPosition = new Vector3(0f, 0.088f, -0.005f);
                        toqueGo.transform.localScale = Vector3.one * 1.24f;
                        foreach (var mr in toqueGo.GetComponentsInChildren<MeshRenderer>(true))
                            mr.sharedMaterial = shirtWhite;
                    }
                    else
                    {
                        var toqueBase = CreatePart(head.transform, PrimitiveType.Cylinder, "Toque_Band",
                            new Vector3(0f, 0.50f * hU, 0f), new Vector3(0.95f * hU, 0.20f * hU, 0.95f * hU), shirtWhite);
                        CreatePart(toqueBase.transform, PrimitiveType.Cylinder, "Toque_Puff",
                            new Vector3(0f, 1.4f, 0f), new Vector3(1.35f, 1.2f, 1.35f), shirtWhite);
                    }

                    // Handheld Signature: Heavy French Kitchen Cleaver
                    var cleaver = CreatePart(rightHand.transform, PrimitiveType.Cube, "Cleaver_Blade",
                        new Vector3(0f, -0.2f, 0.25f), new Vector3(0.04f, 0.32f, 0.20f), shirtWhite);
                    CreatePart(cleaver.transform, PrimitiveType.Cylinder, "Cleaver_Handle",
                        new Vector3(0f, -0.6f, -0.2f), new Vector3(0.8f, 0.6f, 0.8f), woodMahogany);
                    break;

                case NPCRole.HousekeepingMaid:
                    // Frilled Lace Maid Headpiece
                    CreatePart(head.transform, PrimitiveType.Cube, "Maid_LaceCap",
                        new Vector3(0f, 0.48f * hU, -0.1f * hU), new Vector3(0.85f * hU, 0.14f * hU, 0.40f * hU), shirtWhite);

                    // Handheld Signature: Feather Duster
                    var dusterHandle = CreatePart(rightHand.transform, PrimitiveType.Cylinder, "Duster_Handle",
                        new Vector3(0f, 0.1f, 0.2f), new Vector3(0.06f, 0.35f, 0.06f), woodWalnut);
                    CreatePart(dusterHandle.transform, PrimitiveType.Sphere, "Duster_Feathers",
                        new Vector3(0f, 1.1f, 0f), new Vector3(3.2f, 1.8f, 3.2f), shirtWhite);
                    break;

                case NPCRole.MaintenanceEngineer:
                    // Sculpted Blender Tweed Newsboy Flat Cap (preserving Head/FlatCap_Crown contract!)
                    var flatCapPrefab = Resources.Load<GameObject>("Models/Hat_FlatCap");
                    if (flatCapPrefab != null && sculptedHead)
                    {
                        var fcGo = Object.Instantiate(flatCapPrefab, head.transform, false);
                        fcGo.name = "FlatCap_Crown";
                        fcGo.transform.localPosition = new Vector3(0f, 0.086f, 0.0f);
                        fcGo.transform.localScale = Vector3.one * 1.24f;
                        foreach (var mr in fcGo.GetComponentsInChildren<MeshRenderer>(true))
                            mr.sharedMaterial = slateBlack;
                    }
                    else
                    {
                        var cap = CreatePart(head.transform, PrimitiveType.Cylinder, "FlatCap_Crown",
                            new Vector3(0f, 0.44f * hU, -0.05f * hU), new Vector3(1.15f * hU, 0.15f * hU, 1.15f * hU), slateBlack);
                        CreatePart(cap.transform, PrimitiveType.Cube, "FlatCap_Visor",
                            new Vector3(0f, -0.2f, 0.55f), new Vector3(0.75f, 0.05f, 0.35f), slateBlack);
                    }

                    // Handheld Signature: Heavy Pipe Wrench
                    var wrench = CreatePart(rightHand.transform, PrimitiveType.Cube, "PipeWrench_Shaft",
                        new Vector3(0f, 0.1f, 0.25f), new Vector3(0.06f, 0.45f, 0.08f), tieBurgundy);
                    CreatePart(wrench.transform, PrimitiveType.Cube, "Wrench_HookJaw",
                        new Vector3(0f, 0.55f, 0.5f), new Vector3(0.08f, 0.18f, 0.22f), slateBlack);
                    break;

                case NPCRole.HotelManager:
                    if (!sculptedHead)
                    {
                        CreatePart(head.transform, PrimitiveType.Cube, "Manager_Hair",
                            new Vector3(0f, 0.42f, -0.05f), new Vector3(0.95f, 0.18f, 0.95f), slateBlack);
                    }
                    CreatePart(head.transform, PrimitiveType.Cylinder, "Glasses_Rim_L",
                        new Vector3(-0.22f * hU, 0.05f * hU, 0.46f * hU), new Vector3(0.18f * hU, 0.02f * hU, 0.18f * hU), brassGold)
                        .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    CreatePart(head.transform, PrimitiveType.Cylinder, "Glasses_Rim_R",
                        new Vector3(0.22f * hU, 0.05f * hU, 0.46f * hU), new Vector3(0.18f * hU, 0.02f * hU, 0.18f * hU), brassGold)
                        .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                    // Handheld Signature: Leather Executive Folio
                    CreatePart(rightHand.transform, PrimitiveType.Cube, "Executive_Folio",
                        new Vector3(0.1f, 0f, 0.2f), new Vector3(0.08f, 0.38f, 0.28f), woodMahogany);
                    break;

                case NPCRole.WealthyGuest: // Lord Harrington
                    if (!sculptedHead)
                    {
                        CreatePart(head.transform, PrimitiveType.Cube, "Silver_Hair",
                            new Vector3(0f, 0.44f, -0.05f), new Vector3(1.02f, 0.20f, 1.02f), shirtWhite);
                    }
                    CreatePart(head.transform, PrimitiveType.Cylinder, "Gold_Monocle",
                        new Vector3(0.22f * hU, 0.05f * hU, 0.46f * hU), new Vector3(0.20f * hU, 0.02f * hU, 0.20f * hU), brassGold)
                        .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                    // Handheld Signature: Brass Lion-Head Walking Cane
                    var cane = CreatePart(rightHand.transform, PrimitiveType.Cylinder, "WalkingCane_Shaft",
                        new Vector3(0.12f, -0.2f, 0.15f), new Vector3(0.05f, 0.65f, 0.05f), slateBlack);
                    CreatePart(cane.transform, PrimitiveType.Sphere, "Cane_LionHead",
                        new Vector3(0f, 1.05f, 0f), new Vector3(2.5f, 1.8f, 2.5f), brassGold);
                    break;

                case NPCRole.SocietyLady: // Madame Valerie
                    // Sculpted Hair_Female_FingerWaves replaces crude curl sphere when sculptedHead is active
                    if (!sculptedHead)
                    {
                        CreatePart(head.transform, PrimitiveType.Sphere, "Glamour_Curls",
                            new Vector3(0f, 0.30f * hU, -0.18f * hU), new Vector3(0.92f * hU, 0.65f * hU, 0.78f * hU), woodMahogany);
                    }
                    CreatePart(charRoot.transform, PrimitiveType.Cylinder, "Feather_Boa",
                        new Vector3(0f, 1.44f * heightScale, 0f), new Vector3(0.38f, 0.055f, 0.28f), shirtWhite);

                    // Handheld Signature: Champagne Coupe Glass
                    var stem = CreatePart(rightHand.transform, PrimitiveType.Cylinder, "Coupe_Stem",
                        new Vector3(0f, 0.12f, 0.15f), new Vector3(0.03f, 0.18f, 0.03f), brassGold);
                    CreatePart(stem.transform, PrimitiveType.Cylinder, "Coupe_Bowl",
                        new Vector3(0f, 1.0f, 0f), new Vector3(3.5f, 0.4f, 3.5f), brassGold);
                    break;

                case NPCRole.DoctorGuest: // Dr. Sterling
                    if (!sculptedHead)
                    {
                        CreatePart(head.transform, PrimitiveType.Cube, "Doc_Hair",
                            new Vector3(0f, 0.42f, -0.05f), new Vector3(0.96f, 0.18f, 0.96f), woodWalnut);
                    }

                    // Handheld Signature: Doctor's Bag (Sculpted Gladstone Leather Valise)
                    var docBagPrefab = Resources.Load<GameObject>("Models/Prop_DoctorBag_AAA");
                    if (docBagPrefab != null)
                    {
                        var docBag = Object.Instantiate(docBagPrefab, rightHand.transform, false);
                        docBag.name = "Doctor_Bag";
                        docBag.transform.localPosition = new Vector3(0.08f, -0.32f, 0.04f);
                        docBag.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                        docBag.transform.localScale = Vector3.one * 0.92f;
                        var bagLeather = GetTexturedNPPMaterial("Leather_Black", "Tex_Leather_Polished", new Color(0.08f, 0.07f, 0.07f), 0.60f, 0.04f, 0.44f, 4.0f);
                        foreach (var mr in docBag.GetComponentsInChildren<MeshRenderer>(true))
                            mr.sharedMaterial = mr.name == "Bag_Brass" ? brassGold : bagLeather;
                    }
                    else
                    {
                        var docBag = CreatePart(rightHand.transform, PrimitiveType.Cube, "Doctor_Bag",
                            new Vector3(0.15f, -0.2f, 0.05f), new Vector3(0.18f, 0.30f, 0.38f), slateBlack);
                        CreatePart(docBag.transform, PrimitiveType.Cylinder, "Bag_BrassLatch",
                            new Vector3(0f, 0.52f, 0f), new Vector3(0.4f, 0.05f, 0.4f), brassGold);
                    }
                    break;

                case NPCRole.JournalistGuest: // Vivian Monroe
                    // Real Blender 4.5 LTS sculpted low-crown 1930s Reporter Fedora with "PRESS" Card & Open Reporter's Notebook
                    // Preserves Head/Fedora_Brim test contract!
                    var fedoraPrefab = Resources.Load<GameObject>("Models/Hat_Reporter_Fedora");
                    if (fedoraPrefab != null && sculptedHead)
                    {
                        var fedGo = Object.Instantiate(fedoraPrefab, head.transform, false);
                        fedGo.name = "Fedora_Brim";
                        fedGo.transform.localPosition = new Vector3(0f, 0.072f, 0.002f);
                        fedGo.transform.localRotation = Quaternion.Euler(4f, 0f, -3f);
                        fedGo.transform.localScale = Vector3.one * 1.16f;
                        foreach (var mr in fedGo.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            if (mr.name == "Hat_Fedora_Body") mr.sharedMaterial = woodWalnut;
                            else if (mr.name == "Hat_Fedora_Band") mr.sharedMaterial = slateBlack;
                        }
                        CreatePart(fedGo.transform, PrimitiveType.Cube, "Press_Card",
                            new Vector3(0.088f, 0.028f, 0.015f), new Vector3(0.005f, 0.026f, 0.042f), shirtWhite);
                    }
                    else
                    {
                        var fedora = CreatePart(head.transform, PrimitiveType.Cylinder, "Fedora_Brim",
                            new Vector3(0f, 0.40f * hU, 0.04f * hU), new Vector3(1.30f * hU, 0.05f * hU, 1.30f * hU), woodWalnut);
                        fedora.transform.localRotation = Quaternion.Euler(6f, 0f, -4f);
                        CreatePart(fedora.transform, PrimitiveType.Cylinder, "Fedora_Crown",
                            new Vector3(0f, 2.2f, 0f), new Vector3(0.75f, 2.0f, 0.75f), woodWalnut);
                        CreatePart(fedora.transform, PrimitiveType.Cube, "Press_Card",
                            new Vector3(0.38f, 2.4f, 0.1f), new Vector3(0.04f, 0.35f, 0.22f), shirtWhite);
                    }

                    // Handheld Signature: Leather-Bound Reporter's Notebook (Blender FBX)
                    var nbPrefab = Resources.Load<GameObject>("Models/Prop_Notebook_AAA");
                    if (nbPrefab != null)
                    {
                        var nb = Object.Instantiate(nbPrefab, rightHand.transform, false);
                        nb.name = "Reporter_Notebook";
                        nb.transform.localPosition = new Vector3(0.08f, 0.04f, 0.15f);
                        nb.transform.localRotation = Quaternion.Euler(70f, 10f, 0f);
                        var nbLeather = GetTexturedNPPMaterial("Leather_Cognac", "Tex_Leather_Polished", new Color(0.30f, 0.18f, 0.10f), 0.50f, 0.02f, 0.44f, 4.0f);
                        foreach (var mr in nb.GetComponentsInChildren<MeshRenderer>(true))
                            mr.sharedMaterial = mr.name == "Book_Pages" ? shirtWhite : (mr.name == "Book_Brass" ? brassGold : nbLeather);
                    }
                    else
                    {
                        CreatePart(rightHand.transform, PrimitiveType.Cube, "Reporter_Notebook",
                            new Vector3(0.08f, 0.05f, 0.18f), new Vector3(0.05f, 0.25f, 0.18f), velvetGold);
                    }
                    break;

                case NPCRole.Receptionist: // Celeste Moreau
                    // Sculpted Hair_Female_Chignon replaces crude hair sphere when sculptedHead is active
                    if (!sculptedHead)
                    {
                        CreatePart(head.transform, PrimitiveType.Sphere, "Victory_Rolls",
                            new Vector3(0f, 0.34f * hU, -0.16f * hU), new Vector3(0.88f * hU, 0.62f * hU, 0.80f * hU), woodMahogany);
                    }
                    CreatePart(charRoot.transform, PrimitiveType.Capsule, "SilkScarf",
                        new Vector3(0f, 1.46f * heightScale, 0.05f), new Vector3(0.095f, 0.055f, 0.085f), tieBurgundy)
                        .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

                    // Handheld Signature: Walnut Hotel Reservation Clipboard (Blender FBX)
                    var clipPrefab = Resources.Load<GameObject>("Models/Prop_Clipboard_AAA");
                    if (clipPrefab != null)
                    {
                        var clip = Object.Instantiate(clipPrefab, rightHand.transform, false);
                        clip.name = "Reservation_Clipboard";
                        clip.transform.localPosition = new Vector3(0.08f, 0.05f, 0.16f);
                        clip.transform.localRotation = Quaternion.Euler(78f, 12f, 0f);
                        var clipWood = GetTexturedNPPMaterial("Wood_Walnut_Prop", "Tex_Wood_ParquetHerringbone", new Color(0.28f, 0.17f, 0.10f), 0.44f, 0.02f, 0.35f, 2.5f);
                        foreach (var mr in clip.GetComponentsInChildren<MeshRenderer>(true))
                            mr.sharedMaterial = mr.name == "Clip_Paper" ? shirtWhite : (mr.name == "Clip_Brass" ? brassGold : clipWood);
                    }
                    else
                    {
                        var clip = CreatePart(rightHand.transform, PrimitiveType.Cube, "Reservation_Clipboard",
                            new Vector3(0.08f, 0.05f, 0.18f), new Vector3(0.04f, 0.34f, 0.24f), woodWalnut);
                        CreatePart(clip.transform, PrimitiveType.Cube, "Ledger_Paper",
                            new Vector3(0.55f, 0f, 0f), new Vector3(0.05f, 0.85f, 0.85f), shirtWhite);
                    }
                    break;
            }
        }

        private static void BuildRealisticFace(GameObject head, NPCRole role, bool isFemale,
            Material skinMat, Material hairMat, Material eyeWhiteMat, Material pupilMat,
            Material irisMat, Material lipMat, Material brassMat)
        {
            // 1. Clean Tapered Chin & Flush Subtle Face Contour (no bulging cheeks or nutcracker jaw!)
            CreatePart(head.transform, PrimitiveType.Sphere, "Jaw_Chin",
                new Vector3(0f, -0.24f, 0.08f),
                new Vector3(isFemale ? 0.64f : 0.72f, 0.44f, 0.64f), skinMat);

            // 2. Refined Stylized Eyes (calm proportions, slightly recessed, glossy catchlight glints)
            float eyeSpacing = 0.185f;
            float eyeY = 0.08f;
            float eyeZ = 0.42f;

            for (int side = -1; side <= 1; side += 2)
            {
                bool isLeft = side < 0;
                string suffix = isLeft ? "L" : "R";
                float ex = side * eyeSpacing;

                var eye = CreatePart(head.transform, PrimitiveType.Sphere, $"Eye_Sclera_{suffix}",
                    new Vector3(ex, eyeY, eyeZ),
                    new Vector3(0.145f, 0.115f, 0.12f), eyeWhiteMat);

                var iris = CreatePart(eye.transform, PrimitiveType.Sphere, $"Iris_{suffix}",
                    new Vector3(0f, 0f, 0.42f),
                    new Vector3(0.60f, 0.68f, 0.22f), irisMat);

                CreatePart(iris.transform, PrimitiveType.Sphere, $"Pupil_{suffix}",
                    new Vector3(0f, 0f, 0.44f),
                    new Vector3(0.50f, 0.50f, 0.25f), pupilMat);

                // Subtle specular catchlight glint
                CreatePart(eye.transform, PrimitiveType.Sphere, $"Catchlight_{suffix}",
                    new Vector3(0.18f, 0.22f, 0.56f),
                    new Vector3(0.13f, 0.14f, 0.10f), eyeWhiteMat);

                // Clean sleek upper eyelid / lash line
                var lid = CreatePart(head.transform, PrimitiveType.Capsule, $"Eyelid_{suffix}",
                    new Vector3(ex, eyeY + 0.062f, eyeZ + 0.025f),
                    new Vector3(0.036f, 0.088f, 0.05f), hairMat);
                lid.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

                // Refined calm brow arc
                float browTilt = isLeft ? -6f : 6f;
                if (role == NPCRole.HeadChef || role == NPCRole.PoliceOfficer) browTilt *= 1.3f;
                else if (role == NPCRole.SocietyLady || role == NPCRole.Receptionist) browTilt *= 0.5f;
                var brow = CreatePart(head.transform, PrimitiveType.Capsule, $"Eyebrow_{suffix}",
                    new Vector3(ex, eyeY + 0.125f, eyeZ + 0.03f),
                    new Vector3(0.032f, 0.10f, 0.04f), hairMat);
                brow.transform.localRotation = Quaternion.Euler(0f, 0f, 90f + browTilt);
            }

            // 3. Sleek Sculpted Nose (refined, proportional, zero clown tip)
            var bridge = CreatePart(head.transform, PrimitiveType.Capsule, "Nose_Bridge",
                new Vector3(0f, 0.03f, 0.46f),
                new Vector3(0.072f, 0.115f, 0.085f), skinMat);
            bridge.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);

            CreatePart(head.transform, PrimitiveType.Sphere, "Nose_Tip",
                new Vector3(0f, -0.055f, 0.50f),
                new Vector3(0.088f, 0.072f, 0.095f), skinMat);

            // 4. Refined Calm Mouth & Lips (flush to face)
            var lipUpper = CreatePart(head.transform, PrimitiveType.Capsule, "Lip_Upper",
                new Vector3(0f, -0.195f, 0.45f),
                new Vector3(0.038f, 0.095f, 0.052f), lipMat);
            lipUpper.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            CreatePart(head.transform, PrimitiveType.Sphere, "Lip_Lower",
                new Vector3(0f, -0.228f, 0.442f),
                new Vector3(0.165f, 0.052f, 0.062f), lipMat);

            // 5. Neat Proportional Ears
            for (int side = -1; side <= 1; side += 2)
            {
                bool isLeft = side < 0;
                string suffix = isLeft ? "L" : "R";
                float earX = side * 0.485f;
                var ear = CreatePart(head.transform, PrimitiveType.Sphere, $"Ear_{suffix}",
                    new Vector3(earX, 0.0f, -0.03f),
                    new Vector3(0.095f, 0.22f, 0.14f), skinMat);
                ear.transform.localRotation = Quaternion.Euler(isLeft ? 6f : -6f, 0f, isLeft ? 8f : -8f);
            }

            // 6. Tailored Hair Cap hugging the cranium smoothly
            CreatePart(head.transform, PrimitiveType.Sphere, "Hair_Crown",
                new Vector3(0f, 0.19f, -0.06f),
                new Vector3(1.03f, 0.86f, 1.03f), hairMat);

            CreatePart(head.transform, PrimitiveType.Capsule, "Sideburn_L",
                new Vector3(-0.46f, 0.06f, 0.10f),
                new Vector3(0.075f, 0.14f, 0.11f), hairMat);
            CreatePart(head.transform, PrimitiveType.Capsule, "Sideburn_R",
                new Vector3(0.46f, 0.06f, 0.10f),
                new Vector3(0.075f, 0.14f, 0.11f), hairMat);

            if (isFemale)
            {
                CreatePart(head.transform, PrimitiveType.Sphere, "Hair_Chignon",
                    new Vector3(0f, -0.06f, -0.46f),
                    new Vector3(0.52f, 0.42f, 0.38f), hairMat);
                CreatePart(head.transform, PrimitiveType.Sphere, "Hair_FingerWaves_Front",
                    new Vector3(0f, 0.38f, 0.20f),
                    new Vector3(0.80f, 0.24f, 0.36f), hairMat);
                CreatePart(head.transform, PrimitiveType.Sphere, "Hair_Bob_L",
                    new Vector3(-0.44f, -0.08f, 0.02f),
                    new Vector3(0.24f, 0.50f, 0.50f), hairMat);
                CreatePart(head.transform, PrimitiveType.Sphere, "Hair_Bob_R",
                    new Vector3(0.44f, -0.08f, 0.02f),
                    new Vector3(0.24f, 0.50f, 0.50f), hairMat);
            }
            else
            {
                var pompadour = CreatePart(head.transform, PrimitiveType.Sphere, "Hair_Pompadour",
                    new Vector3(0.03f, 0.41f, 0.14f),
                    new Vector3(0.82f, 0.28f, 0.60f), hairMat);
                pompadour.transform.localRotation = Quaternion.Euler(-10f, 6f, -3f);
            }

            // 7. Sleek Sculpted Facial Hair (hugged tightly to upper lip — no floating blocks!)
            if (role == NPCRole.Concierge)
            {
                var stacheL = CreatePart(head.transform, PrimitiveType.Capsule, "Mustache_Handlebar_L",
                    new Vector3(-0.085f, -0.145f, 0.465f),
                    new Vector3(0.040f, 0.082f, 0.045f), hairMat);
                stacheL.transform.localRotation = Quaternion.Euler(0f, 12f, 76f);

                var stacheR = CreatePart(head.transform, PrimitiveType.Capsule, "Mustache_Handlebar_R",
                    new Vector3(0.085f, -0.145f, 0.465f),
                    new Vector3(0.040f, 0.082f, 0.045f), hairMat);
                stacheR.transform.localRotation = Quaternion.Euler(0f, -12f, -76f);
            }
            else if (role == NPCRole.HeadChef)
            {
                var stache = CreatePart(head.transform, PrimitiveType.Capsule, "Chef_Mustache",
                    new Vector3(0f, -0.145f, 0.468f),
                    new Vector3(0.048f, 0.13f, 0.052f), hairMat);
                stache.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
            else if (role == NPCRole.DoctorGuest)
            {
                var stache = CreatePart(head.transform, PrimitiveType.Capsule, "Doctor_Mustache",
                    new Vector3(0f, -0.148f, 0.465f),
                    new Vector3(0.036f, 0.10f, 0.045f), hairMat);
                stache.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                CreatePart(head.transform, PrimitiveType.Sphere, "Doctor_Goatee",
                    new Vector3(0f, -0.32f, 0.415f),
                    new Vector3(0.11f, 0.14f, 0.09f), hairMat);
            }
            else if (role == NPCRole.WealthyGuest)
            {
                var stache = CreatePart(head.transform, PrimitiveType.Capsule, "Pencil_Mustache",
                    new Vector3(0f, -0.150f, 0.465f),
                    new Vector3(0.025f, 0.11f, 0.035f), hairMat);
                stache.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
            else if (role == NPCRole.MaintenanceEngineer)
            {
                CreatePart(head.transform, PrimitiveType.Sphere, "Engineer_Stubble",
                    new Vector3(0f, -0.25f, 0.36f),
                    new Vector3(0.46f, 0.24f, 0.28f), hairMat);
            }
        }

        private static GameObject BuildArticulatedHand(Transform arm, bool isLeft, Material skinMat, Material cuffMat)
        {
            string handName = isLeft ? "Hand_L" : "Hand_R";
            float side = isLeft ? -1f : 1f;

            // Attach cleanly at the wrist end of the Capsule arm (Unity Capsule bottom is localY = -1.0f!)
            var hand = CreatePart(arm, PrimitiveType.Sphere, handName,
                new Vector3(0f, -0.96f, 0.04f),
                new Vector3(0.68f, 0.22f, 0.72f), skinMat);

            // Crisp Tailored Shirt Cuff right above the wrist
            CreatePart(arm, PrimitiveType.Cylinder, isLeft ? "Wrist_Cuff_L" : "Wrist_Cuff_R",
                new Vector3(0f, -0.82f, 0f),
                new Vector3(0.92f, 0.09f, 0.92f), cuffMat);

            // 4 Tapered Rounded Fingers
            float[] lengths = { 0.42f, 0.50f, 0.46f, 0.36f };
            for (int i = 0; i < 4; i++)
            {
                float fx = -0.32f + (i * 0.21f);
                var finger = CreatePart(hand.transform, PrimitiveType.Capsule, $"Finger_{i}",
                    new Vector3(fx, -0.68f, 0.16f),
                    new Vector3(0.20f, lengths[i], 0.20f), skinMat);
                finger.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
            }

            // Opposable Rounded Thumb
            var thumb = CreatePart(hand.transform, PrimitiveType.Capsule, "Thumb",
                new Vector3(side * -0.44f, -0.22f, 0.22f),
                new Vector3(0.24f, 0.42f, 0.24f), skinMat);
            thumb.transform.localRotation = Quaternion.Euler(22f, side * -28f, side * 24f);

            return hand;
        }

        private static void BuildWeltedOxfordShoe(Transform leg, bool isLeft, Material leatherMat, Material weltMat)
        {
            string name = isLeft ? "Shoe_L" : "Shoe_R";

            // Base Shoe Body (Cylinder leg height = 2.0, so bottom of leg is at localY = -1.0f!)
            var shoe = CreatePart(leg, PrimitiveType.Cube, name,
                new Vector3(0f, -0.94f, 0.22f),
                new Vector3(1.12f, 0.18f, 1.48f), leatherMat);

            // Elevated Stacked Heel
            CreatePart(shoe.transform, PrimitiveType.Cube, "Shoe_Heel",
                new Vector3(0f, -0.42f, -0.32f),
                new Vector3(0.96f, 0.42f, 0.38f), weltMat);

            // Welted Outsole Rim
            CreatePart(shoe.transform, PrimitiveType.Cube, "Shoe_WeltRim",
                new Vector3(0f, -0.48f, 0.05f),
                new Vector3(1.08f, 0.16f, 1.05f), weltMat);

            // Front Toe Cap (Curved finish)
            CreatePart(shoe.transform, PrimitiveType.Sphere, "Shoe_ToeCap",
                new Vector3(0f, 0.15f, 0.38f),
                new Vector3(0.92f, 0.78f, 0.56f), leatherMat);

            // Shoe Lacing / Buckle
            CreatePart(shoe.transform, PrimitiveType.Cube, "Shoe_Laces",
                new Vector3(0f, 0.52f, 0.05f),
                new Vector3(0.45f, 0.12f, 0.40f), weltMat);
        }

        private static void BuildEveningPumpShoe(Transform leg, bool isLeft, Material satinMat, Material soleMat)
        {
            string name = isLeft ? "Shoe_L" : "Shoe_R";

            var shoe = CreatePart(leg, PrimitiveType.Cube, name,
                new Vector3(0f, -0.92f, 0.22f),
                new Vector3(1.10f, 0.26f, 1.48f), satinMat);

            // Stiletto / Kitten Heel
            CreatePart(shoe.transform, PrimitiveType.Cylinder, "Shoe_Heel",
                new Vector3(0f, -0.52f, -0.35f),
                new Vector3(0.25f, 0.58f, 0.25f), soleMat);

            // Tapered Almond Toe
            CreatePart(shoe.transform, PrimitiveType.Sphere, "Shoe_Toe",
                new Vector3(0f, 0.10f, 0.42f),
                new Vector3(0.85f, 0.75f, 0.55f), satinMat);
        }

        private static GameObject CreatePart(Transform parent, PrimitiveType type, string name,
            Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.transform.localRotation = Quaternion.identity;

            var r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;

            return go;
        }

        private static Material _cachedCorneaMat;
        private static Material _cachedLashMat;
        private static readonly Dictionary<string, Material> _cachedFaceVariantMats = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Material> _cachedEyeMats = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Material> _cachedTexturedNPPMats = new Dictionary<string, Material>();

        private static Material GetTexturedNPPMaterial(string key, string texResourceName, Color tint, float smoothness, float metallic, float bumpScale, float tiling)
        {
            if (_cachedTexturedNPPMats.TryGetValue(key, out var cached) && cached != null) return cached;

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { name = $"M_NPC_{key}" };
            var alb = Resources.Load<Texture2D>($"Textures/PBR/{texResourceName}");
            var nrm = Resources.Load<Texture2D>($"Textures/PBR/{texResourceName}_Normal");
            if (alb != null)
            {
                if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", alb); m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling)); }
                if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", alb); m.SetTextureScale("_MainTex", new Vector2(tiling, tiling)); }
            }
            if (nrm != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", nrm);
                m.SetTextureScale("_BumpMap", new Vector2(tiling, tiling));
                m.EnableKeyword("_NORMALMAP");
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bumpScale);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            _cachedTexturedNPPMats[key] = m;
            return m;
        }

        private static string GetHeadArchetypeForRole(NPCRole role) => role switch
        {
            NPCRole.Receptionist or NPCRole.HousekeepingMaid or NPCRole.SocietyLady or NPCRole.JournalistGuest => "Female_Elegant",
            NPCRole.WealthyGuest or NPCRole.DoctorGuest or NPCRole.HeadChef => "Male_Distinguished",
            _ => "Male_Sharp"
        };

        private static string GetSkinVariantForRole(NPCRole role) => role switch
        {
            NPCRole.Receptionist or NPCRole.SocietyLady => "Female_Porcelain",
            NPCRole.HousekeepingMaid or NPCRole.JournalistGuest => "Female_Warm",
            NPCRole.WealthyGuest or NPCRole.DoctorGuest or NPCRole.HeadChef => "Male_Mature",
            NPCRole.Concierge or NPCRole.MaintenanceEngineer => "Male_Olive",
            _ => "Male_Fair"
        };

        private static string GetHairResourceForRole(NPCRole role) => role switch
        {
            NPCRole.SocietyLady or NPCRole.JournalistGuest => "Models/Hair_Female_FingerWaves",
            NPCRole.Receptionist or NPCRole.HousekeepingMaid => "Models/Hair_Female_Chignon",
            NPCRole.WealthyGuest or NPCRole.DoctorGuest => "Models/Hair_Male_Mature",
            _ => "Models/Hair_Male_Parted1920s"
        };

        private static Material GetArchetypeFaceMaterial(string archetype, string skinVariant)
        {
            string key = $"{archetype}_{skinVariant}";
            if (_cachedFaceVariantMats.TryGetValue(key, out var cached) && cached != null) return cached;

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { name = $"M_NPC_Face_{key}" };
            var tex = Resources.Load<Texture2D>($"Textures/PBR/Tex_Face_{skinVariant}");
            var nrm = Resources.Load<Texture2D>($"Textures/PBR/Tex_Face_Normal_{archetype}");
            var ao = Resources.Load<Texture2D>($"Textures/PBR/Tex_Face_AO_{archetype}");
            var mask = Resources.Load<Texture2D>($"Textures/PBR/Tex_Face_Mask_{archetype}");

            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            }
            if (nrm != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", nrm);
                m.EnableKeyword("_NORMALMAP");
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 0.32f);
            }
            if (ao != null && m.HasProperty("_OcclusionMap"))
            {
                m.SetTexture("_OcclusionMap", ao);
                if (m.HasProperty("_OcclusionStrength")) m.SetFloat("_OcclusionStrength", 0.72f);
            }
            if (mask != null && m.HasProperty("_MetallicGlossMap"))
            {
                m.SetTexture("_MetallicGlossMap", mask);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                if (m.HasProperty("_SmoothnessTextureChannel")) m.SetFloat("_SmoothnessTextureChannel", 0f);
                if (m.HasProperty("_GlossMapScale")) m.SetFloat("_GlossMapScale", 0.85f);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.28f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.0f);

            _cachedFaceVariantMats[key] = m;
            return m;
        }

        private static Material GetCorneaMaterial()
        {
            if (_cachedCorneaMat != null) return _cachedCorneaMat;
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _cachedCorneaMat = new Material(sh) { name = "M_NPC_CorneaWet" };
            if (_cachedCorneaMat.HasProperty("_BaseColor")) _cachedCorneaMat.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.14f));
            if (_cachedCorneaMat.HasProperty("_Smoothness")) _cachedCorneaMat.SetFloat("_Smoothness", 0.98f);
            if (_cachedCorneaMat.HasProperty("_Metallic")) _cachedCorneaMat.SetFloat("_Metallic", 0.0f);
            if (_cachedCorneaMat.HasProperty("_Surface")) _cachedCorneaMat.SetFloat("_Surface", 1f);
            _cachedCorneaMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _cachedCorneaMat.SetOverrideTag("RenderType", "Transparent");
            _cachedCorneaMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _cachedCorneaMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _cachedCorneaMat.SetInt("_ZWrite", 0);
            _cachedCorneaMat.renderQueue = 3000;
            return _cachedCorneaMat;
        }

        private static Material _cachedMouthInteriorMat;
        private static Material _cachedTeethMat;

        private static Material GetTeethMaterial()
        {
            if (_cachedTeethMat != null) return _cachedTeethMat;
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _cachedTeethMat = new Material(sh) { name = "M_NPC_UpperTeeth" };
            if (_cachedTeethMat.HasProperty("_BaseColor")) _cachedTeethMat.SetColor("_BaseColor", new Color(0.88f, 0.85f, 0.78f));
            if (_cachedTeethMat.HasProperty("_Color")) _cachedTeethMat.SetColor("_Color", new Color(0.88f, 0.85f, 0.78f));
            if (_cachedTeethMat.HasProperty("_Smoothness")) _cachedTeethMat.SetFloat("_Smoothness", 0.42f);
            if (_cachedTeethMat.HasProperty("_Metallic")) _cachedTeethMat.SetFloat("_Metallic", 0.0f);
            return _cachedTeethMat;
        }

        private static Material GetMouthInteriorMaterial()
        {
            if (_cachedMouthInteriorMat != null) return _cachedMouthInteriorMat;
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _cachedMouthInteriorMat = new Material(sh) { name = "M_NPC_MouthInterior" };
            if (_cachedMouthInteriorMat.HasProperty("_BaseColor")) _cachedMouthInteriorMat.SetColor("_BaseColor", new Color(0.14f, 0.042f, 0.048f));
            if (_cachedMouthInteriorMat.HasProperty("_Color")) _cachedMouthInteriorMat.SetColor("_Color", new Color(0.14f, 0.042f, 0.048f));
            if (_cachedMouthInteriorMat.HasProperty("_Smoothness")) _cachedMouthInteriorMat.SetFloat("_Smoothness", 0.12f);
            if (_cachedMouthInteriorMat.HasProperty("_Metallic")) _cachedMouthInteriorMat.SetFloat("_Metallic", 0.0f);
            return _cachedMouthInteriorMat;
        }

        private static Material GetLashMaterial()
        {
            if (_cachedLashMat != null) return _cachedLashMat;
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _cachedLashMat = new Material(sh) { name = "M_NPC_Eyelash" };
            if (_cachedLashMat.HasProperty("_BaseColor")) _cachedLashMat.SetColor("_BaseColor", new Color(0.05f, 0.035f, 0.03f));
            if (_cachedLashMat.HasProperty("_Smoothness")) _cachedLashMat.SetFloat("_Smoothness", 0.25f);
            return _cachedLashMat;
        }

        private static Material GetSculptedEyeMaterial(NPCRole role)
        {
            string key = (role == NPCRole.SocietyLady || role == NPCRole.JournalistGuest) ? "Blue"
                       : (role == NPCRole.Receptionist || role == NPCRole.DoctorGuest) ? "Green"
                       : (role == NPCRole.WealthyGuest || role == NPCRole.PoliceOfficer) ? "Hazel"
                       : "Brown";
            if (_cachedEyeMats.TryGetValue(key, out var cached) && cached != null) return cached;

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { name = $"M_NPC_Eye_{key}" };
            var tex = Resources.Load<Texture2D>($"Textures/PBR/Tex_Eye_{key}");
            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.92f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.0f);
            _cachedEyeMats[key] = m;
            return m;
        }

        private static Material GetMat(Dictionary<string, Material> mats, string key, Color fallbackColor)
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

        private static GameObject CreateStylizedMannequin(Transform parent)
        {
            var root = new GameObject("MannequinVisual");
            root.transform.SetParent(parent);
            root.transform.localPosition = Vector3.zero;

            // Torso
            var torso = GameObject.CreatePrimitive(PrimitiveType.Cube);
            torso.name = "Torso";
            torso.transform.SetParent(root.transform);
            torso.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            torso.transform.localScale = new Vector3(0.55f, 0.75f, 0.32f);

            // Head
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            head.transform.SetParent(root.transform);
            head.transform.localPosition = new Vector3(0f, 1.72f, 0f);
            head.transform.localScale = new Vector3(0.32f, 0.38f, 0.32f);

            // Legs
            var legs = GameObject.CreatePrimitive(PrimitiveType.Cube);
            legs.name = "Legs";
            legs.transform.SetParent(root.transform);
            legs.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            legs.transform.localScale = new Vector3(0.42f, 0.85f, 0.28f);

            // Clean up child primitive colliders
            foreach (var c in root.GetComponentsInChildren<Collider>())
            {
                DestroySafe(c);
            }

            return root;
        }

        private static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }
    }

    /// <summary>
    /// Subtle procedural idle breathing motion for stylized NPC characters so nobody
    /// looks frozen like a statue during first-person exploration or dialogue close-ups.
    /// </summary>
    public class NPCIdleBreathing : MonoBehaviour
    {
        private Transform _torso;
        private Transform _head;
        private Vector3 _baseTorsoPos;
        private Vector3 _baseHeadPos;
        private Vector3 _baseTorsoScale;
        private float _phase;
        private bool _hasProceduralAnimator;

        public void Init(Transform torso, Transform head, float phaseOffset)
        {
            _torso = torso;
            _head = head;
            _phase = phaseOffset;
            _hasProceduralAnimator = GetComponentInParent<TomorrowsCrime.NPC.NPCProceduralAnimator>() != null;
            if (_torso != null)
            {
                _baseTorsoPos = _torso.localPosition;
                _baseTorsoScale = _torso.localScale;
            }
            if (_head != null)
            {
                _baseHeadPos = _head.localPosition;
            }
        }

        private void Update()
        {
            // Yield torso/head transform control when NPCProceduralAnimator is active to avoid fighting/jitter
            if (_hasProceduralAnimator) return;
            float breathe = Mathf.Sin(Time.time * 2.2f + _phase);
            if (_torso != null)
            {
                _torso.localPosition = _baseTorsoPos + new Vector3(0f, breathe * 0.008f, 0f);
                _torso.localScale = new Vector3(_baseTorsoScale.x, _baseTorsoScale.y * (1f + breathe * 0.012f), _baseTorsoScale.z * (1f + breathe * 0.018f));
            }
            if (_head != null)
            {
                _head.localPosition = _baseHeadPos + new Vector3(0f, breathe * 0.011f, 0f);
                _head.localRotation = Quaternion.Euler(breathe * 1.1f, Mathf.Sin(Time.time * 0.7f + _phase) * 2.2f, 0f);
            }
        }
    }
}
