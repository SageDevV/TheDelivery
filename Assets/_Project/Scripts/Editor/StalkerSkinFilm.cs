using System.Collections;
using System.Linq;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// "stalkerskin" (2026-12-23): a pele da criatura, ANTES (material antigo: só cor, brilho 0,78) e DEPOIS, com os MESMOS
    /// movimentos de câmera. Cópia sem scripts no lugar em que ela fica na cena, com duas luzes de estúdio só da filmagem
    /// (no jogo ela aparece quase sempre em contraluz). 4 blocos de 6 s: rosto antes, rosto depois, corpo antes, corpo depois.
    /// Marcador: "90 Assets/Scenes/Nightmare.unity stalkerskin".
    /// </summary>
    [InitializeOnLoad]
    public static class StalkerSkinFilm
    {
        static StalkerSkinFilm() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "stalkerskin") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.StartCoroutine(Run(rec));
        };

        private static Light Lamp(string n, Transform cam, Vector3 off, float inten, Color c)
        {
            var l = new GameObject(n).AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 70f; l.innerSpotAngle = 30f; l.range = 25f; l.intensity = inten; l.color = c; l.shadows = LightShadows.Soft;
            l.transform.SetParent(cam, false); l.transform.localPosition = off; return l;
        }

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(2.5f);
            var pc = Object.FindAnyObjectByType<PlayerController>(); if (pc != null) pc.CanMove = false;
            var src = Resources.FindObjectsOfTypeAll<SkinnedMeshRenderer>().First(r => r.gameObject.scene.IsValid() && r.sharedMaterials.Any(m => m != null && m.name == "Stalker"));
            var root = src.GetComponentInParent<Animator>(true).gameObject;
            var hold = new GameObject("Hold"); hold.SetActive(false);
            var npc = Object.Instantiate(root, hold.transform);
            foreach (var mb in npc.GetComponentsInChildren<MonoBehaviour>(true)) Object.Destroy(mb);
            foreach (var x in npc.GetComponentsInChildren<Collider>(true)) Object.Destroy(x);
            foreach (var x in npc.GetComponentsInChildren<Camera>(true)) x.enabled = false;
            yield return null;
            npc.transform.SetParent(null, false); npc.transform.SetPositionAndRotation(root.transform.position, root.transform.rotation); npc.transform.localScale = root.transform.lossyScale; npc.SetActive(true);
            foreach (var t in npc.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
            var smr = npc.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.sharedMaterials.Any(m => m != null && m.name == "Stalker"));
            for (var t = smr.transform; t != null && t != npc.transform; t = t.parent) t.gameObject.SetActive(true);
            smr.enabled = true; smr.forceRenderingOff = false; smr.updateWhenOffscreen = true;
            var anim = npc.GetComponentInChildren<Animator>(true); anim.speed = 0.25f;
            var now = smr.sharedMaterial;
            var old = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            old.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Models/Stalker/Textures/Stalker_base_color.png")); old.SetFloat("_Smoothness", 0.78f); old.SetFloat("_Metallic", 0.05f);

            var go = new GameObject("SkinCam"); var cam = go.AddComponent<Camera>(); if (Camera.main != null) cam.CopyFrom(Camera.main);
            cam.nearClipPlane = 0.05f; cam.depth = 100; cam.targetTexture = null;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            RenderSettings.fog = false;
            Lamp("Key", go.transform, new Vector3(-2.2f, 1.6f, 0.3f), 45f, new Color(1f, 0.95f, 0.88f)).transform.LookAt(go.transform.position + go.transform.forward * 4f);
            Lamp("Rim", go.transform, new Vector3(2.6f, 0.6f, 0.8f), 22f, new Color(0.7f, 0.82f, 1f)).transform.LookAt(go.transform.position + go.transform.forward * 4f);
            rec.RenderCamera = cam;
            var head = npc.GetComponentsInChildren<Transform>(true).First(t => t.name == "Head"); var hips = npc.GetComponentsInChildren<Transform>(true).First(t => t.name == "Hips");
            float s = npc.transform.lossyScale.y * 1f; Debug.Log($"[StalkerSkinFilm] escala {s} cabeça {head.position} quadril {hips.position} malha {smr.bounds}");
            var state = anim.GetCurrentAnimatorStateInfo(0).fullPathHash;
            rec.Begin(24.5f, 24, false);
            for (int k = 0; k < 4; k++)
            {
                smr.sharedMaterial = k % 2 == 0 ? old : now;
                anim.Play(state, 0, 0.1f); yield return null;
                bool face = k < 2; cam.fieldOfView = face ? 30f : 36f;
                Vector3 fwd = Vector3.ProjectOnPlane(npc.transform.forward, Vector3.up).normalized;
                for (float t = 0; t < 6f; t += Time.deltaTime)
                {
                    float a = Mathf.Lerp(face ? -55f : -14f, face ? 40f : 24f, Mathf.SmoothStep(0, 1, t / 6f));
                    Vector3 f = face ? head.position + Vector3.up * 0.18f : (head.position + hips.position) * 0.5f - Vector3.up * 0.35f;
                    go.transform.position = f + Quaternion.Euler(0, a, 0) * fwd * (face ? 2.3f : 5.0f) + Vector3.up * (face ? 0f : 0.3f);
                    go.transform.LookAt(f); yield return null;
                }
            }
            rec.FinishEarly();
        }
    }
}
