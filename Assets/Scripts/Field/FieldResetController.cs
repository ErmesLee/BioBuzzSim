using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using BioBuzzSim.Robot;

namespace BioBuzzSim.Field
{
    /// <summary>
    /// Tracks initial poses of dynamic field objects (scoring elements and hinged hives)
    /// and resets them cleanly when requested or when pressing R in Play Mode.
    /// </summary>
    public class FieldResetController : MonoBehaviour
    {
        private struct SavedBodyState
        {
            public Rigidbody Body;
            public Vector3 Position;
            public Quaternion Rotation;
        }

        [SerializeField] private Transform dynamicElementsRoot;
        [SerializeField] private Transform hivesRoot;

        private readonly List<SavedBodyState> savedBodies = new List<SavedBodyState>();

        private void Awake()
        {
            CaptureInitialStates();
        }

        private void Update()
        {
            if (BioBuzzSim.Game.BioBuzzKeybinds.WasActionPressedThisFrame(BioBuzzSim.Game.BioBuzzKeybinds.ActionId.ResetField))
            {
                var mgr = FindAnyObjectByType<BioBuzzSim.Game.BioBuzzMatchManager>();
                if (mgr != null)
                {
                    if (!mgr.IsLanMode && mgr.CurrentPhase == BioBuzzSim.Game.BioBuzzMatchManager.MatchPhase.Playing)
                    {
                        mgr.ResetFieldInPlace();
                    }
                }
                else
                {
                    ResetField();
                }
            }
        }

        public void CaptureInitialStates()
        {
            savedBodies.Clear();
            RegisterHierarchy(dynamicElementsRoot);
            RegisterHierarchy(hivesRoot);
        }

        public void SetClientBallKinematicMode(bool isClientReplica)
        {
            for (int i = 0; i < savedBodies.Count; i++)
            {
                Rigidbody body = savedBodies[i].Body;
                if (body == null) continue;
                string n = body.gameObject.name;
                if (!n.StartsWith("Pollen_") && !n.StartsWith("Nectar_")) continue;

                if (isClientReplica)
                {
                    if (!body.isKinematic)
                    {
                        body.linearVelocity = Vector3.zero;
                        body.angularVelocity = Vector3.zero;
                    }
                    body.isKinematic = true;
                    body.interpolation = RigidbodyInterpolation.None;
                    Collider col = body.GetComponent<Collider>();
                    if (col != null) col.enabled = false;
                }
                else
                {
                    body.isKinematic = false;
                    body.interpolation = RigidbodyInterpolation.Interpolate;
                    Collider col = body.GetComponent<Collider>();
                    if (col != null) col.enabled = true;
                }
            }
        }

        public void ResetField()
        {
            VespaTurretAndShooter[] shooters = FindObjectsByType<VespaTurretAndShooter>();
            for (int i = 0; i < shooters.Length; i++)
            {
                shooters[i].ReleaseAllBallsForReset();
            }

            for (int i = 0; i < savedBodies.Count; i++)
            {
                SavedBodyState state = savedBodies[i];
                if (state.Body == null)
                {
                    continue;
                }

                if (!state.Body.isKinematic)
                {
                    state.Body.linearVelocity = Vector3.zero;
                    state.Body.angularVelocity = Vector3.zero;
                }
                state.Body.position = state.Position;
                state.Body.rotation = state.Rotation;
                state.Body.Sleep();
                state.Body.WakeUp();
            }

            HivePivotBalancer[] hives = FindObjectsByType<HivePivotBalancer>();
            for (int i = 0; i < hives.Length; i++)
            {
                hives[i].ResetLatch();
            }

            VespaDrivetrainController[] robots = FindObjectsByType<VespaDrivetrainController>();
            for (int i = 0; i < robots.Length; i++)
            {
                robots[i].ResetToStart();
            }

            for (int i = 0; i < shooters.Length; i++)
            {
                shooters[i].ReloadPreloadBalls();
            }
        }

        private void RegisterHierarchy(Transform root)
        {
            if (root == null)
            {
                return;
            }

            Rigidbody[] bodies = root.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < bodies.Length; i++)
            {
                Rigidbody rb = bodies[i];
                savedBodies.Add(new SavedBodyState
                {
                    Body = rb,
                    Position = rb.position,
                    Rotation = rb.rotation
                });
            }
        }
    }
}
