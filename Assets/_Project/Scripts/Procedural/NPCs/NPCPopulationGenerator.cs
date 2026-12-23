using System.Collections.Generic;
using UnityEngine;
using TomorrowsCrime.Procedural.Core;
using TomorrowsCrime.Procedural.Hotel;
using TomorrowsCrime.Procedural.Mystery;

namespace TomorrowsCrime.Procedural.NPCs
{
    /// <summary>
    /// Procedural NPC population generator for Meridian House.
    /// Creates a 10-person character ecosystem with realistic hotel roles,
    /// personality profiles, room access permissions, and 20-minute scheduled routines,
    /// plus 3 Police Officers stationed around the active crime scene.
    /// </summary>
    public static class NPCPopulationGenerator
    {
        public static List<NPCProfile> GenerateRoster(SeededRandom rng, List<RoomDefinition> rooms,
            string victimId = null, string culpritId = null, string motive = null, MysteryGroundTruth groundTruth = null)
        {
            var roster = new List<NPCProfile>();

            // 1. Staff Members
            var concierge = new NPCProfile("npc_concierge_pierre", "Concierge Pierre", NPCRole.Concierge, 42, "room_reception")
            {
                BaselinePosition = new Vector3(-1.2f, 0f, 10.0f),
                BaselineRotation = new Vector3(0f, 180f, 0f),
                ModelPrefabPath = "Assets/_Project/Art/Models/NPC_Concierge_Pierre.obj",
                MaterialKey = "UniformNavy",
                Personality = { Sociability = 0.6f, Caution = 0.7f, Curiosity = 0.5f, Honesty = 0.8f },
                PermittedRoomIds = { "room_lobby", "room_reception", "room_dining", "room_corridor_ground", "room_upper_corridor", "room_guest_102" }
            };
            roster.Add(concierge);

            var receptionist = new NPCProfile("npc_receptionist_celeste", "Celeste Moreau", NPCRole.Receptionist, 28, "room_reception")
            {
                BaselinePosition = new Vector3(1.2f, 0f, 10.0f),
                BaselineRotation = new Vector3(0f, 180f, 0f),
                MaterialKey = "UniformNavy",
                Personality = { Sociability = 0.7f, Caution = 0.5f, Curiosity = 0.7f, Honesty = 0.6f },
                PermittedRoomIds = { "room_reception", "room_lobby", "room_staff_office", "room_corridor_ground" }
            };
            roster.Add(receptionist);

            var chef = new NPCProfile("npc_chef_marcel", "Chef Marcel", NPCRole.HeadChef, 51, "room_kitchen")
            {
                BaselinePosition = new Vector3(-17.5f, 0f, 10.0f),
                BaselineRotation = new Vector3(0f, 270f, 0f),
                MaterialKey = "ShirtWhite",
                Personality = { Sociability = 0.4f, Caution = 0.5f, Curiosity = 0.3f, Irritability = 0.8f, Honesty = 0.7f },
                PermittedRoomIds = { "room_kitchen", "room_dining", "room_corridor_ground" }
            };
            roster.Add(chef);

            var maid = new NPCProfile("npc_maid_clara", "Clara Vance", NPCRole.HousekeepingMaid, 24, "room_housekeeping")
            {
                BaselinePosition = new Vector3(10.0f, 5f, -8.5f),
                BaselineRotation = new Vector3(0f, 90f, 0f),
                MaterialKey = "ShirtWhite",
                Personality = { Sociability = 0.5f, Caution = 0.8f, Curiosity = 0.8f, Honesty = 0.5f },
                PermittedRoomIds = { "room_housekeeping", "room_upper_corridor", "room_guest_101", "room_guest_102", "room_guest_103", "room_corridor_ground" }
            };
            roster.Add(maid);

            var engineer = new NPCProfile("npc_engineer_otto", "Otto Krause", NPCRole.MaintenanceEngineer, 47, "room_utility")
            {
                BaselinePosition = new Vector3(21.5f, 0f, -4.0f),
                BaselineRotation = new Vector3(0f, 90f, 0f),
                MaterialKey = "TrousersCharcoal",
                Personality = { Sociability = 0.2f, Caution = 0.6f, Curiosity = 0.5f, Irritability = 0.6f, Honesty = 0.8f },
                PermittedRoomIds = { "room_utility", "room_corridor_ground", "room_kitchen", "room_staff_office" }
            };
            roster.Add(engineer);

            var manager = new NPCProfile("npc_manager_adler", "Julian Adler", NPCRole.HotelManager, 55, "room_staff_office")
            {
                BaselinePosition = new Vector3(21.5f, 0f, 6.5f),
                BaselineRotation = new Vector3(0f, 180f, 0f),
                MaterialKey = "WoodMahogany",
                Personality = { Sociability = 0.5f, Caution = 0.9f, Curiosity = 0.4f, Honesty = 0.4f },
                PermittedRoomIds = { "room_staff_office", "room_reception", "room_lobby", "room_dining", "room_corridor_ground" }
            };
            roster.Add(manager);

            // 2. Hotel Guests
            var harrington = new NPCProfile("npc_lord_harrington", "Lord Harrington", NPCRole.WealthyGuest, 63, "room_guest_101")
            {
                BaselinePosition = new Vector3(2.5f, 5f, 8.5f),
                BaselineRotation = new Vector3(0f, 180f, 0f),
                MaterialKey = "WoodWalnut",
                Personality = { Sociability = 0.6f, Caution = 0.4f, Curiosity = 0.4f, Irritability = 0.7f, Honesty = 0.5f },
                PermittedRoomIds = { "room_guest_101", "room_upper_corridor", "room_dining", "room_lobby", "room_corridor_ground" }
            };
            roster.Add(harrington);

            var valerie = new NPCProfile("npc_madame_valerie", "Madame Valerie", NPCRole.SocietyLady, 36, "room_guest_102")
            {
                BaselinePosition = new Vector3(9.5f, 5f, 8.5f),
                BaselineRotation = new Vector3(0f, 180f, 0f),
                MaterialKey = "CarpetBurgundy",
                Personality = { Sociability = 0.8f, Caution = 0.6f, Curiosity = 0.6f, Honesty = 0.4f },
                PermittedRoomIds = { "room_guest_102", "room_upper_corridor", "room_dining", "room_lobby", "room_corridor_ground" }
            };
            roster.Add(valerie);

            var sterling = new NPCProfile("npc_dr_sterling", "Dr. Sterling", NPCRole.DoctorGuest, 49, "room_guest_103")
            {
                BaselinePosition = new Vector3(2.5f, 5f, -8.5f),
                BaselineRotation = new Vector3(0f, 0f, 0f),
                MaterialKey = "MarbleBlack",
                Personality = { Sociability = 0.4f, Caution = 0.8f, Curiosity = 0.7f, Honesty = 0.9f },
                PermittedRoomIds = { "room_guest_103", "room_upper_corridor", "room_lobby", "room_dining", "room_corridor_ground" }
            };
            roster.Add(sterling);

            var monroe = new NPCProfile("npc_journalist_monroe", "Vivian Monroe", NPCRole.JournalistGuest, 31, "room_lobby")
            {
                BaselinePosition = new Vector3(-3.2f, 0f, -2.5f),
                BaselineRotation = new Vector3(0f, 45f, 0f),
                MaterialKey = "TieBurgundy",
                Personality = { Sociability = 0.9f, Caution = 0.3f, Curiosity = 0.95f, Honesty = 0.5f },
                PermittedRoomIds = { "room_lobby", "room_dining", "room_corridor_ground", "room_reception", "room_upper_corridor" }
            };
            roster.Add(monroe);

            // Assign Victim & Culprit flags if specified by the scenario generator
            if (!string.IsNullOrEmpty(victimId))
            {
                var v = roster.Find(p => p.NpcId == victimId);
                if (v != null) v.IsVictim = true;
            }

            if (!string.IsNullOrEmpty(culpritId))
            {
                var c = roster.Find(p => p.NpcId == culpritId);
                if (c != null)
                {
                    c.IsCulprit = true;
                    c.MotiveDescription = motive ?? "Financial desperation and greed.";
                }
            }

            // 3. Crime Scene Police Officers & Partner Arthur Finch (strictly clear of doorways, furniture, body & player spawn)
            if (groundTruth != null)
            {
                Vector3 bodyPos = groundTruth.CrimeSceneBodyPosition;
                string sceneRoomId = groundTruth.CrimeSceneRoomId ?? "room_guest_102";
                string adjCorridor = bodyPos.y >= 4.0f ? "room_upper_corridor" : "room_corridor_ground";
                RoomDefinition sceneRoom = rooms?.Find(r => r.RoomId == sceneRoomId);
                List<Vector3> doorways = CollectRoomDoorways(sceneRoomId, rooms);
                var occupied = new List<Vector3>
                {
                    GetCrimeScenePlayerSpawnPosition(groundTruth, rooms)
                };

                float y = bodyPos.y;
                Vector3 desiredVance, desiredMiller, desiredHayes, desiredArthur;
                switch (sceneRoomId)
                {
                    case "room_guest_101":
                        desiredArthur = new Vector3(2.55f, y, 6.20f);
                        desiredVance = new Vector3(-2.35f, y, 6.45f);
                        desiredMiller = new Vector3(0.25f, y, 7.25f);
                        desiredHayes = new Vector3(-2.55f, y, 4.35f);
                        break;
                    case "room_guest_102":
                        desiredArthur = new Vector3(12.65f, y, 6.75f);
                        desiredVance = new Vector3(7.45f, y, 6.40f);
                        desiredMiller = new Vector3(10.30f, y, 7.35f);
                        desiredHayes = new Vector3(7.45f, y, 4.35f);
                        break;
                    case "room_staff_office":
                        desiredArthur = new Vector3(21.35f, y, 2.15f);
                        desiredVance = new Vector3(19.10f, y, 6.10f);
                        desiredMiller = new Vector3(23.35f, y, 3.55f);
                        desiredHayes = new Vector3(20.65f, y, 1.15f);
                        break;
                    case "room_utility":
                        desiredArthur = new Vector3(21.65f, y, -2.05f);
                        desiredVance = new Vector3(20.65f, y, -1.25f);
                        desiredMiller = new Vector3(22.05f, y, -5.35f);
                        desiredHayes = new Vector3(18.45f, y, -5.35f);
                        break;
                    default:
                        desiredArthur = bodyPos + new Vector3(1.55f, 0f, 1.05f);
                        desiredVance = bodyPos + new Vector3(-1.45f, 0f, 0.55f);
                        desiredMiller = bodyPos + new Vector3(1.45f, 0f, 0.25f);
                        desiredHayes = bodyPos + new Vector3(-1.05f, 0f, -1.15f);
                        break;
                }

                Vector3 vancePos = ResolveSafeCrimeScenePosition(desiredVance, sceneRoom, doorways, bodyPos, occupied);
                occupied.Add(vancePos);
                Vector3 millerPos = ResolveSafeCrimeScenePosition(desiredMiller, sceneRoom, doorways, bodyPos, occupied);
                occupied.Add(millerPos);
                Vector3 hayesPos = ResolveSafeCrimeScenePosition(desiredHayes, sceneRoom, doorways, bodyPos, occupied);
                occupied.Add(hayesPos);
                Vector3 arthurPos = ResolveSafeCrimeScenePosition(desiredArthur, sceneRoom, doorways, bodyPos, occupied);
                occupied.Add(arthurPos);

                var vance = new NPCProfile("npc_police_vance", "Inspector Vance", NPCRole.PoliceOfficer, 46, sceneRoomId)
                {
                    BaselinePosition = vancePos,
                    BaselineRotation = FaceHorizontalTarget(vancePos, bodyPos),
                    MaterialKey = "UniformNavy",
                    Personality = { Sociability = 0.7f, Caution = 0.9f, Curiosity = 0.9f, Honesty = 1.0f },
                    PermittedRoomIds = { sceneRoomId, adjCorridor, "room_lobby" }
                };
                roster.Add(vance);

                var miller = new NPCProfile("npc_police_miller", "Officer Miller", NPCRole.PoliceOfficer, 34, sceneRoomId)
                {
                    BaselinePosition = millerPos,
                    BaselineRotation = FaceHorizontalTarget(millerPos, bodyPos),
                    MaterialKey = "UniformNavy",
                    Personality = { Sociability = 0.6f, Caution = 0.85f, Curiosity = 0.8f, Honesty = 1.0f },
                    PermittedRoomIds = { sceneRoomId, adjCorridor, "room_lobby" }
                };
                roster.Add(miller);

                var hayes = new NPCProfile("npc_police_hayes", "Officer Hayes", NPCRole.PoliceOfficer, 29, sceneRoomId)
                {
                    BaselinePosition = hayesPos,
                    BaselineRotation = FaceHorizontalTarget(hayesPos, bodyPos),
                    MaterialKey = "UniformNavy",
                    Personality = { Sociability = 0.8f, Caution = 0.75f, Curiosity = 0.7f, Honesty = 1.0f },
                    PermittedRoomIds = { sceneRoomId, adjCorridor, "room_lobby" }
                };
                roster.Add(hayes);

                // 4. Detective's Scotland Yard Investigative Partner (Balanced Cluedo Guide & Companion)
                var arthur = new NPCProfile("npc_assistant_arthur", "Arthur Finch", NPCRole.DetectiveAssistant, 32, sceneRoomId)
                {
                    BaselinePosition = arthurPos,
                    BaselineRotation = FaceHorizontalTarget(arthurPos, bodyPos),
                    MaterialKey = "WoodWalnut",
                    Personality = { Sociability = 0.85f, Caution = 0.80f, Curiosity = 0.95f, Honesty = 1.0f },
                    PermittedRoomIds = { sceneRoomId, adjCorridor, "room_lobby", "room_reception", "room_upper_corridor" }
                };
                roster.Add(arthur);
            }

            return roster;
        }

        public static List<Vector3> CollectRoomDoorways(string roomId, List<RoomDefinition> rooms)
        {
            var doorways = new List<Vector3>();
            if (string.IsNullOrEmpty(roomId) || rooms == null) return doorways;

            for (int i = 0; i < rooms.Count; i++)
            {
                var r = rooms[i];
                if (r?.Connections == null) continue;
                for (int j = 0; j < r.Connections.Count; j++)
                {
                    var conn = r.Connections[j];
                    if (conn == null) continue;
                    if (conn.FromRoomId == roomId || conn.ToRoomId == roomId)
                    {
                        doorways.Add(conn.WorldPosition);
                    }
                }
            }

            return doorways;
        }

        public static Vector3 GetCrimeScenePlayerSpawnPosition(MysteryGroundTruth groundTruth, List<RoomDefinition> rooms)
        {
            if (groundTruth == null) return Vector3.zero;

            Vector3 bodyPos = groundTruth.CrimeSceneBodyPosition;
            string sceneRoomId = groundTruth.CrimeSceneRoomId ?? "room_guest_102";
            RoomDefinition sceneRoom = rooms?.Find(r => r.RoomId == sceneRoomId);
            List<Vector3> doorways = CollectRoomDoorways(sceneRoomId, rooms);
            float y = bodyPos.y;

            Vector3 desired = sceneRoomId switch
            {
                "room_guest_101" => new Vector3(-1.35f, y, 4.65f),
                "room_guest_102" => new Vector3(11.65f, y, 5.00f),
                "room_staff_office" => new Vector3(18.60f, y, 1.35f),
                "room_utility" => new Vector3(18.65f, y, -1.65f),
                _ => bodyPos + new Vector3(0.65f, 0f, -1.40f)
            };

            Vector3 safe = ResolveSafeCrimeScenePosition(desired, sceneRoom, doorways, bodyPos, null,
                minDoorClearance: 2.25f, minBodyClearance: 1.15f, minOccupiedClearance: 0.90f, wallMargin: 0.78f);
            safe.y = bodyPos.y + 0.12f;
            return safe;
        }

        private static List<Bounds> GetCrimeSceneFurnitureExclusions(RoomDefinition room)
        {
            var exclusions = new List<Bounds>();
            if (room == null) return exclusions;

            const float pad = 0.35f;
            void AddXZ(float minX, float maxX, float minZ, float maxZ)
            {
                var center = new Vector3((minX + maxX) * 0.5f, room.Bounds.center.y, (minZ + maxZ) * 0.5f);
                var size = new Vector3((maxX - minX) + pad * 2f, 4.0f, (maxZ - minZ) + pad * 2f);
                exclusions.Add(new Bounds(center, size));
            }

            switch (room.RoomId)
            {
                case "room_guest_101":
                    AddXZ(1.5f, 4.2f, 8.1f, 10.9f);   // Bed
                    AddXZ(4.0f, 5.4f, 4.9f, 6.7f);    // Writing desk
                    AddXZ(4.0f, 5.6f, 3.3f, 4.3f);    // Armoire
                    AddXZ(-4.0f, -0.5f, 8.3f, 11.0f); // En-suite bathroom
                    break;
                case "room_guest_102":
                    AddXZ(11.5f, 14.2f, 8.1f, 10.9f); // Bed
                    AddXZ(14.0f, 15.4f, 4.9f, 6.7f);  // Writing desk
                    AddXZ(14.0f, 15.6f, 3.3f, 4.3f);  // Armoire
                    AddXZ(6.0f, 9.5f, 8.3f, 11.0f);   // En-suite bathroom
                    AddXZ(8.5f, 10.3f, 4.0f, 5.4f);   // Dressing vanity
                    break;
                case "room_staff_office":
                    AddXZ(20.1f, 22.9f, 4.1f, 5.9f);  // Executive desk
                    AddXZ(20.8f, 22.2f, 5.9f, 7.1f);  // Chair
                    AddXZ(24.0f, 25.6f, 1.3f, 2.7f);  // Safe
                    AddXZ(24.0f, 25.6f, 5.4f, 6.6f);  // Filing cabinet
                    break;
                case "room_utility":
                    AddXZ(22.9f, 25.1f, -5.1f, -2.9f); // Steam boiler
                    AddXZ(18.6f, 21.4f, -7.6f, -6.0f); // Workbench
                    break;
            }

            return exclusions;
        }

        public static Vector3 ResolveSafeCrimeScenePosition(
            Vector3 desiredPos,
            RoomDefinition room,
            List<Vector3> doorways,
            Vector3 bodyPos,
            List<Vector3> occupiedPositions,
            float minDoorClearance = 2.25f,
            float minBodyClearance = 1.15f,
            float minOccupiedClearance = 1.00f,
            float wallMargin = 0.78f)
        {
            float y = bodyPos.y;
            Vector3 candidateDesired = new Vector3(desiredPos.x, y, desiredPos.z);
            List<Bounds> exclusions = GetCrimeSceneFurnitureExclusions(room);

            if (IsSafeCrimeSceneCandidate(candidateDesired, room, doorways, bodyPos, occupiedPositions, exclusions,
                    minDoorClearance, minBodyClearance, minOccupiedClearance, wallMargin, out _))
            {
                return candidateDesired;
            }

            if (room == null)
            {
                return PushClearOfDoorwaysXZ(candidateDesired, doorways, minDoorClearance);
            }

            float minX = room.Bounds.min.x + wallMargin;
            float maxX = room.Bounds.max.x - wallMargin;
            float minZ = room.Bounds.min.z + wallMargin;
            float maxZ = room.Bounds.max.z - wallMargin;

            // Pass 1: Strict clearances; Pass 2: Gently relax body/occupied spacing while strictly preserving doorway clearance & bounds.
            for (int pass = 0; pass < 2; pass++)
            {
                float doorReq = pass == 0 ? minDoorClearance : Mathf.Max(2.20f, minDoorClearance - 0.05f);
                float bodyReq = pass == 0 ? minBodyClearance : Mathf.Min(minBodyClearance, 0.95f);
                float occReq = pass == 0 ? minOccupiedClearance : Mathf.Min(minOccupiedClearance, 0.85f);

                bool found = false;
                Vector3 best = candidateDesired;
                float bestDistSq = float.MaxValue;
                float bestDoorDist = -1f;

                for (float x = minX; x <= maxX + 0.001f; x += 0.35f)
                {
                    for (float z = minZ; z <= maxZ + 0.001f; z += 0.35f)
                    {
                        var p = new Vector3(x, y, z);
                        if (!IsSafeCrimeSceneCandidate(p, room, doorways, bodyPos, occupiedPositions, exclusions,
                                doorReq, bodyReq, occReq, wallMargin, out float minDoorDist))
                        {
                            continue;
                        }

                        float dx = p.x - candidateDesired.x;
                        float dz = p.z - candidateDesired.z;
                        float distSq = dx * dx + dz * dz;
                        if (!found || distSq < bestDistSq - 0.0001f ||
                            (Mathf.Abs(distSq - bestDistSq) <= 0.0001f && minDoorDist > bestDoorDist))
                        {
                            found = true;
                            best = p;
                            bestDistSq = distSq;
                            bestDoorDist = minDoorDist;
                        }
                    }
                }

                if (found) return best;
            }

            Vector3 clamped = new Vector3(
                Mathf.Clamp(candidateDesired.x, minX, maxX),
                y,
                Mathf.Clamp(candidateDesired.z, minZ, maxZ));
            return PushClearOfDoorwaysXZ(clamped, doorways, Mathf.Max(2.20f, minDoorClearance));
        }

        private static bool IsSafeCrimeSceneCandidate(
            Vector3 pos,
            RoomDefinition room,
            List<Vector3> doorways,
            Vector3 bodyPos,
            List<Vector3> occupiedPositions,
            List<Bounds> exclusions,
            float minDoorClearance,
            float minBodyClearance,
            float minOccupiedClearance,
            float wallMargin,
            out float closestDoorDist)
        {
            closestDoorDist = float.MaxValue;

            if (room != null)
            {
                if (pos.x < room.Bounds.min.x + wallMargin || pos.x > room.Bounds.max.x - wallMargin ||
                    pos.z < room.Bounds.min.z + wallMargin || pos.z > room.Bounds.max.z - wallMargin)
                {
                    return false;
                }
            }

            if (doorways != null)
            {
                for (int i = 0; i < doorways.Count; i++)
                {
                    float d = HorizontalDistance(pos, doorways[i]);
                    if (d < closestDoorDist) closestDoorDist = d;
                    if (d < minDoorClearance) return false;
                }
            }

            if (HorizontalDistance(pos, bodyPos) < minBodyClearance) return false;

            if (occupiedPositions != null)
            {
                for (int i = 0; i < occupiedPositions.Count; i++)
                {
                    if (HorizontalDistance(pos, occupiedPositions[i]) < minOccupiedClearance) return false;
                }
            }

            if (exclusions != null)
            {
                for (int i = 0; i < exclusions.Count; i++)
                {
                    var b = exclusions[i];
                    if (pos.x >= b.min.x && pos.x <= b.max.x && pos.z >= b.min.z && pos.z <= b.max.z)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static Vector3 PushClearOfDoorwaysXZ(Vector3 pos, List<Vector3> doorways, float clearance)
        {
            if (doorways == null) return pos;
            for (int i = 0; i < doorways.Count; i++)
            {
                Vector3 delta = new Vector3(pos.x - doorways[i].x, 0f, pos.z - doorways[i].z);
                float dist = delta.magnitude;
                if (dist < clearance)
                {
                    Vector3 dir = dist > 0.001f ? (delta / dist) : Vector3.forward;
                    pos.x = doorways[i].x + dir.x * clearance;
                    pos.z = doorways[i].z + dir.z * clearance;
                }
            }
            return pos;
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static Vector3 FaceHorizontalTarget(Vector3 from, Vector3 target)
        {
            Vector3 dir = new Vector3(target.x - from.x, 0f, target.z - from.z);
            if (dir.sqrMagnitude < 0.001f) return Vector3.zero;
            return new Vector3(0f, Quaternion.LookRotation(dir.normalized, Vector3.up).eulerAngles.y, 0f);
        }

        public static Dictionary<string, NPCRoutinePlan> GenerateRoutines(List<NPCProfile> roster, SeededRandom rng, MysteryGroundTruth groundTruth = null, List<RoomDefinition> rooms = null)
        {
            var plans = new Dictionary<string, NPCRoutinePlan>();
            List<RoomDefinition> resolvedRooms = rooms;
            if (resolvedRooms == null && groundTruth != null)
            {
                resolvedRooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            }

            foreach (var npc in roster)
            {
                // Victim is deceased at the crime scene and does not walk a living routine
                if (npc.IsVictim) continue;

                var plan = new NPCRoutinePlan(npc.NpcId);

                switch (npc.Role)
                {
                    case NPCRole.Concierge:
                        plan.AddActivity("WaitAtPost", "room_reception", new Vector3(-1.2f, 0f, 10.0f), 0f, 70f, null, "Guarding reception counter and key cubbies.");
                        plan.AddActivity("PatrolLobby", "room_lobby", new Vector3(0f, 0f, 2.0f), 70f, 140f, null, "Inspecting central lobby and coat rack.");
                        plan.AddActivity("CheckTransport", "room_corridor_ground", new Vector3(10.0f, 0f, 0f), 140f, 210f, null, "Inspecting east transport hub and elevator station.");
                        plan.AddActivity("StationAtLobby", "room_reception", new Vector3(-1.2f, 0f, 10.0f), 210f, 300f, null, "Stationed behind reception desk overseeing front hall.");
                        break;

                    case NPCRole.Receptionist:
                        plan.AddActivity("DutyAtDesk", "room_reception", new Vector3(1.2f, 0f, 10.0f), 0f, 90f, null, "Managing guest ledger at reception desk.");
                        plan.AddActivity("ConsultManager", "room_staff_office", new Vector3(19.0f, 0f, 3.5f), 90f, 170f, null, "Delivering registration records to the manager's office.");
                        plan.AddActivity("VisitBar", "room_bar_lounge", new Vector3(-3.0f, 0f, -9.0f), 170f, 230f, null, "Fetching water and checking on bar patrons.");
                        plan.AddActivity("DutyAtDesk", "room_reception", new Vector3(1.2f, 0f, 10.0f), 230f, 300f, null, "Stationed behind front counter sorting mail.");
                        break;

                    case NPCRole.HeadChef:
                        plan.AddActivity("PrepKitchen", "room_kitchen", new Vector3(-16.0f, 0f, 10.0f), 0f, 80f, null, "Prepping midnight broth at commercial cooking range.");
                        plan.AddActivity("CheckPantry", "room_kitchen", new Vector3(-12.0f, 0f, 11.5f), 80f, 160f, null, "Inventorying spice shelf and pantry stores.");
                        plan.AddActivity("ServeDining", "room_dining", new Vector3(-14.0f, 0f, 1.5f), 160f, 230f, null, "Checking dining banquet tables and clearing service ware.");
                        plan.AddActivity("PrepKitchen", "room_kitchen", new Vector3(-16.0f, 0f, 10.0f), 230f, 300f, null, "Sharpening knives and prepping morning breakfast menu.");
                        break;

                    case NPCRole.HousekeepingMaid:
                        plan.AddActivity("OrganizeLinens", "room_housekeeping", new Vector3(10.0f, 5f, -7.0f), 0f, 75f, null, "Folding clean towels on housekeeping service rack.");
                        plan.AddActivity("TurnDown101", "room_guest_101", new Vector3(2.0f, 5f, 7.0f), 75f, 150f, null, "Turn-down service and fluffing pillows in Suite 101.");
                        plan.AddActivity("DustLibrary", "room_library", new Vector3(-8.0f, 5f, 2.0f), 150f, 225f, null, "Dusting reading tables in the Grand Library archive.");
                        plan.AddActivity("CorridorSweep", "room_upper_corridor", new Vector3(4.0f, 5f, 0f), 225f, 300f, null, "Sweeping carpet on the second-floor gallery.");
                        break;

                    case NPCRole.MaintenanceEngineer:
                        plan.AddActivity("MonitorBoiler", "room_utility", new Vector3(21.0f, 0f, -5.0f), 0f, 75f, null, "Checking boiler pressure in utility room.");
                        plan.AddActivity("CheckBreakers", "room_utility", new Vector3(23.5f, 0f, -3.0f), 75f, 150f, null, "Inspecting electrical breaker panel.");
                        plan.AddActivity("InspectLiftGears", "room_corridor_ground", new Vector3(11.0f, 0f, 1.0f), 150f, 225f, null, "Checking freight lift gears and elevator pulleys.");
                        plan.AddActivity("WorkbenchWork", "room_utility", new Vector3(21.0f, 0f, -2.5f), 225f, 300f, null, "Filing replacement brass fittings at utility workbench.");
                        break;

                    case NPCRole.HotelManager:
                        plan.AddActivity("ReviewAccounts", "room_staff_office", new Vector3(21.5f, 0f, 4.5f), 0f, 100f, null, "Auditing secret financial safe and invoices behind executive desk.");
                        plan.AddActivity("InspectDining", "room_dining", new Vector3(-13.5f, 0f, -2.0f), 100f, 170f, null, "Inspecting dining hall presentation and wine inventory.");
                        plan.AddActivity("LobbyAppearance", "room_lobby", new Vector3(2.0f, 0f, 1.5f), 170f, 235f, null, "Observing midnight operations in the main lobby by the fireplace.");
                        plan.AddActivity("LockOfficeSafe", "room_staff_office", new Vector3(23.5f, 0f, 2.0f), 235f, 300f, null, "Locking office safe and filing confidential papers.");
                        break;

                    case NPCRole.WealthyGuest:
                        plan.AddActivity("InRoomWriting", "room_guest_101", new Vector3(1.5f, 5f, 8.5f), 0f, 85f, null, "Drafting will and business telegram at writing desk in Suite 101.");
                        plan.AddActivity("LibraryReading", "room_library", new Vector3(-10.0f, 5f, 0f), 85f, 160f, null, "Studying historical genealogies in Grand Library armchair.");
                        plan.AddActivity("ChessContemplation", "room_card_room", new Vector3(-10.0f, 5f, 9.5f), 160f, 230f, null, "Contemplating a chess problem in the card room.");
                        plan.AddActivity("RetireToRoom", "room_guest_101", new Vector3(1.5f, 5f, 8.5f), 230f, 300f, null, "Resting in Suite 101 and checking pocket watch.");
                        break;

                    case NPCRole.SocietyLady:
                        plan.AddActivity("VanityPreparation", "room_guest_102", new Vector3(12.0f, 5f, 7.5f), 0f, 80f, null, "Fixing jewelry and applying French perfume at Suite 102 vanity.");
                        plan.AddActivity("PoetryBrowsing", "room_library", new Vector3(-6.0f, 5f, 1.0f), 80f, 155f, null, "Browsing rare poetry volumes in the Grand Library archway.");
                        plan.AddActivity("BalconyView", "room_guest_102", new Vector3(11.0f, 5f, 9.5f), 155f, 225f, null, "Looking out into the foggy midnight air on Suite 102 balcony.");
                        plan.AddActivity("SuiteRelaxation", "room_guest_102", new Vector3(10.0f, 5f, 6.5f), 225f, 300f, null, "Sipping champagne at Suite 102 salon table.");
                        break;

                    case NPCRole.DoctorGuest:
                        plan.AddActivity("ReadingJournal", "room_guest_103", new Vector3(2.0f, 5f, -7.5f), 0f, 90f, null, "Reading medical toxicology treatise under Suite 103 bedside lamp.");
                        plan.AddActivity("ResearchArchive", "room_library", new Vector3(-12.0f, 5f, -3.0f), 90f, 165f, null, "Consulting botanical pharmacology records in the library archive.");
                        plan.AddActivity("GalleryWalk", "room_upper_corridor", new Vector3(5.0f, 5f, 0f), 165f, 230f, null, "Pacing the upper gallery corridor for midnight exercise.");
                        plan.AddActivity("ReturnToRoom", "room_guest_103", new Vector3(2.0f, 5f, -7.5f), 230f, 300f, null, "Packing apothecary vials into physician's Gladstone bag.");
                        break;

                    case NPCRole.JournalistGuest:
                        plan.AddActivity("LobbyEavesdrop", "room_lobby", new Vector3(-4.0f, 0f, -2.5f), 0f, 80f, null, "Sitting in lobby lounge pretending to read newspaper while eavesdropping.");
                        plan.AddActivity("CorridorStalk", "room_corridor_ground", new Vector3(10.0f, 0f, 2.0f), 80f, 150f, null, "Loitering near manager's office taking shorthand notes.");
                        plan.AddActivity("BarInquiries", "room_bar_lounge", new Vector3(-5.5f, 0f, -9.5f), 150f, 220f, null, "Sipping gin at the Golden Quill bar and questioning patrons.");
                        plan.AddActivity("LobbyWatch", "room_lobby", new Vector3(3.0f, 0f, -2.0f), 220f, 300f, null, "Watching reception desk from fireplace armchair for suspicious exchanges.");
                        break;

                    case NPCRole.PoliceOfficer:
                        {
                            Vector3 bp = groundTruth != null ? groundTruth.CrimeSceneBodyPosition : npc.BaselinePosition;
                            string sr = groundTruth != null && !string.IsNullOrEmpty(groundTruth.CrimeSceneRoomId) ? groundTruth.CrimeSceneRoomId : npc.AssignedRoomId;
                            RoomDefinition sceneRoom = resolvedRooms?.Find(r => r.RoomId == sr);
                            List<Vector3> doorways = CollectRoomDoorways(sr, resolvedRooms);

                            Vector3 p1 = ResolveSafeCrimeScenePosition(npc.BaselinePosition, sceneRoom, doorways, bp, null);
                            Vector3 rawP2 = bp + (npc.NpcId.Contains("vance") ? new Vector3(-1.35f, 0f, 0.90f) : npc.NpcId.Contains("miller") ? new Vector3(1.15f, 0f, 1.05f) : new Vector3(-1.15f, 0f, -0.55f));
                            Vector3 rawP3 = bp + (npc.NpcId.Contains("vance") ? new Vector3(-0.35f, 0f, 1.45f) : npc.NpcId.Contains("miller") ? new Vector3(-1.05f, 0f, 1.25f) : new Vector3(-1.45f, 0f, 0.35f));

                            Vector3 p2 = ResolveSafeCrimeScenePosition(rawP2, sceneRoom, doorways, bp, null);
                            Vector3 p3 = ResolveSafeCrimeScenePosition(rawP3, sceneRoom, doorways, bp, null);

                            plan.AddActivity("SecurePerimeter", sr, p1, 0f, 300f, null, "Inspecting forensic markers around the victim's body.");
                            plan.AddActivity("LogEvidence", sr, p2, 300f, 600f, null, "Recording crime scene measurements and photographing traces.");
                            plan.AddActivity("CheckEntry", sr, p3, 600f, 900f, null, "Examining evidence perimeter and securing the crime scene.");
                            plan.AddActivity("SecurePerimeter", sr, p1, 900f, 1200f, null, "Maintaining crime scene perimeter and briefing the detective.");
                        }
                        break;

                    case NPCRole.DetectiveAssistant:
                        {
                            string sr = groundTruth != null && !string.IsNullOrEmpty(groundTruth.CrimeSceneRoomId) ? groundTruth.CrimeSceneRoomId : npc.AssignedRoomId;
                            plan.AddActivity("AssistChief", sr, npc.BaselinePosition, 0f, 1200f, null, "Taking case notes beside the crime scene and ready to assist the Chief Detective.");
                        }
                        break;
                }

                plans[npc.NpcId] = plan;
            }

            return plans;
        }
    }
}
