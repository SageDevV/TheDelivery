using System.Collections;
using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// O que despenca na fuga do pesadelo. <see cref="Kind.Topple"/>: móvel que tomba girando na própria base e fica no
    /// caminho. <see cref="Kind.Drop"/>: luminária que solta do teto, estoura no chão e deita. O labirinto dispara quando a
    /// Clear passa do ponto <see cref="TriggerS"/>; a criatura arremessa o que encontra pela frente.
    /// </summary>
    public sealed class NightmareFaller : MonoBehaviour
    {
        public enum Kind { Topple, Drop }
        [SerializeField] private Kind kind;
        [SerializeField] private float triggerS;
        [SerializeField] private bool inCalm;
        [Tooltip("Topple: gira em X local. Drop: a peça inteira.")] [SerializeField] private Transform body;
        [SerializeField] private float angle = 88f;
        [SerializeField] private float time = 0.85f;
        [Tooltip("Drop: altura do vão entre a ponta de baixo e o chão; e o comprimento da peça.")]
        [SerializeField] private float dropHeight = 3.1f, pieceLength = 2.16f;
        [SerializeField] private Collider solid;
        [SerializeField] private Light lamp;
        [SerializeField] private ParticleSystem burst;
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip creakClip, hitClip;

        private bool kicked, landed;
        public bool Triggered { get; private set; }
        public float TriggerS => triggerS;
        public bool InCalm => inCalm;
        public Light Lamp => lamp;

        public void Trigger() { if (Triggered) return; Triggered = true; StartCoroutine(kind == Kind.Topple ? Topple() : Drop()); }

        private IEnumerator Topple()
        {
            if (solid) solid.enabled = false;
            Say(creakClip, 0.8f);
            Quaternion rest = body.localRotation;
            for (float t = 0f; t < time; t += Time.deltaTime) { float k = t / time; body.localRotation = rest * Quaternion.Euler(angle * k * k * k, 0f, 0f); yield return null; }
            Hit();
            for (float t = 0f; t < 0.26f; t += Time.deltaTime) { body.localRotation = rest * Quaternion.Euler(angle - Mathf.Sin(t / 0.26f * Mathf.PI) * 4.5f, 0f, 0f); yield return null; }
            body.localRotation = rest * Quaternion.Euler(angle, 0f, 0f);
            if (solid) solid.enabled = true;
            landed = true;
        }

        private IEnumerator Drop()
        {
            Say(creakClip, 0.8f);
            Vector3 p0 = body.position; Quaternion r0 = body.rotation;
            for (float t = 0f; t < 0.22f; t += Time.deltaTime) { body.rotation = r0 * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 60f) * 1.6f); yield return null; }
            for (float t = 0f; ; t += Time.deltaTime)
            {
                float y = 0.5f * 9.81f * t * t; if (y >= dropHeight) break;
                body.SetPositionAndRotation(p0 + Vector3.down * y, r0 * Quaternion.Euler(0f, 0f, y * 3f)); yield return null;
            }
            if (lamp) lamp.enabled = false;
            Hit();
            // a ponta de baixo ficou no chão: a haste deita em volta dela
            Vector3 foot = p0 + Vector3.down * (dropHeight + pieceLength); Quaternion hit = r0 * Quaternion.Euler(0f, 0f, dropHeight * 3f);
            for (float t = 0f; t < 0.42f; t += Time.deltaTime) { Lay(foot, hit, t / 0.42f); yield return null; }
            Lay(foot, hit, 1f); landed = true;
        }

        private void Lay(Vector3 foot, Quaternion from, float k)
        {
            Quaternion q = Quaternion.Slerp(from, from * Quaternion.Euler(0f, 0f, 78f - dropHeight * 3f), k * k);
            body.SetPositionAndRotation(foot + q * Vector3.up * pieceLength + Vector3.up * 0.12f * k, q);
        }

        private void Hit() { Say(hitClip, 1f); if (burst) burst.Play(); }

        public bool CreatureAt(Vector3 p)
        {
            if (!landed || kicked || kind != Kind.Topple) return false;
            Vector3 d = body.position - p; d.y = 0f; if (d.magnitude > 1.7f) return false;
            kicked = true; if (solid) solid.enabled = false;
            var b = body.gameObject.AddComponent<Rigidbody>(); b.mass = 40f; b.linearVelocity = d.normalized * 2.5f + Vector3.up * 3.2f; b.angularVelocity = new Vector3(3f, 2f, 4f);
            Say(hitClip, 1f); Destroy(body.gameObject, 2.5f); return true;
        }

        private void Say(AudioClip c, float v) { if (c != null && source != null) source.PlayOneShot(c, v); }
    }
}
