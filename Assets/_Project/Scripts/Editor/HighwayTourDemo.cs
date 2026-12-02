using System.Collections;
using TheDelivery.Act6;
using TheDelivery.Core;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>"hwytour" (2026-12-01): Ato 6 — passeio de câmera pelos lugares a pé (condomínio, vila, estação, amanhecer),
    /// com a Clear parada em pontos de vista. Para conferir a montagem do HighwayLocations.</summary>
    [InitializeOnLoad]
    public static class HighwayTourDemo
    {
        static HighwayTourDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "hwytour") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.StartCoroutine(Run(rec));
        };

        private static PlayerController pc;

        private static void View(Transform site, float x, float z, float lookX, float lookZ, float pitch, float up = 0f)
        {
            Vector3 w = site.TransformPoint(new Vector3(x, 0, z));
            Vector3 l = site.TransformPoint(new Vector3(lookX, 0, lookZ));
            float y = w.y + 1.9f;
            if (Physics.Raycast(new Vector3(w.x, y, w.z), Vector3.down, out var hit, 120f, ~0, QueryTriggerInteraction.Ignore)) w.y = hit.point.y;
            var cc = pc.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
            pc.transform.position = w + Vector3.up * (0.05f + up);
            Vector3 d = l - w; d.y = 0;
            pc.transform.rotation = Quaternion.LookRotation(d.sqrMagnitude > 0.01f ? d : Vector3.forward);
            pc.SyncCameraState(pitch, pc.StandEyeHeight);
            pc.CameraHolder.localRotation = Quaternion.Euler(pitch, 0, 0);
            if (cc) cc.enabled = true;
        }

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActHighway, GameScene.Highway);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Highway" && Object.FindAnyObjectByType<Act6Director>() != null);
            var d = Object.FindAnyObjectByType<Act6Director>();
            pc = Object.FindAnyObjectByType<PlayerController>();
            yield return new WaitForSeconds(1.5f);
            d.AdvanceToBeat(Act6Beat.Condo);
            yield return new WaitForSeconds(3f);
            pc.CanMove = false;
            Transform condo = GameObject.Find("Condominio_Mirante").transform, village = GameObject.Find("Vila_SaoBento").transform, station = GameObject.Find("Estacao_MorroDoFacho").transform;
            // acende o condomínio para ver (como depois do disjuntor)
            rec.Begin(80f, 24, true);
            View(condo, 0, -50, 0, 0, 4); yield return new WaitForSeconds(4f);
            View(condo, -3.5f, -38.5f, -7.5f, -33.4f, 8); yield return new WaitForSeconds(3f);
            foreach (var u in Object.FindObjectsByType<Act6Usable>(FindObjectsSortMode.None)) if (u.name == "BreakerPanel" || u.name == "Gaveta") u.UseByScript();
            yield return new WaitForSeconds(2f);
            View(condo, 0, -24, -17, 18, 2); yield return new WaitForSeconds(6f);
            View(condo, -10, 12, -17, 18, 4); yield return new WaitForSeconds(3f);
            View(condo, 9.5f, -1, 17, 3, 10); yield return new WaitForSeconds(3f);     // casa 3 (porta aberta)
            View(village, -30, -30, 0, 0, 3); yield return new WaitForSeconds(4f);
            View(village, 0, -14, 0, 14, 6); yield return new WaitForSeconds(3f);
            View(village, 16.5f, -6.8f, 21, -5, 10); yield return new WaitForSeconds(3f);  // a casa do vigia
            View(village, 0, 6, 0, 18, 4); yield return new WaitForSeconds(3f);          // dentro da igrejinha
            View(village, -10, 22, 6, 40, 4); yield return new WaitForSeconds(3f);         // galpão, cais, canoa
            View(station, 0, -34, 0, 0, -14); yield return new WaitForSeconds(4f);
            View(station, 2, -16, -8, 4, 4); yield return new WaitForSeconds(3f);
            View(station, -8, 0.5f, -7.4f, 6, 10); yield return new WaitForSeconds(3f);    // dentro da casa de equipamentos
            View(station, 4, 2, 8, 6, -65); yield return new WaitForSeconds(3f);           // a torre de baixo
            d.AdvanceToBeat(Act6Beat.Escape);
            yield return new WaitForSeconds(1f); pc.CanMove = false;
            View(station, 6, 112, 0, 700, 2); yield return new WaitForSeconds(14f);
            rec.FinishEarly();
        }
    }
}
