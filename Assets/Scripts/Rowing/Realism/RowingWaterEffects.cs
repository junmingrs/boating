using System.Collections.Generic;
using Effekseer;
using RealisticWater;
using Rowing.Boat;
using Rowing.Input;
using UnityEngine;

namespace Rowing.Realism
{
    // Splashes at the blades, spray at the bow and a burst when something is hit. Never affects the boat.
    [DefaultExecutionOrder(60)]
    public sealed class RowingWaterEffects : MonoBehaviour
    {
        private const float WaterLevel = -.06f;
        private EffekseerEffectAsset splash, spray;
        private RowingBoatController boat;
        private RowingCollisionTracker collisions;
        private IRowingInput input;
        private readonly Transform[] pivots = new Transform[2];
        private readonly bool[] pulling = new bool[2];
        private float nextSpray;
        private int hits;
        // Rings spreading on the water: place (xy), start time (z) and strength (w), drawn by RowingWater.shader.
        private readonly Vector4[] ripples = new Vector4[12];
        private readonly float[] nextRipple = new float[2];
        private int ripple;
        private readonly List<(EffekseerHandle handle, Vector3 position)> playing = new List<(EffekseerHandle, Vector3)>();

        public void Setup(EffekseerEffectAsset splashEffect, EffekseerEffectAsset sprayEffect)
        {
            splash = splashEffect;
            spray = sprayEffect;
            boat = GetComponent<RowingBoatController>();
            collisions = GetComponent<RowingCollisionTracker>();
            input = GetComponent<IRowingInput>();
            pivots[0] = transform.Find("Left Oar Pivot/Oar");
            pivots[1] = transform.Find("Right Oar Pivot/Oar");
            Shader.SetGlobalVectorArray("_RowRipples", ripples);
        }

        private void Ripple(Vector3 at, float strength)
        {
            ripples[ripple] = new Vector4(at.x, at.z, Time.timeSinceLevelLoad, strength);
            ripple = (ripple + 1) % ripples.Length;
            Shader.SetGlobalVectorArray("_RowRipples", ripples);
        }

        private void LateUpdate()
        {
            if (Time.timeScale == 0f) return;
            // Waves move while a splash plays. Keep its base on the surface.
            for (int i = playing.Count - 1; i >= 0; i--)
            {
                if (playing[i].handle.exists) playing[i].handle.SetLocation(OnWater(playing[i].position));
                else playing.RemoveAt(i);
            }
            if (collisions.Count > hits)
            {
                hits = collisions.Count;
                Vector3 bow = transform.TransformPoint(new Vector3(0f, 0f, 2.35f));
                Play(splash, bow, 1.7f, 0f);
                Ripple(bow, 1.6f);
            }
            if (!boat.enabled) return;
            Blade(0, input.Sample.Left);
            Blade(1, input.Sample.Right);
            float speed = Mathf.InverseLerp(1.8f, 6f, boat.Speed);
            if (speed <= 0f || Time.time < nextSpray) return;
            nextSpray = Time.time + Mathf.Lerp(.30f, .11f, speed);
            float heading = transform.eulerAngles.y;
            // Starts just outside the widest part of the hull, so the boat never rows into its own spray.
            for (int side = -1; side <= 1; side += 2)
                Play(spray, transform.TransformPoint(new Vector3(side * 1.02f, 0f, 1.05f)), Mathf.Lerp(.6f, 1.25f, speed), side > 0 ? heading : heading + 180f);
        }

        // Same thresholds as the oar sounds, so each splash is seen and heard together.
        private void Blade(int index, float stroke)
        {
            float effort = Mathf.Abs(stroke);
            bool now = pulling[index] ? effort > .1f : effort > .25f;
            Vector3 blade = pivots[index].TransformPoint(new Vector3(index == 0 ? -1.6f : 1.6f, 0f, 0f));
            // The blade stirs up swirls while it pulls and drips on its way back.
            if (boat.Speed > .4f && Time.time > nextRipple[index])
            {
                nextRipple[index] = Time.time + (now ? .38f : .55f);
                Ripple(blade, now ? .45f : .22f);
            }
            if (now == pulling[index]) return;
            pulling[index] = now;
            Play(splash, blade, now ? 1.15f : .6f, 0f);
            Ripple(blade, now ? 1f : .6f);
        }

        private static Vector3 OnWater(Vector3 position)
        {
            position.y = WaterPhysics.Active != null ? WaterPhysics.Active.GetWaveHeight(position) : WaterLevel;
            return position;
        }

        private void Play(EffekseerEffectAsset effect, Vector3 position, float size, float heading)
        {
            if (!EffekseerSystem.IsValid) return; // scripts were recompiled during Play
            EffekseerHandle handle = EffekseerSystem.PlayEffect(effect, OnWater(position));
            handle.SetScale(Vector3.one * size);
            handle.SetRotation(Quaternion.Euler(0f, heading, 0f));
            playing.Add((handle, position));
        }
    }
}
