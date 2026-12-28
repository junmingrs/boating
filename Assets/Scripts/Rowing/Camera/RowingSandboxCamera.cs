using UnityEngine;
using UnityEngine.InputSystem;
using Rowing.Gameplay;

namespace Rowing.Camera
{
    public sealed class RowingSandboxCamera : MonoBehaviour
    {
        [SerializeField] private Transform boat;
        [SerializeField] private UnityEngine.Camera chase;
        [SerializeField] private UnityEngine.Camera soloFirstPerson;
        [SerializeField] private UnityEngine.Camera leftFirstPerson;
        [SerializeField] private UnityEngine.Camera rightFirstPerson;
        [SerializeField] private float followSpeed = 3f;

        private bool firstPerson;
        private bool cooperative;
        private float chaseFov;
        private float firstPersonFov;
        private float fovOffset;
        public bool Cooperative => cooperative;
        public bool FirstPerson => firstPerson;
        public float FovOffset => fovOffset;

        private void Start()
        {
            cooperative = RowingGameSelection.Cooperative;
            if (chase != null) chaseFov = chase.fieldOfView;
            if (soloFirstPerson != null) firstPersonFov = soloFirstPerson.fieldOfView;
            RefreshCameras();
            if (boat != null)
                chase.transform.SetPositionAndRotation(boat.TransformPoint(new Vector3(0f, 9f, -13f)),
                    Quaternion.LookRotation(boat.TransformPoint(new Vector3(0f, 0f, 8f)) - chase.transform.position));
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.cKey.wasPressedThisFrame)
            {
                firstPerson = !firstPerson;
                RefreshCameras();
            }
            if (keyboard.tabKey.wasPressedThisFrame)
            {
                cooperative = !cooperative;
                RowingGameSelection.Cooperative = cooperative;
                RefreshCameras();
            }
            var mouse = Mouse.current;
            if (mouse != null && (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed))
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > .01f)
                {
                    // Wheel mice usually report 120 per notch; touchpads may send smaller deltas.
                    float notches = Mathf.Abs(scroll) >= 10f ? scroll / 120f : scroll;
                    fovOffset = Mathf.Clamp(fovOffset - Mathf.Clamp(notches, -3f, 3f) * 3f,
                        -20f, 28f);
                    ApplyFov();
                }
            }
        }

        private void LateUpdate()
        {
            if (boat == null || chase == null) return;
            float t = 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime);
            chase.transform.position = Vector3.Lerp(chase.transform.position,
                boat.TransformPoint(new Vector3(0f, 9f, -13f)), t);
            Quaternion look = Quaternion.LookRotation(
                boat.TransformPoint(new Vector3(0f, 0f, 8f)) - chase.transform.position);
            chase.transform.rotation = Quaternion.Slerp(chase.transform.rotation, look, t);
        }

        private void RefreshCameras()
        {
            if (chase == null || soloFirstPerson == null || leftFirstPerson == null || rightFirstPerson == null) return;
            ApplyFov();
            chase.enabled = !firstPerson;
            soloFirstPerson.enabled = firstPerson && !cooperative;
            leftFirstPerson.enabled = firstPerson && cooperative;
            rightFirstPerson.enabled = firstPerson && cooperative;
            chase.rect = Rect.MinMaxRect(0f, 0f, 1f, 1f);
            soloFirstPerson.rect = chase.rect;
            leftFirstPerson.rect = new Rect(0f, 0f, 0.5f, 1f);
            rightFirstPerson.rect = new Rect(0.5f, 0f, 0.5f, 1f);
            // There must only be one active audio listener, even in split-screen.
            foreach (var camera in new[] { chase, soloFirstPerson, leftFirstPerson, rightFirstPerson })
            {
                var listener = camera.GetComponent<AudioListener>();
                if (listener != null) listener.enabled = camera.enabled && camera != rightFirstPerson;
            }
        }

        private void ApplyFov()
        {
            if (chase != null) chase.fieldOfView = Mathf.Clamp(chaseFov + fovOffset, 40f, 100f);
            float first = Mathf.Clamp(firstPersonFov + fovOffset, 40f, 100f);
            if (soloFirstPerson != null) soloFirstPerson.fieldOfView = first;
            if (leftFirstPerson != null) leftFirstPerson.fieldOfView = first;
            if (rightFirstPerson != null) rightFirstPerson.fieldOfView = first;
        }
    }
}
