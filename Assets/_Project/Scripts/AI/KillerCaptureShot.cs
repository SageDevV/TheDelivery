using System.Collections;
using TheDelivery.Act5;
using TheDelivery.FX;
using TheDelivery.Interaction;
using TheDelivery.Player;
using UnityEngine;

namespace TheDelivery.AI
{
    public sealed class KillerCaptureShot : MonoBehaviour
    {
        public AudioClip attackLoop, impact;
        private Camera shot, gameplay;
        private Animator heldAnimator;

        public IEnumerator Play()
        {
            gameplay = Camera.main;
            var animator = GetComponentInChildren<Animator>();
            if (!gameplay || !animator) yield break;
            var head = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : System.Array.Find(animator.GetComponentsInChildren<Transform>(), bone => bone.name.EndsWith("Head", System.StringComparison.OrdinalIgnoreCase));
            if (!head) yield break;
            GetComponent<AntagonistAI>()?.SuspendForDirector();
            var player = gameplay.GetComponentInParent<PlayerController>();
            if (player)
            {
                player.CanMove = false;
                player.CanLookOverride = false;
                var interaction = player.GetComponent<PlayerInteraction>();
                if (interaction) interaction.InteractionEnabled = false;
            }
            animator.SetFloat("Speed", 0f);
            animator.SetBool("IsChasing", false);
            animator.Play("Idle", 0, 0f);
            animator.Update(0f);
            int layer = LayerMask.NameToLayer("JumpScare");
            foreach (var renderer in animator.GetComponentsInChildren<Renderer>())
                renderer.gameObject.layer = layer;

            shot = new GameObject("Killer Capture Camera").AddComponent<Camera>();
            shot.transform.SetParent(transform, true);
            shot.depth = gameplay.depth + 1;
            shot.cullingMask = 1 << layer;
            shot.clearFlags = CameraClearFlags.SolidColor;
            shot.nearClipPlane = .04f;
            shot.fieldOfView = 30f;
            var dark = new Color(.018f, 0f, 0f);
            shot.backgroundColor = dark;
            var phone = gameplay.GetComponentInChildren<PhoneFlashlight>();
            if (phone) phone.On = false;
            gameplay.enabled = false;
            var key = new GameObject("Capture key light");
            key.transform.SetParent(shot.transform, false);
            key.transform.localPosition = new Vector3(-.45f, .55f, .05f);
            var light = key.AddComponent<Light>();
            light.type = LightType.Point;
            light.intensity = 1.4f;
            light.range = 5f;
            light.cullingMask = shot.cullingMask;
            var sound = shot.gameObject.AddComponent<AudioSource>();
            sound.clip = attackLoop;
            sound.loop = true;
            sound.spatialBlend = 0f;
            Vector3 face = head.position + Vector3.up * .07f;
            shot.transform.position = face + transform.forward * .88f - Vector3.up * .54f;
            shot.transform.LookAt(face - Vector3.up * .035f);
            heldAnimator = animator;
            heldAnimator.enabled = false;
            Vector3 sight = (shot.transform.position - head.position).normalized;
            head.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(transform.forward, sight), .72f) * head.rotation;
            yield return new WaitForSeconds(.4f);
            sound.Play();
            JumpscareAudio.Play(impact);
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                float pulse = t < .82f
                    ? 1f - Mathf.SmoothStep(0f, 1f, t / .32f)
                    : .42f * (1f - Mathf.SmoothStep(0f, 1f, (t - .82f) / .38f));
                shot.backgroundColor = Color.Lerp(dark, Color.red, pulse);
                yield return null;
            }
            sound.Stop();
            shot.backgroundColor = Color.black;
            shot.cullingMask = 0; // Hold black beneath the game-over fade until scene unload.
        }

        private void OnDisable()
        {
            if (heldAnimator) heldAnimator.enabled = true;
            if (shot) shot.enabled = false;
            if (gameplay) gameplay.enabled = true;
        }
    }
}
