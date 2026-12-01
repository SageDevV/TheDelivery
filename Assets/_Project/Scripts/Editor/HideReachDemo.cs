using System.Collections;
using System.Linq;
using TheDelivery.AI;
using TheDelivery.Core;
using TheDelivery.Interaction;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>"hidereach" (2026-11-30): para cada HideSpot do apartamento, põe a Clear de frente (de pé e agachada,
    /// a 0,8 / 1,1 / 1,4 m) mirando o colisor do esconderijo e registra o que a mira acerta — achar esconderijos que
    /// o raio da interação não alcança (outro colisor na frente).</summary>
    [InitializeOnLoad]
    public static class HideReachDemo
    {
        static HideReachDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "hidereach") return;
            var go = new GameObject("HideReach"); Object.DontDestroyOnLoad(go);
            go.AddComponent<Runner>().StartCoroutine(Run());
        };
        private sealed class Runner : MonoBehaviour { }

        private static IEnumerator Run()
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.Act4, GameScene.Apartment);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Apartment" && Object.FindAnyObjectByType<Act4Director>() != null);
            yield return new WaitForSeconds(2f);
            var d = Object.FindAnyObjectByType<Act4Director>(); d.StopAllCoroutines();
            var pc = Object.FindAnyObjectByType<PlayerController>(); var cc = pc.GetComponent<CharacterController>();
            var pi = pc.GetComponentInChildren<PlayerInteraction>(); pi.InteractionEnabled = true; pc.CanMove = true;
            var cam = pc.CameraHolder;
            foreach (var spot in Object.FindObjectsByType<HideSpot>(FindObjectsSortMode.None).OrderBy(s => s.name))
            {
                var cols = spot.GetComponentsInChildren<Collider>(true);
                string colInfo = string.Join(";", cols.Select(c => $"{c.GetType().Name}{(c.isTrigger ? "(T)" : "")} {c.bounds.size:F2} layer={LayerMask.LayerToName(c.gameObject.layer)} on={c.enabled && c.gameObject.activeInHierarchy}"));
                Vector3 c0 = cols.Length > 0 ? cols[0].bounds.center : spot.transform.position;
                int ok = 0, tot = 0; var misses = new System.Collections.Generic.List<string>();
                foreach (float dist in new[] { 0.8f, 1.1f, 1.4f })
                    foreach (bool crouch in new[] { false, true })
                        foreach (float side in new[] { -25f, 0f, 25f })
                        {
                            Vector3 dir = Quaternion.Euler(0f, side, 0f) * spot.transform.forward; dir.y = 0f; dir.Normalize();
                            Vector3 p = c0 + dir * dist; p.y = pc.transform.position.y;
                            if (NavMesh.SamplePosition(p, out var h, 0.6f, NavMesh.AllAreas)) p = h.position;
                            float eye = crouch ? 0.76f : pc.StandEyeHeight;
                            if (crouch) { var kb = UnityEngine.InputSystem.Keyboard.current; UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.LeftCtrl)); }
                            else { var kb = UnityEngine.InputSystem.Keyboard.current; UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState()); }
                            cc.enabled = false; pc.transform.SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.ProjectOnPlane(c0 - p, Vector3.up))); cc.enabled = true;
                            float pitch = Mathf.Atan2(p.y + eye - c0.y, Vector3.ProjectOnPlane(c0 - p, Vector3.up).magnitude) * Mathf.Rad2Deg;
                            pc.SyncCameraState(pitch, eye);
                            for (int k = 0; k < 6; k++) yield return null;   // a câmera assenta (agachar leva alguns quadros)
                            tot++;
                            if (pi.Current is HideSpot hs && hs == spot) ok++;
                            else
                            {
                                Physics.Raycast(cam.position, cam.forward, out var rh, 3f, ~0, QueryTriggerInteraction.Collide);
                                misses.Add($"{dist}m{(crouch ? "/agach" : "")}{(side != 0 ? $"/{side:+0;-0}°" : "")}->{(pi.Current != null ? pi.Current.InteractionPrompt : "nada")}[{(rh.collider != null ? rh.collider.name : "-")}]");
                            }
                        }
                Debug.Log($"[HideReach] {spot.transform.parent?.name}/{spot.name}: alcançável {ok}/{tot} | colisores {colInfo} | falhas: {string.Join(", ", misses.Take(6))}");
            }
            System.IO.File.WriteAllText("Temp/HideReach.done", "ok");
            EditorApplication.isPlaying = false;
        }
    }
}
