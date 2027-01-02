using UnityEngine;
using UnityEngine.InputSystem;
using Rowing.Gameplay;
using Rowing.Realism;

namespace Rowing.Camera
{
    [DefaultExecutionOrder(20)]
    public sealed class RowingSandboxCamera : MonoBehaviour
    {
        [SerializeField] private Transform boat;
        [SerializeField] private UnityEngine.Camera chase;
        [SerializeField] private UnityEngine.Camera soloFirstPerson;
        [SerializeField] private UnityEngine.Camera leftFirstPerson;
        [SerializeField] private UnityEngine.Camera rightFirstPerson;
        [SerializeField] private float followSpeed = 3f;
        [Header("First person")]
        [SerializeField, Min(0f)] private float lookSensitivity = .09f;
        [SerializeField, Range(0f, 1f)] private float boatSway = .45f;

        private bool firstPerson = true;
        private bool cooperative;
        private Vector2 look;
        private RowingSandboxSession session;
        private Transform hull;
        private UnityEngine.Camera[] riders;
        private Vector3[] seats;
        private Quaternion[] rests;
        private float chaseFov;
        private float[] riderFovs;
        private float fovOffset;
        public bool Cooperative => cooperative;
        public bool FirstPerson => firstPerson;
        public float FovOffset => fovOffset;

        private void Start()
        {
            cooperative = RowingGameSelection.Cooperative;
            session = FindAnyObjectByType<RowingSandboxSession>();
            if (boat != null) hull = boat.Find("Hull Visuals");
            riders = new[] { soloFirstPerson, leftFirstPerson, rightFirstPerson };
            seats = System.Array.ConvertAll(riders, rider => rider != null ? rider.transform.localPosition : Vector3.zero);
            rests = System.Array.ConvertAll(riders, rider => rider != null ? rider.transform.localRotation : Quaternion.identity);
            if (chase != null) chaseFov = chase.fieldOfView;
            riderFovs = System.Array.ConvertAll(riders, rider => rider != null ? rider.fieldOfView : 60f);
            RefreshCameras();
            if (boat != null)
                chase.transform.SetPositionAndRotation(boat.TransformPoint(new Vector3(0f, 9f, -13f)),
                    Quaternion.LookRotation(boat.TransformPoint(new Vector3(0f, 0f, 8f)) - chase.transform.position));
        }

        private void Update()
        {
            UpdateLook();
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

        // One mouse cannot serve two players, so only solo rowers can look around.
        private void UpdateLook()
        {
            bool menuOpen = Time.timeScale == 0f || (session != null && session.Result.HasValue);
            bool looking = firstPerson && !cooperative && !menuOpen;
            Cursor.lockState = looking ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !looking;
            if (looking && Mouse.current != null)
            {
                Vector2 move = Mouse.current.delta.ReadValue() * lookSensitivity;
                look = new Vector2(Mathf.Clamp(look.x + move.x, -120f, 120f), Mathf.Clamp(look.y - move.y, -55f, 50f));
            }
            else if (!firstPerson || cooperative) look = Vector2.zero;
        }

        private void LateUpdate()
        {
            if (boat == null || chase == null) return;
            for (int i = 0; hull != null && i < riders.Length; i++)
            {
                if (riders[i] == null) continue;
                // Riders move with the rocking hull, but steady their heads against most of the roll.
                Vector3 sway = hull.localPosition + (hull.localRotation * seats[i] - seats[i]) * boatSway;
                riders[i].transform.SetLocalPositionAndRotation(seats[i] + sway,
                    Quaternion.Slerp(Quaternion.identity, hull.localRotation, boatSway) *
                    Quaternion.Euler(0f, look.x, 0f) * rests[i] * Quaternion.Euler(look.y, 0f, 0f));
            }
            float t = 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime);
            Vector3 place = Vector3.Lerp(chase.transform.position,
                boat.TransformPoint(new Vector3(0f, 9f, -13f)), t);
            place.y = Mathf.Max(place.y, RowingScenery.GroundHeight(place) + 2f);
            chase.transform.position = place;
            Quaternion facing = Quaternion.LookRotation(
                boat.TransformPoint(new Vector3(0f, 0f, 8f)) - chase.transform.position);
            chase.transform.rotation = Quaternion.Slerp(chase.transform.rotation, facing, t);
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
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
            for (int i = 0; i < riders.Length; i++)
                if (riders[i] != null) riders[i].fieldOfView = Mathf.Clamp(riderFovs[i] + fovOffset, 40f, 100f);
        }
    }
}
