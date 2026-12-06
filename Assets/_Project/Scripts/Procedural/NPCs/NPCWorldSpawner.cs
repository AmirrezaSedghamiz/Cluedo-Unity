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
                col.radius = 0.40f;
                col.height = 1.95f;
                col.center = new Vector3(0f, 0.98f, 0f);
                col.isTrigger = false;

                // NavMesh Navigation Agent
                var agent = npcGo.AddComponent<NavMeshAgent>();
                agent.height = 1.95f;
                agent.radius = 0.40f;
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

            // Resolve Palette
            Material skinMat = GetMat(mats, "SkinRealistic", new Color(0.92f, 0.78f, 0.70f));
            Material eyeWhiteMat = GetMat(mats, "EyeSclera", new Color(0.97f, 0.97f, 0.98f));
            Material pupilMat = GetMat(mats, "EyePupil", new Color(0.02f, 0.02f, 0.02f));
            Material lipMat = GetMat(mats, "LipsRealistic", new Color(0.78f, 0.46f, 0.44f));
            Material suitNavy = GetMat(mats, "UniformNavy", new Color(0.12f, 0.16f, 0.28f));
            Material shirtWhite = GetMat(mats, "ShirtWhite", new Color(0.96f, 0.96f, 0.98f));
            Material tieBurgundy = GetMat(mats, "TieBurgundy", new Color(0.55f, 0.12f, 0.16f));
            Material trousersCharcoal = GetMat(mats, "TrousersCharcoal", new Color(0.20f, 0.20f, 0.22f));
            Material velvetGold = GetMat(mats, "VelvetGold", new Color(0.85f, 0.70f, 0.25f));
            Material velvetEmerald = GetMat(mats, "VelvetEmerald", new Color(0.12f, 0.40f, 0.22f));
            Material woodMahogany = GetMat(mats, "WoodMahogany", new Color(0.35f, 0.18f, 0.12f));
            Material woodWalnut = GetMat(mats, "WoodWalnut", new Color(0.28f, 0.16f, 0.10f));
            Material brassGold = GetMat(mats, "BrassGold", new Color(0.88f, 0.75f, 0.35f));
            Material slateBlack = GetMat(mats, "FloorSlate", new Color(0.10f, 0.10f, 0.12f));
            Material hairDark = GetMat(mats, "HairDark", new Color(0.09f, 0.07f, 0.06f));

            Material irisMat = GetMat(mats, "EyeIrisHazel", new Color(0.42f, 0.28f, 0.14f));
            if (profile.Role == NPCRole.SocietyLady) irisMat = GetMat(mats, "EyeIrisGreen", new Color(0.12f, 0.38f, 0.20f));
            else if (profile.Role == NPCRole.JournalistGuest || profile.Role == NPCRole.DoctorGuest) irisMat = GetMat(mats, "EyeIrisBlue", new Color(0.14f, 0.32f, 0.58f));
            else if (profile.Role == NPCRole.HeadChef || profile.Role == NPCRole.HotelManager) irisMat = GetMat(mats, "EyeIrisBrown", new Color(0.18f, 0.12f, 0.08f));

            Material hairMat = hairDark;
            if (profile.Role == NPCRole.SocietyLady || profile.Role == NPCRole.JournalistGuest) hairMat = woodWalnut;
            else if (profile.Role == NPCRole.DoctorGuest) hairMat = GetMat(mats, "ShirtWhite", new Color(0.85f, 0.85f, 0.88f));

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

            // 1. Torso & Upper Clothing
            Material jacketMat = trousersCharcoal;
            if (profile.Role == NPCRole.Receptionist || profile.Role == NPCRole.Concierge || profile.Role == NPCRole.PoliceOfficer) jacketMat = suitNavy;
            else if (profile.Role == NPCRole.HeadChef) jacketMat = shirtWhite;
            else if (profile.Role == NPCRole.HousekeepingMaid) jacketMat = slateBlack;
            else if (profile.Role == NPCRole.MaintenanceEngineer) jacketMat = suitNavy; // Denim
            else if (profile.Role == NPCRole.HotelManager) jacketMat = slateBlack;
            else if (profile.Role == NPCRole.WealthyGuest) jacketMat = woodWalnut; // Tweed
            else if (profile.Role == NPCRole.SocietyLady) jacketMat = tieBurgundy; // Silk gown
            else if (profile.Role == NPCRole.DoctorGuest) jacketMat = woodMahogany; // Wool coat
            else if (profile.Role == NPCRole.JournalistGuest) jacketMat = velvetGold; // Trench coat

            var torso = CreatePart(charRoot.transform, PrimitiveType.Cube, "Torso",
                new Vector3(0f, 1.15f * heightScale, 0f),
                new Vector3(shoulderWidth, 0.65f * heightScale, torsoDepth), jacketMat);

            // Shirt / Vest Inlay
            if (profile.Role != NPCRole.SocietyLady && profile.Role != NPCRole.HeadChef)
            {
                CreatePart(torso.transform, PrimitiveType.Cube, "ShirtV",
                    new Vector3(0f, 0.15f, 0.51f),
                    new Vector3(0.22f, 0.45f, 0.05f), shirtWhite);

                // Tie / Ascot / Bowtie
                Material tieMat = (profile.Role == NPCRole.HotelManager || profile.Role == NPCRole.WealthyGuest) ? tieBurgundy : slateBlack;
                CreatePart(torso.transform, PrimitiveType.Cube, "Necktie",
                    new Vector3(0f, 0.05f, 0.54f),
                    new Vector3(0.08f, 0.38f, 0.04f), tieMat);
            }

            // 2. Neck & Anatomically Sculpted Realistic Head
            CreatePart(charRoot.transform, PrimitiveType.Cylinder, "Neck",
                new Vector3(0f, 1.50f * heightScale, 0f),
                new Vector3(0.14f, 0.10f * heightScale, 0.14f), skinMat);

            var head = CreatePart(charRoot.transform, PrimitiveType.Sphere, "Head",
                new Vector3(0f, 1.68f * heightScale, 0f),
                new Vector3(0.30f, 0.34f, 0.30f), skinMat);

            // Realistic facial anatomy: jaw, cheekbones, eyes, sclera, irises, pupils, eyelids, eyebrows, nose, lips, ears, hair
            BuildRealisticFace(head, profile.Role, isFemale, skinMat, hairMat, eyeWhiteMat, pupilMat, irisMat, lipMat, brassGold);

            // 3. Lower Body (Legs or Full Skirt)
            if (profile.Role == NPCRole.SocietyLady)
            {
                // Flowing Evening Gown Skirt
                CreatePart(charRoot.transform, PrimitiveType.Cylinder, "GownSkirt",
                    new Vector3(0f, 0.48f * heightScale, 0f),
                    new Vector3(0.50f, 0.42f * heightScale, 0.46f), jacketMat);

                // Elegant Legs below evening gown
                var leftLeg = CreatePart(charRoot.transform, PrimitiveType.Cube, "LeftLeg",
                    new Vector3(-0.11f, 0.16f * heightScale, 0f),
                    new Vector3(0.12f, 0.32f * heightScale, 0.14f), slateBlack);
                var rightLeg = CreatePart(charRoot.transform, PrimitiveType.Cube, "RightLeg",
                    new Vector3(0.11f, 0.16f * heightScale, 0f),
                    new Vector3(0.12f, 0.32f * heightScale, 0.14f), slateBlack);

                // Satin Evening Pumps parented to legs
                BuildEveningPumpShoe(leftLeg.transform, true, slateBlack, woodWalnut);
                BuildEveningPumpShoe(rightLeg.transform, false, slateBlack, woodWalnut);
            }
            else if (profile.Role == NPCRole.HousekeepingMaid || profile.Role == NPCRole.Receptionist)
            {
                // A-Line Skirt
                CreatePart(charRoot.transform, PrimitiveType.Cylinder, "Skirt",
                    new Vector3(0f, 0.60f * heightScale, 0f),
                    new Vector3(0.48f, 0.30f * heightScale, 0.42f), jacketMat);

                // Frilled White Maid Apron Over Skirt
                if (profile.Role == NPCRole.HousekeepingMaid)
                {
                    CreatePart(charRoot.transform, PrimitiveType.Cube, "MaidApron",
                        new Vector3(0f, 0.72f * heightScale, 0.16f),
                        new Vector3(0.32f, 0.50f * heightScale, 0.04f), shirtWhite);
                }

                // Legs below skirt
                var leftLeg = CreatePart(charRoot.transform, PrimitiveType.Cube, "LeftLeg",
                    new Vector3(-0.11f, 0.22f * heightScale, 0f),
                    new Vector3(0.14f, 0.45f * heightScale, 0.16f), slateBlack);
                var rightLeg = CreatePart(charRoot.transform, PrimitiveType.Cube, "RightLeg",
                    new Vector3(0.11f, 0.22f * heightScale, 0f),
                    new Vector3(0.14f, 0.45f * heightScale, 0.16f), slateBlack);

                // Polished Leather Shoes parented directly to legs
                BuildWeltedOxfordShoe(leftLeg.transform, true, slateBlack, woodWalnut);
                BuildWeltedOxfordShoe(rightLeg.transform, false, slateBlack, woodWalnut);
            }
            else
            {
                // Tailored Trousers
                Material pantsMat = (profile.Role == NPCRole.HeadChef) ? slateBlack : jacketMat;
                var leftLeg = CreatePart(charRoot.transform, PrimitiveType.Cube, "LeftLeg",
                    new Vector3(-0.14f * (shoulderWidth / 0.52f), 0.45f * heightScale, 0f),
                    new Vector3(0.18f, 0.85f * heightScale, 0.22f), pantsMat);
                var rightLeg = CreatePart(charRoot.transform, PrimitiveType.Cube, "RightLeg",
                    new Vector3(0.14f * (shoulderWidth / 0.52f), 0.45f * heightScale, 0f),
                    new Vector3(0.18f, 0.85f * heightScale, 0.22f), pantsMat);

                // Polished Welted Leather Shoes parented directly to legs so they walk in lockstep
                BuildWeltedOxfordShoe(leftLeg.transform, true, slateBlack, woodWalnut);
                BuildWeltedOxfordShoe(rightLeg.transform, false, slateBlack, woodWalnut);
            }

            // 4. Arms & Articulated Hands
            float armSpacing = shoulderWidth * 0.56f;
            var leftArm = CreatePart(charRoot.transform, PrimitiveType.Cube, "Arm_L",
                new Vector3(-armSpacing, 1.08f * heightScale, 0f),
                new Vector3(0.14f, 0.65f * heightScale, 0.16f), jacketMat);
            var rightArm = CreatePart(charRoot.transform, PrimitiveType.Cube, "Arm_R",
                new Vector3(armSpacing, 1.08f * heightScale, 0f),
                new Vector3(0.14f, 0.65f * heightScale, 0.16f), jacketMat);

            // Articulated Hands with fingers & thumb
            var leftHand = BuildArticulatedHand(leftArm.transform, true, skinMat, shirtWhite);
            var rightHand = BuildArticulatedHand(rightArm.transform, false, skinMat, shirtWhite);

            // 5. Distinct Headwear, Accessories & Signature Handheld Props Per Role
            BuildRoleHeadwearAndProps(charRoot, head, rightHand, profile.Role, heightScale, mats);

            // Clean up child primitive colliders (the root CapsuleCollider handles physics)
            foreach (var c in charRoot.GetComponentsInChildren<Collider>())
            {
                Object.DestroyImmediate(c);
            }

            return charRoot;
        }

        private static void BuildRoleHeadwearAndProps(GameObject charRoot, GameObject head, GameObject rightHand,
            NPCRole role, float heightScale, Dictionary<string, Material> mats)
        {
            Material shirtWhite = GetMat(mats, "ShirtWhite", Color.white);
            Material brassGold = GetMat(mats, "BrassGold", new Color(0.88f, 0.75f, 0.35f));
            Material woodMahogany = GetMat(mats, "WoodMahogany", new Color(0.35f, 0.18f, 0.12f));
            Material slateBlack = GetMat(mats, "FloorSlate", new Color(0.10f, 0.10f, 0.12f));
            Material tieBurgundy = GetMat(mats, "TieBurgundy", new Color(0.55f, 0.12f, 0.16f));
            Material velvetGold = GetMat(mats, "VelvetGold", new Color(0.85f, 0.70f, 0.25f));
            Material woodWalnut = GetMat(mats, "WoodWalnut", new Color(0.28f, 0.16f, 0.10f));
            Material suitNavy = GetMat(mats, "UniformNavy", new Color(0.12f, 0.16f, 0.28f));

            switch (role)
            {
                case NPCRole.Concierge:
                    // Distinct Art Deco Concierge Pillbox / Kepi Hat with Gold Braiding
                    var kepi = CreatePart(head.transform, PrimitiveType.Cylinder, "Concierge_Kepi",
                        new Vector3(0f, 0.44f, 0f), new Vector3(0.95f, 0.22f, 0.95f), suitNavy);
                    CreatePart(kepi.transform, PrimitiveType.Cylinder, "Kepi_GoldBraid",
                        new Vector3(0f, 0.15f, 0f), new Vector3(1.02f, 0.06f, 1.02f), brassGold);
                    CreatePart(kepi.transform, PrimitiveType.Cube, "Kepi_Visor",
                        new Vector3(0f, -0.1f, 0.52f), new Vector3(0.70f, 0.04f, 0.32f), slateBlack);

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
                    // Metropolitan Police Peaked Cap with Brass Crest & Chest Badge
                    var policeCap = CreatePart(head.transform, PrimitiveType.Cylinder, "Police_Cap",
                        new Vector3(0f, 0.46f, 0f), new Vector3(1.00f, 0.22f, 1.00f), suitNavy);
                    CreatePart(policeCap.transform, PrimitiveType.Cube, "Police_Cap_Visor",
                        new Vector3(0f, -0.15f, 0.52f), new Vector3(0.74f, 0.05f, 0.34f), slateBlack);
                    CreatePart(policeCap.transform, PrimitiveType.Cube, "Police_Cap_Crest",
                        new Vector3(0f, 0.15f, 0.48f), new Vector3(0.18f, 0.22f, 0.06f), brassGold);

                    // Brass Police Badge on left chest
                    CreatePart(charRoot.transform, PrimitiveType.Cylinder, "Police_Chest_Badge",
                        new Vector3(-0.14f, 1.24f * heightScale, 0.17f), new Vector3(0.10f, 0.02f, 0.10f), brassGold)
                        .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                    // Handheld Signature: Police Casebook
                    var casebook = CreatePart(rightHand.transform, PrimitiveType.Cube, "Police_Casebook",
                        new Vector3(0f, -0.04f, 0.16f), new Vector3(0.18f, 0.04f, 0.24f), slateBlack);
                    CreatePart(casebook.transform, PrimitiveType.Cube, "Casebook_Pages",
                        new Vector3(0f, 0.4f, 0f), new Vector3(0.85f, 0.5f, 0.85f), shirtWhite);
                    break;

                case NPCRole.HeadChef:
                    // Tall Pleated Chef's Toque Blanche
                    var toqueBase = CreatePart(head.transform, PrimitiveType.Cylinder, "Toque_Band",
                        new Vector3(0f, 0.50f, 0f), new Vector3(0.95f, 0.20f, 0.95f), shirtWhite);
                    CreatePart(toqueBase.transform, PrimitiveType.Cylinder, "Toque_Puff",
                        new Vector3(0f, 1.4f, 0f), new Vector3(1.35f, 1.2f, 1.35f), shirtWhite);

                    // Handheld Signature: Heavy French Kitchen Cleaver
                    var cleaver = CreatePart(rightHand.transform, PrimitiveType.Cube, "Cleaver_Blade",
                        new Vector3(0f, -0.2f, 0.25f), new Vector3(0.04f, 0.32f, 0.20f), shirtWhite);
                    CreatePart(cleaver.transform, PrimitiveType.Cylinder, "Cleaver_Handle",
                        new Vector3(0f, -0.6f, -0.2f), new Vector3(0.8f, 0.6f, 0.8f), woodMahogany);
                    break;

                case NPCRole.HousekeepingMaid:
                    // Frilled Lace Maid Headpiece
                    CreatePart(head.transform, PrimitiveType.Cube, "Maid_LaceCap",
                        new Vector3(0f, 0.48f, -0.1f), new Vector3(0.85f, 0.14f, 0.40f), shirtWhite);

                    // Handheld Signature: Feather Duster
                    var dusterHandle = CreatePart(rightHand.transform, PrimitiveType.Cylinder, "Duster_Handle",
                        new Vector3(0f, 0.1f, 0.2f), new Vector3(0.06f, 0.35f, 0.06f), woodWalnut);
                    CreatePart(dusterHandle.transform, PrimitiveType.Sphere, "Duster_Feathers",
                        new Vector3(0f, 1.1f, 0f), new Vector3(3.2f, 1.8f, 3.2f), shirtWhite);
                    break;

                case NPCRole.MaintenanceEngineer:
                    // Tweed Newsboy Flat Cap
                    var cap = CreatePart(head.transform, PrimitiveType.Cylinder, "FlatCap_Crown",
                        new Vector3(0f, 0.44f, -0.05f), new Vector3(1.15f, 0.15f, 1.15f), slateBlack);
                    CreatePart(cap.transform, PrimitiveType.Cube, "FlatCap_Visor",
                        new Vector3(0f, -0.2f, 0.55f), new Vector3(0.75f, 0.05f, 0.35f), slateBlack);

                    // Handheld Signature: Heavy Pipe Wrench
                    var wrench = CreatePart(rightHand.transform, PrimitiveType.Cube, "PipeWrench_Shaft",
                        new Vector3(0f, 0.1f, 0.25f), new Vector3(0.06f, 0.45f, 0.08f), tieBurgundy);
                    CreatePart(wrench.transform, PrimitiveType.Cube, "Wrench_HookJaw",
                        new Vector3(0f, 0.55f, 0.5f), new Vector3(0.08f, 0.18f, 0.22f), slateBlack);
                    break;

                case NPCRole.HotelManager:
                    // Slicked Dark Hair & Wireframe Spectacles
                    CreatePart(head.transform, PrimitiveType.Cube, "Manager_Hair",
                        new Vector3(0f, 0.42f, -0.05f), new Vector3(0.95f, 0.18f, 0.95f), slateBlack);
                    CreatePart(head.transform, PrimitiveType.Cylinder, "Glasses_Rim_L",
                        new Vector3(-0.25f, 0.1f, 0.48f), new Vector3(0.20f, 0.02f, 0.20f), brassGold);
                    CreatePart(head.transform, PrimitiveType.Cylinder, "Glasses_Rim_R",
                        new Vector3(0.25f, 0.1f, 0.48f), new Vector3(0.20f, 0.02f, 0.20f), brassGold);

                    // Handheld Signature: Leather Executive Folio
                    CreatePart(rightHand.transform, PrimitiveType.Cube, "Executive_Folio",
                        new Vector3(0.1f, 0f, 0.2f), new Vector3(0.08f, 0.38f, 0.28f), woodMahogany);
                    break;

                case NPCRole.WealthyGuest: // Lord Harrington
                    // Aristocratic Silver-White Hair & Gold Monocle & Walking Cane
                    CreatePart(head.transform, PrimitiveType.Cube, "Silver_Hair",
                        new Vector3(0f, 0.44f, -0.05f), new Vector3(1.02f, 0.20f, 1.02f), shirtWhite);
                    CreatePart(head.transform, PrimitiveType.Cylinder, "Gold_Monocle",
                        new Vector3(0.25f, 0.1f, 0.48f), new Vector3(0.22f, 0.02f, 0.22f), brassGold);

                    // Handheld Signature: Brass Lion-Head Walking Cane
                    var cane = CreatePart(rightHand.transform, PrimitiveType.Cylinder, "WalkingCane_Shaft",
                        new Vector3(0.12f, -0.2f, 0.15f), new Vector3(0.05f, 0.65f, 0.05f), slateBlack);
                    CreatePart(cane.transform, PrimitiveType.Sphere, "Cane_LionHead",
                        new Vector3(0f, 1.05f, 0f), new Vector3(2.5f, 1.8f, 2.5f), brassGold);
                    break;

                case NPCRole.SocietyLady: // Madame Valerie
                    // Glamour Waves Hair, Feather Boa, Champagne Coupe
                    CreatePart(head.transform, PrimitiveType.Sphere, "Glamour_Curls",
                        new Vector3(0f, 0.35f, -0.1f), new Vector3(1.1f, 0.8f, 1.1f), woodMahogany);
                    CreatePart(charRoot.transform, PrimitiveType.Cylinder, "Feather_Boa",
                        new Vector3(0f, 1.40f * heightScale, 0f), new Vector3(0.55f, 0.12f, 0.40f), shirtWhite);

                    // Handheld Signature: Champagne Coupe Glass
                    var stem = CreatePart(rightHand.transform, PrimitiveType.Cylinder, "Coupe_Stem",
                        new Vector3(0f, 0.12f, 0.15f), new Vector3(0.03f, 0.18f, 0.03f), brassGold);
                    CreatePart(stem.transform, PrimitiveType.Cylinder, "Coupe_Bowl",
                        new Vector3(0f, 1.0f, 0f), new Vector3(3.5f, 0.4f, 3.5f), brassGold);
                    break;

                case NPCRole.DoctorGuest: // Dr. Sterling
                    // Parted Hair & Physician's Black Leather Gladstone Bag
                    CreatePart(head.transform, PrimitiveType.Cube, "Doc_Hair",
                        new Vector3(0f, 0.42f, -0.05f), new Vector3(0.96f, 0.18f, 0.96f), woodWalnut);

                    // Handheld Signature: Doctor's Bag
                    var docBag = CreatePart(rightHand.transform, PrimitiveType.Cube, "Doctor_Bag",
                        new Vector3(0.15f, -0.2f, 0.05f), new Vector3(0.18f, 0.30f, 0.38f), slateBlack);
                    CreatePart(docBag.transform, PrimitiveType.Cylinder, "Bag_BrassLatch",
                        new Vector3(0f, 0.52f, 0f), new Vector3(0.4f, 0.05f, 0.4f), brassGold);
                    break;

                case NPCRole.JournalistGuest: // Vivian Monroe
                    // 1930s Reporter Fedora with "PRESS" Card & Open Reporter's Notebook
                    var fedora = CreatePart(head.transform, PrimitiveType.Cylinder, "Fedora_Brim",
                        new Vector3(0f, 0.42f, 0.05f), new Vector3(1.30f, 0.05f, 1.30f), woodWalnut);
                    fedora.transform.localRotation = Quaternion.Euler(6f, 0f, -4f);
                    CreatePart(fedora.transform, PrimitiveType.Cylinder, "Fedora_Crown",
                        new Vector3(0f, 2.2f, 0f), new Vector3(0.75f, 2.0f, 0.75f), woodWalnut);
                    // Press Card in Hatband
                    CreatePart(fedora.transform, PrimitiveType.Cube, "Press_Card",
                        new Vector3(0.38f, 2.4f, 0.1f), new Vector3(0.04f, 0.35f, 0.22f), shirtWhite);

                    // Handheld Signature: Reporter's Notebook
                    CreatePart(rightHand.transform, PrimitiveType.Cube, "Reporter_Notebook",
                        new Vector3(0.08f, 0.05f, 0.18f), new Vector3(0.05f, 0.25f, 0.18f), velvetGold);
                    break;

                case NPCRole.Receptionist: // Celeste Moreau
                    // Victory Rolls Coiffure & Ledger Clipboard
                    CreatePart(head.transform, PrimitiveType.Sphere, "Victory_Rolls",
                        new Vector3(0f, 0.40f, -0.05f), new Vector3(1.05f, 0.75f, 1.05f), woodMahogany);
                    CreatePart(charRoot.transform, PrimitiveType.Cube, "SilkScarf",
                        new Vector3(0f, 1.44f * heightScale, 0.12f), new Vector3(0.18f, 0.12f, 0.08f), tieBurgundy);

                    // Handheld Signature: Hotel Reservation Clipboard
                    var clip = CreatePart(rightHand.transform, PrimitiveType.Cube, "Reservation_Clipboard",
                        new Vector3(0.08f, 0.05f, 0.18f), new Vector3(0.04f, 0.34f, 0.24f), woodWalnut);
                    CreatePart(clip.transform, PrimitiveType.Cube, "Ledger_Paper",
                        new Vector3(0.55f, 0f, 0f), new Vector3(0.05f, 0.85f, 0.85f), shirtWhite);
                    break;
            }
        }

        private static void BuildRealisticFace(GameObject head, NPCRole role, bool isFemale,
            Material skinMat, Material hairMat, Material eyeWhiteMat, Material pupilMat,
            Material irisMat, Material lipMat, Material brassMat)
        {
            // 1. Defined Jawline & Chin Contour
            var jaw = CreatePart(head.transform, PrimitiveType.Cube, "Jaw_Chin",
                new Vector3(0f, -0.34f, 0.12f),
                new Vector3(isFemale ? 0.58f : 0.68f, 0.38f, 0.55f), skinMat);
            jaw.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);

            // Left & Right Cheekbones
            CreatePart(head.transform, PrimitiveType.Sphere, "Cheekbone_L",
                new Vector3(-0.36f, -0.06f, 0.32f),
                new Vector3(0.38f, 0.30f, 0.38f), skinMat);
            CreatePart(head.transform, PrimitiveType.Sphere, "Cheekbone_R",
                new Vector3(0.36f, -0.06f, 0.32f),
                new Vector3(0.38f, 0.30f, 0.38f), skinMat);

            // 2. Eyes, Sclera, Iris, Pupils & Eyelids (Left & Right)
            float eyeSpacing = 0.22f;
            float eyeY = 0.12f;
            float eyeZ = 0.44f;

            for (int side = -1; side <= 1; side += 2)
            {
                bool isLeft = side < 0;
                string suffix = isLeft ? "L" : "R";
                float ex = side * eyeSpacing;

                // Eyeball / Sclera
                var eye = CreatePart(head.transform, PrimitiveType.Sphere, $"Eye_Sclera_{suffix}",
                    new Vector3(ex, eyeY, eyeZ),
                    new Vector3(0.16f, 0.14f, 0.15f), eyeWhiteMat);

                // Colored Iris
                var iris = CreatePart(eye.transform, PrimitiveType.Sphere, $"Iris_{suffix}",
                    new Vector3(0f, 0f, 0.40f),
                    new Vector3(0.60f, 0.60f, 0.25f), irisMat);

                // Pupil
                CreatePart(iris.transform, PrimitiveType.Sphere, $"Pupil_{suffix}",
                    new Vector3(0f, 0f, 0.45f),
                    new Vector3(0.50f, 0.50f, 0.30f), pupilMat);

                // Upper Eyelid crease
                CreatePart(head.transform, PrimitiveType.Cube, $"Eyelid_{suffix}",
                    new Vector3(ex, eyeY + 0.08f, eyeZ + 0.02f),
                    new Vector3(0.18f, 0.04f, 0.12f), skinMat);

                // Expressive Sculpted 3D Eyebrow
                var brow = CreatePart(head.transform, PrimitiveType.Cube, $"Eyebrow_{suffix}",
                    new Vector3(ex, eyeY + 0.15f, eyeZ + 0.04f),
                    new Vector3(0.20f, 0.045f, 0.08f), hairMat);
                brow.transform.localRotation = Quaternion.Euler(0f, 0f, isLeft ? -8f : 8f);
            }

            // 3. Anatomical Nose (Bridge, Tip, Nostrils)
            var bridge = CreatePart(head.transform, PrimitiveType.Cube, "Nose_Bridge",
                new Vector3(0f, 0.10f, 0.48f),
                new Vector3(0.09f, 0.24f, 0.12f), skinMat);
            bridge.transform.localRotation = Quaternion.Euler(15f, 0f, 0f);

            var tip = CreatePart(head.transform, PrimitiveType.Sphere, "Nose_Tip",
                new Vector3(0f, -0.04f, 0.54f),
                new Vector3(0.12f, 0.11f, 0.14f), skinMat);

            CreatePart(head.transform, PrimitiveType.Sphere, "Nose_Nostril_L",
                new Vector3(-0.07f, -0.06f, 0.51f),
                new Vector3(0.07f, 0.06f, 0.08f), skinMat);
            CreatePart(head.transform, PrimitiveType.Sphere, "Nose_Nostril_R",
                new Vector3(0.07f, -0.06f, 0.51f),
                new Vector3(0.07f, 0.06f, 0.08f), skinMat);

            // 4. Natural Lips & Philtrum
            CreatePart(head.transform, PrimitiveType.Cube, "Philtrum",
                new Vector3(0f, -0.15f, 0.49f),
                new Vector3(0.06f, 0.08f, 0.06f), skinMat);

            // Upper Vermilion Lip with Cupid's Bow
            var lipUpper = CreatePart(head.transform, PrimitiveType.Cube, "Lip_Upper",
                new Vector3(0f, -0.22f, 0.50f),
                new Vector3(0.22f, 0.055f, 0.08f), lipMat);

            // Lower Lip (Fuller natural contour)
            var lipLower = CreatePart(head.transform, PrimitiveType.Cube, "Lip_Lower",
                new Vector3(0f, -0.29f, 0.48f),
                new Vector3(0.20f, 0.065f, 0.085f), lipMat);

            // 5. Anatomical Ears (Left & Right)
            for (int side = -1; side <= 1; side += 2)
            {
                bool isLeft = side < 0;
                string suffix = isLeft ? "L" : "R";
                float earX = side * 0.52f;
                var ear = CreatePart(head.transform, PrimitiveType.Cylinder, $"Ear_{suffix}",
                    new Vector3(earX, 0.02f, -0.05f),
                    new Vector3(0.08f, 0.26f, 0.16f), skinMat);
                ear.transform.localRotation = Quaternion.Euler(isLeft ? 10f : -10f, 0f, isLeft ? 15f : -15f);

                // Inner helix ridge
                CreatePart(ear.transform, PrimitiveType.Cylinder, $"EarHelix_{suffix}",
                    new Vector3(0f, 0f, 0.1f),
                    new Vector3(0.6f, 0.7f, 0.6f), skinMat);
            }

            // 6. Volumetric Hair Styles & Sideburns
            var hairCrown = CreatePart(head.transform, PrimitiveType.Sphere, "Hair_Crown",
                new Vector3(0f, 0.22f, -0.08f),
                new Vector3(1.04f, 0.90f, 1.05f), hairMat);

            // Sideburns
            CreatePart(head.transform, PrimitiveType.Cube, "Sideburn_L",
                new Vector3(-0.50f, 0.05f, 0.12f),
                new Vector3(0.08f, 0.28f, 0.18f), hairMat);
            CreatePart(head.transform, PrimitiveType.Cube, "Sideburn_R",
                new Vector3(0.50f, 0.05f, 0.12f),
                new Vector3(0.08f, 0.28f, 0.18f), hairMat);

            if (isFemale)
            {
                // Elegant 1930s Curled Waves & Chignon Bun
                CreatePart(head.transform, PrimitiveType.Sphere, "Hair_Chignon",
                    new Vector3(0f, -0.08f, -0.48f),
                    new Vector3(0.55f, 0.45f, 0.40f), hairMat);
                CreatePart(head.transform, PrimitiveType.Cube, "Hair_FingerWaves_Front",
                    new Vector3(0f, 0.42f, 0.26f),
                    new Vector3(0.72f, 0.22f, 0.35f), hairMat);
            }
            else
            {
                // Sophisticated Parted Pompadour
                var pompadour = CreatePart(head.transform, PrimitiveType.Cube, "Hair_Pompadour",
                    new Vector3(0.04f, 0.45f, 0.15f),
                    new Vector3(0.78f, 0.26f, 0.65f), hairMat);
                pompadour.transform.localRotation = Quaternion.Euler(-12f, 8f, -4f);
            }

            // 7. Signature Vintage Facial Hair
            if (role == NPCRole.Concierge)
            {
                // Magnificent French Waxed Handlebar Mustache
                var stacheL = CreatePart(head.transform, PrimitiveType.Cube, "Mustache_Handlebar_L",
                    new Vector3(-0.15f, -0.16f, 0.54f),
                    new Vector3(0.18f, 0.06f, 0.08f), hairMat);
                stacheL.transform.localRotation = Quaternion.Euler(0f, 20f, -25f);

                var stacheR = CreatePart(head.transform, PrimitiveType.Cube, "Mustache_Handlebar_R",
                    new Vector3(0.15f, -0.16f, 0.54f),
                    new Vector3(0.18f, 0.06f, 0.08f), hairMat);
                stacheR.transform.localRotation = Quaternion.Euler(0f, -20f, 25f);
            }
            else if (role == NPCRole.HeadChef)
            {
                // Classic French Chef Mustache
                CreatePart(head.transform, PrimitiveType.Cube, "Chef_Mustache",
                    new Vector3(0f, -0.17f, 0.54f),
                    new Vector3(0.30f, 0.08f, 0.09f), hairMat);
            }
            else if (role == NPCRole.DoctorGuest)
            {
                // Distinguished Van Dyke Mustache & Goatee
                CreatePart(head.transform, PrimitiveType.Cube, "Doctor_Mustache",
                    new Vector3(0f, -0.17f, 0.54f),
                    new Vector3(0.24f, 0.065f, 0.08f), hairMat);
                CreatePart(head.transform, PrimitiveType.Cube, "Doctor_Goatee",
                    new Vector3(0f, -0.38f, 0.48f),
                    new Vector3(0.12f, 0.16f, 0.10f), hairMat);
            }
            else if (role == NPCRole.WealthyGuest)
            {
                // Aristocratic Thin Pencil Mustache
                CreatePart(head.transform, PrimitiveType.Cube, "Pencil_Mustache",
                    new Vector3(0f, -0.17f, 0.54f),
                    new Vector3(0.26f, 0.035f, 0.06f), hairMat);
            }
            else if (role == NPCRole.MaintenanceEngineer)
            {
                // Masculine Shadow Stubble Contour
                CreatePart(head.transform, PrimitiveType.Cube, "Engineer_Stubble",
                    new Vector3(0f, -0.28f, 0.42f),
                    new Vector3(0.55f, 0.28f, 0.35f), hairMat);
            }
        }

        private static GameObject BuildArticulatedHand(Transform arm, bool isLeft, Material skinMat, Material cuffMat)
        {
            string handName = isLeft ? "Hand_L" : "Hand_R";
            float side = isLeft ? -1f : 1f;

            var hand = CreatePart(arm, PrimitiveType.Cube, handName,
                new Vector3(0f, -0.52f, 0f),
                new Vector3(0.80f, 0.28f, 0.85f), skinMat);

            // Wrist Cuff
            CreatePart(hand.transform, PrimitiveType.Cylinder, "Wrist_Cuff",
                new Vector3(0f, 0.52f, 0f),
                new Vector3(1.05f, 0.18f, 1.05f), cuffMat);

            // 4 Articulated Fingers
            float[] lengths = { 0.40f, 0.48f, 0.44f, 0.35f };
            for (int i = 0; i < 4; i++)
            {
                float fx = -0.34f + (i * 0.23f);
                var finger = CreatePart(hand.transform, PrimitiveType.Cube, $"Finger_{i}",
                    new Vector3(fx, -0.55f, 0.20f),
                    new Vector3(0.18f, lengths[i], 0.22f), skinMat);
                finger.transform.localRotation = Quaternion.Euler(15f, 0f, 0f);
            }

            // Opposable Thumb
            var thumb = CreatePart(hand.transform, PrimitiveType.Cube, "Thumb",
                new Vector3(side * -0.48f, -0.15f, 0.15f),
                new Vector3(0.22f, 0.42f, 0.25f), skinMat);
            thumb.transform.localRotation = Quaternion.Euler(20f, side * -35f, side * 22f);

            return hand;
        }

        private static void BuildWeltedOxfordShoe(Transform leg, bool isLeft, Material leatherMat, Material weltMat)
        {
            string name = isLeft ? "Shoe_L" : "Shoe_R";

            // Base Shoe Body (parented to leg, named Shoe_L / Shoe_R as required by unit tests)
            var shoe = CreatePart(leg, PrimitiveType.Cube, name,
                new Vector3(0f, -0.46f, 0.18f),
                new Vector3(1.10f, 0.16f, 1.40f), leatherMat);

            // Elevated Stacked Heel
            CreatePart(shoe.transform, PrimitiveType.Cube, "Shoe_Heel",
                new Vector3(0f, -0.45f, -0.32f),
                new Vector3(0.96f, 0.45f, 0.38f), weltMat);

            // Welted Outsole Rim
            CreatePart(shoe.transform, PrimitiveType.Cube, "Shoe_WeltRim",
                new Vector3(0f, -0.50f, 0.05f),
                new Vector3(1.08f, 0.18f, 1.05f), weltMat);

            // Front Toe Cap (Curved finish)
            CreatePart(shoe.transform, PrimitiveType.Sphere, "Shoe_ToeCap",
                new Vector3(0f, 0.15f, 0.38f),
                new Vector3(0.92f, 0.75f, 0.55f), leatherMat);

            // Shoe Lacing / Buckle
            CreatePart(shoe.transform, PrimitiveType.Cube, "Shoe_Laces",
                new Vector3(0f, 0.52f, 0.05f),
                new Vector3(0.45f, 0.12f, 0.40f), weltMat);
        }

        private static void BuildEveningPumpShoe(Transform leg, bool isLeft, Material satinMat, Material soleMat)
        {
            string name = isLeft ? "Shoe_L" : "Shoe_R";

            var shoe = CreatePart(leg, PrimitiveType.Cube, name,
                new Vector3(0f, -0.46f, 0.18f),
                new Vector3(1.10f, 0.20f, 1.45f), satinMat);

            // Stiletto / Kitten Heel
            CreatePart(shoe.transform, PrimitiveType.Cylinder, "Shoe_Heel",
                new Vector3(0f, -0.55f, -0.35f),
                new Vector3(0.25f, 0.60f, 0.25f), soleMat);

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
                Object.DestroyImmediate(c);
            }

            return root;
        }
    }
}
