using System;
using System.Collections;
using UnityEngine;

namespace TheDelivery.Interaction
{
    /// <summary>
    /// Interação de ROTEIRO para pegar um item que não está largado no mundo (2026-12-17): a sacola que o
    /// entregador estende, o isqueiro do bolso, o gancho que ela monta. Aparece no HUD como qualquer
    /// interação ("F  Pegar a sacola") e chama o callback quando a Clear aperta F.
    ///
    /// <see cref="InFrontOfCamera"/> cria um alvo invisível colado à câmera (o raio de interação sempre o
    /// acerta primeiro), para ações "na mão" sem objeto no cenário. <see cref="On"/> torna um objeto visível
    /// pegável (põe um collider de gatilho em volta dele, se não houver).
    /// </summary>
    public sealed class ScriptedItemPrompt : MonoBehaviour, IInteractable
    {
        private const int InteractableLayer = 7;
        private string prompt = "Pegar";
        private Action onTake;
        private bool used;

        public string InteractionPrompt => prompt;
        public bool CanInteract => !used && isActiveAndEnabled;
        public bool Taken => used;

        public void Interact(PlayerInteraction source)
        {
            if (!CanInteract) return;
            used = true;
            var cb = onTake; onTake = null;
            cb?.Invoke();
        }

        /// <summary>Alvo invisível 0,45 m à frente da câmera (segue o olhar).</summary>
        public static ScriptedItemPrompt InFrontOfCamera(Camera cam, string prompt, Action onTake)
        {
            var go = new GameObject("ScriptedItemPrompt");
            go.layer = InteractableLayer;
            if (cam != null)
            {
                go.transform.SetParent(cam.transform, false);
                go.transform.localPosition = new Vector3(0f, 0f, 0.45f);
            }
            var col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.3f;
            var p = go.AddComponent<ScriptedItemPrompt>();
            p.prompt = prompt; p.onTake = onTake;
            return p;
        }

        /// <summary>Torna <paramref name="target"/> pegável com F. O componente é removido depois do uso.</summary>
        public static ScriptedItemPrompt On(GameObject target, string prompt, Action onTake, float minRadius = 0.25f)
        {
            if (target == null) return null;
            var p = target.AddComponent<ScriptedItemPrompt>();
            p.prompt = prompt; p.onTake = onTake;
            if (target.GetComponentInChildren<Collider>() == null)
            {
                target.layer = InteractableLayer;
                var col = target.AddComponent<SphereCollider>();
                col.isTrigger = true;
                Bounds b = new Bounds(target.transform.position, Vector3.zero); bool any = false;
                foreach (var r in target.GetComponentsInChildren<Renderer>())
                { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
                col.center = target.transform.InverseTransformPoint(b.center);
                float s = Mathf.Max(1e-4f, target.transform.lossyScale.x);
                col.radius = Mathf.Max(minRadius, b.extents.magnitude) / s;
            }
            return p;
        }

        /// <summary>Coroutine: cria o alvo à frente da câmera e espera ela apertar F.</summary>
        public static IEnumerator WaitInFrontOfCamera(Camera cam, string prompt)
        {
            bool took = false;
            var p = InFrontOfCamera(cam, prompt, () => took = true);
            // o roteiro pode ter travado a interação (cutscene): libera só enquanto espera o F
            var pi = FindAnyObjectByType<PlayerInteraction>();
            bool was = pi == null || pi.InteractionEnabled;
            if (pi != null) pi.InteractionEnabled = true;
            while (!took && p != null) yield return null;
            if (p != null) Destroy(p.gameObject);
            if (pi != null && !was) pi.InteractionEnabled = false;
        }
    }
}
