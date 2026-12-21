using System.Collections;
using TheDelivery.Interaction;
using TheDelivery.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheDelivery.Act7
{
    /// <summary>
    /// ATO 7 — O ISQUEIRO DA CLEAR. O celular quebrou na batida; a única luz que sobra é a chama de um isqueiro
    /// descartável: pequena, quente, trêmula, que só abre um círculo de 3–4 m em volta dela. Mesmo atalho do celular
    /// (Interagir olhando para o nada acende/apaga). Com a chama acesa o Lenin a enxerga melhor (<see cref="AI.PlayerLight"/>).
    /// Mesma superfície pública que o diretor usava no celular: <see cref="On"/>, <see cref="Raise"/>, <see cref="LeftHand"/>, <see cref="Stowed"/>.
    /// </summary>
    public sealed class Act7Lighter : MonoBehaviour
    {
        private static readonly Vector3 HoldRight = new Vector3(0.15f, -0.17f, 0.34f);
        private static readonly Vector3 HoldLeft = new Vector3(-0.16f, -0.17f, 0.34f);
        private static readonly Vector3 Low = new Vector3(0.20f, -0.45f, 0.28f);
        private static readonly Vector3 NozzleLocal = new Vector3(0f, 0.0535f, 0f);   // pavio do modelo v3 (isqueiro metálico de tampa)

        public float Raise { get; set; } = 1f;
        public bool LeftHand { get; set; }
        /// <summary>Guardado por roteiro (cutscenes): some da mão e apaga.</summary>
        public bool Stowed { get => stowed; set { if (value == stowed) return; stowed = value; if (value) { wasOn = On; SetOn(false, quiet: true); } else if (wasOn) SetOn(true, quiet: true); } }
        /// <summary>Acesa? Atribuir acende/apaga com o som (o roteiro acendendo por ela).</summary>
        public bool On { get => lit || ignitePending >= 0f; set => SetOn(value, quiet: false); }
        /// <summary>Compatibilidade com o celular (bateria fraca): o isqueiro não usa.</summary>
        public bool LowBattery { get; set; }
        /// <summary>Acende/apaga (com o som). Use <see cref="SetOn"/> para escolher se toca.</summary>
        public void Toggle() => SetOn(!On, quiet: false);

        private Transform cam, root, flameRoot, outer, inner;
        private Light flameLight, orientation, bodyFill, regionLight;
        private PlayerController player;
        private PlayerInteraction interaction;
        private AudioSource sfx, loop;
        private AudioClip igniteClip, offClip;
        private Camera gameplayCamera;
        private bool lit, stowed, wasOn;
        private float ignitePending = -1f, bob, seed;
        // 2026-12-11: quanto o espaço em volta é fechado (1 = aberto). A luz de região (feita para ler chão molhado a 3–5 m)
        // estourava em espaço apertado (contêiner, banheiro): paredes a 1 m recebiam ~20x mais luz
        private float openness = 1f, openTarget = 1f, openTimer;
        private int interactMask = -1;
        private float nearK = 1f, nearTarget = 1f;   // 2026-12-19: superfície logo à frente (<4 m) — baixa a luz para não estourar o que está perto
        private static readonly Vector3[] OpenDirs = BuildOpenDirs();
        private Material outerMat, innerMat;

        public static Act7Lighter Create(Camera camera, GameObject lighterTemplate, PlayerController pc, AudioClip ignite, AudioClip flameLoop, AudioClip off)
        {
            var go = new GameObject("Isqueiro");
            go.transform.SetParent(camera.transform, false);
            var l = go.AddComponent<Act7Lighter>();
            l.Build(camera, lighterTemplate, pc, ignite, flameLoop, off);
            return l;
        }

        private void Build(Camera camera, GameObject template, PlayerController pc, AudioClip ignite, AudioClip flameLoop, AudioClip off)
        {
            cam = camera.transform; gameplayCamera = camera; player = pc;
            igniteClip = ignite; offClip = off;
            interaction = pc != null ? pc.GetComponentInChildren<PlayerInteraction>(true) : null;
            seed = Random.value * 50f;

            root = new GameObject("NaMao").transform;
            root.SetParent(transform, false);
            root.localPosition = Low;
            Transform anchor = root;
            if (template != null)
            {
                var vis = Instantiate(template, root);
                vis.name = "Isqueiro";
                vis.SetActive(true);
                foreach (var c in vis.GetComponentsInChildren<Collider>(true)) Destroy(c);
                // três quartos: a lateral oval e o capuz aparecem; a roda de pedra vira para o polegar; leve inclinação para a câmera
                vis.transform.localPosition = new Vector3(0f, 0.03f, 0f);
                vis.transform.localRotation = Quaternion.Euler(-12f, 38f, -6f);
                vis.transform.localScale = Vector3.one;
                foreach (var r in vis.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = true; }
                SetLayer(vis.transform, gameObject.layer);
                anchor = vis.transform;
            }

            // a chama: dois volumes aditivos (núcleo azulado e o corpo laranja) que tremem
            flameRoot = new GameObject("Chama").transform;
            flameRoot.SetParent(anchor, false);
            flameRoot.localPosition = anchor == root ? new Vector3(0f, 0.045f, 0f) : NozzleLocal;
            outerMat = FlameMat(new Color(1.6f, 0.75f, 0.22f, 1f), FlameTex(false));
            innerMat = FlameMat(new Color(1.3f, 1.2f, 1.0f, 1f), FlameTex(true));
            outer = FlameBlob("Corpo", outerMat, new Vector3(0.016f, 0.034f, 1f), new Vector3(0f, 0.013f, 0f));
            inner = FlameBlob("Nucleo", innerMat, new Vector3(0.007f, 0.014f, 1f), new Vector3(0f, 0.006f, 0f));

            var lg = new GameObject("LuzChama");
            lg.transform.SetParent(flameRoot, false);
            lg.transform.localPosition = new Vector3(0f, 0.03f, 0.02f);
            flameLight = lg.AddComponent<Light>();
            flameLight.type = LightType.Point; flameLight.color = new Color(1f, 0.60f, 0.28f);
            flameLight.range = 5.0f; flameLight.intensity = 0f;
            flameLight.shadows = LightShadows.Soft; flameLight.shadowStrength = 0.85f; flameLight.shadowNearPlane = 0.12f;
            flameLight.renderMode = LightRenderMode.ForcePixel;

            // 2026-12-10: "o isqueiro deve iluminar mais a região" — luz larga e suave (sem sombra) que abre o entorno:
            // a chama sozinha só lia 1–2 m; esta alcança ~11 m e decai devagar, sem estourar o que está perto
            var rg = new GameObject("LuzRegiao");
            rg.transform.SetParent(flameRoot, false);
            regionLight = rg.AddComponent<Light>();
            regionLight.type = LightType.Point; regionLight.color = new Color(1f, 0.66f, 0.36f);
            regionLight.range = 14f; regionLight.intensity = 0f; regionLight.shadows = LightShadows.None;
            regionLight.renderMode = LightRenderMode.ForcePixel;

            // preenchimento fraquinho só para o corpo: a luz forte da chama fica à frente (não estoura o plástico vermelho)
            var bf = new GameObject("LuzCorpo");
            bf.transform.SetParent(flameRoot, false);
            bodyFill = bf.AddComponent<Light>();
            bodyFill.type = LightType.Point; bodyFill.color = new Color(1f, 0.62f, 0.32f);
            bodyFill.range = 0.45f; bodyFill.intensity = 0f; bodyFill.shadows = LightShadows.None;
            bodyFill.renderMode = LightRenderMode.ForcePixel;

            // no escuro, sem chama, um mínimo de leitura do espaço (os olhos se acostumando)
            orientation = new GameObject("Orientacao").AddComponent<Light>();
            orientation.transform.SetParent(transform, false);
            orientation.type = LightType.Point; orientation.color = new Color(.34f, .48f, .80f);
            orientation.range = 22f; orientation.intensity = .62f; orientation.shadows = LightShadows.None;
            // longe da mão: colada na câmera ela estourava o metal do isqueiro de azul
            orientation.transform.localPosition = new Vector3(0f, 1.0f, -1.4f);

            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false; sfx.spatialBlend = 0f; sfx.volume = 0.85f;
            loop = gameObject.AddComponent<AudioSource>();
            loop.playOnAwake = false; loop.spatialBlend = 0f; loop.loop = true; loop.clip = flameLoop; loop.volume = 0f;
            SetFlameVisible(false);
        }

        private static Material FlameMat(Color c, Texture2D tex)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(sh);
            m.SetColor("_BaseColor", c); m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f);   // aditivo
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_BLENDMODE_ADD");
            m.renderQueue = (int)RenderQueue.Transparent + 5;
            return m;
        }

        private static Texture2D FlameTex(bool core)
        {
            const int W = 64, H = 128;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    // gota: larga e redonda embaixo, afinando numa ponta em cima
                    float v = y / (float)(H - 1), u = (x / (float)(W - 1) - 0.5f) * 2f;
                    float half = v < 0.3f ? Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((0.3f - v) / 0.3f, 2f))) : Mathf.Pow(1f - (v - 0.3f) / 0.7f, 1.3f);
                    float d = half <= 0.001f ? 9f : Mathf.Abs(u) / half;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    float col = core ? 1f : Mathf.Lerp(1f, 0.55f, v);
                    px[y * W + x] = new Color(1f, col, core ? 1f : col * 0.6f, a * (core ? 0.9f : 0.8f));
                }
            t.SetPixels(px); t.Apply();
            return t;
        }

        private Transform FlameBlob(string n, Material m, Vector3 scale, Vector3 pos)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(g.GetComponent<Collider>());
            g.name = n;
            g.transform.SetParent(flameRoot, false);
            g.transform.localPosition = pos; g.transform.localScale = scale;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            g.layer = gameObject.layer;
            return g.transform;
        }

        public void SetOn(bool on, bool quiet)
        {
            if (on == lit && ignitePending < 0f) return;
            if (on)
            {
                if (!quiet && igniteClip != null) sfx.PlayOneShot(igniteClip);
                // a pedra raspa antes de a chama pegar
                ignitePending = quiet ? 0f : 0.32f;
            }
            else
            {
                ignitePending = -1f;
                if (lit && !quiet && offClip != null) sfx.PlayOneShot(offClip, 0.8f);
                lit = false;
                SetFlameVisible(false);
            }
        }

        private void SetFlameVisible(bool v)
        {
            if (outer != null) outer.gameObject.SetActive(v);
            if (inner != null) inner.gameObject.SetActive(v);
            if (flameLight != null) flameLight.enabled = v;
            if (bodyFill != null) bodyFill.enabled = v;
            if (regionLight != null) regionLight.enabled = v;
            if (loop != null)
            {
                if (v && loop.clip != null && !loop.isPlaying) loop.Play();
                if (!v && loop.isPlaying) loop.Stop();
            }
        }

        private static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform c in t) SetLayer(c, layer);
        }

        private void Update()
        {
            if (cam == null) return;
            var hiding = PlayerHiding.Instance;
            bool hidden = stowed || (hiding != null && (hiding.IsHidden || hiding.IsTransitioning || hiding.IsCaptured));
            if (root.gameObject.activeSelf == hidden) root.gameObject.SetActive(!hidden);
            if (hidden && lit) SetOn(false, quiet: true);

            // Interagir olhando para o nada: acende/apaga
            if (!hidden && interaction != null && interaction.PressedOnNothing && (player == null || player.CanMove)) Toggle();

            if (ignitePending >= 0f)
            {
                ignitePending -= Time.deltaTime;
                if (ignitePending < 0f) { lit = true; SetFlameVisible(true); }
            }

            TheDelivery.AI.PlayerLight.On = lit && isActiveAndEnabled;
            orientation.enabled = !lit && gameplayCamera.isActiveAndEnabled;
            orientation.transform.position = cam.position + Vector3.up * 0.6f - cam.forward * 1.4f;   // longe da mão (não estoura o metal)

            // mão: balança ao andar; a chama se inclina para trás quando ela anda
            bool moving = player != null && player.IsMoving;
            bob += Time.deltaTime * (moving ? (player.IsRunning ? 10f : 7.5f) : 1.2f);
            float amp = moving ? 0.009f : 0.002f;
            float r = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Raise));
            Vector3 hold = LeftHand ? HoldLeft : HoldRight;
            Vector3 target = Vector3.Lerp(Low, hold, r) + new Vector3(Mathf.Sin(bob) * amp, Mathf.Abs(Mathf.Cos(bob)) * amp, 0f) * r;
            root.localPosition = Vector3.Lerp(root.localPosition, target, 1f - Mathf.Exp(-12f * Time.deltaTime));
            Quaternion rot = Quaternion.Slerp(Quaternion.Euler(50f, -20f, 25f), Quaternion.Euler(-4f, LeftHand ? 8f : -8f, LeftHand ? -3f : 3f), r);
            root.localRotation = Quaternion.Slerp(root.localRotation, rot, 1f - Mathf.Exp(-12f * Time.deltaTime));

            if (lit)
            {
                float t = Time.time;
                float n = Mathf.PerlinNoise(seed + t * 9f, 0.4f);
                float gust = Mathf.PerlinNoise(0.8f, seed + t * 2.2f);
                float flick = 0.78f + 0.32f * n - (gust > 0.8f ? (gust - 0.8f) * 2.5f : 0f);
                // 2026-12-11: com o Lenin perto, a chama encolhe e engasga (quase apaga por instantes)
                float dread = Act7KillerDread.Level;
                if (dread > 0.01f)
                {
                    float choke = Mathf.PerlinNoise(seed * 0.37f + t * 5.5f, 2.1f);
                    float gutter = choke > 0.7f ? Mathf.Lerp(1f, 0.18f, (choke - 0.7f) / 0.3f) : 1f;
                    flick *= Mathf.Lerp(1f, 0.55f * gutter, dread);
                }
                openTimer -= Time.deltaTime;
                if (openTimer <= 0f) { openTimer = 0.12f; openTarget = MeasureOpenness(); nearTarget = MeasureNear(); }
                nearK = Mathf.MoveTowards(nearK, nearTarget, Time.deltaTime * 2.0f);
                openness = Mathf.MoveTowards(openness, openTarget, Time.deltaTime * 2.5f);
                float tight = Mathf.Lerp(0.2f, 1f, openness * openness);
                flameLight.intensity = 7.0f * flick * Mathf.Lerp(0.55f, 1f, openness) * Mathf.Sqrt(nearK);
                flameLight.range = 8.0f + 1.0f * n;
                if (regionLight != null) regionLight.intensity = 22f * (0.85f + 0.15f * flick) * tight * nearK;   // chão molhado escuro (albedo ~0,1): precisa de força para ler a 3–5 m
                if (bodyFill != null) bodyFill.intensity = 0.02f * flick;
                float lean = moving ? (player.IsRunning ? 35f : 18f) : 0f;
                flameRoot.rotation = Quaternion.Slerp(flameRoot.rotation,
                    Quaternion.AngleAxis(lean + (n - 0.5f) * 14f, cam.right) * Quaternion.AngleAxis((gust - 0.5f) * 18f, cam.forward), 1f - Mathf.Exp(-10f * Time.deltaTime));
                float shrink = Mathf.Lerp(1f, Mathf.Clamp(flick, 0.35f, 1f), Act7KillerDread.Level);
                outer.localScale = new Vector3(0.016f * Mathf.Lerp(1f, shrink, 0.5f), 0.034f * (0.85f + 0.3f * n) * shrink, 1f);
                // os sprites da chama sempre de frente para a câmera, mas com o "para cima" da chama (que se inclina)
                Quaternion face = Quaternion.LookRotation(cam.forward, flameRoot.up);
                outer.rotation = face; inner.rotation = face;
                // a luz que ilumina o mundo fica à frente da mão (o corpo do isqueiro fica de costas para ela e não estoura);
                // o corpo recebe só o preenchimento fraco, do lado da câmera
                flameLight.transform.position = flameRoot.position + cam.forward * 0.30f + Vector3.up * 0.05f;
                if (bodyFill != null) bodyFill.transform.position = flameRoot.position - cam.forward * 0.09f + Vector3.up * 0.01f;
                if (regionLight != null)
                {
                    // 1,4 m à frente e um pouco acima (o chão e as paredes em volta recebem luz por igual, sem estourar o que
                    // está colado na mão); encostada numa parede, recua para não acender o outro lado (a luz não faz sombra)
                    Vector3 o = flameRoot.position, fwd = cam.forward;
                    float d = 1.4f;
                    if (Physics.Raycast(o, fwd, out var hit, 1.7f, ~0, QueryTriggerInteraction.Ignore)) d = Mathf.Max(0.05f, hit.distance - 0.3f);
                    Vector3 up = Vector3.up * 0.45f;
                    if (Physics.Raycast(o + fwd * d, Vector3.up, out var hitUp, 0.6f, ~0, QueryTriggerInteraction.Ignore)) up = Vector3.up * Mathf.Max(0f, hitUp.distance - 0.15f);
                    regionLight.transform.position = o + fwd * d + up;
                }
                if (loop.clip != null) loop.volume = Mathf.MoveTowards(loop.volume, 0.35f, Time.deltaTime * 2f);
            }
        }

        private static Vector3[] BuildOpenDirs()
        {
            var v = new Vector3[10];
            for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f; v[i] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); }
            v[8] = Vector3.up; v[9] = new Vector3(0f, 0.6f, 0f);   // o último é trocado pelo olhar a cada medida
            return v;
        }

        /// <summary>Distância média até as superfícies em volta da cabeça (8 horizontais + teto + para onde olha),
        /// mapeada para 0 (cubículo, ~0,8 m) .. 1 (rua, 3,5 m ou mais).</summary>
        /// <summary>2026-12-19: o que está logo à frente da câmera (cone estreito, até 4 m). Perto de uma parede, caixa ou
        /// peça, a luz larga de 22 (decaimento quadrático) estourava tudo em branco; abaixa até 8% colado e volta ao normal a 4 m.</summary>
        private float MeasureNear()
        {
            const float Max = 4.0f;
            if (interactMask == -1) { int l = LayerMask.NameToLayer("Interactable"); interactMask = l >= 0 ? 1 << l : 0; }
            Vector3 o = cam.position, f = cam.forward;
            float d = Max;
            for (int i = 0; i < 5; i++)
            {
                Vector3 dir = i == 0 ? f : (f + (i == 1 ? cam.right : i == 2 ? -cam.right : i == 3 ? cam.up : -cam.up) * 0.25f).normalized;
                if (Physics.Raycast(o, dir, out var h, Max, ~0, QueryTriggerInteraction.Ignore)) d = Mathf.Min(d, h.distance);
                // peças de puzzle (caixa de força, teclado…) só têm o colisor de interação: conta a camada Interactable também
                if (interactMask != 0 && Physics.Raycast(o, dir, out var hi, Max, interactMask, QueryTriggerInteraction.Collide)) d = Mathf.Min(d, hi.distance);
            }
            float k = d / Max;
            return Mathf.Lerp(0.08f, 1f, k * k);
        }

        private float MeasureOpenness()
        {
            const float Max = 5f;
            Vector3 o = cam.position;
            OpenDirs[9] = cam.forward;
            float sum = 0f;
            for (int i = 0; i < OpenDirs.Length; i++)
                sum += Physics.Raycast(o, OpenDirs[i], out var h, Max, ~0, QueryTriggerInteraction.Ignore) ? h.distance : Max;
            return Mathf.Clamp01((sum / OpenDirs.Length - 0.8f) / 2.7f);
        }

        private void OnDisable()
        {
            TheDelivery.AI.PlayerLight.On = false;
            if (orientation != null) orientation.enabled = false;
        }
    }
}
