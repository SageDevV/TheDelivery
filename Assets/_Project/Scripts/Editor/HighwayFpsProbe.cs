using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TheDelivery.Act6;
using TheDelivery.Core;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>"hwyfps" (2026-12-01): mede o FPS do Ato 6 em Play, SEM gravar — dirigindo na estrada (dois trechos) e a pé
    /// no condomínio, na vila e na torre, girando a câmera 360° em cada ponto. Escreve média / mínimo / 1% pior por trecho
    /// em Temp/HighwayFps.txt e no log ([FPS]). Serve para comparar antes/depois das otimizações (o Editor é mais lento
    /// que a build, mas a comparação vale).</summary>
    [InitializeOnLoad]
    public static class HighwayFpsProbe
    {
        static HighwayFpsProbe() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "hwyfps") return;
            var go = new GameObject("FpsProbe"); Object.DontDestroyOnLoad(go);
            go.AddComponent<Runner>().StartCoroutine(Run());
        };

        private sealed class Runner : MonoBehaviour { }

        private static readonly List<string> report = new List<string>();

        private static IEnumerator Measure(string name, float seconds, System.Action<float> step)
        {
            var dts = new List<float>();
            float t = 0f;
            yield return null;
            while (t < seconds)
            {
                float dt = Time.unscaledDeltaTime; t += dt; dts.Add(dt);
                step?.Invoke(t / seconds);
                yield return null;
            }
            dts.Sort();
            float avg = dts.Count / dts.Sum();
            float worst = 1f / dts[dts.Count - 1];
            float p1 = 1f / dts[Mathf.Clamp(Mathf.FloorToInt(dts.Count * 0.99f), 0, dts.Count - 1)];
            string line = $"{name,-22} média {avg,6:0.0} fps | 1% pior {p1,6:0.0} | pior quadro {worst,6:0.0} ({dts.Count} quadros)";
            report.Add(line); Debug.Log("[FPS] " + line);
        }

        private static IEnumerator Run()
        {
            report.Clear();
            Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0;
            yield return new WaitForSecondsRealtime(2f);
            while (!GameManager.Instance.GoToAct(GameAct.ActHighway, GameScene.Highway)) yield return new WaitForSecondsRealtime(1f);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Highway" && Object.FindAnyObjectByType<Act6Director>() != null);
            var d = Object.FindAnyObjectByType<Act6Director>();
            var car = Object.FindAnyObjectByType<DrivableCar>();
            var road = Object.FindAnyObjectByType<RoadPath>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            yield return new WaitForSecondsRealtime(3f);
            var terrain = Object.FindAnyObjectByType<Terrain>();
            report.Add($"Árvores no terreno: {terrain.terrainData.treeInstanceCount}, distância {terrain.treeDistance} m; luzes com sombra: {Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.shadows != LightShadows.None && l.isActiveAndEnabled)}");

            // dirigindo (autopiloto)
            void Drive(float _)
            {
                if (car == null || car.Driver == null) return;
                Vector3 target = road.PointAhead(car.transform.position, 14f), to = target - car.transform.position; to.y = 0f;
                float ang = Vector3.SignedAngle(Vector3.ProjectOnPlane(car.transform.forward, Vector3.up), to, Vector3.up);
                float steer = Mathf.Clamp(ang / 25f, -1f, 1f);
                car.ScriptedInput = new Vector2(steer, car.ForwardSpeed < 12.5f - Mathf.Abs(steer) * 5f ? 0.9f : 0f);
            }
            yield return Measure("Estrada (início)", 12f, Drive);
            // o meio da estrada: põe o carro lá
            if (car != null && road != null)
            {
                int i = road.points.Length / 2;
                var rb = car.GetComponent<Rigidbody>();
                Vector3 dir = road.points[i + 4] - road.points[i]; dir.y = 0;
                car.transform.SetPositionAndRotation(road.points[i] + Vector3.up * 0.6f, Quaternion.LookRotation(dir));
                if (rb) { rb.position = car.transform.position; rb.rotation = car.transform.rotation; rb.linearVelocity = car.transform.forward * 10f; }
            }
            yield return new WaitForSecondsRealtime(1f);
            yield return Measure("Estrada (meio)", 12f, Drive);
            if (car != null) { car.ScriptedInput = Vector2.zero; if (car.Driver != null) yield return car.ExitDriver(); }

            // a pé: cada lugar, girando 360°
            foreach (var (label, site, local) in new[] { ("Condomínio", "Condominio_Mirante", new Vector3(0, 0, -10)), ("Vila", "Vila_SaoBento", new Vector3(0, 0, -8)), ("Torre", "Estacao_MorroDoFacho", new Vector3(0, 0, -14)) })
            {
                var s = GameObject.Find(site); if (s == null) { report.Add(label + ": não achei"); continue; }
                Vector3 w = s.transform.TransformPoint(local);
                if (Physics.Raycast(w + Vector3.up * 40f, Vector3.down, out var hit, 120f, ~0, QueryTriggerInteraction.Ignore)) w = hit.point;
                var cc = pc.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
                pc.transform.position = w + Vector3.up * 0.1f; if (cc) cc.enabled = true;
                pc.CanMove = false;
                yield return new WaitForSecondsRealtime(1.5f);
                Quaternion r0 = pc.transform.rotation;
                yield return Measure(label + " (360°)", 10f, k => { pc.transform.rotation = r0 * Quaternion.Euler(0, 360f * k, 0); pc.CameraHolder.localRotation = Quaternion.Euler(4f, 0, 0); });
            }
            File.WriteAllText("Temp/HighwayFps.txt", string.Join("\n", report));
            Debug.Log("[FPS] FIM\n" + string.Join("\n", report));
            File.WriteAllText("Temp/ExitPlay.pending", "");
        }
    }
}
