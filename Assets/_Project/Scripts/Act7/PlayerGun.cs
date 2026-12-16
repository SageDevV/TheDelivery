using System;
using System.Collections;
using System.Collections.Generic;
using TheDelivery.Act5;
using TheDelivery.Player;
using TheDelivery.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TheDelivery.Act7
{
    /// <summary>
    /// ATO 7 — O REVÓLVER .38 EM PRIMEIRA PESSOA (v2, 2026-12-12).
    /// Botão esquerdo atira (ação dupla: o gatilho recua, o cão cai, o tambor gira), botão direito firma a mira (alinha
    /// alça e massa, leve zoom), R recarrega de verdade: o tambor abre para a esquerda, os estojos vazios caem tilintando,
    /// as balas entram uma a uma e o tambor fecha com um tranco. A mira treme de verdade (tremor aplicado na câmera).
    /// A mão direita da Clear (mesmo modelo de mão com manga do volante) segura o cabo; a esquerda segura o isqueiro.
    /// Tiro: clarão de boca com luz que projeta sombra, fumaça que fica no ar, ouvido abafado por um instante,
    /// impacto por superfície (faísca no metal, poeira e lasca no resto) e furo. HUD: tambor com as 6 câmaras + reserva.
    /// A bala é um raycast do centro da tela; acertar a <see cref="CreatureHitbox"/> passa o golpe para a <see cref="CreatureHealth"/>.
    /// </summary>
    public sealed class PlayerGun : MonoBehaviour
    {
        [Header("Tiro")]
        [SerializeField] private float cadence = 0.95f;   // dupla ação pesada: ela não consegue atirar rápido
        [SerializeField] private int cylinder = 6;
        [SerializeField] private int reserve = 18;
        [SerializeField] private float range = 60f;

        [Header("Mira instável (graus)")]
        [SerializeField] private float swayIdle = 2.1f;
        [SerializeField] private float swayMoving = 3.6f;
        [SerializeField] private float swayRunning = 5.6f;
        [SerializeField] private float swaySteady = 0.8f;    // nunca firma de verdade: ela nunca atirou
        [SerializeField] private float spread = 1.1f;

        [Header("Inexperiência (ela nunca segurou uma arma)")]
        [Tooltip("Deriva lenta e larga da mira (graus), mesmo firmando.")]
        [SerializeField] private float wander = 1.3f;
        [Tooltip("Chance de deixar uma bala cair ao municiar.")]
        [Range(0f, 1f)] [SerializeField] private float fumbleChance = 0.22f;

        [Header("Recuo")]
        [SerializeField] private float recoilPitch = 11f;
        [SerializeField] private float recoilYaw = 3.6f;
        [SerializeField] private float recoilRecover = 4.2f;

        [Header("Mãos (posição no espaço da arma: x direita, y cima, z frente)")]
        public Vector3 rightHandOffset = new Vector3(0.004f, -0.03f, -0.02f);
        public Vector3 rightHandEuler = Vector3.zero;
        public Vector3 leftHandOffset = new Vector3(0f, 0.014f, 0f);
        public Vector3 leftHandEuler = Vector3.zero;
        // pegada (medida na malha da mão fechada, 2026-12-12): no suporte da mão, o "tubo" do punho corre em X
        // (0,94; 0,34; 0,06) e o pulso sai para (0,46; 0,61; -0,65). No quadro da arma: cabo inclinado (polegar
        // para cima e um pouco à frente) e antebraço para trás, para baixo e para a direita.
        public float thumbSign = -1f;
        public Vector3 gripUp = new Vector3(0f, 0.94f, 0.34f);
        public Vector3 forearmBack = new Vector3(0.22f, -0.55f, -0.8f);
        private static readonly Vector3 HandTube = new Vector3(0.938f, 0.342f, 0.057f), HandWrist = new Vector3(0.46f, 0.61f, -0.65f);

        private Quaternion GripRotation() =>
            Quaternion.LookRotation(gripUp, forearmBack) * Quaternion.Inverse(Quaternion.LookRotation(HandTube * thumbSign, HandWrist));

        public int Loaded { get; private set; }
        public int Reserve => reserve;
        public bool Reloading { get; private set; }
        /// <summary>Disparou (posição da arma) — o diretor avisa o Lenin do barulho.</summary>
        public event Action<Vector3> Fired;
        /// <summary>Deixou uma bala cair recarregando (a bala se perde).</summary>
        public event Action Fumbled;
        /// <summary>Apertando o gatilho (o tiro sai ao fim do aperto).</summary>
        public bool Squeezing { get; private set; }
        private float flinchP, flinchY;
        /// <summary>Firmar a mira (botão direito). Lido do mouse/gamepad; o vídeo de demonstração pode forçar.</summary>
        public bool? ForceSteady { get; set; }

        private PlayerController pc;
        private Camera cam;
        private Transform view, model, muzzle, rear, crane, drum, hammer, trigger, casingTemplate;
        private Light flash;
        private AudioSource src;
        private AudioClip shotClip, handlingClip, dryClip;
        private AudioClip[] tinkClips;
        private Material flareMat, flameMat, smokeMat, holeMat;
        private float nextShot, steady, recoilP, recoilY, kick, flashT, baseFov;
        private Vector2 noiseSeed;

        // peças: rotação de repouso + eixo no espaço local da peça + sinal
        private struct Part { public Transform t; public Quaternion bind; public Vector3 axis; public float sign; }
        private Part pHammer, pTrigger, pCrane, pDrum;
        private float hammerA, triggerA, craneA, drumA, drumTarget, reloadTilt;
        private Vector3 gunFwdL, gunUpL;   // no espaço da view
        private int spent;                  // estojos vazios no tambor
        private Quaternion casingRel = Quaternion.identity;
        private static Material chipMat;

        // mãos
        private Transform rightHand, leftHand;
        private SkinnedMeshRenderer rightSkin, leftSkin;
        private DrivingArm rightArm, leftArm;
        private Transform lighterHold;

        // ouvido
        private AudioLowPassFilter earFilter;
        private float deaf;

        // HUD
        private RectTransform hud, drumUi;
        private CanvasGroup hudGroup;
        private Image dot;
        private Image[] chamberFill, chamberPrimer, chamberHole;
        private TMP_Text reserveText, promptText;
        private float hudShowUntil, drumUiAngle;
        private int shownLoaded = -1;
        private static Sprite discSprite, ringSprite, notchSprite, roundSprite;

        // ------------------------------------------------------------------ montagem

        public static PlayerGun Equip(PlayerController player, Act7WeaponPickup pickup)
        {
            var cam = player.GetComponentInChildren<Camera>();
            if (cam == null) cam = Camera.main;
            var gun = player.gameObject.GetComponent<PlayerGun>() ?? player.gameObject.AddComponent<PlayerGun>();
            gun.Setup(player, cam, pickup);
            return gun;
        }

        private void Setup(PlayerController player, Camera camera, Act7WeaponPickup p)
        {
            pc = player; cam = camera;
            shotClip = p.ShotClip; handlingClip = p.HandlingClip; dryClip = p.DryFireClip; tinkClips = p.CasingTinkClips;
            flareMat = p.FlareMaterial; flameMat = p.FlameMaterial; smokeMat = p.SmokeMaterial;
            Loaded = cylinder;
            baseFov = cam.fieldOfView;
            cam.nearClipPlane = Mathf.Min(cam.nearClipPlane, 0.02f);
            noiseSeed = new Vector2(UnityEngine.Random.value * 100f, UnityEngine.Random.value * 100f);

            view = new GameObject("RevolverNaMao").transform;
            view.SetParent(cam.transform, false);
            BuildModel(p);
            BuildHands(p);

            var fl = new GameObject("Clarao");
            fl.transform.SetParent(muzzle, false);
            fl.transform.localPosition = new Vector3(0f, 0f, 0.05f);
            flash = fl.AddComponent<Light>();
            flash.type = LightType.Point; flash.range = 11f; flash.intensity = 0f; flash.color = new Color(1f, 0.74f, 0.42f);
            flash.shadows = LightShadows.Soft; flash.shadowNearPlane = 0.1f; flash.enabled = false;

            src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 0f; src.bypassListenerEffects = true;

            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null)
            {
                holeMat = new Material(lit) { name = "FuroBala" };
                holeMat.SetTexture("_BaseMap", HoleTexture());
                holeMat.SetColor("_BaseColor", Color.white);
                holeMat.SetFloat("_AlphaClip", 1f); holeMat.SetFloat("_Cutoff", 0.35f); holeMat.EnableKeyword("_ALPHATEST_ON");
                holeMat.SetFloat("_Smoothness", 0.1f);
                holeMat.renderQueue = 2450;
            }

            var listener = cam.GetComponent<AudioListener>() ?? FindFirstObjectByType<AudioListener>();
            if (listener != null)
            {
                earFilter = listener.GetComponent<AudioLowPassFilter>() ?? listener.gameObject.AddComponent<AudioLowPassFilter>();
                earFilter.cutoffFrequency = 22000f;
            }

            BuildHud();
            view.localPosition = new Vector3(0.18f, -0.42f, 0.22f);   // entra subindo
            view.localRotation = Quaternion.Euler(35f, 0f, 0f);
            if (handlingClip != null) src.PlayOneShot(handlingClip, 0.9f);
            Flash(4f);
        }

        private static Transform Find(Transform root, string n)
        {
            if (root.name == n) return root;
            foreach (Transform c in root) { var r = Find(c, n); if (r != null) return r; }
            return null;
        }

        private void BuildModel(Act7WeaponPickup p)
        {
            var prefab = p.ViewModel;
            if (prefab == null)
            {
                // sem o modelo novo: a malha antiga do armário, como antes
                model = new GameObject("Modelo").transform; model.SetParent(view, false);
                var srcMf = p.WorldModel != null ? p.WorldModel.GetComponentInChildren<MeshFilter>(true) : null;
                if (srcMf != null)
                {
                    model.gameObject.AddComponent<MeshFilter>().sharedMesh = srcMf.sharedMesh;
                    model.gameObject.AddComponent<MeshRenderer>().sharedMaterials = srcMf.GetComponent<MeshRenderer>().sharedMaterials;
                }
                muzzle = new GameObject("Muzzle").transform; muzzle.SetParent(model, false);
                muzzle.localPosition = new Vector3(0f, 0.01f, srcMf != null ? srcMf.sharedMesh.bounds.max.z + 0.02f : 0.2f);
                gunFwdL = Vector3.forward; gunUpL = Vector3.up;
                return;
            }
            var inst = Instantiate(prefab, view);
            inst.name = "Revolver38";
            inst.SetActive(true);
            model = inst.transform;
            model.localPosition = Vector3.zero; model.localRotation = Quaternion.identity; model.localScale = Vector3.one;
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = true; }
            if (p.ViewMaterial != null) foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = p.ViewMaterial;
            Act7WeaponPickup.ApplyFrame(inst.transform, p.FrameMesh, p.FrameMaterial);   // corpo Meshy

            muzzle = Find(model, "Muzzle"); rear = Find(model, "Rear");
            var top = Find(model, "Top");
            crane = Find(model, "Crane"); drum = Find(model, "Cylinder"); hammer = Find(model, "Hammer"); trigger = Find(model, "Trigger");
            if (drum != null && crane != null) drum.SetParent(crane, true);   // o tambor gira junto com o braço ao abrir
            casingTemplate = Find(model, "Casing");
            if (casingTemplate != null)
            {
                casingRel = Quaternion.Inverse(drum != null ? drum.rotation : model.rotation) * casingTemplate.rotation;
                casingTemplate.SetParent(transform, false); casingTemplate.gameObject.SetActive(false);
            }
            // alinha o cano com a frente da view e a alça (rear) na origem
            Vector3 f = model.InverseTransformDirection(muzzle.position - rear.position);
            Vector3 u = model.InverseTransformDirection(top.position - rear.position);
            model.localRotation = Quaternion.Inverse(Quaternion.LookRotation(f, u));
            model.localPosition -= view.InverseTransformPoint(rear.position);
            gunFwdL = Vector3.forward; gunUpL = Vector3.up;

            Vector3 fwdW = view.forward, rightW = view.right;
            pHammer = MakePart(hammer, fwdW, rightW, -fwdW);     // a espora vai para trás
            pTrigger = MakePart(trigger, fwdW, rightW, -fwdW);   // a lâmina recua
            pCrane = MakePart(crane, fwdW, fwdW, -rightW);       // o tambor sai pela esquerda
            pDrum = MakePart(drum, fwdW, fwdW, view.up);
        }

        private static Part MakePart(Transform t, Vector3 fwdW, Vector3 axisW, Vector3 wantW)
        {
            var p = new Part { t = t, sign = 1f };
            if (t == null) return p;
            p.bind = t.localRotation;
            p.axis = Quaternion.Inverse(t.rotation) * axisW;
            var r = t.GetComponentInChildren<Renderer>();
            Vector3 probe = r != null ? Quaternion.Inverse(t.rotation) * (r.bounds.center - t.position) : Vector3.up * 0.02f;
            if (probe.sqrMagnitude < 1e-8f) probe = Quaternion.Inverse(t.rotation) * Vector3.Cross(axisW, fwdW + Vector3.up * 0.3f);
            Vector3 want = Quaternion.Inverse(t.rotation) * wantW;
            p.sign = Vector3.Dot(Quaternion.AngleAxis(5f, p.axis) * probe - probe, want) >= 0f ? 1f : -1f;
            return p;
        }

        private static void Pose(Part p, float deg)
        {
            if (p.t != null) p.t.localRotation = p.bind * Quaternion.AngleAxis(deg * p.sign, p.axis);
        }

        private void BuildHands(Act7WeaponPickup p)
        {
            if (p.RightHandModel != null && model != null)
            {
                rightHand = new GameObject("MaoDireita").transform; rightHand.SetParent(model.parent, false);
                Instantiate(p.RightHandModel, rightHand);   // o FBX mantém a própria rotação (-90° X, escala 100) dentro do suporte
                rightHand.name = "MaoDireita";
                rightSkin = rightHand.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (rightSkin != null)
                {
                    rightArm = new DrivingArm(rightSkin.transform);
                    rightSkin.SetBlendShapeWeight(EscapeCar.WheelGripShape, 100f);
                    rightSkin.SetBlendShapeWeight(EscapeCar.WireReleaseShape, 0f);
                    rightSkin.updateWhenOffscreen = true;
                    if (p.HandMaterial != null) rightSkin.sharedMaterial = p.HandMaterial;
                    rightSkin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            // a esquerda segura o isqueiro (se ele estiver na mão esquerda)
            var lighter = cam.GetComponentInChildren<Act7Lighter>(true);
            if (p.LeftHandModel != null && lighter != null)
            {
                lighterHold = Find(lighter.transform, "NaMao");
                if (lighterHold != null)
                {
                    leftHand = new GameObject("MaoEsquerda").transform; leftHand.SetParent(lighterHold, false);
                    Instantiate(p.LeftHandModel, leftHand);
                    leftHand.name = "MaoEsquerda";
                    leftSkin = leftHand.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    if (leftSkin != null)
                    {
                        leftArm = new DrivingArm(leftSkin.transform);
                        leftSkin.SetBlendShapeWeight(EscapeCar.WheelGripShape, 100f);
                        leftSkin.SetBlendShapeWeight(EscapeCar.WireReleaseShape, 0f);
                        leftSkin.updateWhenOffscreen = true;
                        if (p.HandMaterial != null) leftSkin.sharedMaterial = p.HandMaterial;
                        leftSkin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
            }
            HideBodyArms(true);
        }

        /// <summary>O corpo em 1ª pessoa tem os braços soltos: com a arma, só as mãos da arma/isqueiro aparecem.</summary>
        private void HideBodyArms(bool hide)
        {
            var body = pc != null ? pc.GetComponentInChildren<FirstPersonBody>(true) : null;
            if (body == null || body.BodyAnimator == null) return;
            foreach (var r in body.BodyAnimator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                r.forceRenderingOff = hide;
        }

        private void OnDestroy()
        {
            if (view != null) Destroy(view.gameObject);
            if (leftHand != null) Destroy(leftHand.gameObject);
            if (hud != null) Destroy(hud.gameObject);
            if (earFilter != null) earFilter.cutoffFrequency = 22000f;
            if (cam != null) { cam.transform.localRotation = Quaternion.identity; cam.fieldOfView = baseFov; }
            HideBodyArms(false);
        }

        // ------------------------------------------------------------------ quadro a quadro

        private bool Blocked()
        {
            if (pc == null || !pc.CanMove) return true;
            var hiding = PlayerHiding.Instance;
            return hiding != null && (hiding.IsHidden || hiding.IsTransitioning || hiding.IsCaptured);
        }

        private void Update()
        {
            if (cam == null || view == null) return;
            bool blocked = Blocked();
            bool hidden = PlayerHiding.Instance != null && PlayerHiding.Instance.IsHidden;
            view.gameObject.SetActive(!hidden);
            if (hud != null) hud.gameObject.SetActive(!blocked);

            var mouse = Mouse.current; var kb = Keyboard.current; var gp = Gamepad.current;
            bool fire = !blocked && ((mouse != null && mouse.leftButton.wasPressedThisFrame) || (gp != null && gp.rightTrigger.wasPressedThisFrame));
            bool aim = !blocked && !Reloading && (ForceSteady ?? ((mouse != null && mouse.rightButton.isPressed) || (gp != null && gp.leftTrigger.isPressed)));
            bool reload = !blocked && ((kb != null && kb.rKey.wasPressedThisFrame) || (gp != null && gp.buttonWest.wasPressedThisFrame));
            if (fire) TryFire();
            if (reload) StartReload();
            if (aim) Flash(1.5f);

            // tremor: ruído lento + respiração; firmar leva ~0,4 s para fazer efeito
            steady = Mathf.MoveTowards(steady, aim ? 1f : 0f, Time.deltaTime * 2.5f);
            float amp = pc != null && pc.IsRunning ? swayRunning : pc != null && pc.IsMoving ? swayMoving : swayIdle;
            amp = Mathf.Lerp(amp, swaySteady, steady) + kick * 1.6f;
            float t = Time.time * 0.55f;
            float sx = (Mathf.PerlinNoise(noiseSeed.x + t, 0.3f) - 0.5f) * 2f * amp + Mathf.Sin(Time.time * 1.7f) * amp * 0.15f;
            float sy = (Mathf.PerlinNoise(0.7f, noiseSeed.y + t) - 0.5f) * 2f * amp * 0.7f + Mathf.Sin(Time.time * 1.1f) * amp * 0.2f;
            // inexperiência: a mira passeia devagar (mesmo firmando), as mãos tremem fino e o cano cai ao apertar
            float wt = Time.time * 0.17f, wa = wander * Mathf.Lerp(1f, 0.6f, steady);
            sx += (Mathf.PerlinNoise(noiseSeed.x + 11f + wt, 4.1f) - 0.5f) * 2f * wa;
            sy += (Mathf.PerlinNoise(8.3f, noiseSeed.y + 5f + wt) - 0.5f) * 2f * wa * 0.8f;
            float fine = 0.22f + 0.25f * kick;
            sx += (Mathf.PerlinNoise(noiseSeed.x + Time.time * 9f, 1.7f) - 0.5f) * fine;
            sy += (Mathf.PerlinNoise(2.9f, noiseSeed.y + Time.time * 9f) - 0.5f) * fine;
            flinchP = Mathf.MoveTowards(flinchP, 0f, Time.deltaTime * (Squeezing ? 0f : 3.5f));
            flinchY = Mathf.MoveTowards(flinchY, 0f, Time.deltaTime * (Squeezing ? 0f : 3.5f));
            sy += flinchP; sx += flinchY;
            recoilP = Mathf.Lerp(recoilP, 0f, 1f - Mathf.Exp(-recoilRecover * Time.deltaTime));
            recoilY = Mathf.Lerp(recoilY, 0f, 1f - Mathf.Exp(-recoilRecover * Time.deltaTime));
            kick = Mathf.MoveTowards(kick, 0f, Time.deltaTime * 1.4f);
            cam.transform.localRotation = Quaternion.Euler(-recoilP + sy, recoilY + sx, 0f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, baseFov - 8f * steady, 1f - Mathf.Exp(-8f * Time.deltaTime));

            // a arma: mão direita, sobe para alinhar a mira ao firmar, salta no recuo, vira de lado recarregando
            float bob = pc != null && pc.IsMoving ? Mathf.Sin(Time.time * (pc.IsRunning ? 11f : 7f)) * (pc.IsRunning ? 0.012f : 0.006f) : 0f;
            Vector3 hip = new Vector3(0.12f, -0.07f, 0.34f), ads = new Vector3(0f, -0.0138f, 0.255f);
            Vector3 pos = Vector3.Lerp(hip, ads, steady) + new Vector3(bob * 0.5f, Mathf.Abs(bob), 0f) * (1f - steady * 0.7f)
                          + new Vector3(0f, recoilP * 0.002f, -recoilP * 0.005f);
            Quaternion rot = Quaternion.Euler(-recoilP * 2.4f, (-3.5f * (1f - steady)) - recoilY, -4f * (1f - steady));
            if (reloadTilt != 0f)
            {
                // recarregando: a arma vem para o centro, deitada, o cano para cima (ejetar) ou para baixo (municiar)
                pos = Vector3.Lerp(pos, new Vector3(0.05f, -0.085f, 0.32f), Mathf.Abs(Mathf.Sign(reloadTilt)));
                rot = Quaternion.Euler(-reloadTilt, -10f, -36f);
            }
            view.localPosition = Vector3.Lerp(view.localPosition, pos, 1f - Mathf.Exp(-14f * Time.deltaTime));
            view.localRotation = Quaternion.Slerp(view.localRotation, rot, 1f - Mathf.Exp(-12f * Time.deltaTime));

            // peças
            hammerA = Mathf.MoveTowards(hammerA, 0f, Time.deltaTime * 900f);
            triggerA = Mathf.MoveTowards(triggerA, 0f, Time.deltaTime * 110f);
            drumA = Mathf.MoveTowards(drumA, drumTarget, Time.deltaTime * 900f);
            Pose(pHammer, hammerA); Pose(pTrigger, triggerA); Pose(pDrum, drumA); Pose(pCrane, craneA);

            if (flash.enabled)
            {
                flashT -= Time.deltaTime;
                flash.intensity = Mathf.Max(0f, flashT / 0.06f) * 9f;
                if (flashT <= 0f) flash.enabled = false;
            }
            deaf = Mathf.MoveTowards(deaf, 0f, Time.deltaTime / 1.6f);
            if (earFilter != null) earFilter.cutoffFrequency = Mathf.Lerp(22000f, 900f, deaf * deaf);
            UpdateHud();
        }

        private void LateUpdate()
        {
            if (view == null || !view.gameObject.activeInHierarchy) return;
            // mão direita no cabo; braço resolvido depois de tudo (recuo incluso)
            if (rightHand != null && rear != null)
            {
                var grip = Find(model, "GripR");
                if (grip != null)
                {
                    Quaternion g = view.rotation;
                    rightHand.SetPositionAndRotation(grip.position + g * rightHandOffset,
                        g * Quaternion.Euler(rightHandEuler) * GripRotation());
                    rightArm?.Pose(Quaternion.identity, rightHand.position);
                }
            }
            if (leftHand != null && lighterHold != null)
            {
                leftHand.localPosition = leftHandOffset;
                leftHand.localRotation = Quaternion.Euler(leftHandEuler) * EscapeCar.WheelRotation(-1f);
                leftArm?.Pose(Quaternion.identity, leftHand.position);
            }
        }

        // ------------------------------------------------------------------ tiro

        public bool TryFire()
        {
            // 2026-12-12 (pedido): sem atraso — o tiro sai no clique
            if (Reloading || Time.time < nextShot) return false;
            Flash(4f);
            return FireNow();
        }

        private bool FireNow()
        {
            if (Loaded <= 0)
            {
                nextShot = Time.time + 0.35f;
                hammerA = 34f; triggerA = 20f;   // estalo seco: o cão cai numa câmara vazia
                if (dryClip != null) src.PlayOneShot(dryClip, 0.55f);
                return false;
            }
            nextShot = Time.time + cadence;
            Loaded--; spent++;
            hammerA = 0f; triggerA = 22f; drumTarget += 60f;   // o cão cai
            if (shotClip != null) src.PlayOneShot(shotClip, 0.7f);   // 1,0 estourava (tiros seguidos + cauda)
            flash.enabled = true; flashT = 0.06f;
            StartCoroutine(MuzzleFlash());
            Smoke(muzzle.position, view.forward, 1f);
            recoilP += recoilPitch * Mathf.Lerp(1f, 0.75f, steady);
            recoilY += UnityEngine.Random.Range(-recoilYaw, recoilYaw);
            kick = 1f;
            deaf = Mathf.Max(deaf, 0.75f);

            // bala: do centro da tela (a câmera já carrega o tremor), com um pouco de dispersão
            float sp = spread * Mathf.Lerp(1f, 0.4f, steady);
            Vector3 dir = cam.transform.rotation * Quaternion.Euler(UnityEngine.Random.Range(-sp, sp), UnityEngine.Random.Range(-sp, sp), 0f) * Vector3.forward;
            Ray ray = new Ray(cam.transform.position, dir);
            var hits = Physics.RaycastAll(ray, range, ~0, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(pc.transform)) continue;
                var hb = h.collider.GetComponent<CreatureHitbox>();
                if (hb != null && hb.Owner != null) { hb.Owner.ApplyHit(h.point, ray.direction); break; }
                if (h.collider.isTrigger) continue;
                Impact(h);
                break;
            }
            Fired?.Invoke(muzzle.position);
            return true;
        }

        public void StartReload()
        {
            if (Reloading || Loaded >= cylinder || reserve <= 0) return;
            StartCoroutine(ReloadRoutine());
        }

        private IEnumerator ReloadRoutine()
        {
            Reloading = true;
            Flash(6f);
            if (handlingClip != null) src.PlayOneShot(handlingClip, 0.95f);
            // 1) deita a arma e abre o tambor (às vezes ela não acha o ferrolho de primeira)
            reloadTilt = 8f;
            yield return new WaitForSeconds(0.3f);
            if (UnityEngine.Random.value < 0.35f)
            {
                kick = 0.5f;
                if (dryClip != null) src.PlayOneShot(dryClip, 0.25f);
                yield return new WaitForSeconds(0.45f);
            }
            for (float t = 0f; t < 0.26f; t += Time.deltaTime) { craneA = Mathf.SmoothStep(0f, 80f, t / 0.26f); yield return null; }
            craneA = 80f;
            // 2) cano para cima: a vareta empurra os estojos, que caem
            reloadTilt = 62f;
            yield return new WaitForSeconds(0.4f);
            DropCasings(Mathf.Min(cylinder, spent));
            int keep = Loaded;   // as que não foram disparadas saem também (vão de volta para o bolso)
            reserve += keep; Loaded = 0; spent = 0;
            yield return new WaitForSeconds(0.45f);
            // 3) cano para baixo: bala a bala, com as mãos tremendo — e uma pode escapar dos dedos
            reloadTilt = -38f;
            yield return new WaitForSeconds(0.35f);
            bool fumbled = false;
            while (Loaded < cylinder && reserve > 0)
            {
                yield return new WaitForSeconds(UnityEngine.Random.Range(0.34f, 0.52f));
                kick = Mathf.Max(kick, 0.15f);
                if (!fumbled && reserve > 1 && UnityEngine.Random.value < fumbleChance)
                {
                    fumbled = true;
                    reserve--;   // a bala cai no chão, no escuro: perdida
                    DropRound();
                    kick = 0.7f;
                    Fumbled?.Invoke();
                    yield return new WaitForSeconds(0.6f);
                    continue;
                }
                Loaded++; reserve--;
                if (tinkClips != null && tinkClips.Length > 0) src.PlayOneShot(tinkClips[Loaded % tinkClips.Length], 0.18f);
            }
            // 4) fecha com um tranco e volta a mirar
            yield return new WaitForSeconds(0.15f);
            reloadTilt = 8f;
            for (float t = 0f; t < 0.12f; t += Time.deltaTime) { craneA = Mathf.Lerp(80f, 0f, t / 0.12f); yield return null; }
            craneA = 0f; drumTarget = Mathf.Round(drumTarget / 60f) * 60f; drumA = drumTarget;
            if (dryClip != null) src.PlayOneShot(dryClip, 0.45f);
            kick = 0.4f;
            yield return new WaitForSeconds(0.18f);
            reloadTilt = 0f;
            Reloading = false;
            Flash(3f);
        }

        /// <summary>Uma bala escapa dos dedos e cai no chão (tilinta e rola para o escuro).</summary>
        private void DropRound()
        {
            if (casingTemplate == null || drum == null) return;
            var c = Instantiate(casingTemplate.gameObject);
            c.name = "BalaPerdida";
            c.SetActive(true);
            c.transform.SetPositionAndRotation(drum.position + view.right * 0.03f - view.up * 0.02f, drum.rotation * casingRel);
            var col = c.AddComponent<CapsuleCollider>(); col.radius = 0.005f; col.height = 0.038f; col.direction = 2;
            var rb = c.AddComponent<Rigidbody>();
            rb.mass = 0.01f; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearVelocity = view.right * 0.35f + view.forward * 0.15f + Vector3.down * 0.2f;
            rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 12f;
            Physics.IgnoreCollision(col, pc.GetComponent<Collider>() ?? col, true);
            var tk = c.AddComponent<CasingTink>(); tk.Clips = tinkClips;
            Destroy(c, 25f);
        }

        private void DropCasings(int count)
        {
            if (casingTemplate == null || drum == null || count <= 0) return;
            Vector3 axis = drum.rotation * pDrum.axis;   // eixo do tambor (para a frente)
            Vector3 perp = Vector3.Cross(axis, view.right).normalized;
            for (int i = 0; i < count; i++)
            {
                Vector3 off = Quaternion.AngleAxis(60f * i, axis) * perp * 0.0125f;
                var c = Instantiate(casingTemplate.gameObject);
                c.name = "EstojoVazio";
                c.SetActive(true);
                c.transform.SetPositionAndRotation(drum.position + off, drum.rotation * casingRel);
                foreach (var r in c.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                var col = c.AddComponent<CapsuleCollider>(); col.radius = 0.005f; col.height = 0.038f; col.direction = 2;
                var rb = c.AddComponent<Rigidbody>();
                rb.mass = 0.004f; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                rb.linearVelocity = -axis * UnityEngine.Random.Range(0.4f, 0.9f) + Vector3.down * 0.3f + UnityEngine.Random.insideUnitSphere * 0.25f;
                rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 18f;
                Physics.IgnoreCollision(col, pc.GetComponent<Collider>() ?? col, true);
                var tk = c.AddComponent<CasingTink>(); tk.Clips = tinkClips;
                Destroy(c, 25f);
            }
        }

        // ------------------------------------------------------------------ efeitos

        private IEnumerator MuzzleFlash()
        {
            if (flareMat == null && flameMat == null) yield break;
            var root = new GameObject("ClaraoBoca").transform;
            root.SetParent(muzzle, false);
            root.localPosition = Vector3.zero;
            root.rotation = Quaternion.LookRotation(view.forward, view.up) * Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            var quads = new List<GameObject>();
            void Q(Material m, Vector3 lp, Quaternion lr, Vector3 s)
            {
                if (m == null) return;
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(root, false);
                q.transform.localPosition = lp; q.transform.localRotation = lr; q.transform.localScale = s;
                var r = q.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                quads.Add(q);
            }
            float k = UnityEngine.Random.Range(0.85f, 1.25f);
            // estrela de frente (o que a câmera vê por trás da arma) + línguas de fogo cruzadas ao longo do cano
            Q(flareMat, new Vector3(0f, 0f, 0.02f), Quaternion.identity, Vector3.one * 0.16f * k);
            for (int i = 0; i < 3; i++)
                Q(flameMat, new Vector3(0f, 0f, 0.07f * k), Quaternion.Euler(0f, 90f, 60f * i), new Vector3(0.15f * k, 0.06f * k, 1f));
            yield return null;
            yield return null;
            foreach (var q in quads) if (q != null) q.transform.localScale *= 0.5f;
            yield return null;
            Destroy(root.gameObject);
        }

        private void Smoke(Vector3 pos, Vector3 dir, float amount)
        {
            if (smokeMat == null) return;
            var go = new GameObject("FumacaTiro");
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 1.2f; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.6f, 0.58f, 0.55f, 0.20f), new Color(0.75f, 0.73f, 0.7f, 0.32f));
            main.gravityModifier = -0.012f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            var em = ps.emission; em.rateOverTime = new ParticleSystem.MinMaxCurve(10f * amount, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(14 * amount)) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 16f; sh.radius = 0.01f;
            var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.limit = 0.07f; lim.dampen = 0.3f;
            var nz = ps.noise; nz.enabled = true; nz.strength = 0.05f; nz.frequency = 0.6f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                       new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.06f), new GradientAlphaKey(0.4f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = gr;
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 3.4f));
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = smokeMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            Destroy(go, 5f);
        }

        private static readonly string[] MetalWords = { "metal", "steel", "aco", "aço", "iron", "ferro", "tin", "chrome", "zinc", "grade", "door", "porta", "locker", "armario", "cabinet", "car", "interceptor" };

        private void Impact(RaycastHit h)
        {
            bool metal = false;
            var rend = h.collider.GetComponent<Renderer>() ?? h.collider.GetComponentInParent<Renderer>();
            string n = (h.collider.name + " " + (rend != null && rend.sharedMaterial != null ? rend.sharedMaterial.name : "")).ToLowerInvariant();
            foreach (var w in MetalWords) if (n.Contains(w)) { metal = true; break; }
            BulletHole(h.point, h.normal, h.collider.transform, metal);
            Debris(h.point, h.normal, metal);
        }

        private void Debris(Vector3 p, Vector3 n, bool metal)
        {
            var go = new GameObject(metal ? "Faiscas" : "Lascas");
            go.transform.SetPositionAndRotation(p + n * 0.01f, Quaternion.LookRotation(n));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.1f; main.loop = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 60;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = metal ? 55f : 35f; sh.radius = 0.005f;
            var em = ps.emission; em.rateOverTime = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (metal)
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.35f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.012f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.5f), new Color(1f, 0.6f, 0.25f));
                main.gravityModifier = 1.4f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)UnityEngine.Random.Range(14, 24)) });
                r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.03f; r.lengthScale = 1f;
                if (flareMat != null) r.sharedMaterial = flareMat;
                var l = new GameObject("FaiscaLuz").AddComponent<Light>();
                l.transform.SetParent(go.transform, false); l.type = LightType.Point; l.range = 2.2f; l.intensity = 2.5f; l.color = new Color(1f, 0.75f, 0.4f);
                Destroy(l.gameObject, 0.05f);
            }
            else
            {
                // poeira do reboco + lascas
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.10f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.52f, 0.47f, 0.35f), new Color(0.68f, 0.64f, 0.58f, 0.5f));
                main.gravityModifier = 0.25f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)18) });
                var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.limit = 0.25f; lim.dampen = 0.25f;
                var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
                var col = ps.colorOverLifetime; col.enabled = true;
                var gr = new Gradient();
                gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                           new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.5f, 0.4f), new GradientAlphaKey(0f, 1f) });
                col.color = gr;
                if (smokeMat != null) r.sharedMaterial = smokeMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                // lascas: pedacinhos escuros que caem quicando
                var chips = new GameObject("LascasDuras");
                chips.transform.SetPositionAndRotation(go.transform.position, go.transform.rotation);
                chips.transform.SetParent(go.transform, true);
                var cps = chips.AddComponent<ParticleSystem>();
                cps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var cm = cps.main;
                cm.duration = 0.1f; cm.loop = false; cm.simulationSpace = ParticleSystemSimulationSpace.World;
                cm.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
                cm.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
                cm.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.016f);
                cm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.42f, 0.4f, 0.37f), new Color(0.6f, 0.57f, 0.52f));
                cm.gravityModifier = 1.6f;
                var cem = cps.emission; cem.rateOverTime = 0f; cem.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)12) });
                var csh = cps.shape; csh.shapeType = ParticleSystemShapeType.Cone; csh.angle = 40f; csh.radius = 0.005f;
                var cc = cps.collision; cc.enabled = true; cc.type = ParticleSystemCollisionType.World; cc.bounce = 0.3f; cc.dampen = 0.5f; cc.lifetimeLoss = 0.2f;
                if (chipMat == null && Shader.Find("Universal Render Pipeline/Unlit") != null)
                { chipMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); chipMat.SetColor("_BaseColor", new Color(0.35f, 0.33f, 0.3f)); }
                if (chipMat != null) chips.GetComponent<ParticleSystemRenderer>().sharedMaterial = chipMat;
                cps.Play();
            }
            ps.Play();
            Destroy(go, 3f);
        }

        private readonly Queue<GameObject> holes = new Queue<GameObject>();

        private void BulletHole(Vector3 p, Vector3 n, Transform parent, bool metal)
        {
            if (holeMat == null) return;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = "Furo";
            q.transform.SetPositionAndRotation(p + n * 0.002f, Quaternion.LookRotation(-n) * Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f)));
            q.transform.localScale = Vector3.one * (metal ? UnityEngine.Random.Range(0.025f, 0.035f) : UnityEngine.Random.Range(0.05f, 0.08f));
            q.transform.SetParent(parent, true);
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = holeMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            holes.Enqueue(q);
            while (holes.Count > 40) { var o = holes.Dequeue(); if (o != null) Destroy(o); }
        }

        /// <summary>Furo de bala: núcleo negro, anel lascado e um halo de reboco esfarelado (com alfa recortado).</summary>
        private static Texture2D HoleTexture()
        {
            const int S = 128;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "FuroBala" };
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
                    float jag = (Mathf.PerlinNoise(a * 2.2f + 10f, 3f) - 0.5f) * 0.28f + (Mathf.PerlinNoise(x * 0.25f, y * 0.25f) - 0.5f) * 0.12f;
                    float r = d + jag;
                    Color c;
                    if (r < 0.16f) c = new Color(0.01f, 0.01f, 0.01f, 1f);
                    else if (r < 0.34f) { float k = Mathf.InverseLerp(0.16f, 0.34f, r); c = new Color(0.08f + 0.12f * k, 0.075f + 0.11f * k, 0.07f + 0.1f * k, 1f); }
                    else if (r < 0.85f)
                    {
                        float k = Mathf.InverseLerp(0.34f, 0.85f, r);
                        float speck = Mathf.PerlinNoise(x * 0.5f + 3f, y * 0.5f) > 0.45f + k * 0.35f ? 1f : 0f;
                        c = new Color(0.62f, 0.6f, 0.56f, speck * (1f - k));
                    }
                    else c = new Color(0f, 0f, 0f, 0f);
                    px[y * S + x] = c;
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        // ------------------------------------------------------------------ HUD

        private void Flash(float secs) => hudShowUntil = Mathf.Max(hudShowUntil, Time.time + secs);

        private static Sprite MakeSprite(int size, Func<float, float, float> alpha, string name)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = name };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha(dx, dy)));
                }
            t.SetPixels(px); t.Apply();
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private void BuildHud()
        {
            if (discSprite == null)
            {
                discSprite = MakeSprite(64, (x, y) => (1f - Mathf.Sqrt(x * x + y * y)) * 22f, "Disco");
                ringSprite = MakeSprite(128, (x, y) => { float d = Mathf.Sqrt(x * x + y * y); return Mathf.Min((1f - d) * 40f, (d - 0.9f) * 40f); }, "Anel");
                notchSprite = MakeSprite(32, (x, y) => (0.9f - Mathf.Abs(x) * 1.6f - (1f - (y + 1f) * 0.5f)) * 8f, "Seta");
                roundSprite = MakeSprite(32, (x, y) => Mathf.Min((0.42f - Mathf.Abs(x)) * 30f, y < 0.35f ? 1f : (1f - Mathf.Sqrt((x / 0.42f) * (x / 0.42f) + ((y - 0.35f) / 0.6f) * ((y - 0.35f) / 0.6f))) * 12f), "Bala");
            }
            var cgo = new GameObject("HUD_Revolver");
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 40;
            var sc = cgo.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
            hud = cgo.GetComponent<RectTransform>();
            hudGroup = cgo.AddComponent<CanvasGroup>(); hudGroup.alpha = 0f; hudGroup.blocksRaycasts = false; hudGroup.interactable = false;

            dot = Img(hud, "Ponto", discSprite, new Vector2(5f, 5f), new Color(1f, 1f, 1f, 0.75f));
            Anchor(dot.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero);

            // canto inferior direito: o tambor visto de trás + reserva
            var box = new GameObject("Municao", typeof(RectTransform)).GetComponent<RectTransform>();
            box.SetParent(hud, false); Anchor(box, new Vector2(1f, 0f), new Vector2(-150f, 120f)); box.sizeDelta = new Vector2(220f, 160f);
            drumUi = new GameObject("Tambor", typeof(RectTransform)).GetComponent<RectTransform>();
            drumUi.SetParent(box, false); drumUi.anchoredPosition = new Vector2(-30f, 0f); drumUi.sizeDelta = new Vector2(112f, 112f);
            Img(drumUi, "Corpo", discSprite, new Vector2(112f, 112f), new Color(0.06f, 0.065f, 0.07f, 0.78f));
            Img(drumUi, "Borda", ringSprite, new Vector2(114f, 114f), new Color(0.55f, 0.56f, 0.58f, 0.55f));
            Img(drumUi, "Pino", discSprite, new Vector2(14f, 14f), new Color(0.35f, 0.36f, 0.38f, 0.9f));
            chamberHole = new Image[cylinder]; chamberFill = new Image[cylinder]; chamberPrimer = new Image[cylinder];
            for (int i = 0; i < cylinder; i++)
            {
                float a = Mathf.PI * 0.5f + i * Mathf.PI * 2f / cylinder;
                var at = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 33f;
                chamberHole[i] = Img(drumUi, "Camara" + i, discSprite, new Vector2(28f, 28f), new Color(0.01f, 0.01f, 0.012f, 0.95f));
                chamberHole[i].rectTransform.anchoredPosition = at;
                chamberFill[i] = Img(drumUi, "Culote" + i, discSprite, new Vector2(26f, 26f), new Color(0.86f, 0.66f, 0.32f, 1f));
                chamberFill[i].rectTransform.anchoredPosition = at;
                chamberPrimer[i] = Img(drumUi, "Espoleta" + i, discSprite, new Vector2(10f, 10f), new Color(0.78f, 0.74f, 0.68f, 1f));
                chamberPrimer[i].rectTransform.anchoredPosition = at;
            }
            var notch = Img(box, "ProximaCamara", notchSprite, new Vector2(14f, 12f), new Color(0.9f, 0.9f, 0.88f, 0.8f));
            notch.rectTransform.anchoredPosition = new Vector2(-30f, 66f);

            var theme = MenuTheme.Load();
            TMP_FontAsset font = theme != null ? theme.typewriterFont : null;
            var bullet = Img(box, "IconeBala", roundSprite, new Vector2(12f, 28f), new Color(0.86f, 0.66f, 0.32f, 0.95f));
            bullet.rectTransform.anchoredPosition = new Vector2(48f, -2f);
            reserveText = Txt(box, "Reserva", font, 30f, new Vector2(88f, -2f), TextAlignmentOptions.Left);
            promptText = Txt(box, "Aviso", font, 20f, new Vector2(-10f, -80f), TextAlignmentOptions.Center);
            promptText.rectTransform.sizeDelta = new Vector2(320f, 30f);
        }

        private static void Anchor(RectTransform r, Vector2 a, Vector2 pos) { r.anchorMin = r.anchorMax = a; r.anchoredPosition = pos; }

        private static Image Img(RectTransform parent, string n, Sprite s, Vector2 size, Color c)
        {
            var go = new GameObject(n, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = s; img.color = c; img.raycastTarget = false;
            img.rectTransform.sizeDelta = size;
            return img;
        }

        private static TMP_Text Txt(RectTransform parent, string n, TMP_FontAsset font, float size, Vector2 pos, TextAlignmentOptions align)
        {
            var go = new GameObject(n, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.fontSize = size; t.alignment = align; t.color = new Color(0.9f, 0.89f, 0.85f, 1f); t.raycastTarget = false;
            t.rectTransform.sizeDelta = new Vector2(120f, 40f);
            t.rectTransform.anchoredPosition = pos;
            return t;
        }

        private void UpdateHud()
        {
            if (hudGroup == null) return;
            if (Loaded != shownLoaded) { shownLoaded = Loaded; Flash(3f); }
            bool low = Loaded <= 1;
            float target = Time.time < hudShowUntil || low || Reloading ? 1f : 0.42f;
            hudGroup.alpha = Mathf.MoveTowards(hudGroup.alpha, target, Time.deltaTime * (target > hudGroup.alpha ? 6f : 0.8f));
            // o tambor do HUD gira junto com o de verdade (a câmara de cima é a próxima a disparar)
            drumUiAngle = Mathf.MoveTowards(drumUiAngle, -drumTarget, Time.deltaTime * 700f);
            drumUi.localRotation = Quaternion.Euler(0f, 0f, drumUiAngle);
            int firedSteps = Mathf.RoundToInt(drumTarget / 60f);
            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 6f);
            for (int i = 0; i < cylinder; i++)
            {
                // câmara i (no anel do HUD) contém bala se está entre as próximas "Loaded" a partir do topo
                int rel = ((i - firedSteps) % cylinder + cylinder) % cylinder;
                bool full = Reloading ? i < Loaded : rel < Loaded;
                chamberFill[i].enabled = full; chamberPrimer[i].enabled = full;
                bool spentHere = !full && !Reloading && rel >= Loaded && rel < Loaded + spent;
                chamberHole[i].color = spentHere ? new Color(0.3f, 0.22f, 0.1f, 0.95f) : new Color(0.01f, 0.01f, 0.012f, 0.95f);
                chamberFill[i].color = low && !Reloading ? new Color(0.95f, 0.35f * pulse + 0.2f, 0.2f, 1f) : new Color(0.86f, 0.66f, 0.32f, 1f);
            }
            reserveText.text = "× " + reserve;
            reserveText.color = reserve == 0 ? new Color(0.85f, 0.3f, 0.25f, 1f) : new Color(0.9f, 0.89f, 0.85f, 1f);
            string prompt = "";
            if (Reloading) prompt = "RECARREGANDO";
            else if (Loaded == 0 && reserve > 0) prompt = "[R]  RECARREGAR";
            else if (Loaded == 0) prompt = "SEM MUNIÇÃO";
            else if (Loaded <= 1 && reserve > 0) prompt = "[R]  RECARREGAR";
            promptText.text = prompt;
            promptText.color = new Color(0.92f, 0.9f, 0.86f, Reloading ? 0.8f : pulse);
            dot.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.7f, 0f, steady));
        }
    }

    /// <summary>Estojo vazio: tilinta quando bate no chão (as duas primeiras vezes).</summary>
    public sealed class CasingTink : MonoBehaviour
    {
        public AudioClip[] Clips;
        private int n;
        private void OnCollisionEnter(Collision c)
        {
            if (n >= 2 || Clips == null || Clips.Length == 0 || c.relativeVelocity.magnitude < 0.3f) return;
            n++;
            var go = new GameObject("Tilinto");
            go.transform.position = transform.position;
            var s = go.AddComponent<AudioSource>();
            s.spatialBlend = 1f; s.minDistance = 0.5f; s.maxDistance = 8f; s.rolloffMode = AudioRolloffMode.Linear;
            s.pitch = UnityEngine.Random.Range(1.5f, 1.9f); s.volume = n == 1 ? 0.35f : 0.18f;
            s.clip = Clips[UnityEngine.Random.Range(0, Clips.Length)]; s.Play();
            Destroy(go, 2f);
        }
    }
}
