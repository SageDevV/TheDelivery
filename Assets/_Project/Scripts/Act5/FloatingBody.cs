using UnityEngine;

namespace TheDelivery.Act5
{
    // Apply the ship's tilt after ShipMotion, then add the small local swell.
    [DefaultExecutionOrder(100)]
    public sealed class FloatingBody : MonoBehaviour
    {
        public WaterRipples surface;
        private Vector3 anchor;
        private Quaternion rest;
        private float phase;
        private float freeboard;
        private float previousSwell;

        private void Start()
        {
            anchor = transform.position;
            rest = transform.rotation;
            phase = anchor.x * 0.73f + anchor.z * 0.45f;
            freeboard = anchor.y - surface.SurfaceHeightAt(anchor.x);
            previousSwell = Mathf.Sin(Time.timeSinceLevelLoad * 0.94f + phase);
        }

        private void LateUpdate()
        {
            float t = Time.timeSinceLevelLoad;
            float swell = Mathf.Sin(t * 0.94f + phase);
            float drift = Mathf.Sin(t * 0.43f + phase);
            float x = anchor.x + 0.11f * drift;
            var position = new Vector3(x, surface.SurfaceHeightAt(x) + freeboard + 0.026f * swell,
                anchor.z + 0.08f * Mathf.Cos(t * 0.38f + phase));
            var rocking = Quaternion.Euler(3f * Mathf.Sin(t * 0.79f + phase), 3.5f * drift, 4f * swell);
            transform.SetPositionAndRotation(position, rest * rocking);

            // A small ring where the low shoulder settles back into the water.
            if (previousSwell > 0f && swell <= 0f)
                WaterRipples.Add(position + transform.right * 0.22f, 0.38f);
            previousSwell = swell;
        }
    }
}
