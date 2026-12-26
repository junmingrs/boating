using UnityEngine;

namespace Rowing.Boat
{
    // Put on an oar pivot so its shaft and paddle colliders can be identified
    // as part of the same compound Rigidbody as the hull.
    public sealed class RowingOarCollisionPart : MonoBehaviour
    {
        [SerializeField] private bool leftOar;
        public bool LeftOar => leftOar;
    }
}
