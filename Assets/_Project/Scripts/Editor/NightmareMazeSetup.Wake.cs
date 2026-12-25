using System.Collections.Generic; using System.Linq;
using TheDelivery.FX;
using UnityEditor; using UnityEngine; using UnityEngine.Rendering;
namespace TheDelivery.EditorTools
{
    /// <summary>
    /// O final do pesadelo, a obra (2026-12-24): o corredor largo das que choram (Fim → Sala), a sala do pentagrama (Sala →
    /// SalaFim) e os 4 m até a beira. Piso, paredes e enfeites saem da mesma planta do labirinto; aqui entra só o que é próprio:
    /// testeiras, vigas largas, colunas e calhas. Quem vive ali dentro é o NightmareWakeSetup (o último instalador).
    /// </summary>
    public static partial class NightmareMazeSetup
    {
        static bool Tall(Wall w) { float a = ZE - w.At(0f, 0f).z, b = ZE - w.At(w.len, 0f).z; return Mathf.Min(a, b) > Sala - 0.02f && Mathf.Max(a, b) < SalaFim + 0.02f; }

        static void Wake(Dictionary<string, Material> mats, Transform decor, Transform fixture, List<(float u0, float u1, float d0, float d1)> rects)
        {
            var g = G("Wake"); var band = new MB();
            band.Grid(P(-CryW, Sala, H), Vector3.right, 0, CryW * 2, Vector3.up, 0, SalaH - H, Vector3.back, (x, y) => new Vector2(x, y) / 2f, false, false, false, false);
            band.Grid(P(-HW, SalaFim, H), Vector3.right, 0, HW * 2, Vector3.up, 0, SalaH - H, Vector3.forward, (x, y) => new Vector2(x, y) / 2f, false, false, false, false);
            Place("WakeTesteiras", band, mats["NmPlasterPeel"], g);

            // vigas e pilares, na largura do corredor novo; o último par emoldura a boca da sala
            int nb = 0; for (float d = Fim + 6f; d < Sala - 1f; d += 7f) Beam(d); Beam(Sala - 0.35f);
            void Beam(float d) { var b = Take("NmBeamB", P(0, d, H + 0.004f), Quaternion.identity, g); b.transform.localScale = new Vector3(CryW / HW, 1f, 1f); foreach (float s in new[] { -1f, 1f }) Take("NmPilasterB", P(s * CryW, d), Quaternion.LookRotation(Vector3.left * s), g); nb++; }

            // colunas da sala: dão tamanho ao escuro
            var co = new MB(); var cg = G("Colunas", g); foreach (float s in new[] { -1f, 1f }) foreach (float d in new[] { 4.2f, 11.5f, 19.5f }) { var c = P(s * 7.4f, Sala + d, SalaH / 2f); co.Box(c, new Vector3(0.7f, SalaH, 0.7f)); var bc = cg.gameObject.AddComponent<BoxCollider>(); bc.center = cg.InverseTransformPoint(c); bc.size = new Vector3(0.7f, SalaH, 0.7f); }
            Place("WakeColunas", co, mats["NmConcrete"], g);

            // calhas: quatro no corredor (a última parte fica no escuro, contra a luz da sala) e a que ilumina o pentagrama
            var lr = G("Calhas", g); int i = 0; foreach (float d in new[] { 5.5f, 15.5f, 26f, 36.5f }) Lamp($"Calha{i++}", P(0, Fim + d, H - 0.001f)); Lamp("CalhaSala", P(0, Sala + 11.5f, SalaH - 0.001f));
            void Lamp(string n, Vector3 at) { var t = Object.Instantiate(fixture.gameObject, lr).transform; t.name = n; t.gameObject.SetActive(true); t.SetPositionAndRotation(at, Quaternion.Euler(0, 90, 0)); foreach (var f in t.GetComponentsInChildren<FlickeringLight>(true)) Object.DestroyImmediate(f); var l = t.GetComponentsInChildren<Light>(true).First(k => !k.name.StartsWith("Fill_")); l.enabled = true; foreach (var fg in t.GetComponentsInChildren<FixtureGlow>(true)) { fg.Configure(l, false); EditorUtility.SetDirty(fg); } }
            log.AppendLine($"final: corredor {Sala - Fim:F0} × {CryW * 2:F1} m, sala {SalaFim - Sala:F0} × {SalaW * 2:F0} × {SalaH:F1} m, {nb} vigas largas");
        }
    }
}
