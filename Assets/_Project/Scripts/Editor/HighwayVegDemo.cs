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
    /// <summary>"hwyveg" (2026-12-01): ajustes de design do Ato 6 — dirigir com as mãos no volante e os faróis acesos
    /// (piloto automático, gasolina curta), descer do carro (faróis continuam acesos) e um passeio de câmera pela
    /// vegetação: beira da estrada, condomínio, vila, trilha da estação e o amanhecer sobre a mata.</summary>
    [InitializeOnLoad]
    public static class HighwayVegDemo
    {
        static HighwayVegDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "hwyveg" && p != "hwytexcheck") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.StartCoroutine(p == "hwytexcheck" ? TexCheck(rec) : Run(rec));
        };

        private static PlayerController pc;

        private static void View(Transform site, float x, float z, float lookX, float lookZ, float pitch)
        {
            Vector3 w = site.TransformPoint(new Vector3(x, 0, z));
            Vector3 l = site.TransformPoint(new Vector3(lookX, 0, lookZ));
            if (Physics.Raycast(new Vector3(w.x, w.y + 60f, w.z), Vector3.down, out var hit, 200f, ~0, QueryTriggerInteraction.Ignore)) w.y = hit.point.y;
            var cc = pc.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
            pc.transform.position = w + Vector3.up * 0.05f;
            Vector3 d = l - w; d.y = 0;
            pc.transform.rotation = Quaternion.LookRotation(d.sqrMagnitude > 0.01f ? d : Vector3.forward);
            pc.SyncCameraState(pitch, pc.StandEyeHeight);
            pc.CameraHolder.localRotation = Quaternion.Euler(pitch, 0, 0);
            if (cc) cc.enabled = true;
        }

        private static IEnumerator Pan(float fromYaw, float toYaw, float pitch, float seconds)
        {
            var baseRot = pc.transform.rotation;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                pc.transform.rotation = baseRot * Quaternion.Euler(0, Mathf.Lerp(fromYaw, toYaw, Mathf.SmoothStep(0, 1, t / seconds)), 0);
                pc.CameraHolder.localRotation = Quaternion.Euler(pitch, 0, 0);
                yield return null;
            }
        }

        /// <summary>"hwytexcheck": SÓ PARA CONFERIR AS TEXTURAS — acende a cena (luz de dia artificial, sem névoa) e passa
        /// pelos materiais do ato. Não é evidência de jogo (o ato é de noite).</summary>
        private static IEnumerator TexCheck(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActHighway, GameScene.Highway);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Highway" && Object.FindAnyObjectByType<Act6Director>() != null);
            var d = Object.FindAnyObjectByType<Act6Director>();
            pc = Object.FindAnyObjectByType<PlayerController>();
            yield return new WaitForSeconds(1f);
            d.AdvanceToBeat(Act6Beat.Condo);
            yield return new WaitForSeconds(2f);
            pc.CanMove = false;
            RenderSettings.fog = false; RenderSettings.ambientLight = new Color(0.55f, 0.56f, 0.6f);
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) { l.intensity = 1.6f; l.color = Color.white; l.transform.rotation = Quaternion.Euler(50f, 140f, 0f); }
            Transform condo = GameObject.Find("Condominio_Mirante").transform, village = GameObject.Find("Vila_SaoBento").transform, station = GameObject.Find("Estacao_MorroDoFacho").transform;
            var road = Object.FindAnyObjectByType<RoadPath>();
            rec.Begin(60f, 24, false);
            var roadT = new GameObject("rv").transform; roadT.position = road.points[400]; roadT.rotation = Quaternion.LookRotation(road.points[410] - road.points[400]);
            View(roadT, 0, 0, 0, 20, 12); yield return new WaitForSeconds(2f);
            View(roadT, 14, 2, 0, 12, 8); yield return new WaitForSeconds(2f);
            View(condo, 0, -40, 0, -20, 4); yield return new WaitForSeconds(2f);
            View(condo, -3.5f, -38.5f, -7.5f, -33.4f, 8); yield return new WaitForSeconds(2f);
            View(condo, 0, -10, -12, 6, 6); yield return new WaitForSeconds(2f);
            View(village, -14, -10, 0, 6, 0); yield return new WaitForSeconds(2f);
            View(village, 16.5f, -12f, 21, -5, 6); yield return new WaitForSeconds(2f);
            View(village, 0, -2, 0, 14, -8); yield return new WaitForSeconds(2f);
            View(village, -30, -30, 0, 0, -6); yield return new WaitForSeconds(2f);
            View(station, 2, -16, -8, 4, 4); yield return new WaitForSeconds(2f);
            View(station, -8, -14, -8, -6, 10); yield return new WaitForSeconds(2f);
            rec.FinishEarly();
        }

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActHighway, GameScene.Highway);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Highway" && Object.FindAnyObjectByType<Act6Director>() != null);
            var d = Object.FindAnyObjectByType<Act6Director>();
            var car = Object.FindAnyObjectByType<DrivableCar>();
            var road = Object.FindAnyObjectByType<RoadPath>();
            pc = Object.FindAnyObjectByType<PlayerController>();
            car.FuelSeconds = 46f;
            rec.Begin(200f, 24, true);
            float t0 = Time.time;
            // 1) dirigindo: mãos no volante, o aro gira nas curvas, faróis acesos
            while (d.CurrentBeat == Act6Beat.Drive || d.CurrentBeat == Act6Beat.None || (d.CurrentBeat == Act6Beat.OutOfGas && car.Driver != null))
            {
                Vector3 target = road.PointAhead(car.transform.position, 14f);
                Vector3 to = target - car.transform.position; to.y = 0f;
                float ang = Vector3.SignedAngle(Vector3.ProjectOnPlane(car.transform.forward, Vector3.up), to, Vector3.up);
                float steer = Mathf.Clamp(ang / 25f, -1f, 1f);
                car.ScriptedInput = new Vector2(steer, car.ForwardSpeed < 12.5f - Mathf.Abs(steer) * 5f ? 0.9f : 0f);
                if (Time.time - t0 > 90f) break;
                yield return null;
            }
            car.ScriptedInput = Vector2.zero;
            Debug.Log($"[HwyVeg] {Time.time - t0:0}s fora do carro");
            yield return new WaitForSeconds(1.5f);
            // 2) de fora: o carro parado com os faróis acesos, a mata dos dois lados
            pc.CanMove = false;
            var carT = car.transform;
            View(carT, -2.6f, 9f, 0f, -3f, 6f); yield return new WaitForSeconds(4f);
            View(carT, -1.2f, -9f, 0f, 30f, 2f); yield return Pan(-50f, 50f, 2f, 6f);
            // 3) os lugares
            Transform condo = GameObject.Find("Condominio_Mirante").transform, village = GameObject.Find("Vila_SaoBento").transform, station = GameObject.Find("Estacao_MorroDoFacho").transform;
            d.AdvanceToBeat(Act6Beat.Condo);
            yield return new WaitForSeconds(1.5f); pc.CanMove = false;
            View(condo, 0, -70, 0, 0, 2); yield return Pan(-40f, 40f, 2f, 6f);
            View(village, -30, -30, 0, 0, 2); yield return Pan(-60f, 60f, 1f, 7f);
            View(village, -10, 22, 6, 40, 3); yield return new WaitForSeconds(3f);
            View(station, 0, -45, 0, 0, -8); yield return Pan(-35f, 35f, -8f, 6f);
            d.AdvanceToBeat(Act6Beat.Escape);
            yield return new WaitForSeconds(1f); pc.CanMove = false;
            View(station, 6, 112, 0, 700, 4);
            var cityT = GameObject.Find("LuzesDaCidade");
            if (cityT != null) { Vector3 dc = cityT.transform.position - pc.transform.position; dc.y = 0; pc.transform.rotation = Quaternion.LookRotation(dc); }
            yield return Pan(-25f, 15f, 4f, 22f);
            yield return new WaitForSeconds(4f);
            Debug.Log($"[HwyVeg] fim {Time.time - t0:0}s");
            rec.FinishEarly();
        }
    }
}
