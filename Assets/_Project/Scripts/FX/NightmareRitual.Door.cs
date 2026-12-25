using System.Collections.Generic;
using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// A mão na moldura (2026-12-25): a criatura não se apoia na última porta, ela a agarra. No instante <see cref="GrabAt"/> os dedos fecham
    /// em volta da guarnição, a madeira racha no veio, o reboco solta em placas e as rachaduras correm pela parede; a Clear se assusta e olha para a mão.
    /// O mesmo instante está no clipe "Telecinese" (Blender/build_ritual_actors.py, GRAB) e o estrago é de Blender/build_door_grab.py; montado pelo NightmareWakeSetup.Door.
    /// </summary>
    public sealed partial class NightmareRitual
    {
        [Header("A mão na moldura")]
        [SerializeField, Tooltip("A moldura inteira da última porta.")] private GameObject doorFrame;
        [SerializeField, Tooltip("A mesma moldura rachada, as lascas e as placas de reboco.")] private GameObject doorBroken;
        [SerializeField, Tooltip("As rachaduras da parede, da mais perto à mais longe; a última só no aperto do fim.")] private GameObject[] doorCracks = new GameObject[0];
        [SerializeField] private Transform doorLeaf;
        [SerializeField] private ParticleSystem grabDust, grabSift, grabChips, grabCrumbs;
        [SerializeField, Tooltip("Madeira partindo e pedaços caindo: um golpe só.")] private AudioClip grabHit; [SerializeField, Tooltip("A madeira gemendo quando ele aperta.")] private AudioClip grabCreak;

        private const float GrabAt = 1.34f;
        private Quaternion leafHome; private bool leafHeld; private int warm; private readonly Dictionary<Transform, Vector3> homes = new Dictionary<Transform, Vector3>();

        /// <summary>Onde os dedos passam por cima da guarnição.</summary>
        private Vector3 Grip => door.position + side * 0.665f - fwd * 0.115f + Vector3.up * 2.13f;

        /// <summary>A porta como estava: moldura inteira, nenhuma rachadura.</summary>
        private void Mend()
        {
            warm = 0; foreach (var h in homes) if (h.Key != null) { h.Key.localPosition = h.Value; h.Key.localScale = Vector3.one; } if (doorFrame != null) doorFrame.SetActive(true); if (doorBroken != null) doorBroken.SetActive(false); foreach (var c in doorCracks) if (c != null) c.SetActive(false);
            if (leafHeld && doorLeaf != null) doorLeaf.localRotation = leafHome; leafHeld = false; foreach (var p in new[] { grabDust, grabSift, grabChips, grabCrumbs }) if (p != null) p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        /// <summary>
        /// Ligar tanta coisa nova no quadro da batida fazia a imagem perder um quadro. Então o estrago é ligado antes, com a porta ainda fechada: em miniatura e atrás da folha (a lâmpada da porta está acesa, no lugar ele seria visto),
        /// é desenhado por uns quadros e espera embaixo da sala; na batida ele só vem para o lugar.
        /// </summary>
        private void Warm()
        {
            if (doorFrame == null || doorBroken == null) return; if (homes.Count == 0) { homes[doorFrame.transform] = doorFrame.transform.localPosition; homes[doorBroken.transform] = doorBroken.transform.localPosition; foreach (var c in doorCracks) if (c != null) homes[c.transform] = c.transform.localPosition; }
            doorBroken.SetActive(true); Shrink(doorBroken); foreach (var c in doorCracks) if (c != null) { c.SetActive(true); Shrink(c); } warm = 5; foreach (var p in new[] { grabDust, grabSift, grabChips, grabCrumbs }) if (p != null) p.Emit(new ParticleSystem.EmitParams { position = door.position + fwd * 0.6f + Vector3.up * 1.4f, velocity = Vector3.zero, startSize = 0.004f, startLifetime = 0.2f, applyShapeToPosition = false }, 1);
        }
        private void Shrink(GameObject g) { g.transform.localScale = Vector3.one * 0.02f; g.transform.position = door.position + fwd * 0.40f - side * 0.40f + Vector3.up * 1.2f; }
        private void Place(GameObject g, bool there) { if (g != null && homes.TryGetValue(g.transform, out var h)) { g.transform.localScale = Vector3.one; g.transform.localPosition = there ? h : h + Vector3.down * 60f; } }

        /// <summary>O que a mão faz com a porta, no relógio do ritual.</summary>
        private void Grab()
        {
            if (warm > 0 && --warm == 0) { Place(doorBroken, false); foreach (var c in doorCracks) Place(c, false); }
            if (Cue(11, GrabAt))
            {   // tudo no mesmo quadro: o estrondo, a madeira, a poeira e o tranco
                Place(doorFrame, false); Place(doorBroken, true); Crack(0); foreach (var p in new[] { grabDust, grabSift, grabChips, grabCrumbs }) if (p != null) p.Play();
                if (doorLeaf != null) { leafHome = doorLeaf.localRotation; leafHeld = true; } Say(grabHit != null ? grabHit : thud, 1f); Kick(0.95f); Ring(Grip, 8f, 0.06f, 0.016f, 0.32f);
            }
            if (Cue(12, GrabAt + 0.05f)) { Crack(1); if (bones.Length > 0) Say(bones[0], 0.42f, 0.72f); } if (Cue(13, GrabAt + 0.11f)) Crack(2);
            if (Cue(14, 1.98f)) { Say(grabCreak, 0.50f, 0.78f); if (grabCrumbs != null) grabCrumbs.Emit(7); }   // os dedos apertam: a madeira geme e solta mais um pouco
            if (Cue(15, 4.40f)) { Crack(3); Say(grabCreak, 0.42f, 0.66f); if (grabCrumbs != null) grabCrumbs.Emit(12); if (grabChips != null) grabChips.Emit(5); }   // a força passa por ele inteiro: a mão esmaga o que segurava
            if (T > 9f) foreach (var p in new[] { grabChips, grabCrumbs }) if (p != null && p.isPlaying) p.Pause();   // já assentaram: param de custar colisão até o fim da cena
            float t = T - GrabAt; if (t < 0f || t > 1.6f) return;
            if (doorBroken != null && homes.TryGetValue(doorBroken.transform, out var home)) doorBroken.transform.position = doorBroken.transform.parent.TransformPoint(home) + side * (0.007f * Mathf.Exp(-t * 8f) * Mathf.Sin(t * 95f)) - fwd * (0.004f * Mathf.Exp(-t * 7f) * Mathf.Sin(t * 71f));
            if (leafHeld && doorLeaf != null) doorLeaf.localRotation = leafHome * Quaternion.Euler(0f, 2.6f * Mathf.Exp(-t * 4.5f) * Mathf.Sin(t * 44f), 0f);
        }
        private void Crack(int i) { if (i < doorCracks.Length) Place(doorCracks[i], true); }

        /// <summary>A pancada corre pela fiação: as TVs estouram no quadro do golpe, apagam, engasgam uma vez e voltam aos poucos.</summary>
        private float Brownout() { float t = T - GrabAt; return t < 0f || t > 1.2f ? 1f : t < 0.12f ? 1.6f - 2.5f * t : t < 0.21f ? 0.22f : t < 0.26f ? 0.95f : t < 0.33f ? 0.36f : Mathf.Lerp(0.66f, 1f, S(0.33f, 1.1f, t)) * (0.9f + 0.1f * Mathf.PerlinNoise(T * 30f, 2.7f)); }

        /// <summary>A luz das TVs: de lado na cara dele, e do lado da mão enquanto ela é o assunto.</summary>
        private float OnHand => S(0.75f, 1.30f, T) * (1f - S(3.1f, 4.2f, T));
        private Vector3 Glow() { float k = OnHand; return door.position - fwd * (1.5f - 0.15f * k) + side * Mathf.Lerp(-0.7f, 0.30f, k) + Vector3.up * Mathf.Lerp(1.1f, 1.55f, k); }

        /// <summary>Pelos olhos dela: recua enquanto a porta abre, o estrondo a faz olhar para a mão, volta para a cara dele; quando o dedo aponta, os pés saem do chão.</summary>
        private void Eyes(float t)
        {
            float hit = T - GrabAt, jolt = hit < 0f ? 0f : Mathf.Exp(-hit * 6f); Vector3 p = eyePos - fwd * (0.80f * S(0.45f, 1.25f, T) + 0.17f * S(GrabAt + 0.02f, GrabAt + 0.20f, T) + 0.12f * S(3.0f, 4.4f, T)) + Vector3.up * (0.42f * S(4.75f, 5.6f, T) - 0.05f * jolt * Mathf.Sin(Mathf.Min(hit, 1f) * 17f)); p += Vector3.up * (0.012f * Mathf.Sin(T * 3.4f));
            float hand = S(GrabAt + 0.05f, GrabAt + 0.30f, T) * (1f - S(2.30f, 3.0f, T)); Vector3 face = creatureHead.position + Vector3.down * 0.12f, at = Vector3.Lerp(face, finger.position, 0.42f * S(3.4f, 4.3f, T) + 0.18f * S(4.4f, 4.8f, T)); at = Vector3.Lerp(at, Grip, 0.66f * hand); float stare = Stare; if (stare > 0f) at = Vector3.Lerp(at, Vector3.Lerp(creatureHead.position, eye.Ball.position, 0.75f) + Vector3.down * 0.05f, stare);
            Quaternion q = Quaternion.LookRotation(at - p, Vector3.up); float k = S(0.18f, 0.62f, T); cam.transform.SetPositionAndRotation(p, Quaternion.Slerp(eyeRot, q, k) * Quaternion.Euler(0f, 0f, 2.6f * jolt * Mathf.Sin(Mathf.Max(0f, hit) * 21f) - 5f * S(4.7f, 5.5f, T)));
            float fov = Mathf.Lerp(eyeFov, 38f, S(1.0f, 4.5f, T)); fov = Mathf.Lerp(fov, 31f, S(GrabAt + 0.08f, GrabAt + 0.50f, T) * (1f - S(2.40f, 3.35f, T))); fov = Mathf.Lerp(fov, 19.5f, stare); cam.fieldOfView = fov + 6f * S(4.45f, 5.4f, T); float d = Vector3.Distance(p, creatureHead.position); Focus(d + 1.2f, d + 10f);
        }
    }
}
