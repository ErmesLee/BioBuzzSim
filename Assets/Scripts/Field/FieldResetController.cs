using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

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

        private void Start()
        {
            CaptureInitialStates();
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.rKey.wasPressedThisFrame)
            {
                ResetField();
            }
        }

        public void CaptureInitialStates()
        {
            savedBodies.Clear();
            RegisterHierarchy(dynamicElementsRoot);
            RegisterHierarchy(hivesRoot);
        }

        public void ResetField()
        {
            for (int i = 0; i < savedBodies.Count; i++)
            {
                SavedBodyState state = savedBodies[i];
                if (state.Body == null)
                {
                    continue;
                }

                state.Body.linearVelocity = Vector3.zero;
                state.Body.angularVelocity = Vector3.zero;
                state.Body.position = state.Position;
                state.Body.rotation = state.Rotation;
                state.Body.Sleep();
                state.Body.WakeUp();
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
