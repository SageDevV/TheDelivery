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
    /// <summary>"highwaydrive" (2026-12-01): Ato 6 — piloto automático segue a estrada (mira 14 m à frente), com a
    /// gasolina encurtada para caber no vídeo (prep "highwaydrive" = 75 s; "highwayfull" = os 240 s reais). Registra
    /// velocidade, distância percorrida e gasolina; termina depois da pane e de ela descer do carro.</summary>
    [InitializeOnLoad]
    public static class HighwayDriveDemo
    {
        static HighwayDriveDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "highwaydrive" && p != "highwayfull") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.StartCoroutine(Run(rec, p == "highwayfull" ? 240f : 75f));
        };

        private static IEnumerator Run(DemoFrameRecorder rec, float fuel)
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActHighway, GameScene.Highway);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Highway" && Object.FindAnyObjectByType<Act6Director>() != null);
            var d = Object.FindAnyObjectByType<Act6Director>();
            var car = Object.FindAnyObjectByType<DrivableCar>();
            var road = Object.FindAnyObjectByType<RoadPath>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            car.FuelSeconds = fuel;
            rec.Begin(fuel + 45f, 24, true);
            float t0 = Time.time, lastLog = -10f;
            while (d.CurrentBeat == Act6Beat.Drive || d.CurrentBeat == Act6Beat.None || (d.CurrentBeat == Act6Beat.OutOfGas && car.Driver != null))
            {
                Vector3 target = road.PointAhead(car.transform.position, 14f);
                Vector3 to = target - car.transform.position; to.y = 0f;
                float ang = Vector3.SignedAngle(Vector3.ProjectOnPlane(car.transform.forward, Vector3.up), to, Vector3.up);
                float steer = Mathf.Clamp(ang / 25f, -1f, 1f);
                float throttle = car.ForwardSpeed < 12.5f - Mathf.Abs(steer) * 5f ? 0.9f : 0f;
                car.ScriptedInput = new Vector2(steer, throttle);
                if (Time.time - lastLog > 5f)
                {
                    lastLog = Time.time;
                    road.Closest(car.transform.position, out float along);
                    Debug.Log($"[HighwayDrive] {Time.time - t0:0}s beat={d.CurrentBeat} vel={car.Speed * 3.6f:0} km/h percorrido={along:0}/{road.length:0} m gasolina={car.FuelSecondsLeft:0}s motor={car.EngineOn} alt={car.transform.position.y:0.0} incl={Vector3.Angle(car.transform.up, Vector3.up):0}°");
                }
                if (Time.time - t0 > fuel + 40f) break;
                yield return null;
            }
            car.ScriptedInput = Vector2.zero;
            Debug.Log($"[HighwayDrive] {Time.time - t0:0}s desceu do carro: beat={d.CurrentBeat} podeMover={pc.CanMove}");
            yield return new WaitForSeconds(8f);
            rec.FinishEarly();
        }
    }
}
