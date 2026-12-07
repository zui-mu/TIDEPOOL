using System;
using System.Collections;
using System.Linq;
using TidePool.GiantHand.AutoGrasp;
using TidePool.Settings;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TidePool.GiantHand.Editor
{
    [InitializeOnLoad]
    public static class GiantHandGrabFeedbackCheck
    {
        private const string Marker = "TidePool.GiantHandGrabFeedbackCheck";
        private static IEnumerator flow;
        private static double deadline;
        private static int lastFrame;
        private static float previousCaptureDelta;

        static GiantHandGrabFeedbackCheck() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(SettingsHost.PoolScene);
            var grasp = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<GraspController>(true)).Single();
            using var values = new SerializedObject(grasp);
            foreach (var (field, seconds) in new[]
            {
                ("sampleInterval", 1.5f), ("reachTime", 1f), ("wrapTime", 1.4f), ("liftTime", .375f),
                ("holdTime", .5f), ("lowerTime", .6f), ("openTime", 1.2f), ("returnTime", .9f), ("restTime", .375f)
            })
            {
                float actual = values.FindProperty(field).floatValue;
                Check(Mathf.Abs(actual - seconds) < .0001f, $"{field} must be {seconds} seconds; was {actual}.");
            }
            var feedback = values.FindProperty("feedback")?.objectReferenceValue as GiantHandGrabFeedback;
            Check(feedback, "The saved pool rig must own a grab feedback component.");
            using var bindings = new SerializedObject(feedback);
            var source = bindings.FindProperty("source").objectReferenceValue as AudioSource;
            Check(source && source.outputAudioMixerGroup && source.outputAudioMixerGroup.name == "Effects" &&
                !source.playOnAwake, "The grab must play a one-shot through the shared Effects bus.");
            var impact = AssetDatabase.LoadAssetAtPath<AudioClip>(GiantHandGrabFeedbackAuthoring.ImpactPath);
            Check(impact && bindings.FindProperty("impact").objectReferenceValue == impact,
                "The selected metallic impact must import and be bound in the saved scene.");
            Debug.Log("GIANT HAND GRAB SCENE PASS");
        }

        public static void RunBatch()
        {
            Run();
            SessionState.SetInt(Marker, 1);
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            int status = SessionState.GetInt(Marker, 0);
            if (status == 0) return;
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                flow = Exercise();
                deadline = EditorApplication.timeSinceStartup + 150;
                lastFrame = -1;
                previousCaptureDelta = Time.captureDeltaTime;
                Time.captureDeltaTime = 1f / 30f;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseInt(Marker);
                EditorApplication.Exit(status == 2 ? 0 : 1);
            }
        }

        private static void Tick()
        {
            try
            {
                Check(EditorApplication.timeSinceStartup < deadline, "The grab Play check timed out.");
                if (lastFrame == Time.frameCount) return;
                lastFrame = Time.frameCount;
                if (flow.MoveNext()) return;
                SessionState.SetInt(Marker, 2);
                Debug.Log("GIANT HAND GRAB FEEDBACK PLAY PASS");
            }
            catch (Exception failure)
            {
                Debug.LogException(failure);
            }
            EditorApplication.update -= Tick;
            (flow as IDisposable)?.Dispose();
            Time.captureDeltaTime = previousCaptureDelta;
            EditorApplication.ExitPlaymode();
        }

        private static IEnumerator Exercise()
        {
            yield return null;
            var pool = UnityEngine.Object.FindAnyObjectByType<PoolWaterCycle>();
            var grasp = UnityEngine.Object.FindAnyObjectByType<GraspController>();
            var feedback = grasp.GetComponentInChildren<GiantHandGrabFeedback>();
            var movement = pool.player.GetComponent<PlayerMovement>();
            var capsule = pool.player.GetComponent<CharacterController>();
            var settings = SettingsHost.FindInScene<SettingsHost>(pool.gameObject.scene);
            Vector3 spawn = pool.player.position;
            Quaternion spawnRotation = pool.player.rotation;
            Check(feedback.CurrentHealth == 100, "The scene starts at 100 health.");

            MoveFixture(capsule, spawn + Vector3.forward * 63f);
            for (int frame = 0; frame < 120; frame++) yield return null;
            Check(feedback.CurrentHealth == 100 && !movement.IsMovementLockedBy(grasp),
                "Out-of-reach attempts must leave health and movement alone.");

            grasp.enabled = false;
            Check(pool.TryInteract(), "The pool should drain for the reset fixture.");
            pool.Advance(pool.drainSeconds);
            MoveFixture(capsule, pool.letter.transform.position + Vector3.up * .8f);
            Check(pool.letter.TryPickUp(), "The real pool letter must initiate filling.");
            pool.letter.CloseLetter();
            MoveFixture(capsule, spawn);
            grasp.enabled = true;

            using (var doorwayState = new SerializedObject(grasp))
            {
                var doorway = (Transform)doorwayState.FindProperty("protectedDoorway").objectReferenceValue;
                Check(doorway && Mathf.Abs(doorway.position.z - 54.22f) < .1f, "The grasp boundary is bound to the scene doorway.");
                var phase = doorwayState.FindProperty("phase");
                float reachDeadline = Time.time + 8f;
                doorwayState.Update();
                while (phase.enumNames[phase.enumValueIndex] != "Reach" && Time.time < reachDeadline)
                {
                    yield return null;
                    doorwayState.Update();
                }
                Check(phase.enumNames[phase.enumValueIndex] == "Reach", "The hall can start a real grab attempt.");
                MoveFixture(capsule, new Vector3(7.2f, 1.02f, doorway.position.z + .1f));
                for (int frame = 0; frame < 120; frame++)
                {
                    yield return null;
                    doorwayState.Update();
                    string state = phase.enumNames[phase.enumValueIndex];
                    Check((state == "Return" || state == "Idle") && feedback.CurrentHealth == 100 &&
                        !movement.IsMovementLockedBy(grasp), "Entering the doorway cancels the reach and prevents new grabs.");
                }
                MoveFixture(capsule, spawn);
            }

            float previousGrab = 0f;
            for (int capture = 1; capture <= 4; capture++)
            {
                int healthAfterGrab = 100 - 25 * capture;
                float grabDeadline = Time.time + 12f;
                while (feedback.CurrentHealth != healthAfterGrab && Time.time < grabDeadline) yield return null;
                using var graspState = new SerializedObject(grasp);
                string outcome = graspState.FindProperty("outcome").stringValue;
                Check(feedback.CurrentHealth == healthAfterGrab && movement.IsMovementLockedBy(grasp),
                    $"Capture {capture} should lock movement and leave {healthAfterGrab} HP. Outcome: {outcome}");
                Check(outcome.StartsWith("Grasp confirmed by claw ", StringComparison.Ordinal),
                    "A real single-claw contact should drive the transition.");
                int contacts = graspState.FindProperty("fingerContacts").intValue;
                Check(contacts > 0 && contacts < 5,
                    $"The committed pose must actually touch the player before the old five-finger requirement is met; contacts={contacts}.");
                if (previousGrab > 0f)
                    Check(Time.time - previousGrab < 8f, $"The next grab took {Time.time - previousGrab:F2}s.");
                Debug.Log($"GIANT HAND CAPTURE {capture}: {outcome}; contacts={contacts}, HP={healthAfterGrab}, time={Time.time:F2}");
                previousGrab = Time.time;

                if (capture == 1)
                {
                    Vector3 pausedPosition = pool.player.position;
                    Check(settings.TryOpen(), "Settings must be available during a grab.");
                    for (int i = 0; i < 5; i++) yield return null;
                    Check(pool.player.position == pausedPosition && feedback.CurrentHealth == healthAfterGrab,
                        "A settings pause must freeze the carry and its damage.");
                    settings.Close();
                }

                float peak = pool.player.position.y;
                int frames = 0;
                while (movement.IsMovementLockedBy(grasp) && frames++ < 135)
                {
                    Check(feedback.CurrentHealth == healthAfterGrab, "A held player must not take repeated damage.");
                    peak = Mathf.Max(peak, pool.player.position.y);
                    yield return null;
                }
                Check(!movement.IsMovementLockedBy(grasp) && peak > spawn.y + .25f,
                    $"Capture {capture} should lift and safely release, including a lethal grab; peak {peak:F3}.");
            }

            Check(feedback.CurrentHealth == 100 && !feedback.CanBeGrabbed && !movement.IsMovementLocked &&
                Vector3.Distance(pool.player.position, spawn) < .06f && Quaternion.Angle(pool.player.rotation, spawnRotation) < 1f,
                "After lethal release the player must respawn at the entry, at full health and protected.");
            Check(pool.CurrentPhase == PoolWaterCycle.Phase.Pool && !pool.letter.PickedUp &&
                Mathf.Abs(pool.WaterHeight - pool.poolHeight) < .001f, "Respawn resets the pool and its letter.");
            float protectionEnd = Time.time + 1.8f;
            while (Time.time < protectionEnd)
            {
                Check(!feedback.CanBeGrabbed && feedback.CurrentHealth == 100, "Respawn protection must hold.");
                yield return null;
            }
            for (int frame = 0; frame < 12; frame++) yield return null;
            Check(feedback.CanBeGrabbed && pool.TryInteract(), "Protection expires and the pool can be drained again.");
        }

        private static void MoveFixture(CharacterController capsule, Vector3 position)
        {
            capsule.enabled = false;
            capsule.transform.position = position;
            capsule.GetComponent<PlayerMovement>().ResetMotion();
            capsule.enabled = true;
            Physics.SyncTransforms();
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
