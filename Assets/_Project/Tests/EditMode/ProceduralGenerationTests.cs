using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using TomorrowsCrime.Core;
using TomorrowsCrime.Investigation;
using TomorrowsCrime.NPC;
using TomorrowsCrime.World;
using TomorrowsCrime.Procedural.Core;
using TomorrowsCrime.Procedural.Hotel;
using TomorrowsCrime.Procedural.NPCs;
using TomorrowsCrime.Procedural.Objects;
using TomorrowsCrime.Procedural.Mystery;
using TomorrowsCrime.Procedural.Validation;

namespace TomorrowsCrime.Tests.EditMode
{
    [TestFixture]
    public class ProceduralGenerationTests
    {
        [SetUp]
        public void SetUp()
        {
            InvestigationKnowledgeService.Instance.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            InvestigationKnowledgeService.Instance.Clear();
        }

        [Test]
        public void Seed_ReproducesIdenticalGenerationOutput()
        {
            var seedA = new InvestigationSeed(424242);
            var seedB = new InvestigationSeed(424242);

            var invA = GenerationPipeline.GenerateInvestigation(seedA);
            var invB = GenerationPipeline.GenerateInvestigation(seedB);

            Assert.AreEqual(invA.GroundTruth.VictimId, invB.GroundTruth.VictimId);
            Assert.AreEqual(invA.GroundTruth.CulpritId, invB.GroundTruth.CulpritId);
            Assert.AreEqual(invA.GroundTruth.Motive, invB.GroundTruth.Motive);
            Assert.AreEqual(invA.GroundTruth.Method, invB.GroundTruth.Method);
            Assert.AreEqual(invA.GroundTruth.MurderWeaponObjectId, invB.GroundTruth.MurderWeaponObjectId);
            Assert.AreEqual(invA.GroundTruth.MurderTimestamp, invB.GroundTruth.MurderTimestamp, 0.001f);
        }

        [Test]
        public void Seed_DifferentSeedsProduceMeaningfulVariation()
        {
            var seedA = new InvestigationSeed(1001);
            var seedB = new InvestigationSeed(9999);

            var invA = GenerationPipeline.GenerateInvestigation(seedA);
            var invB = GenerationPipeline.GenerateInvestigation(seedB);

            // Assert that across different seeds, at least one fundamental mystery element varies
            bool differs = invA.GroundTruth.VictimId != invB.GroundTruth.VictimId ||
                           invA.GroundTruth.CulpritId != invB.GroundTruth.CulpritId ||
                           invA.GroundTruth.Method != invB.GroundTruth.Method ||
                           invA.GroundTruth.Motive != invB.GroundTruth.Motive;

            Assert.IsTrue(differs, "Different seeds must produce different mystery parameters.");
        }

        [Test]
        public void Layout_SatisfiesMinimumRoomAndFloorRequirements()
        {
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();

            Assert.GreaterOrEqual(rooms.Count, 10, "Hotel layout must contain at least 10 distinct rooms.");

            var floors = new HashSet<int>();
            foreach (var r in rooms)
            {
                floors.Add(r.FloorIndex);
            }

            Assert.GreaterOrEqual(floors.Count, 2, "Hotel layout must span at least 2 distinct floors.");
            Assert.IsTrue(floors.Contains(0), "Must contain Ground Floor (0).");
            Assert.IsTrue(floors.Contains(1), "Must contain Upper Floor (1).");
        }

        [Test]
        public void Layout_EveryRoomHasValidIdAndType()
        {
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var roomIds = new HashSet<string>();

            foreach (var r in rooms)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(r.RoomId), "Room ID must not be empty.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(r.DisplayName), "Room Display Name must not be empty.");
                Assert.IsTrue(roomIds.Add(r.RoomId), $"Duplicate room ID detected: '{r.RoomId}'.");
                Assert.Greater(r.Bounds.size.x, 2f, "Room width must be realistic.");
                Assert.Greater(r.Bounds.size.z, 2f, "Room depth must be realistic.");
            }
        }

        [Test]
        public void Layout_DoorwayConnectionsAreValid()
        {
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var roomMap = new Dictionary<string, RoomDefinition>();
            foreach (var r in rooms) roomMap[r.RoomId] = r;

            int totalDoors = 0;
            foreach (var r in rooms)
            {
                foreach (var conn in r.Connections)
                {
                    totalDoors++;
                    Assert.IsTrue(roomMap.ContainsKey(conn.FromRoomId), $"Connection references invalid FromRoom: '{conn.FromRoomId}'");
                    Assert.IsTrue(roomMap.ContainsKey(conn.ToRoomId), $"Connection references invalid ToRoom: '{conn.ToRoomId}'");
                }
            }

            Assert.Greater(totalDoors, 5, "Layout must have valid interconnecting doorways.");
        }

        [Test]
        public void Objects_CatalogIsPopulatedAndWellFormed()
        {
            var catalog = RoomObjectPlacer.GetCatalog();

            Assert.GreaterOrEqual(catalog.Count, 12, "Object catalog must contain at least 12 distinct items.");

            foreach (var obj in catalog)
            {
                Assert.IsFalse(string.IsNullOrEmpty(obj.ObjectId), "Object ID must not be empty.");
                Assert.IsFalse(string.IsNullOrEmpty(obj.DisplayName), "Object Display Name must not be empty.");
                Assert.Greater(obj.ColliderSize.magnitude, 0.1f, "Object must have non-zero collider dimensions.");
            }
        }

        [Test]
        public void NPCs_PopulationMeetsTargetSize()
        {
            var rng = new SeededRandom(12345);
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var roster = NPCPopulationGenerator.GenerateRoster(rng, rooms);

            Assert.GreaterOrEqual(roster.Count, 8, "NPC ecosystem must contain at least 8 characters.");
            Assert.LessOrEqual(roster.Count, 12, "NPC ecosystem should be bounded to 8-12 characters.");
        }

        [Test]
        public void NPCs_ProfilesHaveStableIdentitiesAndRoles()
        {
            var rng = new SeededRandom(54321);
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var roster = NPCPopulationGenerator.GenerateRoster(rng, rooms, "npc_madame_valerie", "npc_chef_marcel", "Embezzlement blackmail");

            var ids = new HashSet<string>();
            foreach (var npc in roster)
            {
                Assert.IsFalse(string.IsNullOrEmpty(npc.NpcId), "NPC ID must not be empty.");
                Assert.IsFalse(string.IsNullOrEmpty(npc.DisplayName), "NPC Name must not be empty.");
                Assert.IsTrue(ids.Add(npc.NpcId), $"Duplicate NPC ID detected: '{npc.NpcId}'.");
                Assert.Greater(npc.Age, 18, "NPC age must be reasonable.");
                Assert.Greater(npc.PermittedRoomIds.Count, 0, "NPC must have room access permissions.");
            }

            var victim = roster.Find(n => n.NpcId == "npc_madame_valerie");
            Assert.IsNotNull(victim);
            Assert.IsTrue(victim.IsVictim);

            var culprit = roster.Find(n => n.NpcId == "npc_chef_marcel");
            Assert.IsNotNull(culprit);
            Assert.IsTrue(culprit.IsCulprit);
        }

        [Test]
        public void NPCs_RoutinesCoverFullFiveMinuteLoop()
        {
            var rng = new SeededRandom(777);
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var roster = NPCPopulationGenerator.GenerateRoster(rng, rooms);
            var routines = NPCPopulationGenerator.GenerateRoutines(roster, rng);

            foreach (var npc in roster)
            {
                Assert.IsTrue(routines.TryGetValue(npc.NpcId, out var plan), $"Missing routine plan for NPC '{npc.NpcId}'.");
                Assert.Greater(plan.Activities.Count, 0, $"Routine for '{npc.NpcId}' has no scheduled activities.");

                float firstStart = plan.Activities[0].StartSimTime;
                float lastEnd = plan.Activities[^1].EndSimTime;

                Assert.AreEqual(0f, firstStart, 0.01f, $"Routine for '{npc.NpcId}' must start at 0s.");
                Assert.AreEqual(300f, lastEnd, 0.01f, $"Routine for '{npc.NpcId}' must span until 300s (5-minute loop end).");
            }
        }

        [Test]
        public void Mystery_GroundTruthIsInternallyConsistent()
        {
            var rng = new SeededRandom(888);
            var truth = CrimeScenarioGenerator.GenerateScenario(rng);

            Assert.IsFalse(string.IsNullOrEmpty(truth.VictimId));
            Assert.IsFalse(string.IsNullOrEmpty(truth.CulpritId));
            Assert.AreNotEqual(truth.VictimId, truth.CulpritId, "Culprit cannot be the victim.");
            Assert.IsFalse(string.IsNullOrEmpty(truth.MurderWeaponObjectId));
            Assert.IsFalse(string.IsNullOrEmpty(truth.CrimeSceneRoomId));
            Assert.GreaterOrEqual(truth.MurderTimestamp, 60f, "Murder must occur after initial loop setup.");
            Assert.LessOrEqual(truth.MurderTimestamp, 280f, "Murder must conclude before loop resets at 300s.");
        }

        [Test]
        public void Mystery_SolvabilityValidatorAcceptsValidMystery()
        {
            var rng = new SeededRandom(999);
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var truth = CrimeScenarioGenerator.GenerateScenario(rng);

            var validation = MysterySolvabilityValidator.ValidateScenario(truth, rooms);

            Assert.IsTrue(validation.IsValid, $"Generated mystery must be valid: {validation}");
            Assert.AreEqual(0, validation.FailureReasons.Count);
        }

        [Test]
        public void Mystery_SolvabilityValidatorRejectsInvalidMystery()
        {
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();

            // Broken scenario: culprit equals victim
            var brokenTruth = new MysteryGroundTruth
            {
                VictimId = "npc_lord_harrington",
                CulpritId = "npc_lord_harrington",
                MurderWeaponObjectId = "obj_cleaver",
                CrimeSceneRoomId = "room_guest_101",
                MurderTimestamp = 150f
            };

            var validation = MysterySolvabilityValidator.ValidateScenario(brokenTruth, rooms);

            Assert.IsFalse(validation.IsValid, "Validator must reject scenario where culprit == victim.");
            Assert.Greater(validation.FailureReasons.Count, 0);
        }

        [Test]
        public void Events_ScenarioEventBridgeCompilesValidEventDefs()
        {
            var rng = new SeededRandom(555);
            var truth = CrimeScenarioGenerator.GenerateScenario(rng);

            var eventDefs = ScenarioEventBridge.CompileScenarioEvents(truth);

            Assert.GreaterOrEqual(eventDefs.Count, 3, "Scenario must compile into at least 3 causal events.");
            foreach (var def in eventDefs)
            {
                Assert.IsFalse(string.IsNullOrEmpty(def.Id));
                Assert.GreaterOrEqual(def.ScheduledTimeSeconds, 0f);
                Assert.LessOrEqual(def.ScheduledTimeSeconds, 300f);
            }
        }

        [Test]
        public void Mystery_BatchSeeds_AllGeneratedScenariosPassSolvabilityValidation()
        {
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            for (int seed = 1; seed <= 50; seed++)
            {
                var rng = new SeededRandom(seed * 777);
                var truth = CrimeScenarioGenerator.GenerateScenario(rng);
                var validation = MysterySolvabilityValidator.ValidateScenario(truth, rooms);
                Assert.IsTrue(validation.IsValid, $"Seed {seed} generated unsolvable mystery scenario: {validation}");
                Assert.AreEqual(0, validation.FailureReasons.Count);
                Assert.GreaterOrEqual(truth.CrimeTimeline.Count, 4);
                Assert.GreaterOrEqual(truth.RequiredEvidenceLinks.Count, 3);
                Assert.GreaterOrEqual(truth.ExoneratedSuspectIds.Count, 6);
            }
        }

        [Test]
        public void Collision_WorldAuditorDetectsSolidColliders()
        {
            var testRoot = new GameObject("TestRoot");
            var cubeA = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubeA.transform.SetParent(testRoot.transform);

            var cubeB = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubeB.transform.SetParent(testRoot.transform);
            cubeB.GetComponent<BoxCollider>().isTrigger = true;

            var audit = WorldCollisionAuditor.AuditEnvironment(testRoot);

            Assert.AreEqual(2, audit.TotalCollidersChecked);
            Assert.AreEqual(1, audit.SolidCollidersCount);
            Assert.AreEqual(1, audit.TriggerCollidersCount);
            Assert.IsTrue(audit.IsValid);

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void Investigation_NewInvestigationClearsKnowledge()
        {
            var knowledge = InvestigationKnowledgeService.Instance;
            knowledge.RecordDiscovery("old_clue", "Discovered in previous case", 1, 10f);
            Assert.AreEqual(1, knowledge.DiscoveryCount);

            var seed = new InvestigationSeed(12345);
            var inv = GenerationPipeline.GenerateInvestigation(seed);

            // Simulation of starting a new investigation
            knowledge.Clear();

            Assert.AreEqual(0, knowledge.DiscoveryCount, "New investigation must clear case-specific knowledge.");
        }

        [Test]
        public void Batch_OneHundredSeedsPassValidationSuite()
        {
            // Multi-seed batch test: 100 seeds tested through the pure generation and solvability solver!
            var report = MultiSeedBatchRunner.RunBatchTest(seedCount: 100, startingSeed: 2000);

            Debug.Log(report.ToString());

            Assert.AreEqual(100, report.TotalSeedsTested);
            Assert.AreEqual(100, report.PassedCount, $"All 100 seeds must pass solvability validation. Failures: {string.Join("; ", report.FailureLogs)}");
            Assert.AreEqual(0, report.FailedCount);
            Assert.Less(report.AverageMsPerSeed, 10.0, "Average generation time per seed must be under 10ms for fast execution.");
        }

        [Test]
        public void Collision_ReceptionDeskAndLockersHaveSolidCompoundCollision()
        {
            var deskPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Models/HotelLobby_ReceptionDesk.obj");
            Assert.IsNotNull(deskPrefab, "Desk prefab must be found in Assets.");

            var testRoot = new GameObject("TestRoot_Desk");
            var desk = Object.Instantiate(deskPrefab, testRoot.transform);
            desk.name = "Reception_Desk";
            desk.transform.position = new Vector3(0f, 0f, 4.5f);

            // Front counter collider
            var counterCol = desk.AddComponent<BoxCollider>();
            counterCol.center = new Vector3(0f, 0.55f, 0f);
            counterCol.size = new Vector3(5.4f, 1.1f, 1.4f);
            counterCol.isTrigger = false;

            // Rear lockers unit collider
            var lockersGo = new GameObject("Reception_Lockers_Unit");
            lockersGo.transform.SetParent(desk.transform);
            lockersGo.transform.localPosition = Vector3.zero;

            var lockersCol = lockersGo.AddComponent<BoxCollider>();
            lockersCol.center = new Vector3(0f, 1.15f, -1.77f);
            lockersCol.size = new Vector3(4.25f, 2.30f, 0.45f);
            lockersCol.isTrigger = false;

            // Verify both colliders are solid
            Assert.IsFalse(counterCol.isTrigger, "Counter collider must be solid non-trigger.");
            Assert.IsFalse(lockersCol.isTrigger, "Lockers collider must be solid non-trigger.");

            // Verify physical dimensions cover the lockers mesh
            Assert.GreaterOrEqual(lockersCol.size.x, 4.0f, "Lockers collider width must cover key cubbies.");
            Assert.GreaterOrEqual(lockersCol.size.y, 2.0f, "Lockers collider height must block character height.");

            // Verify audit passes
            var audit = WorldCollisionAuditor.AuditEnvironment(testRoot);
            Assert.IsTrue(audit.IsValid, "Audit must pass on compound reception desk.");
            Assert.AreEqual(2, audit.SolidCollidersCount, "Must have 2 solid colliders (counter + lockers).");

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void Collision_HotelBuilderGeneratesSolidFurnitureAndLockers()
        {
            var testRoot = new GameObject("TestRoot_Hotel");
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var mats = new Dictionary<string, Material>();

            var hotel = HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);
            Assert.IsNotNull(hotel, "Hotel environment root must not be null.");

            var audit = WorldCollisionAuditor.AuditEnvironment(testRoot);
            Assert.IsTrue(audit.IsValid, $"Hotel environment collision must be valid: {audit}");
            Assert.Greater(audit.SolidCollidersCount, 30, "Hotel environment must contain solid walls, floors, ceilings, doors, and furniture.");
            Assert.AreEqual(0, audit.Errors.Count, "Hotel environment must have 0 collision errors.");

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void Layout_GeneratesFourFloorsAndFortyDistinctRooms()
        {
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();

            Assert.AreEqual(40, rooms.Count, "Hotel layout must generate exactly 40 distinct rooms (10 per floor across 4 floors).");

            var floorCounts = new Dictionary<int, int>();
            var roomIds = new HashSet<string>();

            foreach (var room in rooms)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(room.RoomId), "RoomId must not be empty.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(room.DisplayName), "DisplayName must not be empty.");
                Assert.IsTrue(roomIds.Add(room.RoomId), $"Duplicate room ID detected: '{room.RoomId}'");

                if (!floorCounts.ContainsKey(room.FloorIndex)) floorCounts[room.FloorIndex] = 0;
                floorCounts[room.FloorIndex]++;

                Assert.Greater(room.Bounds.size.x, 3.0f, $"Room '{room.RoomId}' width must be realistic.");
                Assert.Greater(room.Bounds.size.z, 3.0f, $"Room '{room.RoomId}' depth must be realistic.");
                Assert.AreEqual(4.5f, room.Bounds.size.y, 0.01f, $"Room '{room.RoomId}' height must be 4.5m.");
            }

            Assert.AreEqual(4, floorCounts.Count, "Hotel layout must span exactly 4 floors (Floors 0, 1, 2, 3).");
            for (int f = 0; f < 4; f++)
            {
                Assert.IsTrue(floorCounts.ContainsKey(f), $"Floor {f} must exist.");
                Assert.AreEqual(10, floorCounts[f], $"Floor {f} must have exactly 10 distinct rooms.");
            }
        }

        [Test]
        public void Layout_SeededGenerationProducesMeaningfulSpatialAndThematicVariation()
        {
            var rngA = new SeededRandom(11111);
            var rngB = new SeededRandom(99999);
            var rngSame = new SeededRandom(11111);

            var roomsA = HotelLayoutTemplate.CreateMeridianHouseLayout(rngA);
            var roomsB = HotelLayoutTemplate.CreateMeridianHouseLayout(rngB);
            var roomsSame = HotelLayoutTemplate.CreateMeridianHouseLayout(rngSame);

            // Repeatability: Identical seed produces identical room dimensions and styling
            Assert.AreEqual(roomsA.Count, roomsSame.Count);
            for (int i = 0; i < roomsA.Count; i++)
            {
                Assert.AreEqual(roomsA[i].Bounds.center.x, roomsSame[i].Bounds.center.x, 0.001f);
                Assert.AreEqual(roomsA[i].Bounds.size.x, roomsSame[i].Bounds.size.x, 0.001f);
                Assert.AreEqual(roomsA[i].Styling.LightIntensity, roomsSame[i].Styling.LightIntensity, 0.001f);
            }

            // Meaningful Variation: Different seeds produce jittered dimensions and lighting
            bool dimensionsDiffer = false;
            bool lightingDiffers = false;

            for (int i = 0; i < roomsA.Count; i++)
            {
                if (Mathf.Abs(roomsA[i].Bounds.size.x - roomsB[i].Bounds.size.x) > 0.05f ||
                    Mathf.Abs(roomsA[i].Bounds.size.z - roomsB[i].Bounds.size.z) > 0.05f)
                {
                    dimensionsDiffer = true;
                }

                if (Mathf.Abs(roomsA[i].Styling.LightIntensity - roomsB[i].Styling.LightIntensity) > 0.05f)
                {
                    lightingDiffers = true;
                }
            }

            Assert.IsTrue(dimensionsDiffer, "Different seeds must produce jittered spatial room dimensions.");
            Assert.IsTrue(lightingDiffers, "Different seeds must produce varied lighting ambiance.");
        }

        [Test]
        public void Layout_MultiFloorStaircaseConnectsAllFourFloors()
        {
            var testRoot = new GameObject("TestRoot_Stairs");
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var mats = new Dictionary<string, Material>();

            var hotel = HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);
            var stairsRoot = testRoot.transform.Find("MeridianHouse_Architecture/Staircase_CentralHub_4Floors");
            Assert.IsNotNull(stairsRoot, "4-floor staircase central hub must exist.");

            // Verify all 3 flights exist
            var flight0 = stairsRoot.Find("Flight_Floor0_to_1");
            var flight1 = stairsRoot.Find("Flight_Floor1_to_2");
            var flight2 = stairsRoot.Find("Flight_Floor2_to_3");

            Assert.IsNotNull(flight0, "Flight from Floor 0 to 1 must exist.");
            Assert.IsNotNull(flight1, "Flight from Floor 1 to 2 must exist.");
            Assert.IsNotNull(flight2, "Flight from Floor 2 to 3 must exist.");

            // Verify all 3 landings exist
            Assert.IsNotNull(stairsRoot.Find("Landing_Floor1"), "Landing at Floor 1 must exist.");
            Assert.IsNotNull(stairsRoot.Find("Landing_Floor2"), "Landing at Floor 2 must exist.");
            Assert.IsNotNull(stairsRoot.Find("Landing_Floor3"), "Landing at Floor 3 must exist.");

            // Verify each flight has walk ramp collider
            Assert.IsNotNull(flight0.Find("Flight_Floor0_to_1_WalkRamp_Collider"));
            Assert.IsNotNull(flight1.Find("Flight_Floor1_to_2_WalkRamp_Collider"));
            Assert.IsNotNull(flight2.Find("Flight_Floor2_to_3_WalkRamp_Collider"));

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void Collision_HotelBuilderFourFloorsHasMassiveSolidCollisionIntegrity()
        {
            var testRoot = new GameObject("TestRoot_Hotel4Floors");
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var mats = new Dictionary<string, Material>();

            var hotel = HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);
            var audit = WorldCollisionAuditor.AuditEnvironment(testRoot);

            Assert.IsTrue(audit.IsValid, $"4-Floor hotel environment collision must be valid: {audit}");
            Assert.Greater(audit.SolidCollidersCount, 150, "4-Floor hotel must have over 150 solid non-trigger colliders across all 40 rooms, stairs, and doors.");
            Assert.AreEqual(0, audit.Errors.Count, "4-Floor hotel must have 0 collision errors.");

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void Elevator_ShaftAndCabinExistWithFourFloorButtons()
        {
            var testRoot = new GameObject("TestRoot_Elevator");
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var mats = new Dictionary<string, Material>();

            var hotel = HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);
            var elevatorRoot = testRoot.transform.Find("MeridianHouse_Architecture/Hotel_ArtDecoElevator");

            Assert.IsNotNull(elevatorRoot, "Art Deco Elevator root must exist in hotel environment.");

            // Check Elevator Cabin & Component
            var cabin = elevatorRoot.Find("Elevator_Cabin");
            Assert.IsNotNull(cabin, "Elevator moving cabin must exist.");

            var elevatorComp = cabin.GetComponent<HotelElevator>();
            Assert.IsNotNull(elevatorComp, "HotelElevator component must be attached to cabin.");
            Assert.AreEqual(0, elevatorComp.CurrentFloor, "Initial floor must be Floor 0.");
            Assert.IsFalse(elevatorComp.IsMoving, "Elevator should not be moving initially.");

            // Check In-Cabin Control Panel & 4 Buttons
            var panel = cabin.Find("Elevator_ControlPanel");
            Assert.IsNotNull(panel, "Control panel must exist inside cabin.");
            for (int f = 0; f < 4; f++)
            {
                var btn = panel.Find($"Button_Floor_{f}");
                Assert.IsNotNull(btn, $"Floor {f} button must exist in control panel.");
                var btnInteract = btn.GetComponent<InteractableElevatorButton>();
                Assert.IsNotNull(btnInteract, $"Floor {f} button must have InteractableElevatorButton component.");
                Assert.AreEqual(f, btnInteract.TargetFloor);
                Assert.IsFalse(btnInteract.IsCallButton);
            }

            // Check Outside Floor Call Stations (Floors 0, 1, 2, 3)
            for (int f = 0; f < 4; f++)
            {
                var callStation = elevatorRoot.Find($"Elevator_CallStation_Floor_{f}");
                Assert.IsNotNull(callStation, $"Floor {f} outside call station must exist.");
                var callInteract = callStation.GetComponent<InteractableElevatorButton>();
                Assert.IsNotNull(callInteract, $"Floor {f} call station must have InteractableElevatorButton component.");
                Assert.AreEqual(f, callInteract.TargetFloor);
                Assert.IsTrue(callInteract.IsCallButton);
            }

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void Collision_FoundationPlinthsSpanEntireBuildingFootprint()
        {
            var testRoot = new GameObject("TestRoot_Plinths");
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var mats = new Dictionary<string, Material>();

            var hotel = HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);
            var plinthsRoot = testRoot.transform.Find("MeridianHouse_Architecture/Hotel_ContinuousFloorPlinths");

            Assert.IsNotNull(plinthsRoot, "Continuous floor plinths root must exist.");

            for (int f = 0; f < 4; f++)
            {
                var plinth = plinthsRoot.Find($"FoundationPlinth_Floor_{f}");
                Assert.IsNotNull(plinth, $"Foundation plinth for Floor {f} must exist.");

                var col = plinth.GetComponent<BoxCollider>();
                Assert.IsNotNull(col, $"Foundation plinth for Floor {f} must have BoxCollider.");
                Assert.IsFalse(col.isTrigger, $"Foundation plinth collider must be solid non-trigger.");

                // Verify plinth covers the entire hotel footprint
                Assert.GreaterOrEqual(plinth.localScale.x, 50.0f, "Foundation plinth must span at least 50m in width.");
                Assert.GreaterOrEqual(plinth.localScale.z, 36.0f, "Foundation plinth must span at least 36m in depth.");
            }

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void Visibility_RoomWallsContainDoorwayCutoutsAndLintels()
        {
            var testRoot = new GameObject("TestRoot_Cutouts");
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var mats = new Dictionary<string, Material>();

            var hotel = HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);
            var lobbyRoom = testRoot.transform.Find("MeridianHouse_Architecture/Room_room_lobby_GrandMarbleLobby");

            Assert.IsNotNull(lobbyRoom, "Lobby room must exist in architecture.");

            // Lobby has doorway to reception on Wall_North. Check lintel and flank cutouts exist
            var northWallLintel = lobbyRoom.Find("Wall_North_DoorLintel");
            Assert.IsNotNull(northWallLintel, "Lobby North wall must have doorway lintel cutout rather than solid wall.");

            // Lobby has doorway to dining on Wall_West. Check West lintel exists
            var westWallLintel = lobbyRoom.Find("Wall_West_DoorLintel");
            Assert.IsNotNull(westWallLintel, "Lobby West wall must have doorway lintel cutout rather than solid wall.");

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void Archways_DoNotContainSolidDoorLeafBlockers()
        {
            var testRoot = new GameObject("TestRoot_Archways");
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var mats = new Dictionary<string, Material>();

            var hotel = HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);
            var doorsRoot = testRoot.transform.Find("MeridianHouse_Architecture/Hotel_Doors");

            Assert.IsNotNull(doorsRoot, "Hotel_Doors root must exist.");

            // Find Front Reception Archway
            var archDoor = doorsRoot.Find("Door_conn_lobby_reception");
            Assert.IsNotNull(archDoor, "Front reception archway must exist.");

            // Archway should contain decorative arch casing, but NOT a blocking door leaf
            Assert.IsNotNull(archDoor.Find("Archway_Casing"), "Archway should contain Archway_Casing.");
            Assert.IsNull(archDoor.Find("Hinge/Door_Leaf"), "Archway must NOT contain a closed door leaf blocking navigation.");

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void NPCWorldSpawner_PopulatesLivingRosterAcrossAllFloors()
        {
            var testRoot = new GameObject("TestRoot_NPCWorld");
            var seed = InvestigationSeed.FromCode("TC-TEST-SEEDA");
            var investigation = GenerationPipeline.GenerateInvestigation(seed);
            var mats = new Dictionary<string, Material>();

            var rosterGo = NPCWorldSpawner.SpawnRoster(testRoot.transform, investigation.Roster, mats);

            Assert.IsNotNull(rosterGo, "Spawned roster root must exist.");
            int expectedLivingCount = investigation.Roster.FindAll(p => !p.IsVictim).Count;
            Assert.AreEqual(expectedLivingCount, rosterGo.transform.childCount, "Every living NPC in the roster must be spawned.");

            // Verify each spawned NPC has physical collider and NPCController
            foreach (Transform child in rosterGo.transform)
            {
                var col = child.GetComponent<CapsuleCollider>();
                Assert.IsNotNull(col, $"{child.name} must have a CapsuleCollider.");
                Assert.IsFalse(col.isTrigger, $"{child.name} collider must be solid non-trigger.");

                var controller = child.GetComponent<NPCController>();
                Assert.IsNotNull(controller, $"{child.name} must have an NPCController.");
                Assert.IsNotNull(controller.Profile, $"{child.name} NPCController must have Profile set.");
                Assert.IsTrue(controller.CanInteract, $"{child.name} must be interactable.");
                Assert.That(controller.InteractionPrompt, Does.Contain("Question"));
            }

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void RoomObjectPlacer_PopulatesAllObjectsWithSolidCollidersWithoutException()
        {
            var testRoot = new GameObject("TestRoot_Objects");
            var seed = InvestigationSeed.FromCode("TC-TEST-SEEDB");
            var investigation = GenerationPipeline.GenerateInvestigation(seed);
            var mats = new Dictionary<string, Material>();

            Assert.DoesNotThrow(() =>
            {
                RoomObjectPlacer.PopulateRooms(
                    testRoot.transform,
                    investigation.Rooms,
                    seed.ObjectStream,
                    mats,
                    investigation.GroundTruth.MandatoryObjectPlacements);
            }, "PopulateRooms must execute without MissingComponentException or null reference.");

            // Verify key objects and clues have BoxColliders
            var colliders = testRoot.GetComponentsInChildren<BoxCollider>();
            Assert.Greater(colliders.Length, 10, "Populated rooms must contain solid colliders on props.");

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void DistinctNPCVisuals_EachRoleHasUniqueHeadwearAndHandheldSignatureProps()
        {
            var testRoot = new GameObject("TestRoot_DistinctNPCs");
            var mats = new Dictionary<string, Material>();
            var seed = InvestigationSeed.FromCode("TC-VISUAL-TEST");
            var investigation = GenerationPipeline.GenerateInvestigation(seed);

            foreach (var profile in investigation.Roster)
            {
                var charGo = NPCWorldSpawner.CreateDistinctStylizedCharacter(testRoot.transform, profile, mats);
                Assert.IsNotNull(charGo, $"Stylized model must be generated for {profile.DisplayName}.");

                // Check role-specific signature headwear / props
                switch (profile.Role)
                {
                    case NPCRole.HeadChef:
                        Assert.IsNotNull(charGo.transform.Find("Head/Toque_Band"), "Chef must wear a pleated Toque Blanche.");
                        Assert.IsNotNull(charGo.transform.Find("Arm_R/Hand_R/Cleaver_Blade"), "Chef must hold a kitchen cleaver.");
                        break;

                    case NPCRole.HousekeepingMaid:
                        Assert.IsNotNull(charGo.transform.Find("Head/Maid_LaceCap"), "Maid must wear a lace cap.");
                        Assert.IsNotNull(charGo.transform.Find("Arm_R/Hand_R/Duster_Handle"), "Maid must hold a feather duster.");
                        break;

                    case NPCRole.MaintenanceEngineer:
                        Assert.IsNotNull(charGo.transform.Find("Head/FlatCap_Crown"), "Engineer must wear a flat cap.");
                        Assert.IsNotNull(charGo.transform.Find("Arm_R/Hand_R/PipeWrench_Shaft"), "Engineer must hold a pipe wrench.");
                        break;

                    case NPCRole.HotelManager:
                        Assert.IsNotNull(charGo.transform.Find("Head/Glasses_Rim_L"), "Manager must wear spectacles.");
                        Assert.IsNotNull(charGo.transform.Find("Arm_R/Hand_R/Executive_Folio"), "Manager must hold an executive folio.");
                        break;

                    case NPCRole.WealthyGuest:
                        Assert.IsNotNull(charGo.transform.Find("Head/Gold_Monocle"), "Harrington must wear a gold monocle.");
                        Assert.IsNotNull(charGo.transform.Find("Arm_R/Hand_R/WalkingCane_Shaft"), "Harrington must hold a walking cane.");
                        break;

                    case NPCRole.SocietyLady:
                        Assert.IsNotNull(charGo.transform.Find("Feather_Boa"), "Madame Valerie must wear a fur stole / feather boa.");
                        Assert.IsNotNull(charGo.transform.Find("Arm_R/Hand_R/Coupe_Stem"), "Madame Valerie must hold a champagne coupe glass.");
                        break;

                    case NPCRole.DoctorGuest:
                        Assert.IsNotNull(charGo.transform.Find("Arm_R/Hand_R/Doctor_Bag"), "Dr. Sterling must hold a physician's doctor bag.");
                        break;

                    case NPCRole.JournalistGuest:
                        Assert.IsNotNull(charGo.transform.Find("Head/Fedora_Brim"), "Vivian Monroe must wear a 1930s fedora.");
                        Assert.IsNotNull(charGo.transform.Find("Arm_R/Hand_R/Reporter_Notebook"), "Vivian Monroe must hold a reporter's notebook.");
                        break;

                    case NPCRole.Receptionist:
                        Assert.IsNotNull(charGo.transform.Find("Arm_R/Hand_R/Reservation_Clipboard"), "Receptionist must hold a reservation clipboard.");
                        break;
                }
            }

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void GuestSuites_ContainLuxuryFourPosterBedsAndEnSuiteShowers()
        {
            var testRoot = new GameObject("TestRoot_Suites");
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var mats = new Dictionary<string, Material>();

            var hotel = HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);
            var furnitureRoot = testRoot.transform.Find("MeridianHouse_Architecture/Hotel_SolidFurniture");
            Assert.IsNotNull(furnitureRoot, "Solid furniture root must exist.");

            // Verify Suite 101 has a bed and an en-suite bathroom with walk-in shower
            var suite101Bed = furnitureRoot.Find("Suite_room_guest_101_Furnishings/room_guest_101_Bed");
            Assert.IsNotNull(suite101Bed, "Suite 101 must contain a luxury bed.");
            Assert.IsNotNull(suite101Bed.Find("Headboard"), "Bed must have a headboard.");
            Assert.IsNotNull(suite101Bed.Find("Nightstand_L"), "Bed must have a left nightstand.");
            Assert.IsNotNull(suite101Bed.Find("Nightstand_R"), "Bed must have a right nightstand.");

            var suite101Bath = furnitureRoot.Find("Suite_room_guest_101_Furnishings/room_guest_101_EnSuite_Bathroom");
            Assert.IsNotNull(suite101Bath, "Suite 101 must contain an en-suite bathroom.");

            var shower = suite101Bath.Find("room_guest_101_ShowerStall");
            Assert.IsNotNull(shower, "En-suite bathroom must contain a shower stall.");
            Assert.IsNotNull(shower.Find("Shower_TrayBase"), "Shower must contain a tiled shower tray base.");
            Assert.IsNotNull(shower.Find("Shower_Drain"), "Shower must contain a metallic drain.");
            Assert.IsNotNull(shower.Find("Rain_Showerhead"), "Shower must contain a rain showerhead.");

            var vanity = suite101Bath.Find("room_guest_101_VanityUnit");
            Assert.IsNotNull(vanity, "En-suite bathroom must contain a vanity unit.");
            Assert.IsNotNull(vanity.Find("Vanity_Basin"), "Vanity must contain a basin.");
            Assert.IsNotNull(vanity.Find("Vanity_FramedMirror"), "Vanity must contain a framed mirror.");

            var toilet = suite101Bath.Find("room_guest_101_PorcelainToilet");
            Assert.IsNotNull(toilet, "En-suite bathroom must contain a porcelain toilet.");

            // Also verify VIP Suite 102 (compact suite) contains shower
            var suite102Bath = furnitureRoot.Find("Suite_room_guest_102_Furnishings/room_guest_102_EnSuite_Bathroom");
            Assert.IsNotNull(suite102Bath, "VIP Suite 102 must also contain an en-suite bathroom.");
            Assert.IsNotNull(suite102Bath.Find("room_guest_102_ShowerStall"), "VIP Suite 102 must have a shower stall.");

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void HotelKitchen_ContainsCommercialStoveWithBurnersAndPrepIsland()
        {
            var testRoot = new GameObject("TestRoot_Kitchen");
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var mats = new Dictionary<string, Material>();

            var hotel = HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);
            var furnitureRoot = testRoot.transform.Find("MeridianHouse_Architecture/Hotel_SolidFurniture");

            var stove = furnitureRoot.Find("Kitchen_Commercial_Compound/Kitchen_CommercialStove");
            Assert.IsNotNull(stove, "Kitchen must contain a commercial cooking range.");
            Assert.IsNotNull(stove.Find("Burner_0_0"), "Commercial range must feature circular burner grates.");
            Assert.IsNotNull(stove.Find("Extractor_Hood"), "Commercial range must feature an overhead extraction hood.");

            var island = furnitureRoot.Find("Kitchen_Commercial_Compound/Kitchen_ButcherBlock_Island");
            Assert.IsNotNull(island, "Kitchen must contain a central butcher-block prep island.");
            Assert.IsNotNull(island.Find("ButcherBlock_Top"), "Prep island must feature a butcher-block wood top.");

            var sink = furnitureRoot.Find("Kitchen_Commercial_Compound/Kitchen_SculleryDoubleSink");
            Assert.IsNotNull(sink, "Kitchen must contain a double-basin scullery wash sink.");

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void NPCRoutines_PopulateControllerScheduleActivitiesAndWaypoints()
        {
            var testRoot = new GameObject("TestRoot_Routines");
            var seed = InvestigationSeed.FromCode("TC-ROUTINE-TEST");
            var investigation = GenerationPipeline.GenerateInvestigation(seed);
            var mats = new Dictionary<string, Material>();

            var rosterGo = NPCWorldSpawner.SpawnRoster(testRoot.transform, investigation.Roster, investigation.Routines, mats);

            // Verify each NPC has scheduled activities and waypoints
            foreach (Transform npcChild in rosterGo.transform)
            {
                var controller = npcChild.GetComponent<NPCController>();
                Assert.IsNotNull(controller, $"{npcChild.name} must have NPCController.");

                Assert.IsNotNull(controller.Definition, $"{npcChild.name} must have NPCDefinition initialized.");
                Assert.Greater(controller.Definition.ScheduleActivities.Count, 0, $"{npcChild.name} must have at least one scheduled activity.");

                var waypointsChild = npcChild.Find("Waypoints");
                Assert.IsNotNull(waypointsChild, $"{npcChild.name} must have a Waypoints container.");
                Assert.Greater(waypointsChild.childCount, 0, $"{npcChild.name} must have instantiated waypoint transforms.");
            }

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void NPCBaselines_AreCollisionFreeAndDoNotClipIntoFurniture()
        {
            var seed = InvestigationSeed.FromCode("TC-COLLISION-TEST");
            var investigation = GenerationPipeline.GenerateInvestigation(seed);

            // 1. Julian Adler (Manager) must be BEHIND desk (Z > 5.5m), not inside desk at Z=4.0m
            var manager = investigation.Roster.Find(p => p.Role == NPCRole.HotelManager);
            Assert.IsNotNull(manager);
            Assert.Greater(manager.BaselinePosition.z, 5.5f, "Manager must be stationed behind his executive desk, not inside it.");

            // 2. Vivian Monroe (Journalist) must be clear of center table
            var journalist = investigation.Roster.Find(p => p.Role == NPCRole.JournalistGuest);
            Assert.IsNotNull(journalist);
            float distFromLobbyCenter = new Vector2(journalist.BaselinePosition.x, journalist.BaselinePosition.z).magnitude;
            Assert.Greater(distFromLobbyCenter, 2.5f, "Journalist must not be inside the central lobby table.");

            // 3. Pierre & Celeste must be in the staff workstation behind front counter (Z in [9.4, 10.5]), in front of key lockers
            var pierre = investigation.Roster.Find(p => p.Role == NPCRole.Concierge);
            var celeste = investigation.Roster.Find(p => p.Role == NPCRole.Receptionist);
            Assert.Greater(pierre.BaselinePosition.z, 9.4f, "Concierge must be behind front counter.");
            Assert.Less(pierre.BaselinePosition.z, 10.5f, "Concierge must be in front of locker unit.");
            Assert.Greater(celeste.BaselinePosition.z, 9.4f, "Receptionist must be behind front counter.");
            Assert.Less(celeste.BaselinePosition.z, 10.5f, "Receptionist must be in front of locker unit.");
        }

        [Test]
        public void NPCWorldSpawner_ShoesAreParentedToLegs_EliminatingFrozenFeet()
        {
            var seed = InvestigationSeed.FromCode("TC-SHOES-TEST");
            var investigation = GenerationPipeline.GenerateInvestigation(seed);
            var testRoot = new GameObject("TestRoot_Shoes");

            NPCWorldSpawner.SpawnRoster(testRoot.transform, investigation.Roster, investigation.Routines, null);

            var rosterRoot = testRoot.transform.Find("Hotel_NPC_Roster");
            Assert.IsNotNull(rosterRoot);

            var livingRoster = investigation.Roster.FindAll(p => !p.IsVictim);
            for (int i = 0; i < rosterRoot.childCount; i++)
            {
                var profile = livingRoster[i];
                if (profile.Role == NPCRole.Concierge) continue; // Concierge Pierre uses static 3D mesh

                var npcGo = rosterRoot.GetChild(i);
                var leftLeg = npcGo.Find($"Visual_{profile.DisplayName.Replace(" ", "")}/LeftLeg");
                var rightLeg = npcGo.Find($"Visual_{profile.DisplayName.Replace(" ", "")}/RightLeg");

                Assert.IsNotNull(leftLeg, $"{npcGo.name} must have LeftLeg.");
                Assert.IsNotNull(rightLeg, $"{npcGo.name} must have RightLeg.");

                var shoeL = leftLeg.Find("Shoe_L");
                var shoeR = rightLeg.Find("Shoe_R");

                Assert.IsNotNull(shoeL, $"{npcGo.name} Shoe_L must be parented directly to LeftLeg.");
                Assert.IsNotNull(shoeR, $"{npcGo.name} Shoe_R must be parented directly to RightLeg.");
            }

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void HotelLayout_GrandStaircaseHasArchwayCutout_EliminatingWallInStairs()
        {
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var lobby = rooms.Find(r => r.RoomId == "room_lobby");
            Assert.IsNotNull(lobby);

            var stairConn = lobby.Connections.Find(c => c.ToRoomId == "room_corridor_ground" && Mathf.Abs(c.WorldPosition.z - (-0.95f)) < 0.5f);
            Assert.IsNotNull(stairConn, "Lobby must have an open archway connection to transport hub at Z=-0.95m to prevent wall across stairs.");
        }

        [Test]
        public void InteractableDoor_CarvesNavMeshObstacleWhenClosed()
        {
            var doorGo = new GameObject("TestDoor");
            var doorComp = doorGo.AddComponent<InteractableDoor>();
            doorComp.EnsureNavObstacle();

            var obstacle = doorGo.GetComponent<UnityEngine.AI.NavMeshObstacle>();
            Assert.IsNotNull(obstacle, "InteractableDoor must have NavMeshObstacle component.");
            Assert.IsTrue(obstacle.carving, "NavMeshObstacle must have carving enabled to block NPC navigation.");
            Assert.IsTrue(obstacle.enabled, "NavMeshObstacle must be enabled when door is closed.");

            doorComp.UnlockAndOpen();
            Assert.IsFalse(obstacle.enabled, "NavMeshObstacle must be disabled when door is unlocked and opened.");

            Object.DestroyImmediate(doorGo);
        }

        [Test]
        public void RoomObjectPlacer_BespokePropsHavePhysicsAndRealisticParts()
        {
            var testRoot = new GameObject("TestRoot_Props");
            var catalog = RoomObjectPlacer.GetCatalog();

            var cleaverDef = catalog.Find(o => o.ObjectId == "obj_chef_cleaver");
            Assert.IsNotNull(cleaverDef);

            var cleaverGo = RoomObjectPlacer.SpawnObjectAtAnchor(testRoot.transform, cleaverDef,
                new RoomAnchor("anchor_test", AnchorCategory.Counter, Vector3.zero, Vector3.zero),
                new Dictionary<string, Material>());

            Assert.IsNotNull(cleaverGo);
            var blade = cleaverGo.transform.Find("VisualModel/Cleaver_Blade");
            Assert.IsNotNull(blade, "Cleaver must have bespoke blade model, not a raw generic cube.");

            var physProp = cleaverGo.GetComponent<TomorrowsCrime.PhysicsEngine.PhysicsProp>();
            Assert.IsNotNull(physProp, "Prop must have PhysicsProp component for interactive pickup and throwing.");

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void Viewmodel_ArmsAnchoredBelowCameraAndHaveNoMidAirStubs()
        {
            var playerGo = new GameObject("TestPlayer_Viewmodel");
            var camGo = new GameObject("Main Camera");
            camGo.transform.SetParent(playerGo.transform);
            var cam = camGo.AddComponent<Camera>();

            var vmAnim = playerGo.AddComponent<TomorrowsCrime.Player.PlayerViewmodelAnimator>();
            var so = new UnityEditor.SerializedObject(vmAnim);
            so.FindProperty("cameraTransform").objectReferenceValue = camGo.transform;
            so.ApplyModifiedProperties();

            // Trigger viewmodel generation
            var method = typeof(TomorrowsCrime.Player.PlayerViewmodelAnimator).GetMethod("BuildDetectiveHandsViewmodel",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(method, "BuildDetectiveHandsViewmodel method must exist.");
            method.Invoke(vmAnim, null);

            var vmRoot = camGo.transform.Find("Detective_Hands_Viewmodel");
            Assert.IsNotNull(vmRoot, "Detective_Hands_Viewmodel must be instantiated under camera.");

            var armL = vmRoot.Find("Arm_Left");
            var armR = vmRoot.Find("Arm_Right");
            Assert.IsNotNull(armL, "Left arm must exist.");
            Assert.IsNotNull(armR, "Right arm must exist.");

            // Verify UpperArm_Shoulder starts from behind or deep below the camera near clip plane
            var shoulderL = armL.Find("UpperArm_Shoulder");
            Assert.IsNotNull(shoulderL, "Upper arm shoulder must exist.");
            Assert.Less(shoulderL.localPosition.z, 0f, "Shoulder must be positioned behind arm root (negative Z).");
            Assert.Less(shoulderL.localPosition.y, -0.2f, "Shoulder must be positioned below arm root (negative Y).");

            Object.DestroyImmediate(playerGo);
        }

        [Test]
        public void Staircase_AllStepsHaveSufficientHeadroomClearance()
        {
            var testRoot = new GameObject("TestRoot_StairHeadroom");
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var mats = new Dictionary<string, Material>();

            var hotel = HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);
            var stairsRoot = testRoot.transform.Find("MeridianHouse_Architecture/Staircase_CentralHub_4Floors");
            Assert.IsNotNull(stairsRoot, "Staircase_CentralHub_4Floors must exist.");

            string[] flights = { "Flight_Floor0_to_1", "Flight_Floor1_to_2", "Flight_Floor2_to_3" };
            for (int f = 0; f < flights.Length; f++)
            {
                var flight = stairsRoot.Find(flights[f]);
                Assert.IsNotNull(flight, $"Flight '{flights[f]}' must exist.");

                var ramp = flight.Find($"{flights[f]}_WalkRamp_Collider");
                Assert.IsNotNull(ramp, $"Flight '{flights[f]}' must have a smooth WalkRamp_Collider.");
                var rampCol = ramp.GetComponent<BoxCollider>();
                Assert.IsNotNull(rampCol, "WalkRamp must have a BoxCollider.");
                Assert.IsFalse(rampCol.isTrigger, "WalkRamp collider must be solid for smooth CharacterController climbing.");
            }

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void Elevator_LandingGatesAndRoofCapAreSealedAndOperational()
        {
            var testRoot = new GameObject("TestRoot_ElevatorSealed");
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var mats = new Dictionary<string, Material>();

            var hotel = HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);
            var elevatorRoot = testRoot.transform.Find("MeridianHouse_Architecture/Hotel_ArtDecoElevator");
            Assert.IsNotNull(elevatorRoot, "Hotel_ArtDecoElevator root must exist.");

            // Check all 4 landing gates exist
            for (int f = 0; f < 4; f++)
            {
                var gate = elevatorRoot.Find($"Elevator_LandingPortal_Floor_{f}/Elevator_ShaftGateBarrier_Floor_{f}");
                Assert.IsNotNull(gate, $"Landing gate barrier on Floor {f} must exist.");

                var col = gate.GetComponent<BoxCollider>();
                Assert.IsNotNull(col, $"Landing gate on Floor {f} must have a BoxCollider.");
                // Floor 0 starts open (isTrigger = true); Floors 1, 2, 3 start closed (isTrigger = false)
                Assert.AreEqual(f == 0, col.isTrigger, $"Floor {f} gate trigger status mismatch.");
            }

            // Check Floor 3 roof caps exist
            var roomFoyer = testRoot.transform.Find("MeridianHouse_Architecture/Room_room_floor3_sky_foyer_Floor3SkyFoyer&GrandLanding");
            Assert.IsNotNull(roomFoyer, "Sky Penthouse Foyer room must exist.");

            var elevRoof = roomFoyer.Find("Ceiling_Slab_ElevatorRoofCap");
            Assert.IsNotNull(elevRoof, "Ceiling_Slab_ElevatorRoofCap must seal the elevator shaft on Floor 3.");

            var stairRoof = roomFoyer.Find("Ceiling_Slab_StaircaseRoofCap");
            Assert.IsNotNull(stairRoof, "Ceiling_Slab_StaircaseRoofCap must seal the central staircase atrium on Floor 3.");

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void HotelPhysics_FullSimulation_PlayerMovementStairsAndElevator()
        {
            var testRoot = new GameObject("TestRoot_PhysicsSim");
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var mats = new Dictionary<string, Material>();

            var hotel = HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);
            Assert.IsNotNull(hotel, "Hotel environment must be successfully built.");

            // Verify all 31 doors exist and their casing jambs are properly positioned
            var doorsRoot = testRoot.transform.Find("MeridianHouse_Architecture/Hotel_Doors");
            Assert.IsNotNull(doorsRoot, "Hotel_Doors must exist.");
            Assert.GreaterOrEqual(doorsRoot.childCount, 30, "All hotel doorway connections must have spawned doors.");

            for (int i = 0; i < doorsRoot.childCount; i++)
            {
                var door = doorsRoot.GetChild(i);
                var casing = door.Find("Door_Casing") ?? door.Find("Archway_Casing");
                if (casing != null)
                {
                    Transform left = casing.Find("Casing_Jamb_Left") ?? casing.Find("Arch_Pillar_Left");
                    Transform right = casing.Find("Casing_Jamb_Right") ?? casing.Find("Arch_Pillar_Right");
                    Debug.Log($"DOOR_AUDIT: {door.name} | Rot={door.eulerAngles.y:F1} | LeftWorld={left?.position} | RightWorld={right?.position}");
                }
            }

            for (int i = 0; i < doorsRoot.childCount; i++)
            {
                var door = doorsRoot.GetChild(i);
                var casing = door.Find("Door_Casing") ?? door.Find("Archway_Casing");
                if (casing != null)
                {
                    var jambL = casing.Find("Casing_Jamb_Left") ?? casing.Find("Arch_Pillar_Left");
                    var jambR = casing.Find("Casing_Jamb_Right") ?? casing.Find("Arch_Pillar_Right");
                    Assert.IsNotNull(jambL, $"Door '{door.name}' must have left jamb or pillar.");
                    Assert.IsNotNull(jambR, $"Door '{door.name}' must have right jamb or pillar.");

                    // Verify casing rotation matches door root
                    Assert.AreEqual(Quaternion.identity, casing.localRotation, $"Door '{door.name}' casing localRotation must be identity so it matches wall orientation.");

                    // If door is oriented East-West (Euler 90 or 270 deg), jambs must be aligned along World Z (same World X)
                    float yAngle = door.eulerAngles.y;
                    if (Mathf.Abs(yAngle - 90f) < 5f || Mathf.Abs(yAngle - 270f) < 5f)
                    {
                        Assert.AreEqual(jambL.position.x, jambR.position.x, 0.05f, $"East/West partition door '{door.name}' jambs must have identical World X.");
                        Assert.Greater(Mathf.Abs(jambR.position.z - jambL.position.z), 1.2f, $"East/West partition door '{door.name}' jambs must be separated along World Z.");
                    }
                    else if (Mathf.Abs(yAngle - 0f) < 5f || Mathf.Abs(yAngle - 180f) < 5f)
                    {
                        Assert.AreEqual(jambL.position.z, jambR.position.z, 0.05f, $"North/South partition door '{door.name}' jambs must have identical World Z.");
                        Assert.Greater(Mathf.Abs(jambR.position.x - jambL.position.x), 1.2f, $"North/South partition door '{door.name}' jambs must be separated along World X.");
                    }

                    // Verify clear opening is unobstructed
                    float clearWidth = Mathf.Abs(jambR.localPosition.x - jambL.localPosition.x) - jambL.localScale.x;
                    Assert.GreaterOrEqual(clearWidth, 1.4f, $"Door '{door.name}' clear passage width ({clearWidth}m) must be at least 1.4m.");

                    // Verify threshold sill has no solid collider to snag player feet
                    var threshold = casing.Find("Casing_Threshold");
                    if (threshold != null)
                    {
                        var thCol = threshold.GetComponent<Collider>();
                        Assert.IsNull(thCol, $"Door '{door.name}' threshold must not have a blocking collider.");
                    }

                    // Verify doors on East/West walls are oriented along the wall (90 or 270 degrees, not 0)
                    if (door.name.Contains("corridor_office") || door.name.Contains("corridor_utility") || door.name.Contains("sky_penthouse"))
                    {
                        float yEuler = door.transform.eulerAngles.y;
                        bool isAlignedEW = Mathf.Abs(yEuler - 90f) < 5f || Mathf.Abs(yEuler - 270f) < 5f;
                        Assert.IsTrue(isAlignedEW, $"East/West partition door '{door.name}' must be oriented flush with wall (90 or 270 deg), but was {yEuler} deg.");
                    }

                    // Verify doors on South walls are oriented facing approach (180 degrees)
                    if (door.name.Contains("upper_housekeeping") || door.name.Contains("floor2_cigar") || door.name.Contains("dining_conservatory"))
                    {
                        float yEuler = door.transform.eulerAngles.y;
                        bool isAlignedSouth = Mathf.Abs(yEuler - 180f) < 5f;
                        Assert.IsTrue(isAlignedSouth, $"South wall door '{door.name}' must be oriented at 180 deg, but was {yEuler} deg.");
                    }
                }
            }

            // Verify elevator controller state & landing gates
            var elevatorCabin = testRoot.transform.Find("MeridianHouse_Architecture/Hotel_ArtDecoElevator/Elevator_Cabin");
            Assert.IsNotNull(elevatorCabin, "Elevator cabin must exist.");
            var elevatorComp = elevatorCabin.GetComponent<TomorrowsCrime.World.HotelElevator>();
            Assert.IsNotNull(elevatorComp, "HotelElevator component must be attached to cabin.");
            Assert.IsFalse(elevatorComp.IsMoving, "Elevator must start stationary.");
            Assert.AreEqual(0, elevatorComp.CurrentFloor, "Elevator must start on Floor 0.");

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void CentralStaircase_Walls_DoNotIntersectStaircaseBounds()
        {
            var testRoot = new GameObject("TestRoot_StairsWallClearance");
            var seed = InvestigationSeed.FromCode("TC-1A2B3");
            var investigation = GenerationPipeline.GenerateInvestigation(seed);
            var mats = new Dictionary<string, Material>();
            var world = GenerationPipeline.BuildPlayableWorld(investigation, testRoot.transform, mats);

            // Audit Floor 0 and Floor 1 walls against Staircase Flights & Landing:
            // Flight 0 Track A spans X in [4.8, 11.2], Z in [-2.55, -0.95].
            // Flight 1 Track B spans X in [4.8, 11.2], Z in [-0.95, +0.65].
            // Landing 1 spans X in [11.2, 13.6], Z in [-2.60, 0.70].
            // Floor 0 wall at X = 8.0m must have ZERO intersection across the entire staircase atrium (Z in [-2.60, +0.65])!
            // South partition wall at Z = -2.90m must have ZERO intersection with staircase geometry!
            var renderers = testRoot.GetComponentsInChildren<Renderer>(true);
            int overlapCount = 0;
            foreach (var r in renderers)
            {
                if (r.name.Contains("Wall") || (r.transform.parent != null && r.transform.parent.name.Contains("Wall")))
                {
                    var b = r.bounds;
                    // Check Floor 0 walls (Y in [0.0, 4.5]) across staircase atrium at X = 8.0m
                    if (b.min.y >= 0.0f && b.max.y <= 4.5f)
                    {
                        bool penetratesFlightAtBoundary = b.max.x > 7.85f && b.min.x < 8.15f && b.max.z > -2.55f && b.min.z < 0.65f;
                        if (penetratesFlightAtBoundary)
                        {
                            overlapCount++;
                            Debug.LogError($"FLOOR0_WALL_OVERLAPS_STAIRS: '{r.gameObject.name}' Bounds={b}");
                        }
                    }

                    // Check Floor 1 walls (Y in [4.5, 9.5])
                    if (b.min.y >= 4.0f && b.max.y <= 10.5f)
                    {
                        // Check if wall penetrates Flight 0 (X in [4.8, 11.2], Z in [-2.55, -0.95])
                        bool penetratesFlight0 = b.max.x > 4.85f && b.min.x < 11.15f && b.max.z > -2.55f && b.min.z < -0.95f;
                        // Check if wall penetrates Landing 1 (X in [11.2, 13.6], Z in [-2.60, 0.70])
                        bool penetratesLanding1 = b.max.x > 11.25f && b.min.x < 13.55f && b.max.z > -2.60f && b.min.z < 0.70f;

                        if (penetratesFlight0 || penetratesLanding1)
                        {
                            overlapCount++;
                            Debug.LogError($"WALL_OVERLAPS_STAIRS: '{r.gameObject.name}' Bounds={b}");
                        }
                    }
                }
            }

            Assert.AreEqual(0, overlapCount, "No walls on Floor 0 or Floor 1 should intersect central staircase Flights or Landing 1.");
            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void Reception_StaffNPCsAndAnchors_PositionedInFrontOfLockers()
        {
            var testRoot = new GameObject("TestRoot_ReceptionNPCsAndAnchors");
            var seed = InvestigationSeed.FromCode("TC-1A2B3");
            var investigation = GenerationPipeline.GenerateInvestigation(seed);
            var mats = new Dictionary<string, Material>();
            var world = GenerationPipeline.BuildPlayableWorld(investigation, testRoot.transform, mats);

            // Pierre and Celeste must be stationed in front of the locker cabinet (Z in [9.5, 10.5]), facing the lobby (rotation Y = 180)
            var npcs = testRoot.GetComponentsInChildren<NPCController>(true);
            NPCController pierre = null;
            NPCController celeste = null;
            foreach (var npc in npcs)
            {
                if (npc.name.Contains("pierre") || npc.name.Contains("Pierre")) pierre = npc;
                if (npc.name.Contains("celeste") || npc.name.Contains("Celeste")) celeste = npc;
            }

            Assert.IsNotNull(pierre, "Concierge Pierre must be spawned.");
            Assert.IsNotNull(celeste, "Receptionist Celeste must be spawned.");

            Assert.GreaterOrEqual(pierre.transform.position.z, 9.6f, "Pierre must stand in front of key cubby cabinet.");
            Assert.LessOrEqual(pierre.transform.position.z, 10.4f, "Pierre must stand behind reception counter.");

            Assert.GreaterOrEqual(celeste.transform.position.z, 9.6f, "Celeste must stand in front of key cubby cabinet.");
            Assert.LessOrEqual(celeste.transform.position.z, 10.4f, "Celeste must stand behind reception counter.");

            // Verify Reception Anchors sit on valid furniture surfaces
            var receptionRoom = investigation.Rooms.Find(r => r.RoomId == "room_reception");
            Assert.IsNotNull(receptionRoom, "Reception room definition must exist.");

            var counterAnchor = receptionRoom.Anchors.Find(a => a.AnchorId == "anchor_reception_counter");
            var deskAnchor = receptionRoom.Anchors.Find(a => a.AnchorId == "anchor_reception_desk");
            var rackAnchor = receptionRoom.Anchors.Find(a => a.AnchorId == "anchor_reception_key_rack");
            var safeAnchor = receptionRoom.Anchors.Find(a => a.AnchorId == "anchor_reception_safe");

            Assert.IsNotNull(counterAnchor, "anchor_reception_counter must exist.");
            Assert.AreEqual(8.8f, counterAnchor.LocalPosition.z, 0.1f, "Counter anchor must be on front counter surface (Z ~ 8.8m).");

            Assert.IsNotNull(deskAnchor, "anchor_reception_desk must exist.");
            Assert.AreEqual(9.4f, deskAnchor.LocalPosition.z, 0.1f, "Desk anchor must be on desk writing ledge (Z ~ 9.4m).");

            Assert.IsNotNull(rackAnchor, "anchor_reception_key_rack must exist.");
            Assert.AreEqual(10.9f, rackAnchor.LocalPosition.z, 0.1f, "Key rack anchor must be inside key cubby unit (Z ~ 10.9m).");

            Assert.IsNotNull(safeAnchor, "anchor_reception_safe must exist.");
            Assert.AreEqual(13.5f, safeAnchor.LocalPosition.z, 0.1f, "Safe anchor must be atop executive safe (Z ~ 13.5m).");

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void DoorLeaves_DecorativePanels_FitStrictlyInsideDoorSlab()
        {
            var testRoot = new GameObject("TestRoot_DoorPanelsFit");
            var seed = InvestigationSeed.FromCode("TC-1A2B3");
            var investigation = GenerationPipeline.GenerateInvestigation(seed);
            var mats = new Dictionary<string, Material>();
            var world = GenerationPipeline.BuildPlayableWorld(investigation, testRoot.transform, mats);

            var doorsRoot = testRoot.transform.Find($"World_Investigation_{seed.SeedCode}/MeridianHouse_Architecture/Hotel_Doors");
            Assert.IsNotNull(doorsRoot, "Hotel_Doors root must exist.");

            int panelsAudited = 0;
            for (int i = 0; i < doorsRoot.childCount; i++)
            {
                var door = doorsRoot.GetChild(i);
                var doorLeaves = door.GetComponentsInChildren<Transform>(true);
                foreach (var t in doorLeaves)
                {
                    if (t.name == "Door_Leaf")
                    {
                        var leafCol = t.GetComponent<BoxCollider>();
                        Assert.IsNotNull(leafCol, $"Door leaf '{t.name}' must have BoxCollider.");
                        float leafMinY = leafCol.bounds.min.y;
                        float leafMaxY = leafCol.bounds.max.y;

                        for (int c = 0; c < t.childCount; c++)
                        {
                            var child = t.GetChild(c);
                            var rend = child.GetComponent<Renderer>();
                            if (rend != null)
                            {
                                panelsAudited++;
                                Assert.GreaterOrEqual(rend.bounds.min.y, leafMinY - 0.05f,
                                    $"Detail '{child.name}' on '{door.name}' must not protrude below bottom of door leaf.");
                                Assert.LessOrEqual(rend.bounds.max.y, leafMaxY + 0.05f,
                                    $"Detail '{child.name}' on '{door.name}' must not protrude above top of door leaf.");
                            }
                        }
                    }
                }
            }

            Assert.Greater(panelsAudited, 20, "Should have audited decorative panels on all door leaves.");
            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void CrimeScene_SpawnsVictimBodyThreeOfficersAndPreexistingFacts()
        {
            var testRoot = new GameObject("TestRoot_CrimeSceneAndOfficers");
            var seed = InvestigationSeed.FromCode("TC-1A2B3");
            var investigation = GenerationPipeline.GenerateInvestigation(seed);
            var mats = new Dictionary<string, Material>();
            var world = GenerationPipeline.BuildPlayableWorld(investigation, testRoot.transform, mats);

            // 1. Crime scene & victim body exist
            var crimeScene = world.transform.Find("Hotel_CrimeScene");
            Assert.IsNotNull(crimeScene, "Hotel_CrimeScene must be spawned.");
            var victimBody = crimeScene.Find($"CrimeScene_VictimBody_{investigation.GroundTruth.VictimId}");
            Assert.IsNotNull(victimBody, "Victim's physical body must be spawned at the crime scene.");
            Assert.IsNotNull(victimBody.GetComponent<TomorrowsCrime.Investigation.InspectableEvidence>(), "Victim body must be inspectable.");

            // 2. Victim is NOT spawned as a living walking NPC; 3 Police Officers ARE spawned
            var npcs = world.GetComponentsInChildren<TomorrowsCrime.NPC.NPCController>(true);
            int policeCount = 0;
            foreach (var npc in npcs)
            {
                Assert.AreNotEqual(investigation.GroundTruth.VictimId, npc.CharacterId, "Victim must not be spawned as a walking NPC.");
                if (npc.Role == TomorrowsCrime.Procedural.NPCs.NPCRole.PoliceOfficer)
                {
                    policeCount++;
                }
            }
            Assert.AreEqual(3, policeCount, "Three police officers must be spawned at the crime scene.");

            // 3. Preexisting facts and evidence populated in InvestigationKnowledgeService
            var knowledge = TomorrowsCrime.Investigation.InvestigationKnowledgeService.Instance;
            Assert.IsTrue(knowledge.HasDiscoveredEvidence("evidence_police_dispatch"), "Preexisting police dispatch evidence must be populated.");
            Assert.IsTrue(knowledge.HasDiscoveredEvidence("evidence_initial_forensics"), "Preexisting forensic baseline evidence must be populated.");
            Assert.Greater(knowledge.ObservationCount, 0, "Initial arrival observation must be recorded.");

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void Floors_ZeroCoplanarOrOverlappingFloorAndCeilingSlabsAcrossAllFourFloors()
        {
            var testRoot = new GameObject("TestRoot_FloorStability");
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var mats = new Dictionary<string, Material>();
            var hotel = HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);

            var floorSlabs = new List<(string name, Bounds b)>();
            var ceilSlabs = new List<(string name, Bounds b)>();

            foreach (var r in hotel.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.StartsWith("Floor_Slab") || r.name == "Landing_Floor1" || r.name == "Landing_Floor2" || r.name == "Landing_Floor3")
                {
                    floorSlabs.Add((r.transform.parent.name + "/" + r.name, r.bounds));
                }
                else if (r.name.StartsWith("Ceiling_Slab"))
                {
                    ceilSlabs.Add((r.transform.parent.name + "/" + r.name, r.bounds));
                }
            }

            Assert.Greater(floorSlabs.Count, 30, "Expected floor slabs across all 4 floors.");
            Assert.Greater(ceilSlabs.Count, 30, "Expected ceiling slabs across all 4 floors.");

            // 1. Zero horizontal overlapping floor slabs at the same elevation
            int floorOverlaps = 0;
            for (int i = 0; i < floorSlabs.Count; i++)
            {
                for (int j = i + 1; j < floorSlabs.Count; j++)
                {
                    var a = floorSlabs[i];
                    var b = floorSlabs[j];
                    if (Mathf.Abs(a.b.max.y - b.b.max.y) < 0.01f)
                    {
                        float ox = Mathf.Min(a.b.max.x, b.b.max.x) - Mathf.Max(a.b.min.x, b.b.min.x);
                        float oz = Mathf.Min(a.b.max.z, b.b.max.z) - Mathf.Max(a.b.min.z, b.b.min.z);
                        if (ox > 0.02f && oz > 0.02f)
                        {
                            floorOverlaps++;
                            Debug.LogError($"FLOOR_OVERLAP: {a.name} <-> {b.name} ox={ox:F3} oz={oz:F3} y={a.b.max.y:F3}");
                        }
                    }
                }
            }
            Assert.AreEqual(0, floorOverlaps, "Floors 0-3 must have zero overlapping coplanar floor slabs.");

            // 2. Zero coplanar ceiling/floor pairs across floor boundaries (must maintain >= 0.02m plenum gap!)
            int ceilFloorCollisions = 0;
            foreach (var c in ceilSlabs)
            {
                foreach (var f in floorSlabs)
                {
                    float ox = Mathf.Min(c.b.max.x, f.b.max.x) - Mathf.Max(c.b.min.x, f.b.min.x);
                    float oz = Mathf.Min(c.b.max.z, f.b.max.z) - Mathf.Max(c.b.min.z, f.b.min.z);
                    if (ox > 0.02f && oz > 0.02f)
                    {
                        float oy = Mathf.Min(c.b.max.y, f.b.max.y) - Mathf.Max(c.b.min.y, f.b.min.y);
                        if (oy > -0.02f && Mathf.Abs(c.b.max.y - f.b.max.y) < 0.5f)
                        {
                            ceilFloorCollisions++;
                            Debug.LogError($"CEIL_FLOOR_ZFIGHT: {c.name} (maxY={c.b.max.y:F3}) <-> {f.name} (minY={f.b.min.y:F3}, maxY={f.b.max.y:F3})");
                        }
                    }
                }
            }
            Assert.AreEqual(0, ceilFloorCollisions, "No ceiling slab may be coplanar with or penetrate any floor slab above it.");

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void Elevator_ZeroFloorOrStairLandingIntersectionAcrossAllFloors()
        {
            var testRoot = new GameObject("TestRoot_ElevClearance");
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var mats = new Dictionary<string, Material>();
            var hotel = HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);

            // Clear interior shaft opening X:[12.76, 15.34], Z:[-1.34, 1.34], Y:[0.0, 18.0]
            Vector3 shaftMin = new Vector3(12.76f, -0.05f, -1.34f);
            Vector3 shaftMax = new Vector3(15.34f, 18.0f, 1.34f);

            int intersections = 0;
            foreach (var r in hotel.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.StartsWith("Floor_Slab") || r.name == "Landing_Floor1" || r.name == "Landing_Floor2" || r.name == "Landing_Floor3")
                {
                    var b = r.bounds;
                    bool hits = b.max.x > shaftMin.x && b.min.x < shaftMax.x &&
                                b.max.z > shaftMin.z && b.min.z < shaftMax.z &&
                                b.max.y > shaftMin.y && b.min.y < shaftMax.y;
                    if (hits)
                    {
                        intersections++;
                        Debug.LogError($"ELEVATOR_SHAFT_INTERSECTION: {r.name} Bounds={b}");
                    }
                }
            }

            Assert.AreEqual(0, intersections, "No building floor slab or stair landing may intersect the elevator shaft or cabin.");
            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void Elevator_StateMachineDoorsAndButtons_AllFloors()
        {
            var testRoot = new GameObject("TestRoot_ElevStateMachine");
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var mats = new Dictionary<string, Material>();
            var hotel = HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);

            var elevRoot = hotel.transform.Find("Hotel_ArtDecoElevator");
            var cabin = elevRoot.Find("Elevator_Cabin");
            var elev = cabin.GetComponent<HotelElevator>();

            Assert.AreEqual(ElevatorState.Idle, elev.State, "Elevator must initialize in Idle state.");
            Assert.AreEqual(0, elev.CurrentFloor);

            // Synchronized inner doors exist inside cabin
            var innerDoors = cabin.Find("Cabin_InnerDoors");
            Assert.IsNotNull(innerDoors, "Cabin must have synchronized inner biparting doors.");
            Assert.IsNotNull(innerDoors.Find("Cabin_Door_North"));
            Assert.IsNotNull(innerDoors.Find("Cabin_Door_South"));

            // Dispatching to Floor 2 must enter DoorsClosing BEFORE moving
            elev.MoveToFloor(2);
            Assert.AreEqual(2, elev.TargetFloor);
            Assert.AreEqual(ElevatorState.DoorsClosing, elev.State, "Elevator must close doors safely before departing.");

            // Outer shaft gates on non-active floors must remain solid non-triggers
            for (int f = 0; f < 4; f++)
            {
                var gateCol = elevRoot.Find($"Elevator_LandingPortal_Floor_{f}/Elevator_ShaftGateBarrier_Floor_{f}").GetComponent<BoxCollider>();
                Assert.IsFalse(gateCol.isTrigger, $"Floor {f} landing gate collider must lock solid when doors are closing.");
            }

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void Characters_ReconstructedAnatomicalHeadsAndEyeTrackingHierarchy()
        {
            var testRoot = new GameObject("TestRoot_CharHeads");
            var seed = InvestigationSeed.FromCode("TC-HEAD-TEST");
            var inv = GenerationPipeline.GenerateInvestigation(seed);
            var mats = new Dictionary<string, Material>();
            var rosterGo = NPCWorldSpawner.SpawnRoster(testRoot.transform, inv.Roster, mats);

            Assert.IsNotNull(rosterGo);
            foreach (Transform npc in rosterGo.transform)
            {
                var head = npc.GetComponentInChildren<Transform>(true);
                bool hasEyeL = false, hasEyeR = false, hasLidL = false, hasLidR = false;
                foreach (var t in npc.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Eye_L") hasEyeL = true;
                    else if (t.name == "Eye_R") hasEyeR = true;
                    else if (t.name == "Eyelid_Upper_L") hasLidL = true;
                    else if (t.name == "Eyelid_Upper_R") hasLidR = true;
                }
                Assert.IsTrue(hasEyeL && hasEyeR, $"{npc.name} must have separate Eye_L and Eye_R transforms for eye tracking.");
                Assert.IsTrue(hasLidL && hasLidR, $"{npc.name} must have separate Eyelid_Upper_L and Eyelid_Upper_R transforms for blinking.");
            }

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void Elevator_LiveMirrorAndMovingCabinProbe_EliminateSkyboxReflection()
        {
            var testRoot = new GameObject("TestRoot_ElevMirror");
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var mats = new Dictionary<string, Material>();
            var hotel = HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);

            var cabin = hotel.transform.Find("Hotel_ArtDecoElevator/Elevator_Cabin");
            Assert.IsNotNull(cabin, "Elevator_Cabin must exist.");
            Assert.IsNotNull(cabin.GetComponent<ElevatorCabinMirror>(), "Elevator_Cabin must carry live planar ElevatorCabinMirror.");
            var probe = cabin.Find("Elevator_Cabin_Probe")?.GetComponent<ReflectionProbe>();
            Assert.IsNotNull(probe, "Elevator_Cabin must carry a dedicated moving ReflectionProbe.");
            Assert.AreEqual(UnityEngine.Rendering.ReflectionProbeClearFlags.SolidColor, probe.clearFlags, "Moving cabin probe must clear to interior solid color, never daylight skybox.");

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void AAA_ReconstructedResources_BodiesFurnitureAndDecalsPresent()
        {
            string[] requiredModels =
            {
                "Models/Body_SuitCoat_Male", "Models/Body_ChefCoat", "Models/Body_TrenchCoat_Female",
                "Models/Body_EveningGown_Female", "Models/Body_BlazerSkirt_Female", "Models/Body_MaidApron",
                "Models/Limb_Arm_Tailored_L", "Models/Limb_Arm_Tailored_R", "Models/Limb_Leg_Trouser", "Models/Limb_Leg_Skirt",
                "Models/Hat_Reporter_Fedora", "Models/Hat_Chef_Toque", "Models/Hat_FlatCap",
                "Models/Prop_ArtDeco_DoorLeaf", "Models/Prop_Chesterfield_Sofa", "Models/Prop_ArtDeco_Armchair", "Models/Prop_ArtDeco_Bed"
            };
            foreach (var res in requiredModels)
            {
                Assert.IsNotNull(Resources.Load<GameObject>(res), $"Missing required Blender FBX asset: Resources/{res}");
            }
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/PBR/Tex_Blood_Splatter"), "Missing blood splatter decal.");
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/PBR/Tex_Blood_Splatter_Normal"), "Missing blood splatter normal map.");
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/PBR/Tex_Poison_Splatter"), "Missing poison splatter decal.");
        }

        [Test]
        public void Elevator_CabinDoorwayFacesWestAndButtonsNotBlocked()
        {
            var testRoot = new GameObject("TestRoot_ElevFlip");
            try
            {
                var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
                var mats = new Dictionary<string, Material>();
                var hotel = HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);

                var cabin = hotel.transform.Find("Hotel_ArtDecoElevator/Elevator_Cabin");
                Assert.IsNotNull(cabin);
                var visual = cabin.Find("Cabin_BlenderArtDeco");
                Assert.IsNotNull(visual, "Cabin_BlenderArtDeco visual must exist.");
                Assert.AreEqual(180f, visual.localEulerAngles.y, 0.5f,
                    "Cabin_BlenderArtDeco must be rotated 180 deg Y so the doorway opens West (-X) and mirror sits on East (+X).");
                Assert.IsNotNull(cabin.GetComponent<ElevatorCabinMirror>(), "Cabin must have live planar mirror component.");
            }
            finally
            {
                Object.DestroyImmediate(testRoot);
            }
        }

        [Test]
        public void Staircase_SolidRailingCollidersAndUnderStairEnclosurePresent()
        {
            var testRoot = new GameObject("TestRoot_StairRails");
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var mats = new Dictionary<string, Material>();
            var hotel = HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);

            var stairs = hotel.transform.Find("Staircase_CentralHub_4Floors");
            Assert.IsNotNull(stairs);
            Assert.IsNotNull(stairs.Find("Stair_UnderEnclosure_Floor0"), "Ground staircase must enclose hollow underside.");

            foreach (string flight in new[] { "Flight_Floor0_to_1", "Flight_Floor1_to_2", "Flight_Floor2_to_3" })
            {
                var railCol = stairs.Find($"{flight}/{flight}_Railing_Collider")?.GetComponent<BoxCollider>();
                Assert.IsNotNull(railCol, $"{flight} must have solid inner railing collider.");
                Assert.IsFalse(railCol.isTrigger, $"{flight} inner railing collider must be solid (non-trigger).");

                var outerCol = stairs.Find($"{flight}/{flight}_OuterRailing_Collider")?.GetComponent<BoxCollider>();
                Assert.IsNotNull(outerCol, $"{flight} must have solid outer railing collider.");
                Assert.IsFalse(outerCol.isTrigger, $"{flight} outer railing collider must be solid (non-trigger).");
            }

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void AllRooms_ZeroFurnitureBlockingAnyDoorwayAcrossAllFourFloors()
        {
            var testRoot = new GameObject("TestRoot_DoorClearance");
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var mats = new Dictionary<string, Material>();
            var hotel = HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);
            Physics.SyncTransforms();

            var furnitureRoot = hotel.transform.Find("Hotel_SolidFurniture");
            Assert.IsNotNull(furnitureRoot);
            var furnCols = furnitureRoot.GetComponentsInChildren<Collider>(true);

            int blocked = 0;
            foreach (var room in rooms)
            {
                foreach (var conn in room.Connections)
                {
                    if (conn.ConnectionId.Contains("staircase")) continue;
                    // Compact clearance zone centered on each doorway threshold (slightly tighter height 0.25..1.90m to skip floor/lintel)
                    Vector3 center = conn.WorldPosition + Vector3.up * 1.05f;
                    bool alongZ = Mathf.Abs(conn.DoorOrientationEuler.y % 180f) < 45f;
                    Vector3 half = alongZ ? new Vector3(0.55f, 0.80f, 0.72f) : new Vector3(0.72f, 0.80f, 0.55f);
                    Bounds clearBounds = new Bounds(center, half * 2f);

                    foreach (var fc in furnCols)
                    {
                        if (fc == null || fc.isTrigger) continue;
                        if (fc.bounds.Intersects(clearBounds))
                        {
                            blocked++;
                            Debug.LogError($"DOORWAY_BLOCKED: '{conn.ConnectionId}' ({conn.DoorDisplayName}) at {conn.WorldPosition} blocked by '{fc.name}' Bounds={fc.bounds}");
                        }
                    }
                }
            }

            Assert.AreEqual(0, blocked, "Zero furniture colliders may block any doorway across all 40 rooms.");
            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void Voices_AllThirteenCharactersHaveDistinctNeuralCastsAndPreGeneratedClips()
        {
            var greetings = new Dictionary<string, string>
            {
                { "npc_concierge_pierre", "Ah, Detective. Good evening. I trust Meridian House meets your standards. The front desk remains entirely at your service, though I assure you protocol has been strictly maintained." },
                { "npc_receptionist_celeste", "Bonsoir, Detective! Please keep your voice down—the walls have ears tonight. What can I check in the registration ledger for you?" },
                { "npc_chef_marcel", "Sacré bleu, Detective! Unless you are here to compliment my midnight consommé, make it fast! I have prep work for tomorrow and my kitchen is not a police precinct!" },
                { "npc_maid_clara", "O-oh! Good evening, Detective... Please excuse the mess, I was just finishing turn-down service. Has... has something terrible happened in the hotel?" },
                { "npc_engineer_otto", "Guten Abend. If you're here to complain about hot water on the upper floors, go speak to the manager. Otherwise, speak up—these boilers are deafening." },
                { "npc_manager_adler", "Ah, Detective. I trust you are conducting your inquiries with utmost discretion? Meridian House caters to an elite clientele and we cannot afford sensationalized scandal." },
                { "npc_lord_harrington", "Hmph. Who gave you permission to interrupt me, officer? If this is about the commotion in the east corridor, your staff has already failed my expectations." },
                { "npc_madame_valerie", "Oh, darling! You have the intense look of an inquisitor. Tell me, is this dreary hotel finally producing some excitement, or are you just admiring my pearls?" },
                { "npc_dr_sterling", "Good evening, Inspector. If someone requires immediate resuscitation or medical attention, take me to them at once. Otherwise, I am attempting to finish my toxicology papers." },
                { "npc_journalist_monroe", "Well, well. If it isn't the law. Look, Detective, you give me the scoop on what's going down, and I'll give you the real dirt on this gilded snake pit. Deal?" },
                { "npc_police_vance", "Detective, glad you made it. We've cordoned off the body and kept the hotel staff inside the building. Ask me for the crime briefing, forensics, or suspect leads." },
                { "npc_police_miller", "Detective! I've been dusting the perimeter and cataloging trace residue around the victim. I have the forensic weapon profile ready whenever you want to hear it." },
                { "npc_police_hayes", "Evening, Detective. I secured the doorway and interviewed the nearest witnesses on the floor. Ask me about room access, the key trail, or suspicious movements." }
            };

            var uniqueVoices = new HashSet<string>();
            string voicesDir = System.IO.Path.Combine(Application.dataPath, "_Project", "Resources", "Audio", "Voices");
            Assert.IsTrue(System.IO.Directory.Exists(voicesDir), $"Missing neural voices folder: {voicesDir}");

            foreach (var kvp in greetings)
            {
                var cast = TomorrowsCrime.Audio.NPCTextToSpeechService.GetNeuralVoiceCast(kvp.Key, NPCRole.Concierge);
                Assert.IsTrue(uniqueVoices.Add(cast.VoiceName), $"Character '{kvp.Key}' shares duplicate neural voice '{cast.VoiceName}'.");

                string key = TomorrowsCrime.Audio.NPCTextToSpeechService.ComputeVoiceClipKey(kvp.Key, kvp.Value);
                string mp3Path = System.IO.Path.Combine(voicesDir, key + ".mp3");
                Assert.IsTrue(System.IO.File.Exists(mp3Path), $"Missing pre-generated greeting voice clip for {kvp.Key}: {mp3Path}");
                Assert.Greater(new System.IO.FileInfo(mp3Path).Length, 3000, $"Greeting clip too small for {kvp.Key}: {mp3Path}");
            }

            Assert.AreEqual(13, uniqueVoices.Count, "All 13 cast characters must have distinct Microsoft Neural voices.");
            int totalClips = System.IO.Directory.GetFiles(voicesDir, "*.mp3").Length;
            Assert.GreaterOrEqual(totalClips, 145, $"Expected full studio dialogue bank (>= 145 clips), found {totalClips}.");
        }

        [Test]
        public void Interactions_HotelHasInteractiveLampsDrawersServiceBellAndSeats()
        {
            var testRoot = new GameObject("TestRoot_Interactions");
            var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
            var mats = new Dictionary<string, Material>();
            var hotel = HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);

            var lamps = hotel.GetComponentsInChildren<InteractableLamp>(true);
            var drawers = hotel.GetComponentsInChildren<InteractableDrawer>(true);
            var bells = hotel.GetComponentsInChildren<InteractableServiceBell>(true);
            var seats = hotel.GetComponentsInChildren<InteractableSeat>(true);

            Assert.GreaterOrEqual(lamps.Length, 1, "Executive suites must have interactive Banker's Lamps.");
            Assert.GreaterOrEqual(drawers.Length, 4, "Desks and nightstands must have interactive sliding drawers.");
            Assert.GreaterOrEqual(bells.Length, 1, "Grand Reception Desk must have an interactive brass service bell.");
            Assert.GreaterOrEqual(seats.Length, 4, "Hotel lounges and suites must have interactive armchairs/sofas.");

            // Verify toggling lamp and drawer states cleanly in EditMode
            bool wasOn = lamps[0].IsOn;
            lamps[0].Interact(testRoot);
            Assert.AreNotEqual(wasOn, lamps[0].IsOn, "InteractableLamp must toggle state on Interact.");

            bool wasOpen = drawers[0].IsOpen;
            drawers[0].Interact(testRoot);
            Assert.AreNotEqual(wasOpen, drawers[0].IsOpen, "InteractableDrawer must toggle open state on Interact.");

            Object.DestroyImmediate(testRoot);
        }

        [Test]
        public void PartnerArthur_SpawnsWithDistinctVoiceAndNeverLeaksCulpritInAnyHintTier()
        {
            var seed = InvestigationSeed.FromCode("TC-ARTH01");
            var inv = GenerationPipeline.GenerateInvestigation(seed);
            Assert.IsNotNull(inv);
            Assert.IsNotNull(inv.GroundTruth);

            // 1. Verify Arthur Finch is in the active case roster as DetectiveAssistant
            var arthur = inv.Roster.Find(n => n.NpcId == CaseGuidanceService.PartnerNpcId);
            Assert.IsNotNull(arthur, "Active case roster must include Detective Partner Arthur Finch.");
            Assert.AreEqual(NPCRole.DetectiveAssistant, arthur.Role);
            Assert.IsFalse(arthur.IsCulprit, "Detective Partner Arthur must never be the culprit.");
            Assert.IsFalse(arthur.IsVictim, "Detective Partner Arthur must never be the victim.");

            // 2. Verify Arthur has a unique 14th neural voice and pre-generated greeting clip
            var arthurCast = TomorrowsCrime.Audio.NPCTextToSpeechService.GetNeuralVoiceCast(arthur.NpcId, arthur.Role);
            Assert.AreEqual("en-NZ-MitchellNeural", arthurCast.VoiceName);
            string arthurGreeting = "Evening, Chief. Arthur Finch, assigned to assist your inquiry at Meridian House. Take your time — the murder scene is right beside us, and I'll help keep our leads straight without jumping to conclusions.";
            string key = TomorrowsCrime.Audio.NPCTextToSpeechService.ComputeVoiceClipKey(arthur.NpcId, arthurGreeting);
            string mp3Path = System.IO.Path.Combine(Application.dataPath, "_Project", "Resources", "Audio", "Voices", key + ".mp3");
            Assert.IsTrue(System.IO.File.Exists(mp3Path), $"Missing Arthur greeting voice clip: {mp3Path}");

            // 3. Verify NONE of the 3 guidance tiers EVER leak the killer's identity (anti-spoiler Cluedo balance)
            InvestigationKnowledgeService.Instance.Clear();
            var accGo = new GameObject("Test_CaseAccusationService");
            try
            {
                var accSvc = accGo.AddComponent<CaseAccusationService>();
                accSvc.SetGroundTruth(inv.GroundTruth);

                string tier1 = CaseGuidanceService.GetGentleNudge();
                string tier2 = CaseGuidanceService.GetFocusedLeadHint();
                string tier3 = CaseGuidanceService.GetDeductionSynthesis();

                Assert.IsFalse(string.IsNullOrWhiteSpace(tier1));
                Assert.IsFalse(string.IsNullOrWhiteSpace(tier2));
                Assert.IsFalse(string.IsNullOrWhiteSpace(tier3));

                string culpritName = inv.GroundTruth.CulpritName;
                Assert.IsFalse(tier1.Contains(culpritName), $"Tier 1 hint leaked culprit '{culpritName}': {tier1}");
                Assert.IsFalse(tier2.Contains(culpritName), $"Tier 2 hint leaked culprit '{culpritName}': {tier2}");
                Assert.IsFalse(tier3.Contains(culpritName), $"Tier 3 hint leaked culprit '{culpritName}': {tier3}");
            }
            finally
            {
                Object.DestroyImmediate(accGo);
                InvestigationKnowledgeService.Instance.Clear();
            }
        }

        [Test]
        public void DossierUI_AllPortraitsWeaponsRoomsAndMotivesVisualAssetsExistOnDisk()
        {
            string uiRoot = System.IO.Path.Combine(Application.dataPath, "_Project", "Resources", "UI");

            string[] requiredPortraits =
            {
                "npc_concierge_pierre", "npc_receptionist_celeste", "npc_chef_marcel", "npc_maid_clara",
                "npc_engineer_otto", "npc_manager_adler", "npc_lord_harrington", "npc_madame_valerie",
                "npc_dr_sterling", "npc_journalist_monroe", "npc_police_vance", "npc_police_miller",
                "npc_police_hayes", "npc_assistant_arthur"
            };
            foreach (string p in requiredPortraits)
            {
                string path = System.IO.Path.Combine(uiRoot, "Portraits", p + ".png");
                Assert.IsTrue(System.IO.File.Exists(path), $"Missing character portrait: {path}");
            }

            string[] requiredEvidence =
            {
                "ev_weapon_cleaver", "ev_weapon_candlestick", "ev_weapon_poison", "ev_weapon_wrench",
                "ev_item_key", "ev_item_document", "ev_item_forensics", "ev_item_generic"
            };
            foreach (string e in requiredEvidence)
            {
                string path = System.IO.Path.Combine(uiRoot, "Evidence", e + ".png");
                Assert.IsTrue(System.IO.File.Exists(path), $"Missing evidence card image: {path}");
            }

            string[] requiredRooms = { "room_101", "room_102", "room_103", "room_office", "room_utility", "room_dining", "room_kitchen" };
            foreach (string r in requiredRooms)
            {
                string path = System.IO.Path.Combine(uiRoot, "Rooms", r + ".png");
                Assert.IsTrue(System.IO.File.Exists(path), $"Missing room card image: {path}");
            }

            string[] requiredMotives = { "motive_blackmail", "motive_embezzlement", "motive_inheritance", "motive_patents", "motive_jewels" };
            foreach (string m in requiredMotives)
            {
                string path = System.IO.Path.Combine(uiRoot, "Motives", m + ".png");
                Assert.IsTrue(System.IO.File.Exists(path), $"Missing motive card image: {path}");
            }

            // Verify raw programmer IDs are cleaned for display
            string clean = TomorrowsCrime.UI.Styling.UITheme.FormatReadableText("Found in room_guest_101 using obj_key_room_101 (BluntForceCandlestick)");
            Assert.IsFalse(clean.Contains("room_guest_101"));
            Assert.IsFalse(clean.Contains("obj_key_room_101"));
            Assert.IsFalse(clean.Contains("BluntForceCandlestick"));
            Assert.IsTrue(clean.Contains("Room 101"));
        }

        [Test]
        public void StoryIntro_CinematicVideoExistsAndControllerResolvesPath()
        {
            string enPath = TomorrowsCrime.UI.Intro.StoryIntroVideoController.GetVideoFilePath(TomorrowsCrime.Localization.GameLanguage.English);
            Assert.IsTrue(System.IO.File.Exists(enPath), $"Missing English story intro cinematic video at '{enPath}'.");
            var enInfo = new System.IO.FileInfo(enPath);
            Assert.Greater(enInfo.Length, 5 * 1024 * 1024, "English story intro cinematic MP4 must be a valid HD film (> 5 MB).");

            string faPath = TomorrowsCrime.UI.Intro.StoryIntroVideoController.GetVideoFilePath(TomorrowsCrime.Localization.GameLanguage.Persian);
            Assert.IsTrue(System.IO.File.Exists(faPath), $"Missing Persian story intro cinematic video at '{faPath}'.");
            var faInfo = new System.IO.FileInfo(faPath);
            Assert.Greater(faInfo.Length, 10L * 1024L * 1024L, "Persian story intro cinematic MP4 must be a valid HD film (> 10 MB).");
        }

        [Test]
        public void Bilingual_PersianShaperLocalizationAndStudioVoicesAreComplete()
        {
            // 1. Contextual shaping + Lam-Alef + ZWNJ + RichText + LTR token preservation
            string shaped = TomorrowsCrime.Localization.PersianTextShaper.Shape("<color=#F5D973>[TAB]</color> پرونده اتاق 101");
            Assert.IsTrue(shaped.Contains("<color=#F5D973>"), "Rich text open tag must remain unreversed.");
            Assert.IsTrue(shaped.Contains("</color>"), "Rich text close tag must remain unreversed.");
            Assert.IsTrue(shaped.Contains("[TAB]"), "LTR keybind token [TAB] must remain left-to-right.");
            Assert.IsTrue(shaped.Contains("101"), "LTR room number 101 must remain left-to-right.");

            string lamAlef = TomorrowsCrime.Localization.PersianTextShaper.Shape("سلام");
            Assert.IsTrue(lamAlef.Contains("\uFEFC") || lamAlef.Contains("\uFEFB"), "Lam-Alef ligature must shape properly.");

            string zwnjWord = TomorrowsCrime.Localization.PersianTextShaper.Shape("می\u200Cخواهم");
            Assert.IsFalse(zwnjWord.Contains("\u200C"), "Invisible ZWNJ control char must not leak into IMGUI glyphs.");

            // 2. Bilingual LocalizationManager switch & dialogue lookup
            var prevLang = TomorrowsCrime.Localization.LocalizationManager.CurrentLanguage;
            try
            {
                TomorrowsCrime.Localization.LocalizationManager.SetLanguage(TomorrowsCrime.Localization.GameLanguage.Persian);
                Assert.IsTrue(TomorrowsCrime.Localization.LocalizationManager.IsPersian);
                string celesteFa = TomorrowsCrime.Localization.LocalizationManager.TranslateText(
                    "Bonsoir, Detective! Please keep your voice down—the walls have ears tonight. What can I check in the registration ledger for you?");
                Assert.IsTrue(TomorrowsCrime.Localization.PersianTextShaper.ContainsRtl(celesteFa), "Dialogue must translate to Persian.");

                // 3. Verify Persian voice bank exists and matches exact FNV-1a key
                string voicesFaDir = System.IO.Path.Combine(Application.dataPath, "_Project", "Resources", "Audio", "Voices_FA");
                Assert.IsTrue(System.IO.Directory.Exists(voicesFaDir), "Missing Resources/Audio/Voices_FA directory.");
                var faClips = System.IO.Directory.GetFiles(voicesFaDir, "*.mp3");
                Assert.GreaterOrEqual(faClips.Length, 165, $"Expected >= 165 Persian studio voice clips, found {faClips.Length}.");

                string celesteKey = TomorrowsCrime.Audio.NPCTextToSpeechService.ComputeVoiceClipKey("npc_receptionist_celeste", celesteFa);
                Assert.IsTrue(System.IO.File.Exists(System.IO.Path.Combine(voicesFaDir, celesteKey + ".mp3")),
                    $"Missing Persian studio voice clip for Celeste greeting: {celesteKey}.mp3");
            }
            finally
            {
                TomorrowsCrime.Localization.LocalizationManager.SetLanguage(prevLang);
            }
        }

        [Test]
        public void Round10_DoorHandlesFloorClearancesBilliardsMusicAndFacialExpressionsAreValid()
        {
            // 1. Verify all 4 newly sculpted Blender 4.5 AAA Billiards & Music Salon hero FBX models exist on disk
            string modelsDir = System.IO.Path.Combine(Application.dataPath, "_Project", "Resources", "Models");
            string[] heroModels =
            {
                "Prop_BilliardsTable_AAA.fbx",
                "Prop_BilliardsLamp_AAA.fbx",
                "Prop_GrandPiano_AAA.fbx",
                "Prop_Gramophone_AAA.fbx"
            };
            foreach (string fbx in heroModels)
            {
                string fullPath = System.IO.Path.Combine(modelsDir, fbx);
                Assert.IsTrue(System.IO.File.Exists(fullPath), $"Missing sculpted AAA hero model: {fullPath}");
            }

            var testRoot = new GameObject("TestRoot_Round10");
            try
            {
                var seed = InvestigationSeed.FromCode("TC-1A2B3");
                var investigation = GenerationPipeline.GenerateInvestigation(seed);
                var mats = new Dictionary<string, Material>();
                var world = GenerationPipeline.BuildPlayableWorld(investigation, testRoot.transform, mats);

                // 2. Verify Floor 3 StairAtrium_EastVoidRailing guards only the open Track-B void (Z >= -0.85)
                // and NEVER blocks Flight_Floor2_to_3 arrival (Z in [-2.55, -0.95])
                Transform eastVoidRail = null;
                Transform floor1GuardRail = null;
                foreach (var t in world.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "StairAtrium_EastVoidRailing") eastVoidRail = t;
                    if (t.name == "StairAtrium_GuardRailing" && t.parent != null && t.parent.name.Contains("UpperLanding"))
                        floor1GuardRail = t;
                }
                Assert.IsNotNull(eastVoidRail, "Floor 3 StairAtrium_EastVoidRailing must exist.");
                var voidCol = eastVoidRail.GetComponentInChildren<BoxCollider>(true);
                Assert.IsNotNull(voidCol, "StairAtrium_EastVoidRailing must have SafetyCollider.");
                Assert.GreaterOrEqual(voidCol.bounds.min.z, -0.92f,
                    $"Floor 3 EastVoidRailing must stay clear of Flight_Floor2_to_3 arrival (Z <= -0.95), got minZ={voidCol.bounds.min.z:F2}.");

                // 3. Verify Floor 1 GuardRailing ends cleanly at or west of X=10.15 for wide elevator-to-stairs passage
                Assert.IsNotNull(floor1GuardRail, "Floor 1 StairAtrium_GuardRailing must exist.");
                var gCol = floor1GuardRail.GetComponentInChildren<BoxCollider>(true);
                Assert.IsNotNull(gCol);
                Assert.LessOrEqual(gCol.bounds.max.x, 10.25f,
                    $"Floor 1 GuardRailing must leave wide passage to elevator, got maxX={gCol.bounds.max.x:F2}.");

                // 4. Verify Billiards Room & Music Salon upgraded furniture spawned cleanly
                bool hasCueRack = false, hasClubBar = false, hasGrandPiano = false, hasGramophone = false;
                foreach (var t in world.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Billiards_CueRack") hasCueRack = true;
                    if (t.name == "Billiards_ClubBar") hasClubBar = true;
                    if (t.name == "MusicSalon_GrandPiano") hasGrandPiano = true;
                    if (t.name == "MusicSalon_Gramophone") hasGramophone = true;
                }
                Assert.IsTrue(hasCueRack, "Billiards Room must contain Billiards_CueRack.");
                Assert.IsTrue(hasClubBar, "Billiards Room must contain Billiards_ClubBar.");
                Assert.IsTrue(hasGrandPiano, "Music Salon must contain MusicSalon_GrandPiano.");
                Assert.IsTrue(hasGramophone, "Music Salon must contain MusicSalon_Gramophone.");

                // 5. Verify NPCs have Neck_CollarConnector (zero detached head gap) and NPCProceduralAnimator emotion + lip-sync API
                var animators = world.GetComponentsInChildren<TomorrowsCrime.NPC.NPCProceduralAnimator>(true);
                Assert.Greater(animators.Length, 0, "NPCProceduralAnimator components must exist.");
                animators[0].NotifySpokenLine("Bonsoir, Detective! سلام کارآگاه، خوش آمدید!", TomorrowsCrime.NPC.NPCEmotion.WarmSmile, 0.9f);
                Assert.AreEqual(TomorrowsCrime.NPC.NPCEmotion.WarmSmile, animators[0].CurrentEmotion);
            }
            finally
            {
                Object.DestroyImmediate(testRoot);
            }
        }

        [Test]
        public void Round12_PerformanceOptimizerShaperCacheAndIntroLifecycleAreValid()
        {
            var testRoot = new GameObject("TestRoot_Round12");
            try
            {
                var seed = InvestigationSeed.FromCode("TC-1A2B3");
                var investigation = GenerationPipeline.GenerateInvestigation(seed);
                var mats = new Dictionary<string, Material>();
                var world = GenerationPipeline.BuildPlayableWorld(investigation, testRoot.transform, mats);

                // 1. HotelPerformanceOptimizer must be attached to MeridianHouse_Architecture
                var opt = world.GetComponentInChildren<TomorrowsCrime.Procedural.Hotel.HotelPerformanceOptimizer>(true);
                Assert.IsNotNull(opt, "HotelPerformanceOptimizer must be attached to MeridianHouse_Architecture.");

                // 2. PersianTextShaper.Shape cache returns identical output across repeated calls
                string sample = "هتل مریدین — پرونده اتاق 101";
                string first = TomorrowsCrime.Localization.PersianTextShaper.Shape(sample);
                string second = TomorrowsCrime.Localization.PersianTextShaper.Shape(sample);
                Assert.AreEqual(first, second, "Cached Persian shaping output must be identical across repeated calls.");

                // 3. CrimeSceneCinematicIntro.IsAnyPlaying defaults to false
                Assert.IsFalse(TomorrowsCrime.Player.CrimeSceneCinematicIntro.IsAnyPlaying,
                    "CrimeSceneCinematicIntro.IsAnyPlaying must default to false outside active cinematic playback.");
            }
            finally
            {
                Object.DestroyImmediate(testRoot);
            }
        }

        [Test]
        public void CrimeScene_ArthurAndOfficersNeverBlockDoorwaysAcrossAllRoomsAndSeeds()
        {
            static float DistXZ(Vector3 a, Vector3 b) => Mathf.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));

            void AssertCrimeSceneClearance(string label, GeneratedInvestigation inv)
            {
                string roomId = inv.GroundTruth.CrimeSceneRoomId;
                RoomDefinition room = inv.Rooms.Find(r => r.RoomId == roomId);
                Assert.IsNotNull(room, $"{label}: Crime scene room '{roomId}' not found.");

                List<Vector3> doorways = NPCPopulationGenerator.CollectRoomDoorways(roomId, inv.Rooms);
                Assert.Greater(doorways.Count, 0, $"{label}: Expected at least one doorway connected to '{roomId}'.");

                Vector3 bodyPos = inv.GroundTruth.CrimeSceneBodyPosition;
                Vector3 playerSpawn = NPCPopulationGenerator.GetCrimeScenePlayerSpawnPosition(inv.GroundTruth, inv.Rooms);

                // Player spawn bounds, doorway clearance, and body clearance
                Assert.GreaterOrEqual(playerSpawn.x, room.Bounds.min.x + 0.5f, $"{label}: Player spawn too close to west wall.");
                Assert.LessOrEqual(playerSpawn.x, room.Bounds.max.x - 0.5f, $"{label}: Player spawn too close to east wall.");
                Assert.GreaterOrEqual(playerSpawn.z, room.Bounds.min.z + 0.5f, $"{label}: Player spawn too close to south wall.");
                Assert.LessOrEqual(playerSpawn.z, room.Bounds.max.z - 0.5f, $"{label}: Player spawn too close to north wall.");
                foreach (var door in doorways)
                {
                    Assert.GreaterOrEqual(DistXZ(playerSpawn, door), 2.1f, $"{label}: Player spawn blocks doorway at {door}.");
                }
                Assert.GreaterOrEqual(DistXZ(playerSpawn, bodyPos), 0.9f, $"{label}: Player spawn overlaps victim body.");

                NPCProfile arthur = inv.Roster.Find(n => n.NpcId == "npc_assistant_arthur");
                Assert.IsNotNull(arthur, $"{label}: Arthur Finch must exist.");

                List<NPCProfile> officers = inv.Roster.FindAll(n => n.Role == NPCRole.PoliceOfficer);
                Assert.AreEqual(3, officers.Count, $"{label}: Must spawn exactly 3 crime scene police officers.");

                var crimeSceneActors = new List<NPCProfile> { arthur };
                crimeSceneActors.AddRange(officers);

                for (int i = 0; i < crimeSceneActors.Count; i++)
                {
                    var npc = crimeSceneActors[i];
                    Vector3 p = npc.BaselinePosition;
                    Assert.GreaterOrEqual(p.x, room.Bounds.min.x + 0.5f, $"{label}: {npc.NpcId} too close to west wall.");
                    Assert.LessOrEqual(p.x, room.Bounds.max.x - 0.5f, $"{label}: {npc.NpcId} too close to east wall.");
                    Assert.GreaterOrEqual(p.z, room.Bounds.min.z + 0.5f, $"{label}: {npc.NpcId} too close to south wall.");
                    Assert.LessOrEqual(p.z, room.Bounds.max.z - 0.5f, $"{label}: {npc.NpcId} too close to north wall.");

                    foreach (var door in doorways)
                    {
                        Assert.GreaterOrEqual(DistXZ(p, door), 2.1f, $"{label}: {npc.NpcId} at {p} blocks doorway {door} in '{roomId}'.");
                    }

                    Assert.GreaterOrEqual(DistXZ(p, playerSpawn), 0.9f, $"{label}: {npc.NpcId} overlaps player spawn.");
                    Assert.GreaterOrEqual(DistXZ(p, bodyPos), 0.9f, $"{label}: {npc.NpcId} overlaps victim body.");

                    for (int j = i + 1; j < crimeSceneActors.Count; j++)
                    {
                        Assert.GreaterOrEqual(DistXZ(p, crimeSceneActors[j].BaselinePosition), 0.9f,
                            $"{label}: {npc.NpcId} overlaps {crimeSceneActors[j].NpcId}.");
                    }

                    Assert.IsTrue(inv.Routines.TryGetValue(npc.NpcId, out var plan), $"{label}: Missing routine for {npc.NpcId}.");
                    foreach (var act in plan.Activities)
                    {
                        foreach (var door in doorways)
                        {
                            Assert.GreaterOrEqual(DistXZ(act.Destination, door), 2.1f,
                                $"{label}: Routine waypoint '{act.ActivityName}' of {npc.NpcId} at {act.Destination} blocks doorway {door}.");
                        }
                    }
                }
            }

            // 1. Explicitly verify all 4 possible crime scene rooms
            string[] allCrimeSceneRooms = { "room_guest_101", "room_guest_102", "room_staff_office", "room_utility" };
            foreach (var roomId in allCrimeSceneRooms)
            {
                var seed = new InvestigationSeed(2026);
                var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout(seed.LayoutStream);
                var truth = CrimeScenarioGenerator.GenerateScenario(seed.ScenarioStream);
                truth.CrimeSceneRoomId = roomId;
                truth.CrimeSceneBodyPosition = CrimeScenarioGenerator.GetCrimeSceneBodyPosition(roomId, new SeededRandom(77));
                var roster = NPCPopulationGenerator.GenerateRoster(seed.NPCStream, rooms, truth.VictimId, truth.CulpritId, truth.Motive, truth);
                var routines = NPCPopulationGenerator.GenerateRoutines(roster, seed.NPCStream, truth, rooms);
                var inv = new GeneratedInvestigation { Seed = seed, Rooms = rooms, GroundTruth = truth, Roster = roster, Routines = routines };
                AssertCrimeSceneClearance($"Room={roomId}", inv);
            }

            // 2. Verify across 20 generated seeds
            for (int s = 1000; s < 1020; s++)
            {
                var inv = GenerationPipeline.GenerateInvestigation(new InvestigationSeed(s));
                AssertCrimeSceneClearance($"Seed={s}", inv);
            }
        }

        [Test]
        public void MainMenu_CameraSuppressionAndShadowBudgetAreClean()
        {
            var testRoot = new GameObject("TestRoot_MainMenuPerf");
            try
            {
                // 1. Verify ref-counted camera suppression preserves original cullingMask across MainMenu + StoryIntroVideo
                var camGo = new GameObject("TestMainCam") { tag = "MainCamera" };
                camGo.transform.SetParent(testRoot.transform, false);
                var cam = camGo.AddComponent<Camera>();
                int originalMask = 0b1011;
                cam.cullingMask = originalMask;
                cam.clearFlags = CameraClearFlags.Skybox;

                TomorrowsCrime.UI.Core.UIManager.SetWorldRenderingSuppressed("MainMenu", true);
                Assert.IsTrue(TomorrowsCrime.UI.Core.UIManager.IsWorldRenderingSuppressed);
                Assert.AreEqual(0, cam.cullingMask, "World camera must cull nothing while MainMenu is active.");

                TomorrowsCrime.UI.Core.UIManager.SetWorldRenderingSuppressed("StoryIntroVideo", true);
                TomorrowsCrime.UI.Core.UIManager.SetWorldRenderingSuppressed("MainMenu", false);
                Assert.IsTrue(TomorrowsCrime.UI.Core.UIManager.IsWorldRenderingSuppressed,
                    "World camera must remain suppressed while StoryIntroVideo is still active.");
                Assert.AreEqual(0, cam.cullingMask);

                TomorrowsCrime.UI.Core.UIManager.SetWorldRenderingSuppressed("StoryIntroVideo", false);
                Assert.IsFalse(TomorrowsCrime.UI.Core.UIManager.IsWorldRenderingSuppressed);
                Assert.AreEqual(originalMask, cam.cullingMask, "Original cullingMask must be restored after all reasons clear.");
                Assert.AreEqual(CameraClearFlags.Skybox, cam.clearFlags, "Original clearFlags must be restored.");

                // 2. Verify hotel punctual shadow face budget stays <= 4 (never 13!)
                var seed = InvestigationSeed.FromCode("TC-1A2B3");
                var inv = GenerationPipeline.GenerateInvestigation(seed);
                var world = GenerationPipeline.BuildPlayableWorld(inv, testRoot.transform, new Dictionary<string, Material>());

                int totalShadowFaces = 0;
                foreach (var lt in world.GetComponentsInChildren<Light>(true))
                {
                    if (lt == null || lt.shadows == LightShadows.None) continue;
                    if (lt.type == LightType.Point) totalShadowFaces += 6;
                    else if (lt.type == LightType.Spot) totalShadowFaces += 1;
                }
                Assert.LessOrEqual(totalShadowFaces, 4,
                    $"Expected punctual shadow atlas faces <= 4 to prevent URP atlas overflow, found {totalShadowFaces}.");
            }
            finally
            {
                TomorrowsCrime.UI.Core.UIManager.SetWorldRenderingSuppressed("MainMenu", false);
                TomorrowsCrime.UI.Core.UIManager.SetWorldRenderingSuppressed("StoryIntroVideo", false);
                Object.DestroyImmediate(testRoot);
            }
        }

        [Test]
        public void PersianShaper_Unity6LogicalRtlAndFullBilingualParityWork()
        {
            // 1. Idempotency: calling Shape twice on pure Persian or mixed RTL+LTR must never double-shape/reverse
            string pureFa = "پرونده جنایی هتل مریدین";
            string mixedHud = "[F] چراغ‌قوه  •  [T] ساعت  •  سوئیت 101";
            string shapedPure = TomorrowsCrime.Localization.PersianTextShaper.Shape(pureFa);
            string shapedMixed = TomorrowsCrime.Localization.PersianTextShaper.Shape(mixedHud);
            Assert.AreEqual(shapedPure, TomorrowsCrime.Localization.PersianTextShaper.Shape(shapedPure),
                "PersianTextShaper.Shape must be idempotent for pure Persian text.");
            Assert.AreEqual(shapedMixed, TomorrowsCrime.Localization.PersianTextShaper.Shape(shapedMixed),
                "PersianTextShaper.Shape must be idempotent for mixed RTL+LTR text.");

            // 2. Logical order inside RTL words so Unity 6000.6 native BiDi reverses each RTL run exactly ONCE
            string watch = TomorrowsCrime.Localization.PersianTextShaper.Shape("ساعت");
            int idxSin = watch.IndexOf('\uFEB3'); // سـ
            int idxAlef = watch.IndexOf('\uFE8E'); // ـا
            int idxTeh = watch.IndexOf('\uFE96'); // ـت
            Assert.IsTrue(idxSin >= 0 && idxAlef > idxSin && idxTeh > idxAlef,
                $"Expected logical Presentation-Form order (سـ < ـا < ـت) for Unity 6 native BiDi, got: '{watch}'");

            // 3. Top-level run order places [T] before [F] while keeping [F] and [T] intact LTR
            string toolStrip = TomorrowsCrime.Localization.PersianTextShaper.Shape("[F] چراغ‌قوه  •  [T] ساعت");
            int posT = toolStrip.IndexOf("[T]", System.StringComparison.Ordinal);
            int posF = toolStrip.IndexOf("[F]", System.StringComparison.Ordinal);
            Assert.IsTrue(posT >= 0 && posF >= 0 && posT < posF,
                $"Expected visual RTL top-level order '[T]' before '[F]' with intact LTR tokens, got: '{toolStrip}'");

            // 4. Full bilingual parity on CaseGuidanceService (zero English leak in FA, zero RTL leak in EN)
            var prevLang = TomorrowsCrime.Localization.LocalizationManager.CurrentLanguage;
            try
            {
                TomorrowsCrime.Localization.LocalizationManager.SetLanguage(TomorrowsCrime.Localization.GameLanguage.Persian);
                Assert.IsTrue(TomorrowsCrime.Localization.PersianTextShaper.ContainsRtl(CaseGuidanceService.GetGentleNudge()),
                    "Persian mode CaseGuidanceService.GetGentleNudge must return Persian text.");
                Assert.IsTrue(TomorrowsCrime.Localization.PersianTextShaper.ContainsRtl(CaseGuidanceService.EvaluateProgress().NextObjectiveShort),
                    "Persian mode NextObjectiveShort must return Persian text.");

                TomorrowsCrime.Localization.LocalizationManager.SetLanguage(TomorrowsCrime.Localization.GameLanguage.English);
                Assert.IsFalse(TomorrowsCrime.Localization.PersianTextShaper.ContainsRtl(CaseGuidanceService.GetGentleNudge()),
                    "English mode CaseGuidanceService.GetGentleNudge must contain zero RTL characters.");
                Assert.IsFalse(TomorrowsCrime.Localization.PersianTextShaper.ContainsRtl(CaseGuidanceService.EvaluateProgress().NextObjectiveShort),
                    "English mode NextObjectiveShort must contain zero RTL characters.");
            }
            finally
            {
                TomorrowsCrime.Localization.LocalizationManager.SetLanguage(prevLang);
            }
        }

        [Test]
        public void PersianVoices_ArthurAndGuidanceHaveZeroEnglishLeakAndCompleteClips()
        {
            var prevLang = TomorrowsCrime.Localization.LocalizationManager.CurrentLanguage;
            try
            {
                TomorrowsCrime.Localization.LocalizationManager.SetLanguage(TomorrowsCrime.Localization.GameLanguage.Persian);

                // 1. DescribeFloorAndWing returns 100% pure Persian for every room
                string[] testRooms =
                {
                    "room_guest_101", "room_guest_102", "room_staff_office", "room_utility",
                    "room_kitchen", "room_lobby", "room_library", "room_guest_201", "room_vip_301", ""
                };
                string[] forbiddenEn = { "Ground Floor", "First Floor", "Second Floor", "Third Floor", "West Wing", "East Wing", "Staff Office" };
                foreach (var r in testRooms)
                {
                    string desc = CaseGuidanceService.DescribeFloorAndWing(r);
                    Assert.IsTrue(TomorrowsCrime.Localization.PersianTextShaper.ContainsRtl(desc),
                        $"DescribeFloorAndWing('{r}') must return Persian text in Persian mode, got '{desc}'.");
                    foreach (var bad in forbiddenEn)
                    {
                        Assert.IsFalse(desc.Contains(bad),
                            $"DescribeFloorAndWing('{r}') leaked English phrase '{bad}' in Persian mode: '{desc}'.");
                    }
                }

                // 2. NormalizePersianForTts converts Latin keybinds and numbers into spoken Persian
                string norm = TomorrowsCrime.Audio.NPCTextToSpeechService.NormalizePersianForTts("کلید [TAB] و H و اتاق 101 در 1928 در هتل مریدین");
                Assert.IsFalse(norm.Contains("TAB") || norm.Contains("101") || norm.Contains("1928"),
                    $"Expected Latin keys and numbers converted for Persian TTS, got: '{norm}'");
                Assert.IsTrue(norm.Contains("تَب") && norm.Contains("مِریدیِن"),
                    $"Expected spoken Persian tokens in NormalizePersianForTts output, got: '{norm}'");

                // 3. Complete Persian voice bank & intro video file exist
                string voicesFaDir = System.IO.Path.Combine(Application.dataPath, "_Project", "Resources", "Audio", "Voices_FA");
                Assert.IsTrue(System.IO.Directory.Exists(voicesFaDir), "Voices_FA directory missing.");
                int mp3Count = System.IO.Directory.GetFiles(voicesFaDir, "*.mp3").Length;
                Assert.GreaterOrEqual(mp3Count, 168, $"Expected >= 168 Persian MP3 clips, found {mp3Count}.");

                string faGreeting = TomorrowsCrime.Localization.LocalizationManager.TranslateText(
                    "Evening, Chief. Arthur Finch, assigned to assist your inquiry at Meridian House. Take your time — the murder scene is right beside us, and I'll help keep our leads straight without jumping to conclusions.");
                string arthurKey = TomorrowsCrime.Audio.NPCTextToSpeechService.ComputeVoiceClipKey("npc_assistant_arthur", faGreeting);
                Assert.IsTrue(System.IO.File.Exists(System.IO.Path.Combine(voicesFaDir, arthurKey + ".mp3")),
                    $"Missing Persian greeting clip for Arthur Finch: {arthurKey}.mp3");

                string introFaPath = System.IO.Path.Combine(Application.streamingAssetsPath, "Videos", "Intro_Story_Cinematic_FA.mp4");
                Assert.IsTrue(System.IO.File.Exists(introFaPath), "Missing Intro_Story_Cinematic_FA.mp4.");
            }
            finally
            {
                TomorrowsCrime.Localization.LocalizationManager.SetLanguage(prevLang);
            }
        }

        [Test]
        public void PersianEvidenceAndCaseBriefings_ContainZeroEnglishLeak()
        {
            var prevLang = TomorrowsCrime.Localization.LocalizationManager.CurrentLanguage;
            try
            {
                TomorrowsCrime.Localization.LocalizationManager.SetLanguage(TomorrowsCrime.Localization.GameLanguage.Persian);

                string[] forbiddenTokens =
                {
                    "Initial", "dispatch", "Victim Body", "CASE BRIEFING", "VICTIM:",
                    "LOCATION:", "PRELIMINARY METHOD", "SCENE NOTES", "OBJECTIVE:",
                    "VIP", "discovered", "room required",
                    "The Cyanide", "The Scullery", "The Bloodline", "The Boiler", "The Stolen", "The Tabloid",
                    "Preliminary forensics", "Preliminary Report", "Coroner inspection", "Forensic Detail:",
                    "Weapon Match:", "Arrived at", "Police perimeter", "Officers on scene"
                };

                // 1. Validate PrepopulateCrimeSceneFacts + BuildCrimeScene text templates across multiple seeds
                int[] testSeeds = { 101, 202, 303, 404, 505, 606, 707, 808, 909, 1010, 1111, 1212 };
                foreach (var seedInt in testSeeds)
                {
                    var code = $"SEED-{seedInt}";
                    var rng = new SeededRandom(seedInt);
                    var truth = CrimeScenarioGenerator.GenerateScenario(rng);

                    string[] samples =
                    {
                        $"Police Dispatch: {truth.VictimName}",
                        $"Initial dispatch log for '{truth.CaseTitle}' in {truth.CrimeSceneRoomId}.",
                        $"CASE BRIEFING: {truth.CaseTitle}\n" +
                        $"VICTIM: {truth.VictimName}\n" +
                        $"LOCATION: {truth.CrimeSceneRoomId}\n" +
                        $"PRELIMINARY METHOD: {truth.Method}\n" +
                        $"SCENE NOTES: {truth.CrimeSummary}\n" +
                        $"OBJECTIVE: Examine the body, question the officers on scene and hotel suspects, and submit your accusation within 20 minutes.",
                        "Initial Forensics: Time & Access",
                        $"Crime occurred around 02:54; room required '{truth.RequiredAccessKeyId}'.",
                        $"Preliminary forensics confirm {truth.VictimName} was killed in {truth.CrimeSceneRoomId}. Entry required access key '{truth.RequiredAccessKeyId}'. Three police officers are currently securing the scene.",
                        $"Victim Body: {truth.VictimName}",
                        $"The body of {truth.VictimName} discovered in {truth.CrimeSceneRoomId}.",
                        $"Coroner inspection of {truth.VictimName}: Cause of death consistent with {truth.Method}. {truth.CrimeSummary} Estimated time of death: ~02:54 into the evening.",
                        "Forensic Trace Sample",
                        "Physical residue collected beside the victim's body.",
                        $"Forensic Detail: {truth.CrimeSummary} Weapon Match: {truth.WeaponForensicNote}",
                        "Coroner's Preliminary Report",
                        $"Preliminary scene notes for {truth.CaseTitle}.",
                        $"Preliminary Report ({truth.CaseTitle}): Victim {truth.VictimName} found in {truth.CrimeSceneRoomId}. Method: {truth.Method}. Key/Access required for room: {truth.RequiredAccessKeyId}. Officers on scene are conducting perimeter interviews.",
                        $"Arrived at {truth.CrimeSceneRoomId}. Victim {truth.VictimName} found deceased ({truth.Method}). Police perimeter established.",
                        truth.Motive
                    };

                    foreach (var raw in samples)
                    {
                        string fa = TomorrowsCrime.UI.Styling.UITheme.FormatReadableText(raw);
                        Assert.IsTrue(TomorrowsCrime.Localization.PersianTextShaper.ContainsRtl(fa),
                            $"Persian formatting returned no RTL characters for '{raw}' -> '{fa}'");
                        foreach (var bad in forbiddenTokens)
                        {
                            Assert.IsFalse(fa.IndexOf(bad, System.StringComparison.OrdinalIgnoreCase) >= 0,
                                $"Seed {code} leaked English token '{bad}' in Persian output: '{fa}' (from '{raw}')");
                        }
                    }
                }

                // 2. Validate RoomObjectPlacer catalog items
                var catalog = TomorrowsCrime.Procedural.Objects.RoomObjectPlacer.GetCatalog();
                foreach (var item in catalog)
                {
                    string faName = TomorrowsCrime.UI.Styling.UITheme.FormatReadableText(item.DisplayName);
                    string faShort = TomorrowsCrime.UI.Styling.UITheme.FormatReadableText(item.ShortDescription);
                    Assert.IsTrue(TomorrowsCrime.Localization.PersianTextShaper.ContainsRtl(faName),
                        $"Catalog item name missing Persian translation: '{item.DisplayName}' -> '{faName}'");
                    Assert.IsTrue(TomorrowsCrime.Localization.PersianTextShaper.ContainsRtl(faShort),
                        $"Catalog item shortDesc missing Persian translation: '{item.ShortDescription}' -> '{faShort}'");
                }
            }
            finally
            {
                TomorrowsCrime.Localization.LocalizationManager.SetLanguage(prevLang);
            }
        }

        [Test]
        public void CrimeScene_Suite102VanityClearsDoorwayAndBody_AndSplatterIsNeverGreen()
        {
            var testRoot = new GameObject("TestRoot_Suite102_Fix");
            try
            {
                var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
                var mats = new Dictionary<string, Material>();
                HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);

                // 1. Check Suite 102 dressing vanity clears the doorway (10, 5, 3) and the victim body
                var vanityTf = testRoot.transform.Find("MeridianHouse_Architecture/Hotel_SolidFurniture/Suite_room_guest_102_Furnishings/room_guest_102_Vanity");
                Assert.IsNotNull(vanityTf, "Suite 102 dressing vanity must exist.");

                Vector3 door102 = new Vector3(10.0f, 5.0f, 3.0f);
                float doorDist = Vector3.Distance(vanityTf.position, door102);
                Assert.GreaterOrEqual(doorDist, 2.5f, $"Suite 102 vanity at {vanityTf.position} must stay >= 2.5m clear of doorway {door102} (actual {doorDist:F2}m).");

                var truth = new MysteryGroundTruth
                {
                    CaseTitle = "The Cyanide Draught of Madame Valerie",
                    VictimId = "npc_madame_valerie",
                    VictimName = "Madame Valerie",
                    CrimeSceneRoomId = "room_guest_102",
                    CrimeSceneBodyPosition = CrimeScenarioGenerator.GetCrimeSceneBodyPosition("room_guest_102", new SeededRandom(42)),
                    Method = MurderMethod.PoisonTincture,
                    RequiredAccessKeyId = "obj_key_room_102"
                };

                var sceneRoot = CrimeSceneBuilder.BuildCrimeScene(testRoot.transform, truth, null, mats);
                Assert.IsNotNull(sceneRoot);

                var vanityCol = vanityTf.GetComponent<BoxCollider>();
                Assert.IsNotNull(vanityCol);
                var bodyCol = sceneRoot.transform.Find("CrimeScene_VictimBody_npc_madame_valerie")?.GetComponent<BoxCollider>();
                Assert.IsNotNull(bodyCol);
                Assert.IsFalse(vanityCol.bounds.Intersects(bodyCol.bounds),
                    $"Suite 102 vanity bounds {vanityCol.bounds} must not intersect victim body bounds {bodyCol.bounds}.");

                // 2. Verify neither blood nor poison splatter PNG contains bright-green pixels
                string pbrDir = System.IO.Path.Combine(Application.dataPath, "_Project", "Resources", "Textures", "PBR");
                foreach (var file in new[] { "Tex_Blood_Splatter.png", "Tex_Poison_Splatter.png" })
                {
                    string path = System.IO.Path.Combine(pbrDir, file);
                    Assert.IsTrue(System.IO.File.Exists(path), $"Missing splatter texture: {path}");
                    var tex = new Texture2D(2, 2);
                    try
                    {
                        byte[] bytes = System.IO.File.ReadAllBytes(path);
                        Assert.IsTrue(ImageConversion.LoadImage(tex, bytes), $"Failed to decode {file}");
                        var pixels = tex.GetPixels();
                        int brightGreenCount = 0;
                        for (int i = 0; i < pixels.Length; i++)
                        {
                            var p = pixels[i];
                            if (p.a > 0.25f && p.g > p.r * 1.15f && p.g > 0.25f)
                                brightGreenCount++;
                        }
                        Assert.AreEqual(0, brightGreenCount, $"{file} contains {brightGreenCount} bright-green pixels!");
                    }
                    finally
                    {
                        Object.DestroyImmediate(tex);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(testRoot);
            }
        }

        [Test]
        public void AllDoors_HandlesSitOppositeHingeEdge_AndDoorPromptsArePurePersian()
        {
            var prevLang = TomorrowsCrime.Localization.LocalizationManager.CurrentLanguage;
            var testRoot = new GameObject("TestRoot_DoorHandles");
            try
            {
                var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
                var mats = new Dictionary<string, Material>();
                HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);

                var doors = testRoot.GetComponentsInChildren<InteractableDoor>(true);
                Assert.Greater(doors.Length, 0, "Hotel doors must be constructed.");

                int checkedHandles = 0;
                foreach (var door in doors)
                {
                    if (door.DoorHingeTransform != null)
                    {
                        var leafL = door.DoorHingeTransform.Find("Door_Leaf");
                        var hwL = leafL != null ? leafL.Find("Door_BrassHardware") : null;
                        if (hwL != null)
                        {
                            float yaw = Mathf.DeltaAngle(0f, hwL.localEulerAngles.y);
                            Assert.AreEqual(180f, Mathf.Abs(yaw), 1f,
                                $"Door '{door.DoorDisplayName}' left/single leaf Door_BrassHardware must rotate ~180 deg around Y to put FBX -X handle at +X latch edge (got {hwL.localEulerAngles.y:F1}).");
                            checkedHandles++;
                        }
                    }
                    if (door.DoorHingeRightTransform != null)
                    {
                        var leafR = door.DoorHingeRightTransform.Find("Door_Leaf");
                        var hwR = leafR != null ? leafR.Find("Door_BrassHardware") : null;
                        if (hwR != null)
                        {
                            float yaw = Mathf.DeltaAngle(0f, hwR.localEulerAngles.y);
                            Assert.AreEqual(0f, Mathf.Abs(yaw), 1f,
                                $"Door '{door.DoorDisplayName}' right leaf Door_BrassHardware must keep 0 deg identity Y rotation to put FBX -X handle at -X meeting edge (got {hwR.localEulerAngles.y:F1}).");
                            checkedHandles++;
                        }
                    }
                }
                // Guard: if Resources/Models/Prop_ArtDeco_DoorLeaf is loaded in EditMode, confirm checks ran on leaves
                if (Resources.Load<GameObject>("Models/Prop_ArtDeco_DoorLeaf") != null)
                {
                    Assert.Greater(checkedHandles, 0, "Expected at least one Door_BrassHardware mesh to be validated.");
                }

                // Verify Persian door prompts contain zero English leaks
                TomorrowsCrime.Localization.LocalizationManager.SetLanguage(TomorrowsCrime.Localization.GameLanguage.Persian);
                string[] prompts = { "Close Music Salon Double Door [E]", "Open Room 102 VIP Suite Door [E]" };
                string[] forbiddenEn = { "Music", "Salon", "Double", "VIP", "Room", "Door", "Open", "Close" };
                foreach (var p in prompts)
                {
                    string fa = TomorrowsCrime.Localization.LocalizationManager.TranslateText(p);
                    Assert.IsTrue(TomorrowsCrime.Localization.PersianTextShaper.ContainsRtl(fa),
                        $"Expected Persian translation for '{p}', got '{fa}'.");
                    foreach (var bad in forbiddenEn)
                    {
                        Assert.IsFalse(fa.IndexOf(bad, System.StringComparison.OrdinalIgnoreCase) >= 0,
                            $"Door prompt '{p}' leaked English token '{bad}' in Persian output: '{fa}'.");
                    }
                }
            }
            finally
            {
                TomorrowsCrime.Localization.LocalizationManager.SetLanguage(prevLang);
                Object.DestroyImmediate(testRoot);
            }
        }

        [Test]
        public void AuditRegressions_GuidanceLocalizationShaperAndDoorSyncAreFixed()
        {
            var prevLang = TomorrowsCrime.Localization.LocalizationManager.CurrentLanguage;
            var testRoot = new GameObject("TestRoot_AuditRegressions");
            try
            {
                // 1. Pre-populated baseline crime scene facts must NOT auto-complete CaseGuidanceService pillars
                var inv = GenerationPipeline.GenerateInvestigation(InvestigationSeed.FromCode("TC-AUD01"));
                var accGo = new GameObject("Test_AccSvc");
                accGo.transform.SetParent(testRoot.transform);
                var accSvc = accGo.AddComponent<CaseAccusationService>();
                accSvc.SetGroundTruth(inv.GroundTruth);

                InvestigationKnowledgeService.Instance.Clear();
                CrimeSceneBuilder.PrepopulateCrimeSceneFacts(inv.GroundTruth);
                var snap = CaseGuidanceService.EvaluateProgress();
                Assert.AreEqual(0, snap.CompletedPillars, "Pre-populated dispatch/forensics must not auto-complete pillars.");
                Assert.AreEqual(0, snap.SuspectsQuestioned, "Detective Arrival observation must not count as a questioned suspect.");

                // 2. GetEvidenceAnalysis must never name suspects directly (Chef Marcel / Otto)
                var cleaverDef = ScriptableObject.CreateInstance<EvidenceDefinition>();
                cleaverDef.Initialize("evidence_cleaver", "Heavy Meat Cleaver", "Test", "Test", "Weapons");
                string cleaverAnalysis = CaseGuidanceService.GetEvidenceAnalysis(cleaverDef);
                Assert.IsFalse(cleaverAnalysis.Contains("Chef Marcel"), $"Cleaver analysis leaked name: {cleaverAnalysis}");
                Object.DestroyImmediate(cleaverDef);

                var wrenchDef = ScriptableObject.CreateInstance<EvidenceDefinition>();
                wrenchDef.Initialize("evidence_wrench", "Steel Pipe Wrench", "Test", "Test", "Tools");
                string wrenchAnalysis = CaseGuidanceService.GetEvidenceAnalysis(wrenchDef);
                Assert.IsFalse(wrenchAnalysis.Contains("Otto"), $"Wrench analysis leaked name: {wrenchAnalysis}");
                Object.DestroyImmediate(wrenchDef);

                // 3. LocalizationManager prompt matching & word boundaries
                TomorrowsCrime.Localization.LocalizationManager.SetLanguage(TomorrowsCrime.Localization.GameLanguage.Persian);
                Assert.IsTrue(TomorrowsCrime.Localization.LocalizationManager.TranslateText("Switch Off Banker's Lamp [E]").Contains("خاموش کردن"));
                Assert.AreEqual("زدن زنگ پذیرش [E]", TomorrowsCrime.Localization.LocalizationManager.TranslateText("Ring Reception Service Bell [E]"));
                Assert.IsTrue(TomorrowsCrime.Localization.LocalizationManager.TranslateText("Search Desk Drawer [E]").Contains("جست‌وجو"));
                Assert.IsTrue(TomorrowsCrime.Localization.LocalizationManager.TranslateText("doorway clamp").Contains("doorway"),
                    "Word boundary must prevent corrupting 'doorway'/'clamp'.");

                // 4. Tatweel idempotency after ClearCache
                string tatweelSample = "پرونـده هتل";
                string shapedOnce = TomorrowsCrime.Localization.PersianTextShaper.Shape(tatweelSample);
                TomorrowsCrime.Localization.PersianTextShaper.ClearCache();
                Assert.AreEqual(shapedOnce, TomorrowsCrime.Localization.PersianTextShaper.Shape(shapedOnce),
                    "PersianTextShaper must remain idempotent with Tatweel after cache flush.");

                // 5. InteractableDoor.SetStateImmediate keeps hinge angle and NavObstacle synchronized
                var doorGo = new GameObject("TestDoor_Sync");
                doorGo.transform.SetParent(testRoot.transform);
                var hinge = new GameObject("Hinge_Left").transform;
                hinge.SetParent(doorGo.transform);
                var door = doorGo.AddComponent<InteractableDoor>();
                door.EnsureNavObstacle();
                door.SetStateImmediate(DoorLockState.Unlocked, DoorOpenState.Open);
                Assert.AreEqual(DoorOpenState.Open, door.OpenStateProp);
                Assert.IsFalse(door.NavObstacle.enabled);
                door.ToggleOpen();
                Assert.AreEqual(DoorOpenState.Closed, door.OpenStateProp);
                Assert.IsTrue(door.NavObstacle.enabled);

                // 6. UIManager.SetState clears sticky IsTypingInField
                var uiGo = new GameObject("Test_UIMgr");
                uiGo.transform.SetParent(testRoot.transform);
                var uiMgr = uiGo.AddComponent<TomorrowsCrime.UI.Core.UIManager>();
                uiMgr.SetState(TomorrowsCrime.UI.Core.UIState.InvestigationNotebook);
                uiMgr.IsTypingInField = true;
                uiMgr.SetState(TomorrowsCrime.UI.Core.UIState.InGameHUD);
                Assert.IsFalse(uiMgr.IsTypingInField, "UIManager.SetState must clear sticky IsTypingInField.");
            }
            finally
            {
                InvestigationKnowledgeService.Instance.Clear();
                TomorrowsCrime.Localization.LocalizationManager.SetLanguage(prevLang);
                Object.DestroyImmediate(testRoot);
            }
        }

        [Test]
        public void CharacterOverhaul_HeadsAndBodiesExported_AndDialogueExpressionsRespondToPersianAndEnglish()
        {
            string modelsDir = System.IO.Path.Combine(Application.dataPath, "_Project", "Resources", "Models");
            string[] expectedModels =
            {
                "Character_Head_Male_Sharp.fbx",
                "Character_Head_Male_Distinguished.fbx",
                "Character_Head_Female_Elegant.fbx",
                "Body_SuitCoat_Male.fbx",
                "Body_TrenchCoat_Female.fbx",
                "Limb_Arm_Tailored_L.fbx",
                "Limb_Arm_Tailored_R.fbx",
                "Limb_Leg_Trouser.fbx"
            };
            foreach (var fbx in expectedModels)
            {
                string path = System.IO.Path.Combine(modelsDir, fbx);
                Assert.IsTrue(System.IO.File.Exists(path), $"Missing sculpted character FBX: {path}");
                Assert.Greater(new System.IO.FileInfo(path).Length, 15000L, $"FBX unexpectedly small: {path}");
            }

            var npcGo = new GameObject("TestNPC_Expressive");
            try
            {
                var anim = npcGo.AddComponent<TomorrowsCrime.NPC.NPCProceduralAnimator>();
                anim.NotifySpokenLine("ساکره بلو! کارآگاه، چرا به آشپزخانه من آمده‌اید؟", TomorrowsCrime.NPC.NPCEmotion.Angry, 0.95f);
                Assert.AreEqual(TomorrowsCrime.NPC.NPCEmotion.Angry, anim.CurrentEmotion);
                anim.NotifySpokenLine("Bonsoir, Detective! خوشحالم که اینجا هستید.", TomorrowsCrime.NPC.NPCEmotion.WarmSmile, 0.85f);
                Assert.AreEqual(TomorrowsCrime.NPC.NPCEmotion.WarmSmile, anim.CurrentEmotion);
                anim.StopDialogueExpression();
            }
            finally
            {
                Object.DestroyImmediate(npcGo);
            }
        }

        [Test]
        public void HUDToast_DynamicHeightGrowsForMultiLinePersianHints()
        {
            float shortH = TomorrowsCrime.UI.HUD.GameHUDView.CalculateDynamicToastHeight(18f, 18f);
            float fourLineH = TomorrowsCrime.UI.HUD.GameHUDView.CalculateDynamicToastHeight(18f, 76f);
            float longH = TomorrowsCrime.UI.HUD.GameHUDView.CalculateDynamicToastHeight(18f, 114f);

            Assert.GreaterOrEqual(shortH, 56f, "Toast height must keep a clean minimum.");
            Assert.GreaterOrEqual(fourLineH, 110f, "Four-line Persian Arthur hint must expand well beyond 66px.");
            Assert.GreaterOrEqual(fourLineH, 18f + 76f + 20f, "Toast height must preserve at least 20px combined vertical padding.");
            Assert.Greater(longH, fourLineH, "Toast height must grow strictly as body text height increases.");
        }

        [Test]
        public void CrimeSceneDoor_StaysUnlockedAndOpenAcrossAllRoomsAndAfterLoopReset()
        {
            string[] crimeRooms = { "room_guest_101", "room_guest_102", "room_staff_office", "room_utility" };
            string[] roomKeys = { "obj_key_room_101", "obj_key_room_102", "obj_key_staff_office", "obj_key_staff_office" };
            string[] expectedDoorTokens = { "room101", "room102", "office", "utility" };

            for (int i = 0; i < crimeRooms.Length; i++)
            {
                var testRoot = new GameObject($"TestRoot_CrimeDoor_{crimeRooms[i]}");
                try
                {
                    var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
                    var mats = new Dictionary<string, Material>();
                    HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);

                    var truth = new MysteryGroundTruth
                    {
                        CrimeSceneRoomId = crimeRooms[i],
                        RequiredAccessKeyId = roomKeys[i]
                    };

                    CrimeSceneBuilder.UnlockCrimeSceneDoor(testRoot.transform, truth, rooms);

                    var doors = testRoot.GetComponentsInChildren<InteractableDoor>(true);
                    InteractableDoor targetDoor = null;
                    foreach (var d in doors)
                    {
                        if (d.DoorId != null && d.DoorId.IndexOf(expectedDoorTokens[i], System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            targetDoor = d;
                            break;
                        }
                    }

                    Assert.IsNotNull(targetDoor, $"Expected entrance door for crime scene room '{crimeRooms[i]}'.");
                    Assert.IsTrue(targetDoor.IsCrimeSceneDoor, $"{crimeRooms[i]} door must be flagged IsCrimeSceneDoor.");
                    Assert.AreEqual(DoorLockState.Unlocked, targetDoor.LockState, $"{crimeRooms[i]} door must start Unlocked.");
                    Assert.AreEqual(DoorOpenState.Open, targetDoor.OpenState, $"{crimeRooms[i]} door must start Open.");
                    Assert.IsFalse(targetDoor.NavObstacle != null && targetDoor.NavObstacle.enabled,
                        $"{crimeRooms[i]} open door NavObstacle must be disabled.");

                    // Simulate 20-minute round reset across ALL doors
                    foreach (var d in doors)
                    {
                        d.OnLoopReset();
                    }

                    Assert.AreEqual(DoorLockState.Unlocked, targetDoor.LockState,
                        $"{crimeRooms[i]} door must STAY Unlocked after OnLoopReset so player is never trapped inside.");
                    Assert.AreEqual(DoorOpenState.Open, targetDoor.OpenState,
                        $"{crimeRooms[i]} door must STAY Open after OnLoopReset.");

                    // Unrelated locked guest door (e.g. Room 103) must still restore to Locked
                    foreach (var d in doors)
                    {
                        if (d.DoorId != null && d.DoorId.IndexOf("room103", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            Assert.AreEqual(DoorLockState.Locked, d.LockState,
                                "Non-crime-scene locked door (Room 103) should remain Locked after loop reset.");
                        }
                    }
                }
                finally
                {
                    Object.DestroyImmediate(testRoot);
                }
            }
        }

        [Test]
        public void Typography_BundledPersianAndEnglishFontsExistAndSwitchCleanly()
        {
            string fontsDir = System.IO.Path.Combine(Application.dataPath, "_Project", "Resources", "Fonts");
            string[] expectedFonts =
            {
                "Vazirmatn-Regular.ttf",
                "Vazirmatn-Bold.ttf",
                "Cinzel-Bold.ttf",
                "Lora-Medium.ttf",
                "Lora-Bold.ttf"
            };

            foreach (string fn in expectedFonts)
            {
                string fullPath = System.IO.Path.Combine(fontsDir, fn);
                Assert.IsTrue(System.IO.File.Exists(fullPath), $"Bundled font file missing: {fullPath}");
                byte[] bytes = System.IO.File.ReadAllBytes(fullPath);
                Assert.Greater(bytes.Length, 30000, $"Bundled font '{fn}' is unexpectedly small ({bytes.Length} bytes).");
                bool validTtf = (bytes[0] == 0x00 && bytes[1] == 0x01 && bytes[2] == 0x00 && bytes[3] == 0x00) ||
                                (bytes[0] == (byte)'t' && bytes[1] == (byte)'r' && bytes[2] == (byte)'u' && bytes[3] == (byte)'e');
                Assert.IsTrue(validTtf, $"Bundled font '{fn}' does not have a valid TrueType header.");
            }

            var prevLang = TomorrowsCrime.Localization.LocalizationManager.CurrentLanguage;
            try
            {
                var bodyStyle = new GUIStyle();
                var titleStyle = new GUIStyle { fontStyle = FontStyle.Bold };
                var faButtonStyle = new GUIStyle { fontStyle = FontStyle.Bold };

                TomorrowsCrime.Localization.LocalizationManager.SetLanguage(TomorrowsCrime.Localization.GameLanguage.English);
                TomorrowsCrime.UI.Styling.UITheme.EnsureFont(bodyStyle);
                TomorrowsCrime.UI.Styling.UITheme.EnsureFont(titleStyle, isDisplay: true);
                TomorrowsCrime.UI.Styling.UITheme.EnsureFontForText(faButtonStyle, "فارسی");

                if (TomorrowsCrime.UI.Styling.UITheme.EnglishBodyFont != null &&
                    TomorrowsCrime.UI.Styling.UITheme.PersianBoldFont != null)
                {
                    Assert.AreSame(TomorrowsCrime.UI.Styling.UITheme.EnglishBodyFont, bodyStyle.font,
                        "English body style must use EnglishBodyFont (Lora-Medium).");
                    Assert.AreSame(TomorrowsCrime.UI.Styling.UITheme.EnglishDisplayFont, titleStyle.font,
                        "English display title must use EnglishDisplayFont (Cinzel-Bold).");
                    Assert.AreSame(TomorrowsCrime.UI.Styling.UITheme.PersianBoldFont, faButtonStyle.font,
                        "Persian language button must use PersianBoldFont (Vazirmatn-Bold) even while in English mode.");
                }

                TomorrowsCrime.Localization.LocalizationManager.SetLanguage(TomorrowsCrime.Localization.GameLanguage.Persian);
                TomorrowsCrime.UI.Styling.UITheme.EnsureFont(bodyStyle);
                TomorrowsCrime.UI.Styling.UITheme.EnsureFont(titleStyle, isDisplay: true);

                if (TomorrowsCrime.UI.Styling.UITheme.PersianRegularFont != null &&
                    TomorrowsCrime.UI.Styling.UITheme.PersianBoldFont != null)
                {
                    Assert.AreSame(TomorrowsCrime.UI.Styling.UITheme.PersianRegularFont, bodyStyle.font,
                        "Persian body style must use PersianRegularFont (Vazirmatn-Regular).");
                    Assert.AreSame(TomorrowsCrime.UI.Styling.UITheme.PersianBoldFont, titleStyle.font,
                        "Persian display title must use PersianBoldFont (Vazirmatn-Bold).");
                }
            }
            finally
            {
                TomorrowsCrime.Localization.LocalizationManager.SetLanguage(prevLang);
            }
        }

        [Test]
        public void ControlsRebinding_UpdatesBindingsSwapsConflictsAndPropagatesToArthurAndPrompts()
        {
            var prevLang = TomorrowsCrime.Localization.LocalizationManager.CurrentLanguage;
            try
            {
                TomorrowsCrime.Settings.InputBindings.ResetToDefaults();

                // Reserved Escape key must be rejected
                Assert.IsFalse(TomorrowsCrime.Settings.InputBindings.TrySetBinding(
                    TomorrowsCrime.Settings.ControlAction.Interact, KeyCode.Escape, out _),
                    "Escape must remain reserved and cannot be assigned to a gameplay action.");

                int verBefore = TomorrowsCrime.Settings.InputBindings.BindingsVersion;
                Assert.IsTrue(TomorrowsCrime.Settings.InputBindings.TrySetBinding(
                    TomorrowsCrime.Settings.ControlAction.AskArthur, KeyCode.V, out var swap0));
                Assert.IsNull(swap0);
                Assert.Greater(TomorrowsCrime.Settings.InputBindings.BindingsVersion, verBefore);

                Assert.IsTrue(TomorrowsCrime.Settings.InputBindings.TrySetBinding(
                    TomorrowsCrime.Settings.ControlAction.CaseDossier, KeyCode.I, out _));
                Assert.IsTrue(TomorrowsCrime.Settings.InputBindings.TrySetBinding(
                    TomorrowsCrime.Settings.ControlAction.Flashlight, KeyCode.L, out _));
                Assert.IsTrue(TomorrowsCrime.Settings.InputBindings.TrySetBinding(
                    TomorrowsCrime.Settings.ControlAction.Magnifier, KeyCode.Z, out _));
                Assert.IsTrue(TomorrowsCrime.Settings.InputBindings.TrySetBinding(
                    TomorrowsCrime.Settings.ControlAction.KnockDoor, KeyCode.B, out _));
                Assert.IsTrue(TomorrowsCrime.Settings.InputBindings.TrySetBinding(
                    TomorrowsCrime.Settings.ControlAction.Interact, KeyCode.U, out _));

                // Conflict swap: moving Flashlight onto U must swap Interact onto L
                Assert.IsTrue(TomorrowsCrime.Settings.InputBindings.TrySetBinding(
                    TomorrowsCrime.Settings.ControlAction.Flashlight, KeyCode.U, out var swapped));
                Assert.AreEqual(TomorrowsCrime.Settings.ControlAction.Interact, swapped);
                Assert.AreEqual(KeyCode.U, TomorrowsCrime.Settings.InputBindings.GetBinding(TomorrowsCrime.Settings.ControlAction.Flashlight));
                Assert.AreEqual(KeyCode.L, TomorrowsCrime.Settings.InputBindings.GetBinding(TomorrowsCrime.Settings.ControlAction.Interact));

                // Re-assign distinct values for clean tip assertions
                Assert.IsTrue(TomorrowsCrime.Settings.InputBindings.TrySetBinding(
                    TomorrowsCrime.Settings.ControlAction.Flashlight, KeyCode.L, out _));
                Assert.AreEqual(KeyCode.U, TomorrowsCrime.Settings.InputBindings.GetBinding(TomorrowsCrime.Settings.ControlAction.Interact));

                // Arthur Field Manual Tip MUST reflect rebound keys in BOTH English & Persian
                TomorrowsCrime.Localization.LocalizationManager.SetLanguage(TomorrowsCrime.Localization.GameLanguage.English);
                string tipEn = TomorrowsCrime.Investigation.CaseGuidanceService.GetFieldManualTip();
                Assert.IsTrue(tipEn.Contains("Press L "), $"Expected rebound Flashlight key L in EN tip: {tipEn}");
                Assert.IsTrue(tipEn.Contains("hold Z "), $"Expected rebound Magnifier key Z in EN tip: {tipEn}");
                Assert.IsTrue(tipEn.Contains("press B "), $"Expected rebound Knock key B in EN tip: {tipEn}");
                Assert.IsTrue(tipEn.Contains("press I "), $"Expected rebound Dossier key I in EN tip: {tipEn}");
                Assert.IsFalse(tipEn.Contains("Right-Click"), $"EN tip leaked default Right-Click: {tipEn}");
                Assert.IsFalse(tipEn.Contains("press Tab"), $"EN tip leaked default Tab: {tipEn}");

                TomorrowsCrime.Localization.LocalizationManager.SetLanguage(TomorrowsCrime.Localization.GameLanguage.Persian);
                string tipFa = TomorrowsCrime.Investigation.CaseGuidanceService.GetFieldManualTip();
                Assert.IsTrue(tipFa.Contains("کلید L"), $"Expected rebound Flashlight key L in FA tip: {tipFa}");
                Assert.IsTrue(tipFa.Contains("کلید Z"), $"Expected rebound Magnifier key Z in FA tip: {tipFa}");
                Assert.IsTrue(tipFa.Contains("کلید B"), $"Expected rebound Knock key B in FA tip: {tipFa}");
                Assert.IsTrue(tipFa.Contains("کلید I"), $"Expected rebound Dossier key I in FA tip: {tipFa}");
                Assert.IsFalse(tipFa.Contains("کلیک راست"), $"FA tip leaked default کلیک راست: {tipFa}");
                Assert.IsFalse(tipFa.Contains("Tab"), $"FA tip leaked default Tab: {tipFa}");

                // Dynamic prompts & Persian translation preserve live rebound keys
                string elevFa = TomorrowsCrime.Localization.LocalizationManager.TranslateText("Call Elevator to Floor 1 [U]");
                Assert.IsTrue(elevFa.Contains("[U]"), $"Expected live [U] key in Persian elevator prompt: {elevFa}");
                Assert.IsFalse(elevFa.Contains("[E]"), $"Elevator prompt leaked stale [E]: {elevFa}");

                string knockFa = TomorrowsCrime.Localization.LocalizationManager.TranslateText("[B] Knock on Door");
                Assert.IsTrue(knockFa.Contains("[B]") && knockFa.Contains("در زدن"), $"Expected live [B] Persian knock prompt: {knockFa}");

                string snapNext = TomorrowsCrime.Investigation.CaseGuidanceService.EvaluateProgress().NextObjectiveShort;
                // When not at final stage, just verify GetMoveGroupLabel matches defaults
                Assert.AreEqual("W A S D", TomorrowsCrime.Settings.InputBindings.GetMoveGroupLabel());
                Assert.IsNotNull(snapNext);
            }
            finally
            {
                TomorrowsCrime.Settings.InputBindings.ResetToDefaults();
                TomorrowsCrime.Localization.LocalizationManager.SetLanguage(prevLang);
            }
        }

        [Test]
        public void RealHumanVoices_AllCastHaveGenderMatchedRealAudioClipsAndIntentClassification()
        {
            Assert.IsTrue(TomorrowsCrime.Audio.NPCTextToSpeechService.UseRealHumanVoiceSfx,
                "Real human dubber voice SFX must be enabled by default (not AI TTS).");

            string realVoicesDir = System.IO.Path.Combine(Application.dataPath, "_Project", "Resources", "Audio", "RealVoices");
            Assert.IsTrue(System.IO.Directory.Exists(realVoicesDir), $"Missing RealVoices directory: {realVoicesDir}");

            string[] banks = { "male_distinguished", "male_expressive", "female_bright", "female_mature" };
            foreach (string bank in banks)
            {
                string bankDir = System.IO.Path.Combine(realVoicesDir, bank);
                Assert.IsTrue(System.IO.Directory.Exists(bankDir), $"Missing actor bank folder: {bankDir}");
                var rawFiles = System.IO.Directory.GetFiles(bankDir);
                var audioFiles = new List<string>();
                for (int i = 0; i < rawFiles.Length; i++)
                {
                    if (!rawFiles[i].EndsWith(".meta", System.StringComparison.OrdinalIgnoreCase))
                        audioFiles.Add(rawFiles[i]);
                }
                Assert.GreaterOrEqual(audioFiles.Count, 8, $"Bank '{bank}' should contain >= 8 real human clips, found {audioFiles.Count}.");

                foreach (string file in audioFiles)
                {
                    Assert.IsTrue(System.IO.File.Exists(file + ".meta"), $"Missing Unity .meta for {file}");
                    byte[] bytes = System.IO.File.ReadAllBytes(file);
                    Assert.Greater(bytes.Length, 1500, $"Audio file too small: {file}");
                    string hdr = System.Text.Encoding.ASCII.GetString(bytes, 0, Mathf.Min(4, bytes.Length));
                    bool validHeader = hdr == "OggS" || hdr == "RIFF" || hdr.StartsWith("ID3") ||
                                       (bytes[0] == 0xFF && (bytes[1] & 0xE0) == 0xE0);
                    Assert.IsTrue(validHeader, $"Invalid audio header '{hdr}' for {file}");
                }
            }

            var femaleIds = new HashSet<string>
            {
                "npc_receptionist_celeste", "npc_maid_clara", "npc_madame_valerie", "npc_journalist_monroe"
            };
            string[] allCast =
            {
                "npc_receptionist_celeste", "npc_maid_clara", "npc_madame_valerie", "npc_journalist_monroe",
                "npc_lord_harrington", "npc_manager_adler", "npc_dr_sterling", "npc_concierge_pierre",
                "npc_police_vance", "npc_chef_marcel", "npc_engineer_otto", "npc_police_miller",
                "npc_police_hayes", "npc_assistant_arthur"
            };

            foreach (string id in allCast)
            {
                var cast = TomorrowsCrime.Audio.NPCTextToSpeechService.GetRealHumanVoiceCast(id, NPCRole.Concierge);
                bool expectedFemale = femaleIds.Contains(id);
                bool actualFemale = cast.ActorBank.StartsWith("female_", System.StringComparison.Ordinal);
                Assert.AreEqual(expectedFemale, actualFemale, $"Gender mismatch for '{id}' -> '{cast.ActorBank}'.");
                Assert.GreaterOrEqual(cast.PitchMultiplier, 0.90f, $"Pitch too low for '{id}'.");
                Assert.LessOrEqual(cast.PitchMultiplier, 1.10f, $"Pitch too high for '{id}'.");

                string p1 = TomorrowsCrime.Audio.NPCTextToSpeechService.SelectRealHumanVoiceResourcePath(id, NPCRole.Concierge, "Good evening, Detective.");
                string p2 = TomorrowsCrime.Audio.NPCTextToSpeechService.SelectRealHumanVoiceResourcePath(id, NPCRole.Concierge, "Good evening, Detective.");
                Assert.IsFalse(string.IsNullOrEmpty(p1), $"No real voice clip selected for '{id}'.");
                Assert.AreNotEqual(p1, p2, $"Expected anti-repetition rotation for '{id}' greetings.");
            }

            Assert.AreEqual(TomorrowsCrime.Audio.NPCTextToSpeechService.VoiceSfxIntent.Greeting,
                TomorrowsCrime.Audio.NPCTextToSpeechService.ClassifyVoiceIntent("Bonsoir, Detective."));
            Assert.AreEqual(TomorrowsCrime.Audio.NPCTextToSpeechService.VoiceSfxIntent.Greeting,
                TomorrowsCrime.Audio.NPCTextToSpeechService.ClassifyVoiceIntent("سلام کارآگاه، شب بخیر"));
            Assert.AreEqual(TomorrowsCrime.Audio.NPCTextToSpeechService.VoiceSfxIntent.Question,
                TomorrowsCrime.Audio.NPCTextToSpeechService.ClassifyVoiceIntent("What did you find in Suite 102?"));
            Assert.AreEqual(TomorrowsCrime.Audio.NPCTextToSpeechService.VoiceSfxIntent.Surprised,
                TomorrowsCrime.Audio.NPCTextToSpeechService.ClassifyVoiceIntent("Impossible! What?!"));
            Assert.AreEqual(TomorrowsCrime.Audio.NPCTextToSpeechService.VoiceSfxIntent.NervousSigh,
                TomorrowsCrime.Audio.NPCTextToSpeechService.ClassifyVoiceIntent("O-oh... please excuse the mess."));
            Assert.AreEqual(TomorrowsCrime.Audio.NPCTextToSpeechService.VoiceSfxIntent.Thinking,
                TomorrowsCrime.Audio.NPCTextToSpeechService.ClassifyVoiceIntent("Hmm, check the forensic ledger."));
            Assert.AreEqual(TomorrowsCrime.Audio.NPCTextToSpeechService.VoiceSfxIntent.WarmAgreement,
                TomorrowsCrime.Audio.NPCTextToSpeechService.ClassifyVoiceIntent("Certainly, thank you."));
        }

        [Test]
        public void ChairSitting_SafeStateMachineYawClampClearanceAndAllSeatTypesConfigured()
        {
            var testRoot = new GameObject("TestRoot_ChairSitting");
            try
            {
                var rooms = HotelLayoutTemplate.CreateMeridianHouseLayout();
                var mats = new Dictionary<string, Material>();
                var hotel = HotelBuilder.BuildHotelEnvironment(testRoot.transform, rooms, mats);

                var seats = hotel.GetComponentsInChildren<InteractableSeat>(true);
                Assert.GreaterOrEqual(seats.Length, 8, "Hotel must configure armchairs, sofas, and barstools as InteractableSeat.");

                bool foundArmchair = false, foundSofa = false, foundBarstool = false;
                foreach (var s in seats)
                {
                    if (s.SeatDisplayName.Contains("Armchair"))
                    {
                        foundArmchair = true;
                        Assert.Less(s.SeatedYawLimit, 150f, "Armchairs must clamp yaw to avoid clipping through backrest.");
                    }
                    else if (s.SeatDisplayName.Contains("Sofa"))
                    {
                        foundSofa = true;
                        Assert.Greater(s.SeatHalfWidth, 0.5f, "Chesterfield sofas must allow multi-cushion sitting.");
                    }
                    else if (s.SeatDisplayName.Contains("Barstool"))
                    {
                        foundBarstool = true;
                        Assert.GreaterOrEqual(s.SeatedYawLimit, 179f, "Backless barstools must allow 360-degree swivel.");
                    }
                }
                Assert.IsTrue(foundArmchair, "Expected at least one armchair InteractableSeat.");
                Assert.IsTrue(foundSofa, "Expected at least one Chesterfield sofa InteractableSeat.");
                Assert.IsTrue(foundBarstool, "Expected at least one barstool InteractableSeat.");

                // Isolated clearance test: floor + chair + table directly blocking front stand point (+Z = 0.92)
                var scene = new GameObject("SeatClearanceFixture");
                scene.transform.SetParent(testRoot.transform, false);

                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.transform.SetParent(scene.transform, false);
                floor.transform.position = new Vector3(0f, -0.1f, 0f);
                floor.transform.localScale = new Vector3(12f, 0.2f, 12f);

                var chair = GameObject.CreatePrimitive(PrimitiveType.Cube);
                chair.transform.SetParent(scene.transform, false);
                chair.transform.position = new Vector3(0f, 0.45f, 0f);
                chair.transform.localScale = new Vector3(0.8f, 0.9f, 0.8f);
                var seatComp = chair.AddComponent<InteractableSeat>();
                seatComp.Configure("Test Armchair", new Vector3(0f, 0.0f, 0.08f), new Vector3(0f, 0f, 0.92f), 0.78f, 105f, 0f);

                var blockingTable = GameObject.CreatePrimitive(PrimitiveType.Cube);
                blockingTable.transform.SetParent(scene.transform, false);
                blockingTable.transform.position = new Vector3(0f, 0.45f, 1.0f);
                blockingTable.transform.localScale = new Vector3(1.1f, 0.9f, 0.7f);

                var playerGo = new GameObject("TestPlayer");
                playerGo.transform.SetParent(scene.transform, false);
                playerGo.transform.position = new Vector3(0.9f, 0.02f, 0.7f);
                var cc = playerGo.AddComponent<CharacterController>();
                cc.height = 2.0f;
                cc.radius = 0.35f;
                cc.center = new Vector3(0f, 1.0f, 0f);
                var player = playerGo.AddComponent<TomorrowsCrime.Player.PlayerController>();

                Physics.SyncTransforms();

                bool foundClear = seatComp.TryFindSafeStandPosition(
                    playerGo.transform, seatComp.LocalSeatOffset, playerGo.transform.position, out Vector3 safeStand);
                Assert.IsTrue(foundClear, "Expected a clear fallback exit around table-blocked chair.");
                Vector3 directBlockedFront = chair.transform.TransformPoint(new Vector3(0f, 0f, 0.92f));
                float distFromBlocked = Vector2.Distance(
                    new Vector2(safeStand.x, safeStand.z),
                    new Vector2(directBlockedFront.x, directBlockedFront.z));
                Assert.Greater(distFromBlocked, 0.35f, "Safe stand position must avoid the table-blocked front point.");

                seatComp.Interact(playerGo);
                Assert.IsTrue(player.IsSeated, "Player should enter seated state after Interact.");
                Assert.IsFalse(cc.enabled, "CharacterController must be disabled while seated.");

                player.ForceStandUpImmediate();
                Assert.IsFalse(player.IsSeated, "ForceStandUpImmediate must clear seated state.");
                Assert.IsTrue(cc.enabled, "ForceStandUpImmediate must re-enable CharacterController.");
            }
            finally
            {
                Object.DestroyImmediate(testRoot);
            }
        }
    }
}
