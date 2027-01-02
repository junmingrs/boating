using Rowing.Boat;
using Rowing.Camera;
using Rowing.Input;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rowing.Realism
{
    // Dips the oars, moves the rower's arms and tells the water where the boat is.
    // The oar pivots and their colliders keep their original motion.
    [DefaultExecutionOrder(50)]
    public sealed class RowingRowerVisual : MonoBehaviour
    {
        public const float SharedSeat = .23f;
        private const float UpperArm = .33f, Forearm = .30f;
        private sealed class Arm
        {
            public float Side, Dip;
            public Transform Oar, Hand, Upper, Lower;
        }

        private sealed class Rower
        {
            public int Side;
            public Transform Hips, Back;
            public MeshRenderer[] Parts;
        }

        private readonly List<Rower> rowers = new List<Rower>();
        private readonly Arm[] arms = new Arm[2];
        private IRowingInput input;
        private Rigidbody body;
        private Transform hull;
        private RowingSandboxCamera view;

        public void Setup(RowingScenery scenery, Material wood, Material glove, Material cloth)
        {
            input = GetComponent<IRowingInput>();
            body = GetComponent<Rigidbody>();
            hull = transform.Find("Hull Visuals");
            view = FindAnyObjectByType<RowingSandboxCamera>();
            Mesh upper = scenery.Model("Upper Sleeve"), lower = scenery.Model("Lower Sleeve");
            for (int i = 0; i < 2; i++)
            {
                float side = i * 2f - 1f;
                Transform pivot = transform.Find(i == 0 ? "Left Oar Pivot" : "Right Oar Pivot");
                var arm = arms[i] = new Arm { Side = side };
                arm.Oar = scenery.Place("Oar", RowingBoatModel.Oar(side), wood, pivot).transform;
                arm.Hand = scenery.Place("Glove", scenery.Model("Hand"), glove, arm.Oar).transform;
                arm.Hand.localScale = new Vector3(side, 1f, 1f);
                arm.Hand.localPosition = new Vector3(-side * .70f, 0f, 0f);
                arm.Upper = scenery.Place("Upper Arm", upper, cloth, hull).transform;
                arm.Lower = scenery.Place("Forearm", lower, cloth, hull).transform;
            }
            Pose(1f);
        }

        public void Seat(Transform hips, Transform back, int side) =>
            rowers.Add(new Rower { Hips = hips, Back = back, Side = side, Parts = hips.GetComponentsInChildren<MeshRenderer>() });

        private void LateUpdate() => Pose(1f - Mathf.Exp(-10f * Time.deltaTime));

        private void Pose(float blend)
        {
            Shader.SetGlobalMatrix("_RowBoat", hull.worldToLocalMatrix);
            float speed = Vector3.Dot(body.linearVelocity, transform.forward);
            Shader.SetGlobalVector("_RowBoatMotion", new Vector4(speed, transform.forward.x, transform.forward.z, 0f));
            bool firstPerson = view == null || view.FirstPerson;
            bool together = view != null && view.Cooperative;
            foreach (Rower rower in rowers)
            {
                bool seated = together ? rower.Side != 0 : rower.Side == 0;
                if (rower.Hips.gameObject.activeSelf != seated) rower.Hips.gameObject.SetActive(seated);
                foreach (MeshRenderer part in rower.Parts)
                {
                    // Your own body would block the view, but it still casts its shadow.
                    bool hidden = firstPerson && (together || part.transform.parent == rower.Back);
                    part.shadowCastingMode = hidden ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
                }
                // Backs swing forward as the hands reach out and back again as they pull.
                float reached = 0f;
                foreach (Arm arm in arms)
                    if (rower.Side == 0 || rower.Side == (int)arm.Side)
                        reached += hull.InverseTransformPoint(arm.Hand.position).z * (rower.Side == 0 ? .5f : 1f);
                float lean = firstPerson ? 0f : Mathf.Clamp((reached + .38f) * 55f, -14f, 20f);
                rower.Back.localRotation = Quaternion.Slerp(rower.Back.localRotation, Quaternion.Euler(lean, 0f, 0f), blend);
            }
            foreach (Arm arm in arms)
            {
                float stroke = arm.Side < 0f ? input.Sample.Left : input.Sample.Right;
                // Blades bite during the drive and skim clear of the water on the way back.
                arm.Dip = Mathf.Lerp(arm.Dip, Mathf.Lerp(11f, 21.5f, Mathf.Abs(stroke) * 1.5f), blend);
                arm.Oar.localRotation = Quaternion.Euler(0f, -arm.Side * 11f, -arm.Side * arm.Dip);

                Vector3 wrist = arm.Hand.TransformPoint(new Vector3(0f, .008f, -.125f));
                Rower owner = null;
                foreach (Rower rower in rowers)
                    if (rower.Side == (together ? (int)arm.Side : 0)) owner = rower;
                if (owner == null) continue;
                Vector3 shoulder = owner.Back.TransformPoint(new Vector3(arm.Side * .21f, .42f, .08f));
                Vector3 reach = wrist - shoulder;
                float length = Mathf.Min(reach.magnitude, UpperArm + Forearm - .005f);
                float along = (UpperArm * UpperArm - Forearm * Forearm + length * length) / (2f * length);
                float bend = Mathf.Sqrt(Mathf.Max(0f, UpperArm * UpperArm - along * along));
                Vector3 outward = Vector3.ProjectOnPlane(hull.TransformDirection(new Vector3(arm.Side * .7f, -1f, -.2f)), reach).normalized;
                Vector3 elbow = shoulder + reach.normalized * along + outward * bend;
                Stretch(arm.Upper, shoulder, elbow);
                Stretch(arm.Lower, elbow - (wrist - elbow).normalized * .03f, wrist);
            }
        }

        private static void Stretch(Transform part, Vector3 from, Vector3 to)
        {
            part.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
            part.localScale = new Vector3(1f, 1f, Vector3.Distance(from, to));
        }
    }
}
