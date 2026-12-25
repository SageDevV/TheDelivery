using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// Porta de apartamento entreaberta que se fecha quando a Clear chega perto, como se alguém a espiasse. Uma vez só.
    /// Com <see cref="slam"/> ela bate de repente em vez de encostar devagar.
    /// </summary>
    public sealed class NightmareShyDoor : MonoBehaviour
    {
        [SerializeField] private Transform leaf;
        [SerializeField] private float ajar = 24f, distance = 4.5f, time = 1.6f;
        [SerializeField] private bool slam;
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip creakClip, shutClip;
        private float t = -1f, yaw;
        private Transform cam;

        private void Awake() { yaw = leaf.localEulerAngles.y; Turn(ajar); }
        private void Turn(float a) => leaf.localRotation = Quaternion.Euler(0f, yaw + a, 0f);

        private void Update()
        {
            if (t < 0f)
            {
                if (cam == null) { var c = Camera.main; if (c == null) return; cam = c.transform; }
                Vector3 d = transform.position - cam.position; d.y = 0f;
                // só quando ela pode ver: na frente dela, ou já ao lado
                if (d.magnitude > distance || Vector3.Dot(d.normalized, cam.forward) < 0.35f) return;
                t = 0f; if (creakClip != null && source != null) source.PlayOneShot(creakClip, slam ? 0.4f : 0.7f);
            }
            t += Time.deltaTime; float k = Mathf.Clamp01(t / time);
            Turn(ajar * (1f - (slam ? k * k * k : Mathf.SmoothStep(0f, 1f, k))));
            if (k < 1f) return;
            if (shutClip != null && source != null) source.PlayOneShot(shutClip, slam ? 1f : 0.35f);
            enabled = false;
        }
    }
}
