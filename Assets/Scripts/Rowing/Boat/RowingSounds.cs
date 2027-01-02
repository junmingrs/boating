using Rowing.Gameplay;
using Rowing.Input;
using UnityEngine;

namespace Rowing.Boat
{
    // Rowing and river sounds. Only listens to the boat; never changes how it moves.
    [RequireComponent(typeof(RowingBoatController))]
    public sealed class RowingSounds : MonoBehaviour
    {
        [SerializeField] private AudioClip river, forest, hullWash, hullLap, bump, goal;
        [SerializeField] private AudioClip[] oars, pulls, drips, rowlocks;
        [SerializeField, Range(0f, 1f)] private float volume = 1f;

        private sealed class Oar
        {
            public AudioSource Source;
            public bool Pulling;
        }

        private RowingBoatController boat;
        private RowingCollisionTracker collisions;
        private RowingSandboxSession session;
        private IRowingInput input;
        private AudioSource wash, lap, events;
        private Oar left, right;
        private int hits, gates;
        private bool finished;

        private void Start()
        {
            boat = GetComponent<RowingBoatController>();
            collisions = GetComponent<RowingCollisionTracker>();
            input = GetComponent<IRowingInput>();
            session = FindAnyObjectByType<RowingSandboxSession>();
            Source(river, .55f);
            Source(forest, .38f);
            lap = Source(hullLap, .6f);
            wash = Source(hullWash, 0f);
            events = Source(null, 1f);
            left = new Oar { Source = Source(null, 1f, -.45f) };
            right = new Oar { Source = Source(null, 1f, .45f) };
        }

        private AudioSource Source(AudioClip loop, float level, float pan = 0f)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.volume = level * volume;
            source.panStereo = pan;
            if (loop == null) return source;
            source.clip = loop;
            source.loop = true;
            source.Play();
            return source;
        }

        private void Update()
        {
            AudioListener.pause = Time.timeScale == 0f;
            if (AudioListener.pause) return;
            float speed = Mathf.InverseLerp(.3f, 7f, Mathf.Abs(boat.Speed));
            wash.volume = Mathf.MoveTowards(wash.volume, speed * .8f * volume, Time.deltaTime);
            // Lapping is what you hear at rest; the rush along the hull covers it at speed.
            lap.volume = Mathf.Lerp(.6f, .25f, speed) * volume;
            wash.pitch = Mathf.Lerp(.8f, 1.2f, speed);
            var stroke = boat.enabled ? input.Sample : default;
            Pull(left, Mathf.Abs(stroke.Left));
            Pull(right, Mathf.Abs(stroke.Right));

            if (collisions != null && collisions.Count > hits)
            {
                hits = collisions.Count;
                events.PlayOneShot(bump, .8f);
            }
            if (session == null) return;
            if (session.CheckpointsPassed > gates)
            {
                gates = session.CheckpointsPassed;
                events.PlayOneShot(goal, .45f);
            }
            if (!finished && session.Result.HasValue)
            {
                finished = true;
                events.PlayOneShot(goal, .8f);
            }
        }

        private static AudioClip Pick(AudioClip[] clips) => clips[Random.Range(0, clips.Length)];

        // A splash and a rush of water as the blade bites; drips and a wooden creak as it lifts out.
        private void Pull(Oar oar, float effort)
        {
            bool pulling = oar.Pulling ? effort > .1f : effort > .25f;
            if (pulling == oar.Pulling) return;
            oar.Pulling = pulling;
            oar.Source.pitch = Random.Range(.92f, 1.08f);
            oar.Source.PlayOneShot(Pick(pulling ? oars : drips), pulling ? Random.Range(.52f, .68f) : Random.Range(.32f, .44f));
            oar.Source.PlayOneShot(Pick(pulling ? pulls : rowlocks), pulling ? Random.Range(.27f, .39f) : Random.Range(.26f, .38f));
        }

        private void OnDestroy() => AudioListener.pause = false;
    }
}
