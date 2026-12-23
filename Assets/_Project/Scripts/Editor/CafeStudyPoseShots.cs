using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TheDelivery.Characters;
using TheDelivery.Core;
using TheDelivery.Interaction;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// "cafestudypose" (2026-12-22): fotos da POSE do estudo do Ato 1, sem o fluxo inteiro — a Clear sentada com o
    /// caderno aberto (as mãos dela por IK), a Marina escrevendo; fotos de vários ângulos em Temp/CafeStudyPose/ e
    /// medidas (ponta da caneta × alvo, mãos × apoios) em Temp/CafeStudyPose/pose.txt. Termina saindo do Play.
    /// Marcador "60 Assets/Scenes/Boot.unity cafestudypose".
    /// </summary>
    [InitializeOnLoad]
    public static class CafeStudyPoseShots
    {
        private const string Dir = "Temp/CafeStudyPose";

        static CafeStudyPoseShots() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "cafestudypose") return;
            var host = new GameObject("CafeStudyPoseShots").AddComponent<Host>();
            Object.DontDestroyOnLoad(host.gameObject);
            host.StartCoroutine(Run());
        };

        private sealed class Host : MonoBehaviour { }

        private static IEnumerator Run()
        {
            const BindingFlags I = BindingFlags.NonPublic | BindingFlags.Instance;
            var log = new StringBuilder();
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.Act1, GameScene.Cafeteria);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Cafeteria" && Object.FindAnyObjectByType<Act1Director>() != null);
            yield return new WaitForSeconds(1.0f);
            var d = Object.FindAnyObjectByType<Act1Director>();
            T F<T>(object o, string n) => (T)o.GetType().GetField(n, I).GetValue(o);
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var pi = pc.GetComponentInChildren<PlayerInteraction>();
            var chair = F<SittableChair>(d, "clearChair");
            var marina = F<Marina>(d, "marina");
            var sit = F<Transform>(d, "marinaSitPoint");
            var session = F<CafeStudySession>(d, "studySession");
            var reader = F<CafeSeatedReaderIK>(session, "clearReader");
            var writing = F<CafeWritingIK>(session, "marinaWriting");
            var focus = F<Transform>(session, "readFocus");
            d.StopAllCoroutines(); d.enabled = false;
            ThoughtSystem.Instance?.Interrupt();

            marina.transform.SetPositionAndRotation(sit.position, sit.rotation);
            marina.gameObject.SetActive(true);
            marina.Sit(sit);
            if (!chair.IsSeated) chair.Interact(pi);
            yield return new WaitUntil(() => chair.IsSeated);
            yield return new WaitForSeconds(0.5f);
            pi.InteractionEnabled = false;
            typeof(CafeStudySession).GetMethod("SetOut", I).Invoke(session, null);
            Transform cam = pc.CameraHolder;
            // como no jogo: a leitura começa com o olhar ainda no caderno de cima do livro (à direita dela)
            cam.rotation = Quaternion.LookRotation(focus.position + new Vector3(0f, 0f, 0.45f) - cam.position, Vector3.up);
            reader.Begin(cam);
            yield return new WaitUntil(() => reader.Ready);
            yield return null; yield return null;
            var penT = F<Transform>(writing, "pen");
            log.AppendLine($"caneta antes de escrever: ativa {penT.gameObject.activeInHierarchy}, na mesa {F<bool>(writing, "penOnTable")}, pai {penT.parent.name}, ponta {penT.position:F3}");
            writing.SeatPen(); writing.Weight = 1f;
            cam.rotation = Quaternion.LookRotation(focus.position - cam.position, Vector3.up);
            yield return new WaitForSeconds(0.45f);
            log.AppendLine($"pegando a caneta (0,45 s): na mesa {F<bool>(writing, "penOnTable")}, pai {penT.parent.name}");
            yield return new WaitForSeconds(1.55f);
            log.AppendLine($"escrevendo (2 s): na mesa {F<bool>(writing, "penOnTable")}, pai {penT.parent.name}, elevação da caneta {90f - Vector3.Angle(penT.up, Vector3.up):0}°, comprimento {penT.GetComponent<MeshFilter>().sharedMesh.bounds.size.y * penT.lossyScale.y * 100f:0.0} cm");

            var shots = new (string name, Vector3 pos, Vector3 look, float fov)[]
            {
                ("1_clear_side", new Vector3(214.55f, 1.22f, 94.35f), new Vector3(214.62f, 0.93f, 93.62f), 50f),
                ("2_clear_body", new Vector3(215.05f, 1.05f, 95.05f), new Vector3(215.0f, 0.85f, 93.62f), 55f),
                ("3_marina_hand", new Vector3(214.05f, 1.12f, 93.18f), new Vector3(213.90f, 0.93f, 93.58f), 45f),
                ("4_marina_front", new Vector3(214.55f, 1.25f, 93.62f), new Vector3(213.6f, 1.0f, 93.62f), 50f),
                ("5_marina_side", new Vector3(213.70f, 1.10f, 92.75f), new Vector3(213.75f, 0.98f, 93.62f), 50f),
            };
            cam.rotation = Quaternion.LookRotation(focus.position - cam.position, Vector3.up);   // os olhos já andaram (ela chega o corpo para a frente)
            yield return null;
            yield return new WaitForEndOfFrame();
            var main = cam.GetComponentInChildren<Camera>();
            Save(main, Dir + "/0_pov.png");
            foreach (var s in shots)
            {
                var go = new GameObject("PoseShotCam"); var c = go.AddComponent<Camera>();
                if (main != null) c.CopyFrom(main);
                c.transform.SetPositionAndRotation(s.pos, Quaternion.LookRotation(s.look - s.pos, Vector3.up));
                c.fieldOfView = s.fov; c.nearClipPlane = 0.02f;
                Save(c, $"{Dir}/{s.name}.png");
                Object.Destroy(go);
            }

            // a câmera dentro do braço? (corte 0,02 na leitura + pescoço recuado)
            log.AppendLine($"câmera: plano de corte {main.nearClipPlane:0.###} m, FOV {main.fieldOfView:0.#}°");
            // lendo: as mãos no colo, os braços nem desenhados (e, mesmo que fossem, fora do quadro)
            bool armsOn = reader.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r => r.enabled);
            log.AppendLine($"   lendo (mãos no colo): braços desenhados {armsOn} | " + ArmDepth(reader, main, "colo", includeHidden: true));
            var table = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                .FirstOrDefault(r => Mathf.Abs(r.bounds.max.y - 0.9015f) < 0.03f && r.bounds.size.x > 0.4f && r.bounds.size.z > 0.4f
                                     && r.bounds.min.x < focus.position.x && r.bounds.max.x > focus.position.x && r.bounds.min.z < focus.position.z && r.bounds.max.z > focus.position.z);
            Save(main, $"{Dir}/0_pov_colo.png");
            // a virada: a mão sai do colo, passa por cima da borda e vai ao canto da folha
            var corners = F<Transform[]>(session, "flipCorners");
            reader.RightHandFollow = corners != null && corners.Length > 0 ? corners[0] : null; reader.RightFollowWeight = 1f;
            foreach (float s in new[] { 0.15f, 0.3f, 0.45f, 0.6f, 0.75f, 0.9f, 1f })
            {
                reader.RightReach = s;
                yield return null; yield return new WaitForEndOfFrame();
                var rh = reader.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.RightHand);
                bool on = reader.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r => r.enabled);
                log.AppendLine($"   caminho {s:0.00}: mão {rh.position:F3} ({(table != null ? (rh.position.x - table.bounds.max.x) * 100f : 0f):+0.0;-0.0} cm da borda, {(rh.position.y - 0.9015f) * 100f:+0.0;-0.0} cm do tampo) | desenhados {on} | " + ArmDepth(reader, main, "", includeHidden: true) + " || " + ArmShape(reader, table, cam, includeHidden: true));
                if (s == 0.3f || s == 0.45f || s == 0.6f || s == 1f) Save(main, $"{Dir}/0_pov_reach{s * 100f:0}.png");
                if (s == 0.45f || s == 1f)
                {
                    var go = new GameObject("PoseShotCam"); var c = go.AddComponent<Camera>(); c.CopyFrom(main);
                    Vector3 pos = focus.position + new Vector3(0.10f, 0.20f, -0.75f), look = focus.position + new Vector3(0.22f, 0.05f, 0f);
                    c.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));
                    c.fieldOfView = 50f; c.nearClipPlane = 0.02f;
                    Save(c, $"{Dir}/0_arms_side_reach{s * 100f:0}.png");
                    Object.Destroy(go);
                }
            }
            reader.RightReach = 0f; reader.RightFollowWeight = 0f; reader.RightHandFollow = null;
            yield return null; yield return null;
            // olhando a Marina (o tronco endireita)
            reader.Upright = 1f; yield return new WaitForSeconds(1.5f);
            cam.rotation = Quaternion.LookRotation(writing.HeadPosition - Vector3.up * 0.1f - cam.position, Vector3.up);
            yield return null; yield return new WaitForEndOfFrame();
            Save(main, $"{Dir}/0_pov_upright.png");
            log.AppendLine("   endireitada: " + ArmShape(reader, table, cam));
            reader.Upright = 0f; yield return new WaitForSeconds(1.5f);
            cam.rotation = Quaternion.LookRotation(focus.position - cam.position, Vector3.up);
            yield return null; yield return new WaitForEndOfFrame();
            // de lado e de cima, para ver o desenho dos braços
            foreach (var (n, pos, look) in new[] {
                ("0_arms_side", focus.position + new Vector3(0.10f, 0.20f, -0.75f), focus.position + new Vector3(0.22f, 0.05f, 0f)),
                ("0_arms_top", cam.position + new Vector3(0.25f, 0.45f, 0f), focus.position + new Vector3(0.12f, 0f, 0f)) })
            {
                var go = new GameObject("PoseShotCam"); var c = go.AddComponent<Camera>(); c.CopyFrom(main);
                c.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));
                c.fieldOfView = 50f; c.nearClipPlane = 0.02f;
                Save(c, $"{Dir}/{n}.png");
                Object.Destroy(go);
            }

            // as pausas da Marina, congeladas no meio
            var cupBody = F<Transform>(writing, "cupBody");
            var head = writing.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
            var mhand = writing.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.RightHand);
            log.AppendLine($"xícara: {(cupBody != null ? cupBody.position.ToString("F3") : "SEM")} | boca (offset) {F<Vector3>(writing, "mouthOffset"):F3}");
            var poses = new (string name, bool sip, float t)[] { ("5_sip_lay", true, 0.45f), ("6_sip_grab", true, 1.55f), ("7_sip_lift", true, 2.3f), ("8_sip_drink", true, 3.6f), ("6b_sip_regrab", true, 6.44f), ("9_stretch", false, 2.2f), ("9b_stretch_regrab", false, 4.34f) };
            foreach (var p in poses)
            {
                writing.DebugFreeze(p.sip, p.t);
                yield return new WaitForSeconds(0.9f);
                yield return new WaitForEndOfFrame();
                string extra = "";
                if (p.sip && cupBody != null)
                {
                    Vector3 rimC = cupBody.TransformPoint(F<Vector3>(writing, "cupRimCenterLocal"));
                    Vector3 handle = cupBody.TransformPoint(F<Vector3>(writing, "cupHandleLocal"));
                    Vector3 mouth = head.position + head.rotation * F<Vector3>(writing, "mouthOffset");
                    extra = $" | mão→alça {Vector3.Distance(mhand.position, handle):0.000} | boca da xícara→boca {Vector3.Distance(rimC, mouth):0.000} | xícara presa {F<bool>(writing, "cupInHand")} | inclinação da xícara {Vector3.Angle(cupBody.TransformDirection(Vector3.up), Vector3.up):0}°";
                    if (p.t > 3f)
                    {
                        Vector3 rimInHand = F<Vector3>(writing, "rimInHand");
                        extra += $" | borda→lábio {Vector3.Distance(mhand.position + mhand.rotation * rimInHand, mouth) * 1000f:0} mm";
                    }
                }
                {
                    // a caneta: onde está x onde a mão a seguraria; o ponto mais baixo da mão sobre o papel
                    Vector3 tih = F<Vector3>(writing, "tipInHand"); Quaternion pih = F<Quaternion>(writing, "penRotInHand");
                    Vector3 lt = F<Vector3>(writing, "layTip");
                    float low = mhand.position.y;
                    foreach (var ch in F<Transform[][]>(writing, "rFingers")) foreach (var b in ch) if (b != null) low = Mathf.Min(low, b.position.y);
                    extra += $" | caneta na mesa {F<bool>(writing, "penOnTable")}: ponta→ponta na mão {Vector3.Distance(penT.position, mhand.position + mhand.rotation * tih) * 100f:0.0} cm, giro {Quaternion.Angle(penT.rotation, mhand.rotation * pih):0}° | caneta→ponto de deitar {Vector3.Distance(penT.position, lt) * 100f:0.0} cm | osso mais baixo da mão {(low - lt.y) * 100f:0.0} cm sobre o papel";
                }
                log.AppendLine($"{p.name} t={p.t}: mão dir {mhand.position:F3} cabeça {head.position:F3}{extra}");
                cam.rotation = Quaternion.LookRotation(head.position - Vector3.up * 0.12f - cam.position, Vector3.up);
                yield return null; yield return new WaitForEndOfFrame();
                Save(main, $"{Dir}/{p.name}_pov.png");
                foreach (var s in new[] { shots[3], shots[4], ("x_marina_close", new Vector3(214.25f, 1.12f, 93.10f), new Vector3(213.68f, 1.05f, 93.50f), 42f) })
                {
                    var go = new GameObject("PoseShotCam"); var c = go.AddComponent<Camera>();
                    if (main != null) c.CopyFrom(main);
                    c.transform.SetPositionAndRotation(s.Item2, Quaternion.LookRotation(s.Item3 - s.Item2, Vector3.up));
                    c.fieldOfView = s.Item4; c.nearClipPlane = 0.02f;
                    Save(c, $"{Dir}/{p.name}_{s.Item1}.png");
                    Object.Destroy(go);
                }
            }
            // o ângulo de deitar a caneta: a folga dos dedos x a mão no papel (no instante de pegar de volta)
            foreach (float el in new[] { 0f })
            {
                writing.DebugFreeze(true, 6.44f);
                yield return new WaitForSeconds(0.6f);
                yield return new WaitForEndOfFrame();
                Vector3 tih = F<Vector3>(writing, "tipInHand"); Quaternion pih = F<Quaternion>(writing, "penRotInHand");
                Vector3 lt = F<Vector3>(writing, "layTip");
                Vector3 hTip = mhand.position + mhand.rotation * tih, hUp = mhand.rotation * pih * Vector3.up;
                Vector3 gH = hTip + hUp * 0.03f, gR = penT.position + penT.up * 0.03f;
                float low = mhand.position.y;
                foreach (var ch in F<Transform[][]>(writing, "rFingers")) foreach (var b in ch) if (b != null) low = Mathf.Min(low, b.position.y);
                log.AppendLine($"pegar de volta: ponta {Vector3.Distance(penT.position, hTip) * 100f:0.0} cm | pegada (3 cm da ponta) {Vector3.Distance(gH, gR) * 100f:0.0} cm | osso mais baixo da mão {(low - lt.y) * 100f:0.0} cm sobre o papel");
                foreach (var (n, pos, look, fov) in new[] {
                    ("close", new Vector3(214.20f, 1.10f, 93.15f), new Vector3(213.92f, 0.93f, 93.47f), 28f),
                    ("side", new Vector3(213.93f, 0.955f, 93.12f), new Vector3(213.92f, 0.93f, 93.47f), 34f) })
                {
                    var go = new GameObject("PoseShotCam"); var c = go.AddComponent<Camera>();
                    if (main != null) c.CopyFrom(main);
                    c.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));
                    c.fieldOfView = fov; c.nearClipPlane = 0.02f;
                    Save(c, $"{Dir}/lay{el:0}_{n}.png");
                    Object.Destroy(go);
                }
            }
            writing.DebugRelease();
            yield return new WaitForSeconds(0.8f);
            log.AppendLine($"depois das pausas: xícara {(cupBody != null ? cupBody.position.ToString("F3") : "-")} presa {F<bool>(writing, "cupInHand")}, caneta na mesa {F<bool>(writing, "penOnTable")}");

            // as folhas: a meio caminho (a 2ª) e todas viradas (a página da prova)
            var sheetAt = typeof(CafeStudySession).GetMethod("SheetAt", I);
            var sheets = F<Transform[]>(session, "flipSheets");
            log.AppendLine($"folhas: {sheets.Length}");
            cam.rotation = Quaternion.LookRotation(focus.position - cam.position, Vector3.up);
            sheetAt.Invoke(session, new object[] { 0, 1f });
            yield return null; yield return new WaitForEndOfFrame();
            Save(main, $"{Dir}/a_spread_B.png");
            sheetAt.Invoke(session, new object[] { 1, 0.5f });
            yield return null; yield return new WaitForEndOfFrame();
            Save(main, $"{Dir}/b_flip2_half.png");
            sheetAt.Invoke(session, new object[] { 1, 1f });
            yield return null; yield return new WaitForEndOfFrame();
            Save(main, $"{Dir}/c_spread_C.png");
            sheetAt.Invoke(session, new object[] { 2, 1f });
            yield return null; yield return new WaitForEndOfFrame();
            Save(main, $"{Dir}/d_spread_D.png");
            {
                var go = new GameObject("PoseShotCam"); var c = go.AddComponent<Camera>(); c.CopyFrom(main);
                c.transform.SetPositionAndRotation(focus.position + Vector3.up * 0.45f + Vector3.right * 0.05f, Quaternion.LookRotation(Vector3.down + Vector3.left * 0.15f, Vector3.left));
                c.fieldOfView = 40f; c.nearClipPlane = 0.02f;
                Save(c, $"{Dir}/e_sheets_top.png");
                c.transform.SetPositionAndRotation(focus.position + new Vector3(0.05f, 0.06f, 0.42f), Quaternion.LookRotation(new Vector3(-0.05f, -0.06f, -0.42f), Vector3.up));
                Save(c, $"{Dir}/f_sheets_edge.png");
                Object.Destroy(go);
            }
            // a rua pela janela
            var wf = F<Transform>(session, "windowFocus");
            if (wf != null)
            {
                cam.rotation = Quaternion.LookRotation(wf.position - cam.position, Vector3.up);
                yield return null; yield return new WaitForEndOfFrame();
                Save(main, $"{Dir}/g_window.png");
            }
            for (int i = 0; i < sheets.Length; i++) sheetAt.Invoke(session, new object[] { i, 0f });
            cam.rotation = Quaternion.LookRotation(focus.position - cam.position, Vector3.up);
            yield return new WaitForSeconds(0.5f);

            // medidas
            var ra = reader.GetComponent<Animator>();
            foreach (var (side, bone, palmName) in new[] { ("esq", HumanBodyBones.LeftHand, "leftPalm"), ("dir", HumanBodyBones.RightHand, "rightPalm") })
            {
                var h = ra.GetBoneTransform(bone); var palm = F<Transform>(reader, palmName);
                log.AppendLine($"Clear mão {side}: pulso {h.position:F3} | apoio {palm.position:F3} | dist {Vector3.Distance(h.position, palm.position):0.000} | eixos mão: right {h.right:F2} up {h.up:F2} fwd {h.forward:F2}");
            }
            log.AppendLine($"Clear torção pedida ao antebraço: esq {reader.LastTwist.x:0}°, dir {reader.LastTwist.y:0}°");
            var neck = ra.GetBoneTransform(HumanBodyBones.Neck);
            log.AppendLine($"Clear pescoço {neck.position:F3} | câmera {cam.position:F3} | raiz {reader.transform.position:F3}");
            var ua = ra.GetBoneTransform(HumanBodyBones.LeftUpperArm); var la = ra.GetBoneTransform(HumanBodyBones.LeftLowerArm); var lh = ra.GetBoneTransform(HumanBodyBones.LeftHand);
            log.AppendLine($"Clear braço esq: ombro {ua.position:F3} braço {Vector3.Distance(ua.position, la.position):0.000} antebraço {Vector3.Distance(la.position, lh.position):0.000} ombro→pulso {Vector3.Distance(ua.position, lh.position):0.000}");
            var pen = F<Transform>(writing, "pen");
            log.AppendLine($"Marina: ponta da caneta {pen.position:F3} | alvo {writing.PenTip:F3} | erro {Vector3.Distance(pen.position, writing.PenTip) * 1000f:0.0} mm | caneta ativa {pen.gameObject.activeInHierarchy}");
            var ma = writing.GetComponent<Animator>();
            var mh = ma.GetBoneTransform(HumanBodyBones.RightHand); var mu = ma.GetBoneTransform(HumanBodyBones.RightUpperArm);
            log.AppendLine($"Marina mão dir {mh.position:F3} | ombro {mu.position:F3} | ombro→pulso {Vector3.Distance(mu.position, mh.position):0.000}");
            // a coluna da Marina responde à inclinação?
            log.AppendLine($"Marina coluna: spine {ma.GetBoneTransform(HumanBodyBones.Spine)?.name} chest {ma.GetBoneTransform(HumanBodyBones.Chest)?.name} upper {ma.GetBoneTransform(HumanBodyBones.UpperChest)?.name} hips {ma.GetBoneTransform(HumanBodyBones.Hips)?.name}");
            var leanF = typeof(CafeWritingIK).GetField("leanDeg", I);
            float leanWas = (float)leanF.GetValue(writing);
            foreach (float lv in new[] { 0f, 40f })
            {
                leanF.SetValue(writing, lv);
                yield return null; yield return new WaitForEndOfFrame();
                log.AppendLine($"   inclinação {lv:0}°: ombro {mu.position:F3} pescoço {ma.GetBoneTransform(HumanBodyBones.Neck).position:F3}");
            }
            leanF.SetValue(writing, leanWas);
            File.WriteAllText(Dir + "/pose.txt", log.ToString());
            Debug.Log("[CafeStudyPose]\n" + log);
            yield return new WaitForSeconds(0.3f);
            EditorApplication.isPlaying = false;
        }

        /// <summary>Quão perto da câmera a manga chega, entre os vértices que caem dentro do quadro.</summary>
        /// <summary>Cotovelo (ângulo), alcance usado, altura do cotovelo e do antebraço sobre o tampo, vértices da manga dentro da mesa.</summary>
        private static string ArmShape(CafeSeatedReaderIK reader, Renderer table, Transform cam, bool includeHidden = false)
        {
            var a = reader.GetComponent<Animator>();
            float top = table != null ? table.bounds.max.y : 0.9015f;
            var sb = new StringBuilder();
            foreach (var (n, u, l, h) in new[] { ("esq", HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand), ("dir", HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand) })
            {
                Vector3 S = a.GetBoneTransform(u).position, E = a.GetBoneTransform(l).position, W = a.GetBoneTransform(h).position;
                float ang = Vector3.Angle(S - E, W - E), reach = Vector3.Distance(S, W) / (Vector3.Distance(S, E) + Vector3.Distance(E, W));
                // o ponto mais baixo do antebraço sobre o tampo
                float minAbove = 9f;
                for (int i = 0; i <= 10; i++)
                {
                    Vector3 p = Vector3.Lerp(E, W, i / 10f);
                    if (table == null || (p.x > table.bounds.min.x && p.x < table.bounds.max.x && p.z > table.bounds.min.z && p.z < table.bounds.max.z)) minAbove = Mathf.Min(minAbove, p.y - top);
                }
                sb.Append($"{n}: cotovelo {ang:0}° | alcance {reach * 100f:0}% | cotovelo {(E.y - top) * 100f:+0.0;-0.0} cm do tampo, {(table != null ? (E.x - table.bounds.max.x) * 100f : 0f):+0.0;-0.0} cm da borda | antebraço sobre o tampo {(minAbove < 8f ? (minAbove * 100f).ToString("0.0") + " cm" : "fora")} || ");
            }
            int inside = 0;
            if (table != null)
            {
                var b = table.bounds;
                foreach (var smr in reader.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (!smr.enabled && !includeHidden) continue;
                    var baked = new Mesh(); smr.BakeMesh(baked, true);
                    var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    foreach (var lv in baked.vertices)
                    {
                        var w = m.MultiplyPoint3x4(lv);
                        if (w.x > b.min.x && w.x < b.max.x && w.z > b.min.z && w.z < b.max.z && w.y < top - 0.003f && w.y > top - 0.045f) inside++;
                    }
                    Object.DestroyImmediate(baked);
                }
            }
            sb.Append($"manga dentro do tampo: {inside} v | câmera {cam.position:F3}");
            return sb.ToString();
        }

        private static string ArmDepth(CafeSeatedReaderIK reader, Camera c, string label, bool includeHidden = false)
        {
            float minZ = 999f; int inView = 0, cut = 0, total = 0, strict = 0;
            foreach (var smr in reader.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!smr.enabled && !includeHidden) continue;
                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                foreach (var lv in baked.vertices)
                {
                    total++;
                    var vp = c.WorldToViewportPoint(m.MultiplyPoint3x4(lv));
                    if (vp.x >= 0f && vp.x <= 1f && vp.y >= 0f && vp.y <= 1f && vp.z > c.nearClipPlane) strict++;
                    if (vp.x < -0.1f || vp.x > 1.1f || vp.y < -0.1f || vp.y > 1.1f || vp.z < -0.3f) continue;
                    inView++;
                    if (vp.z < minZ) minZ = vp.z;
                    if (vp.z < c.nearClipPlane) cut++;
                }
                Object.Destroy(baked);
            }
            var ra = reader.GetComponent<Animator>();
            var cv = c.WorldToViewportPoint(ra.GetBoneTransform(HumanBodyBones.RightLowerArm).position);
            var lv2 = c.WorldToViewportPoint(ra.GetBoneTransform(HumanBodyBones.LeftLowerArm).position);
            return $"{label}: {strict} vértices NA TELA ({inView}/{total} perto do quadro), mais perto {minZ:0.000} m, {cut} atrás do corte | cotovelos na tela esq ({lv2.x:0.00},{lv2.y:0.00}) dir ({cv.x:0.00},{cv.y:0.00}) | câmera {c.transform.position:F3}";
        }

        private static void Save(Camera c, string path)
        {
            if (c == null) return;
            int w = 1280, h = 720;
            var rt = new RenderTexture(w, h, 24);
            var old = c.targetTexture;
            c.targetTexture = rt; c.Render(); c.targetTexture = old;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
        }
    }
}
