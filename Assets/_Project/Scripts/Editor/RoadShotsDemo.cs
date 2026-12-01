using System.Collections;
using System.IO;
using System.Linq;
using TheDelivery.Core;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>"roadshots" (2026-11-30): fotos de diagnóstico no Interlúdio — o lambe-lambe na parede, o cartaz da
    /// Helena no poste e o orelhão, de frente e de perto, com a câmera do jogo. Saída Temp/RoadShots/*.png + info.txt.</summary>
    [InitializeOnLoad]
    public static class RoadShotsDemo
    {
        static RoadShotsDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "roadshots") return;
            var go = new GameObject("RoadShots"); Object.DontDestroyOnLoad(go);
            go.AddComponent<Runner>().StartCoroutine(Run());
        };
        private sealed class Runner : MonoBehaviour { }

        private static IEnumerator Run()
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActJourney, GameScene.Road);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Road");
            yield return new WaitForSeconds(4f);
            Directory.CreateDirectory("Temp/RoadShots");
            var info = new System.Text.StringBuilder();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var cc = pc.GetComponent<CharacterController>();
            pc.CanMove = false;
            var cam = pc.CameraHolder;
            var all = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            int shot = 0;
            foreach (var key in new[] { "PosterWall", "PolePoster", "Orelhao" })
            {
                var items = all.Where(t => t.name.StartsWith(key) && t.GetComponent<MeshFilter>() != null).Take(2).ToArray();
                info.AppendLine($"{key}: {all.Count(t => t.name.StartsWith(key) && t.GetComponent<MeshFilter>() != null)} na cena");
                foreach (var t in items)
                {
                    var mf = t.GetComponent<MeshFilter>(); var mr = t.GetComponent<MeshRenderer>();
                    var b = mr.bounds;
                    info.AppendLine($"  {t.name} pos={t.position:F2} rot={t.eulerAngles:F0} escala={t.lossyScale:F2} malha={mf.sharedMesh.name} v={mf.sharedMesh.vertexCount} tris={mf.sharedMesh.triangles.Length / 3} bounds={b.size:F2} materiais={mr.sharedMaterials.Length} lod={t.GetComponentInParent<LODGroup>() != null}");
                    // de frente: o "frente" dos cartazes é -Z local (o texto está em y=-0.0025); o orelhão abre para -Z também
                    Vector3 front = t.forward;   // a frente aponta para a rua (+Z = normal da fachada)
                    float dist = key == "Orelhao" ? 2.2f : key == "PolePoster" ? 1.0f : 2.4f;
                    Vector3 target = b.center;
                    Vector3 eye = target + front * dist; eye.y = Mathf.Max(target.y, 1.2f);
                    cc.enabled = false; pc.transform.position = new Vector3(eye.x, eye.y - pc.EyeHeight, eye.z);
                    pc.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(target - eye, Vector3.up));
                    float pitch = Mathf.Atan2(eye.y - target.y, Vector3.ProjectOnPlane(target - eye, Vector3.up).magnitude) * Mathf.Rad2Deg;
                    pc.SyncCameraState(pitch, pc.EyeHeight);
                    yield return new WaitForSeconds(0.6f);
                    ScreenCapture.CaptureScreenshot($"Temp/RoadShots/{shot:00}_{t.name}.png"); shot++;
                    yield return new WaitForSeconds(0.4f);
                    // de lado (45°)
                    Vector3 side = Quaternion.Euler(0, 50, 0) * front;
                    eye = target + side * dist; eye.y = Mathf.Max(target.y, 1.2f);
                    pc.transform.position = new Vector3(eye.x, eye.y - pc.EyeHeight, eye.z);
                    pc.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(target - eye, Vector3.up));
                    pc.SyncCameraState(pitch, pc.EyeHeight);
                    yield return new WaitForSeconds(0.6f);
                    ScreenCapture.CaptureScreenshot($"Temp/RoadShots/{shot:00}_{t.name}_lado.png"); shot++;
                    yield return new WaitForSeconds(0.4f);
                    // de cima e de trás: há parede atrás?
                    eye = target + front * 3.5f + Vector3.up * 3.0f;
                    pc.transform.position = new Vector3(eye.x, eye.y - pc.EyeHeight, eye.z);
                    pc.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(target - eye, Vector3.up));
                    pc.SyncCameraState(Mathf.Atan2(eye.y - target.y, 3.5f) * Mathf.Rad2Deg, pc.EyeHeight);
                    yield return new WaitForSeconds(0.6f);
                    ScreenCapture.CaptureScreenshot($"Temp/RoadShots/{shot:00}_{t.name}_cima.png"); shot++;
                    yield return new WaitForSeconds(0.4f);
                }
            }
            File.WriteAllText("Temp/RoadShots/info.txt", info.ToString());
            File.WriteAllText("Temp/RoadShots/done.txt", "ok");
            EditorApplication.isPlaying = false;
        }
    }
}
