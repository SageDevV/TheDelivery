using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TheDelivery.UI
{
    /// <summary>
    /// Estúdio 3D isolado que filma UM item girando numa RenderTexture (2026-12-17). Usado pela vitrine de item
    /// novo (<see cref="ItemShowcase"/>) e pela tela de inventário (<see cref="InventoryMenu"/>).
    ///
    /// Fica longe do mapa (cada estúdio na sua origem), na layer 31, com 3 luzes pontuais próprias que
    /// acompanham o tamanho do item e sem névoa — o breu do navio e a noite do Ato 7 não apagam o item.
    /// Itens compridos e finos (barra, gancho, pé-de-cabra) giram inclinados na diagonal, para não virarem
    /// um risco quando ficam de ponta para a câmera.
    /// </summary>
    public sealed class ItemStudio
    {
        public const int Layer = 31;
        private const float NormalRadius = 0.25f;
        public RenderTexture Texture { get; }
        public bool HasModel => model != null;

        private readonly Camera cam;
        private readonly Transform root, pivot;
        private readonly List<Light> lights = new List<Light>();
        private readonly List<Vector3> lightDirs = new List<Vector3>();
        private readonly List<float> lightBase = new List<float>();
        private GameObject model;
        private float radius = 0.1f;

        private static readonly HashSet<Camera> studioCams = new HashSet<Camera>();
        private static bool hooked;
        private static bool fogWas;

        public ItemStudio(Transform parent, Vector3 origin, int size, string name)
        {
            root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = origin;
            pivot = new GameObject("Pivot").transform;
            pivot.SetParent(root, false);
            AddLight("Key", new Vector3(-0.9f, 0.9f, -1.1f), new Color(1f, 0.93f, 0.82f), 2.6f);
            AddLight("Fill", new Vector3(1.1f, 0.2f, -0.8f), new Color(0.75f, 0.82f, 1f), 1.1f);
            AddLight("Rim", new Vector3(0.2f, 0.8f, 1.2f), new Color(1f, 0.85f, 0.7f), 2.0f);

            Texture = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = name + "_RT" };
            var camGo = new GameObject("StudioCamera");
            camGo.transform.SetParent(root, false);
            cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.cullingMask = 1 << Layer;
            cam.fieldOfView = 24f;
            cam.targetTexture = Texture;
            cam.enabled = false;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.None;
            studioCams.Add(cam);
            if (!hooked)
            {
                hooked = true;
                RenderPipelineManager.beginCameraRendering += (ctx, c) => { if (studioCams.Contains(c)) { fogWas = RenderSettings.fog; RenderSettings.fog = false; } };
                RenderPipelineManager.endCameraRendering += (ctx, c) => { if (studioCams.Contains(c)) RenderSettings.fog = fogWas; };
            }
        }

        /// <summary>Liga/desliga a câmera do estúdio (desligada não custa nada).</summary>
        public bool Rendering { get => cam != null && cam.enabled; set { if (cam != null) cam.enabled = value; } }

        private void AddLight(string n, Vector3 local, Color c, float intensity)
        {
            var go = new GameObject("Light_" + n);
            go.transform.SetParent(root, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << Layer;
            lights.Add(l); lightDirs.Add(local.normalized); lightBase.Add(intensity);
        }

        /// <summary>
        /// Copia só a APARÊNCIA (MeshRenderer/SkinnedMeshRenderer → malha + materiais) de <paramref name="source"/>,
        /// sem nenhum script. Serve para objeto de cena ou prefab. A cópia nasce desativada, na layer do estúdio.
        /// </summary>
        public static GameObject CopyVisual(GameObject source, Transform parent)
        {
            var copy = new GameObject("StudioModel");
            copy.transform.SetParent(parent, false);
            copy.SetActive(false);
            if (source == null) return copy;
            Matrix4x4 toLocal = source.transform.worldToLocalMatrix;
            foreach (var r in source.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || HiddenBelow(r.transform, source.transform)) continue;   // desligado/escondido de propósito (ex.: etapas da mordida)
                Mesh mesh; Matrix4x4 m;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    mesh = new Mesh { name = smr.sharedMesh.name + "_baked" };
                    smr.BakeMesh(mesh, true);
                    m = toLocal * Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                }
                else if (r is MeshRenderer)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    mesh = mf.sharedMesh;
                    m = toLocal * r.transform.localToWorldMatrix;
                }
                else continue;
                var part = new GameObject(r.name);
                part.layer = Layer;
                part.transform.SetParent(copy.transform, false);
                part.transform.localPosition = m.GetColumn(3);
                part.transform.localRotation = m.rotation;
                part.transform.localScale = m.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = part.AddComponent<MeshRenderer>();
                mr.sharedMaterials = r.sharedMaterials;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            return copy;
        }

        /// <summary>True se algum objeto entre o renderer e a raiz copiada (a raiz não conta) está desativado.</summary>
        private static bool HiddenBelow(Transform t, Transform root)
        {
            for (; t != null && t != root; t = t.parent)
                if (!t.gameObject.activeSelf) return true;
            return false;
        }

        /// <summary>Copia a aparência de <paramref name="source"/> e já põe no estúdio.</summary>
        public void Show(GameObject source, float startYaw = 25f) => SetModel(CopyVisual(source, root), startYaw);

        /// <summary>Põe a cópia (de <see cref="CopyVisual"/>) no estúdio, centraliza e enquadra. O estúdio passa a ser dono dela.</summary>
        public void SetModel(GameObject copy, float startYaw = 25f)
        {
            Clear();
            if (copy == null) return;
            model = copy;
            model.transform.SetParent(pivot, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.SetActive(true);
            pivot.localRotation = Quaternion.identity;
            pivot.localPosition = Vector3.zero;

            // compridos e finos: o eixo maior inclinado 32° na diagonal (gira em cone, sempre legível)
            Bounds local = LocalBounds(model.transform);
            Vector3 s = local.size;
            int longest = s.x >= s.y && s.x >= s.z ? 0 : s.y >= s.z ? 1 : 2;
            float l0 = s[longest], mid = Mathf.Max(1e-4f, Mathf.Max(longest == 0 ? s.y : s.x, longest == 2 ? s.y : s.z));
            if (l0 / mid > 2.4f)
            {
                Vector3 axis = Vector3.zero; axis[longest] = 1f;
                Vector3 world = model.transform.TransformDirection(axis);
                float a = 32f * Mathf.Deg2Rad;
                model.transform.rotation = Quaternion.FromToRotation(world, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f)) * model.transform.rotation;
            }

            // tamanho normalizado: FBX em centímetro (sacola, celular) e um galão de 50 cm saem do mesmo tamanho
            Bounds b = WorldBounds(model);
            float r0 = b.extents.magnitude;
            if (r0 > 1e-6f) model.transform.localScale *= NormalRadius / r0;
            b = WorldBounds(model);
            model.transform.position -= b.center - pivot.position;
            radius = Mathf.Max(0.02f, b.extents.magnitude);
            float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.08f;
            const float tilt = 14f;
            cam.transform.position = pivot.position + Quaternion.Euler(tilt, 0f, 0f) * new Vector3(0f, 0f, -dist);
            cam.transform.LookAt(pivot.position);
            cam.nearClipPlane = Mathf.Max(0.005f, dist - radius * 1.5f);
            cam.farClipPlane = dist + radius * 1.5f;
            // as luzes acompanham a escala do item: ~1,1× a distância da câmera, intensidade compensando a queda
            // com o quadrado da distância (um isqueiro de 6 cm e um galão de 40 cm saem igualmente iluminados)
            float ld = dist * 1.1f;
            for (int i = 0; i < lights.Count; i++)
            {
                lights[i].transform.position = pivot.position + lightDirs[i] * ld;
                lights[i].range = ld * 3f;
                lights[i].intensity = lightBase[i] * ld * ld * 1.6f;
            }
            pivot.localRotation = Quaternion.Euler(0f, startYaw, 0f);
        }

        /// <summary>Gira e balança levemente (chamar a cada quadro com tempo NÃO escalado).</summary>
        public void Tick(float dt, float time, float degreesPerSecond = 70f)
        {
            if (model == null) return;
            pivot.Rotate(0f, degreesPerSecond * dt, 0f, Space.World);
            pivot.localPosition = new Vector3(0f, Mathf.Sin(time * 1.6f) * 0.03f * radius, 0f);
        }

        public void Clear()
        {
            if (model != null) Object.Destroy(model);
            model = null;
        }

        public void Dispose()
        {
            Clear();
            if (cam != null) studioCams.Remove(cam);
            if (Texture != null) { Texture.Release(); Object.Destroy(Texture); }
            if (root != null) Object.Destroy(root.gameObject);
        }

        private static Bounds WorldBounds(GameObject go)
        {
            Bounds b = new Bounds(go.transform.position, Vector3.zero); bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            return b;
        }

        private static Bounds LocalBounds(Transform t)
        {
            Bounds b = new Bounds(Vector3.zero, Vector3.zero); bool any = false;
            foreach (var mf in t.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                Matrix4x4 m = t.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = m.MultiplyPoint3x4(c);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }
    }
}
