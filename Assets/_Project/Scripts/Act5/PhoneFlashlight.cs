using TheDelivery.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheDelivery.Act5
{
    /// <summary>
    /// Lanterna do celular e luz azul de orientação próxima à Clear no Ato 5.
    /// </summary>
    public sealed class PhoneFlashlight : MonoBehaviour
    {
        [SerializeField] private Vector3 holdPosition = new Vector3(0.14f, -0.155f, 0.36f);
        [SerializeField] private Vector3 holdEuler = new Vector3(-12f, -8f, 4f);
        [SerializeField] private float phoneLength = 0.15f;
        [SerializeField] private float lag = 9f;
        [SerializeField] private float beamIntensity = 18f;
        [SerializeField] private float beamRange = 26f;
        [SerializeField] private float beamAngle = 62f;

        [Header("Bateria fraca (falhas intermitentes)")]
        [Tooltip("Intervalo (s) entre crises de falha, sorteado entre x e y.")]
        [SerializeField] private Vector2 flickerGap = new Vector2(14f, 32f);
        [Tooltip("Volume dos chiados de mau contato (sutil).")]
        [Range(0f, 1f)] [SerializeField] private float flickerVolume = 0.16f;
        /// <summary>Liga/desliga as falhas (ex.: uma cutscene que precisa da luz firme).</summary>
        public bool LowBattery { get; set; } = true;
        private AudioClip[] flickerClips;
        private AudioSource flickerSource;
        private float nextFlicker = -1f, flickerMul = 1f;
        private System.Collections.IEnumerator flickerRoutine;
        /// <summary>Multiplicador atual do feixe (1 = firme). Para testes.</summary>
        public float FlickerLevel => flickerMul;
        /// <summary>Quantas crises de falha já aconteceram (para testes).</summary>
        public int FlickerEpisodes { get; private set; }

        private Transform cam, root, beamPivot;
        private Light beam, glow, orientationLight;
        private Camera gameplayCamera;
        private PlayerController player;
        private TheDelivery.Interaction.PlayerInteraction interaction;
        private AudioClip toggleClip;
        private AudioSource clickSource;
        private float bob;
        /// <summary>0 = o celular caído na mão junto ao chão (ela deitada); 1 = erguido na posição de sempre.</summary>
        public float Raise { get; set; } = 1f;
        /// <summary>Ato 7 (revólver na mão direita): espelha a pose do celular para a mão esquerda.</summary>
        public bool LeftHand { get; set; }
        private static readonly Vector3 LowPosition = new Vector3(0.22f, -0.42f, 0.30f);
        private static readonly Vector3 LowEuler = new Vector3(55f, -25f, 30f);
        private Quaternion beamRot;

        public Light Beam => beam;

        /// <summary>(2026-12-03, Ato 6) GUARDADO: o celular sai da mão (ex.: subindo a escada da torre — as duas mãos nos
        /// degraus). A lanterna apaga e volta como estava quando ele reaparece.</summary>
        public bool Stowed { get => stowedByScript; set { if (value == stowedByScript) return; stowedByScript = value; if (value) { wasOn = On; On = false; } else On = wasOn; } }
        private bool stowedByScript, wasOn;
        /// <summary>(2026-12-03, Ato 6) Barras de sinal na tela (canto de cima): −1 esconde; 0 = sem sinal (o "x"); 1..4.</summary>
        public int SignalBars { get => signalBars; set { signalBars = value; RefreshBars(); } }
        private int signalBars = -1;
        /// <summary>0..1: traz o celular para o meio da vista, perto do rosto (ela olhando a tela — ex.: o sinal voltando).</summary>
        public float Inspect { get; set; }
        private static readonly Vector3 InspectPosition = new Vector3(0.035f, -0.07f, 0.37f);   // (mais perto que ~0,3 m o plano de corte da câmera some com ele)
        private static readonly Vector3 InspectEuler = new Vector3(-6f, 0f, 0f);
        private Transform barsRoot; private Renderer[] barR; private Renderer noSignal; private Material barOn, barOff;

        private void BuildBars()
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) return;
            barOn = new Material(sh); barOn.SetColor("_BaseColor", new Color(0.92f, 0.96f, 1f) * 1.4f);
            barOff = new Material(sh); barOff.SetColor("_BaseColor", new Color(0.16f, 0.18f, 0.22f));
            barsRoot = new GameObject("SinalNaTela").transform; barsRoot.SetParent(root, false);
            // canto de cima, à direita da tela (a tela olha para −Z do root; o aparelho tem ~15 cm de altura)
            barsRoot.localPosition = new Vector3(0.006f, phoneLength * 0.33f, -0.0065f);
            barR = new Renderer[4];
            for (int i = 0; i < 4; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
                q.name = "Barra" + (i + 1); q.transform.SetParent(barsRoot, false);
                float h = 0.0055f + i * 0.0035f;
                q.transform.localPosition = new Vector3(i * 0.0065f, h / 2f, 0f); q.transform.localScale = new Vector3(0.0045f, h, 1f);
                q.transform.localRotation = Quaternion.identity;   // o Quad do Unity já é visto de −Z (a câmera)
                var r = q.GetComponent<Renderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; barR[i] = r;
                SetLayer(q.transform, gameObject.layer);
            }
            // "sem sinal": um traço baixo ao lado das barras
            var x = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(x.GetComponent<Collider>());
            x.name = "SemSinal"; x.transform.SetParent(barsRoot, false); x.transform.localPosition = new Vector3(-0.005f, 0.002f, 0f);
            x.transform.localScale = new Vector3(0.004f, 0.0012f, 1f); x.transform.localRotation = Quaternion.identity;
            noSignal = x.GetComponent<Renderer>(); noSignal.shadowCastingMode = ShadowCastingMode.Off; noSignal.sharedMaterial = barOn;
            SetLayer(x.transform, gameObject.layer);
            RefreshBars();
        }

        private void RefreshBars()
        {
            if (barsRoot == null) return;
            barsRoot.gameObject.SetActive(signalBars >= 0);
            for (int i = 0; i < barR.Length; i++) barR[i].sharedMaterial = i < signalBars ? barOn : barOff;
            if (noSignal != null) noSignal.enabled = signalBars == 0;
        }
        public bool On { get => beam != null && beam.enabled; set { if (beam != null) beam.enabled = value; } }   // a tela continua acesa (fraca) com a lanterna apagada

        public static PhoneFlashlight Create(Camera camera, GameObject phonePrefab, PlayerController pc, AudioClip toggleClip = null, AudioClip[] flickerClips = null)
        {
            var go = new GameObject("PhoneFlashlight");
            go.transform.SetParent(camera.transform, false);
            var pf = go.AddComponent<PhoneFlashlight>();
            pf.Build(camera.transform, phonePrefab, pc);
            pf.toggleClip = toggleClip;
            pf.interaction = pc != null ? pc.GetComponentInChildren<TheDelivery.Interaction.PlayerInteraction>(true) : null;
            pf.clickSource = go.AddComponent<AudioSource>();
            pf.clickSource.playOnAwake = false; pf.clickSource.spatialBlend = 0f; pf.clickSource.volume = 0.7f;
            pf.flickerClips = flickerClips;
            pf.flickerSource = go.AddComponent<AudioSource>();
            pf.flickerSource.playOnAwake = false; pf.flickerSource.spatialBlend = 0f;
            return pf;
        }

        /// <summary>
        /// BATERIA FRACA (2026-11-30): de tempos em tempos (<see cref="flickerGap"/>) o feixe engasga — 2 a 6 quedas
        /// rápidas de brilho (às vezes uma mais longa, quase apagando) com um chiado baixinho de mau contato. Só mexe na
        /// INTENSIDADE: a lanterna continua "acesa" para o jogo (o Lenin a vê, o F continua valendo) e nenhuma queda passa
        /// de ~0,35 s, para não roubar a visão numa fuga. Corre no tempo do jogo (para na pausa).
        /// </summary>
        private void UpdateFlicker()
        {
            if (beam == null) return;
            bool can = On && LowBattery && isActiveAndEnabled && Time.timeScale > 0f;
            if (!can)
            {
                if (flickerRoutine != null) { StopCoroutine(flickerRoutine); flickerRoutine = null; }
                flickerMul = 1f;
                if (!On) nextFlicker = -1f;
            }
            else
            {
                if (nextFlicker < 0f) nextFlicker = Time.time + Random.Range(4f, 9f);   // a primeira vem logo depois de acender
                if (flickerRoutine == null && Time.time >= nextFlicker)
                {
                    flickerRoutine = FlickerEpisode();
                    StartCoroutine(flickerRoutine);
                }
            }
            beam.intensity = beamIntensity * flickerMul;
        }

        /// <summary>Força uma crise agora (testes / roteiro).</summary>
        public void FlickerNow() { if (On) nextFlicker = Time.time; }

        private System.Collections.IEnumerator FlickerEpisode()
        {
            FlickerEpisodes++;
            int drops = Random.Range(2, 7);
            bool longDip = Random.value < 0.35f;
            for (int i = 0; i < drops; i++)
            {
                bool deep = longDip && i == drops - 1;
                flickerMul = deep ? Random.Range(0.08f, 0.18f) : Random.Range(0.12f, 0.45f);
                if (flickerClips != null && flickerClips.Length > 0 && flickerSource != null && (i == 0 || Random.value < 0.45f))
                {
                    var c = flickerClips[Random.Range(0, flickerClips.Length)];
                    if (c != null) { flickerSource.pitch = Random.Range(1.25f, 1.6f); flickerSource.PlayOneShot(c, flickerVolume * Random.Range(0.6f, 1f)); }
                }
                yield return new WaitForSeconds(deep ? Random.Range(0.22f, 0.35f) : Random.Range(0.03f, 0.09f));
                flickerMul = Random.Range(0.75f, 1f);
                yield return new WaitForSeconds(Random.Range(0.04f, 0.16f));
            }
            // volta firme com um leve "puxão" (o LED reacendendo)
            for (float t = 0f; t < 0.2f; t += Time.deltaTime) { flickerMul = Mathf.Lerp(0.85f, 1f, t / 0.2f); yield return null; }
            flickerMul = 1f;
            nextFlicker = Time.time + Random.Range(flickerGap.x, flickerGap.y);
            flickerRoutine = null;
        }

        /// <summary>F (a tecla de interagir) sem nada interativo na mira liga/desliga a lanterna. Só com ela livre:
        /// não escondida, não em cutscene, já de pé.</summary>
        private void HandleToggle()
        {
            if (interaction == null || !interaction.PressedOnNothing) return;
            if (player != null && !player.CanMove) return;
            var hiding = PlayerHiding.Instance;
            if (hiding != null && (hiding.IsHidden || hiding.IsTransitioning || hiding.IsCaptured)) return;
            On = !On;
            if (toggleClip != null && clickSource != null) { clickSource.pitch = On ? 1.08f : 0.94f; clickSource.PlayOneShot(toggleClip); }
        }

        private void Build(Transform camera, GameObject phonePrefab, PlayerController pc)
        {
            cam = camera; player = pc;
            gameplayCamera = camera.GetComponent<Camera>();
            orientationLight = new GameObject("OrientationLight").AddComponent<Light>();
            orientationLight.transform.SetParent(transform, false);
            orientationLight.type = LightType.Point;
            orientationLight.color = new Color(.34f, .52f, .85f);
            orientationLight.range = 30f;
            orientationLight.intensity = .48f;
            orientationLight.shadows = LightShadows.None;
            orientationLight.enabled = false;
            root = new GameObject("HeldPhone").transform;
            root.SetParent(transform, false);
            root.localPosition = holdPosition; root.localRotation = Quaternion.Euler(holdEuler);

            if (phonePrefab != null)
            {
                var vis = Instantiate(phonePrefab, root);
                vis.name = "Cellphone";
                foreach (var c in vis.GetComponentsInChildren<Collider>(true)) Destroy(c);
                // de pé, tela para a câmera: o eixo mais fino do aparelho aponta para trás (−Z do root), o mais comprido para cima
                vis.transform.localPosition = Vector3.zero; vis.transform.localRotation = Quaternion.identity; vis.transform.localScale = Vector3.one;
                var rs = vis.GetComponentsInChildren<Renderer>(true);
                Bounds lb = LocalBounds(vis.transform, rs);
                Vector3 s = lb.size;
                int thin = s.x <= s.y && s.x <= s.z ? 0 : (s.y <= s.z ? 1 : 2);
                int lng = s.x >= s.y && s.x >= s.z ? 0 : (s.y >= s.z ? 1 : 2);
                Vector3 ax(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;
                // a tela é a face do eixo fino: ScreenSign decide o lado (+1 = +eixo fino é a tela)
                vis.transform.localRotation = Quaternion.Inverse(Quaternion.LookRotation(ax(thin) * -ScreenSign, ax(lng)));
                float k = phoneLength / Mathf.Max(0.0001f, s[lng]);
                vis.transform.localScale = Vector3.one * k;
                vis.transform.localPosition = -(vis.transform.localRotation * (lb.center * k));
                // a tela acesa, mas fraca (no breu, cheia ela estoura a imagem)
                var mpb = new MaterialPropertyBlock();
                foreach (var r in rs)
                {
                    r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                    r.GetPropertyBlock(mpb); mpb.SetColor("_EmissionColor", new Color(0.12f, 0.14f, 0.18f)); r.SetPropertyBlock(mpb);
                }
                SetLayer(vis.transform, gameObject.layer);
            }

            // a lanterna: no topo do aparelho, apontando para a frente da câmera (com atraso)
            beamPivot = new GameObject("Flashlight").transform;
            beamPivot.SetParent(transform, false);
            beam = beamPivot.gameObject.AddComponent<Light>();
            beam.enabled = false;
            beam.type = LightType.Spot; beam.color = new Color(1f, 0.96f, 0.88f);
            beam.intensity = beamIntensity; beam.range = beamRange; beam.spotAngle = beamAngle; beam.innerSpotAngle = beamAngle * 0.45f;
            beam.shadows = LightShadows.Soft; beam.shadowStrength = 0.95f; beam.shadowNearPlane = 0.2f;
            beam.renderMode = LightRenderMode.ForcePixel;
            beamRot = cam.rotation;

            // o brilho da tela (frio, fraco): ilumina a mão e o moletom
            var g = new GameObject("ScreenGlow"); g.transform.SetParent(root, false);
            g.transform.localPosition = new Vector3(0f, 0f, -0.06f);
            glow = g.AddComponent<Light>();
            glow.type = LightType.Point; glow.color = new Color(0.62f, 0.75f, 1f); glow.intensity = 0.05f; glow.range = 0.45f; glow.shadows = LightShadows.None;
            BuildBars();

        }

        /// <summary>+1: a tela é o lado +eixo fino do FBX; −1: o lado −eixo fino. Ajustado olhando a evidência.</summary>
        public static float ScreenSign = 1f;

        private void LateUpdate()
        {
            if (cam == null) return;
            var hiding = PlayerHiding.Instance;
            bool stowed = stowedByScript || (hiding != null && (hiding.IsHidden || hiding.IsTransitioning || hiding.IsCaptured));
            if (root.gameObject.activeSelf == stowed) root.gameObject.SetActive(!stowed);
            if (stowed) On = false;
            else HandleToggle();
            UpdateFlicker();
            TheDelivery.AI.PlayerLight.On = On && isActiveAndEnabled;
            orientationLight.enabled = !On && gameplayCamera.isActiveAndEnabled;
            orientationLight.transform.position = cam.position - Vector3.up * .4f;
            // balanço ao andar
            bool moving = player != null && player.IsMoving;
            bob += Time.deltaTime * (moving ? 7.5f : 1.2f);
            float amp = moving ? 0.008f : 0.002f;
            float r = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Raise));
            float ins = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Inspect));
            Vector3 hp = holdPosition, he = holdEuler;
            if (LeftHand) { hp = new Vector3(-0.17f, -0.17f, 0.36f); he = new Vector3(-12f, 10f, -4f); }
            Vector3 target = Vector3.Lerp(Vector3.Lerp(LowPosition, hp, r), InspectPosition, ins) + new Vector3(Mathf.Sin(bob) * amp, Mathf.Abs(Mathf.Cos(bob)) * amp, 0f) * r * (1f - ins);
            root.localPosition = Vector3.Lerp(root.localPosition, target, 1f - Mathf.Exp(-12f * Time.deltaTime));
            root.localRotation = Quaternion.Slerp(root.localRotation, Quaternion.Slerp(Quaternion.Slerp(Quaternion.Euler(LowEuler), Quaternion.Euler(he), r), Quaternion.Euler(InspectEuler), ins), 1f - Mathf.Exp(-12f * Time.deltaTime));
            // o feixe segue o olhar com um leve atraso (a mão não é uma câmera)
            beamRot = Quaternion.Slerp(beamRot, cam.rotation, 1f - Mathf.Exp(-lag * Time.deltaTime));
            beamPivot.position = root.TransformPoint(new Vector3(0f, phoneLength * 0.45f, 0.01f));
            beamPivot.rotation = beamRot;
        }

        private void OnDisable()
        {
            TheDelivery.AI.PlayerLight.On = false;
            if (orientationLight) orientationLight.enabled = false;
        }

        private static Bounds LocalBounds(Transform root, Renderer[] rs)
        {
            var b = new Bounds(); bool init = false;
            foreach (var r in rs)
            {
                Mesh m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                if (m == null) continue;
                var mb = m.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 w = root.InverseTransformPoint(r.transform.TransformPoint(p));
                    if (!init) { b = new Bounds(w, Vector3.zero); init = true; } else b.Encapsulate(w);
                }
            }
            return b;
        }

        private static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform c in t) SetLayer(c, layer);
        }
    }
}
