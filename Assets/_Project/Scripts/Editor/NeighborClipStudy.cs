using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TheDelivery.Interaction;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Estudo da animação "Closing" do vizinho Rafael (Ato 3, 2026-12-21): toca o clipe INTEIRO com a porta parada
    /// aberta e mede, quadro a quadro, as mãos no referencial da porta FECHADA (origem na dobradiça): ângulo da folha que
    /// passaria pela mão, raio, altura. Grava 3 vezes: de cima (atravessando o teto), na visão da Clear e de lado.
    /// Temp/GameScreenshot.pending: "&lt;s&gt; Assets/Scenes/Apartment.unity neighborclip". Log em Temp/NeighborClipStudy.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class NeighborClipStudy
    {
        static NeighborClipStudy() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "neighborclip") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.StartCoroutine(Run(rec));
        };

        private static readonly StringBuilder log = new StringBuilder();
        private const BindingFlags I = BindingFlags.NonPublic | BindingFlags.Instance;
        private static void L(string s) { log.AppendLine(s); }
        private static string V(Vector3 v) => $"({v.x:0.00}, {v.y:0.00}, {v.z:0.00})";
        private static T Get<T>(object o, string f) => (T)o.GetType().GetField(f, I)?.GetValue(o);

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            log.Clear();
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Apartment" && Object.FindFirstObjectByType<Act3Director>() != null);
            yield return new WaitForSeconds(2f);
            var director = Object.FindFirstObjectByType<Act3Director>();
            var player = Object.FindFirstObjectByType<PlayerController>();
            var cc = player.GetComponent<CharacterController>();
            var door = Get<Door>(director, "neighborDoor");
            var zone = Get<Transform>(director, "neighborDoorZone");
            var neighbor = Get<GameObject>(director, "neighbor");
            var spawn = Get<Transform>(director, "neighborSpawn");
            director.AdvanceToBeat(Act3Beat.EatAndSleep);
            yield return null;
            director.StopAllCoroutines();

            var leaf = door.GetComponentsInChildren<MeshFilter>(true).First(m => m.sharedMesh != null);
            float closedYaw = Get<float>(door, "closedYaw");
            Vector3 le = door.transform.localEulerAngles;
            Quaternion parentRot = door.transform.parent != null ? door.transform.parent.rotation : Quaternion.identity;
            Quaternion closedRot = parentRot * Quaternion.Euler(le.x, closedYaw, le.z);
            Vector3 hinge = door.transform.position;
            // chão: raycast para baixo a partir do vão
            float floorY = hinge.y - 0.93f;
            if (Physics.Raycast(hinge + closedRot * new Vector3(-0.4f, 0f, 0.3f), Vector3.down, out var fh, 3f, ~0, QueryTriggerInteraction.Ignore)) floorY = fh.point.y;
            Vector3 C(Vector3 w) { Vector3 q = Quaternion.Inverse(closedRot) * (w - hinge); q.y = w.y - floorY; return q; }

            // folha no referencial da porta (= referencial fechado quando a porta está fechada)
            var b = leaf.sharedMesh.bounds;
            Vector3[] corners = new Vector3[8];
            for (int i = 0; i < 8; i++)
                corners[i] = door.transform.InverseTransformPoint(leaf.transform.TransformPoint(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z)));
            Vector3 mn = corners.Aggregate(Vector3.Min), mx = corners.Aggregate(Vector3.Max);
            L($"folha (local da porta): min {V(mn)} max {V(mx)} | chão y={floorY:0.00} | dobradiça {V(hinge)} | closedYaw {closedYaw:0.0} | abre {Get<float>(door, "openAngle"):0}°");
            Vector3 wdir = Mathf.Abs(mn.x) + Mathf.Abs(mx.x) > Mathf.Abs(mn.z) + Mathf.Abs(mx.z)
                ? new Vector3(Mathf.Abs(mn.x) > Mathf.Abs(mx.x) ? -1 : 1, 0, 0) : new Vector3(0, 0, Mathf.Abs(mn.z) > Mathf.Abs(mx.z) ? -1 : 1);
            float W = Mathf.Max(Mathf.Abs(Vector3.Dot(mn, wdir)), Mathf.Abs(Vector3.Dot(mx, wdir)));
            L($"direção da folha fechada {V(wdir)} largura {W:0.00} m | frente da porta (normal) = +z local | maçaneta provável: borda livre a {W:0.00} m");
            L($"Clear na zona: {V(C(zone.position))} | ponto de surgir: {V(C(spawn.position))} | transform da porta: pai {door.transform.parent?.name}");

            void Put(Vector3 p, Vector3 look)
            {
                if (UnityEngine.AI.NavMesh.SamplePosition(p, out var h, 2.5f, UnityEngine.AI.NavMesh.AllAreas)) p = h.position;
                cc.enabled = false; player.transform.position = p;
                Vector3 d = look - p; d.y = 0f; player.transform.rotation = Quaternion.LookRotation(d); cc.enabled = true;
                player.SyncCameraState(4f, player.EyeHeight);
            }

            var anim = neighbor.GetComponentInChildren<Animator>(true);
            var go = new GameObject("StudyCam");
            var cam = go.AddComponent<Camera>();
            var main = Camera.main;
            if (main != null) cam.CopyFrom(main);
            cam.targetTexture = null; cam.depth = 100; cam.enabled = false;
            var dst = cam.GetUniversalAdditionalCameraData();
            var srcData = main != null ? main.GetComponent<UniversalAdditionalCameraData>() : null;
            if (srcData != null) { dst.renderPostProcessing = srcData.renderPostProcessing; dst.antialiasing = srcData.antialiasing; dst.volumeLayerMask = srcData.volumeLayerMask; }
            dst.volumeTrigger = go.transform;

            Vector3 W2(Vector3 c) => hinge + closedRot * new Vector3(c.x, 0f, c.z) + Vector3.up * (floorY + c.y - hinge.y);
            rec.Begin(40f, 24, true);
            for (int run = 0; run < 3; run++)
            {
                Put(zone.position, hinge);
                door.SetOpenInstant(true);
                neighbor.SetActive(true);
                neighbor.transform.position = spawn.position;
                Vector3 f = player.transform.position - neighbor.transform.position; f.y = 0f;
                neighbor.transform.rotation = Quaternion.LookRotation(f);
                anim.Rebind(); anim.Update(0f);
                Transform rh = anim.GetBoneTransform(HumanBodyBones.RightHand), lh = anim.GetBoneTransform(HumanBodyBones.LeftHand);
                Transform rf = anim.GetBoneTransform(HumanBodyBones.RightMiddleDistal) ?? rh, lf = anim.GetBoneTransform(HumanBodyBones.LeftMiddleDistal) ?? lh;
                Vector3 nb = C(neighbor.transform.position);
                Vector3 doorOpenDir = Quaternion.Euler(0, Get<float>(door, "openAngle"), 0) * wdir;
                if (run == 0)
                {
                    L($"vizinho (ref. fechado): {V(nb)} olhando {V(Quaternion.Inverse(closedRot) * neighbor.transform.forward)} | folha aberta aponta {V(doorOpenDir)}");
                    // de cima, atravessando o teto: centro entre a dobradiça e o vizinho
                    Vector3 mid = W2(new Vector3((nb.x + 0f) * 0.5f, 0f, (nb.z + 0f) * 0.5f));
                    go.transform.position = mid + Vector3.up * 5.2f;
                    go.transform.rotation = Quaternion.LookRotation(Vector3.down, closedRot * Vector3.forward);
                    cam.nearClipPlane = 2.6f; cam.farClipPlane = 12f; cam.fieldOfView = 34f;
                    cam.enabled = true; rec.RenderCamera = cam;
                }
                else if (run == 1) { cam.enabled = false; rec.RenderCamera = null; }
                else
                {
                    // de lado: no corredor, do lado da borda livre, olhando o vão na diagonal
                    Vector3 eye = W2(new Vector3(wdir.x * (W + 1.3f) + wdir.z * 0f, 1.55f, -1.6f + wdir.z * (W + 1.3f)));
                    go.transform.position = eye;
                    go.transform.rotation = Quaternion.LookRotation(W2(new Vector3(nb.x, 1.15f, nb.z)) - eye);
                    cam.nearClipPlane = 0.05f; cam.farClipPlane = 60f; cam.fieldOfView = 50f;
                    cam.enabled = true; rec.RenderCamera = cam;
                }
                yield return new WaitForSeconds(0.6f);
                anim.SetTrigger("Closing");
                float t0 = Time.time;
                bool entered = false;
                while (Time.time - t0 < 7.5f)
                {
                    var st = anim.GetCurrentAnimatorStateInfo(0);
                    if (st.IsName("Closing")) entered = true;
                    if (run == 0 && entered)
                    {
                        float n = st.IsName("Closing") ? st.normalizedTime : (anim.IsInTransition(0) ? -2f : -1f);
                        string H(string nm, Transform hand, Transform tip)
                        {
                            Vector3 c = C(hand.position), ct = C(tip.position);
                            Vector3 hz = new Vector3(c.x, 0, c.z), tz = new Vector3(ct.x, 0, ct.z);
                            return $"{nm} {V(c)} α {Vector3.SignedAngle(wdir, hz, Vector3.up):0} r {hz.magnitude:0.00} | ponta α {Vector3.SignedAngle(wdir, tz, Vector3.up):0} r {tz.magnitude:0.00}";
                        }
                        L($"{n:0.000} | {H("DIR", rh, rf)} || {H("ESQ", lh, lf)} | corpo {V(C(neighbor.transform.position))} quadril {V(C(anim.GetBoneTransform(HumanBodyBones.Hips).position))}");
                    }
                    yield return null;
                }
                cam.enabled = false; rec.RenderCamera = null;
            }
            neighbor.SetActive(false);
            door.SetOpenInstant(false);
            File.WriteAllText("Temp/NeighborClipStudy.txt", log.ToString());
            rec.FinishEarly();
        }
    }
}
