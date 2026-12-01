using System.Collections;
using TheDelivery.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TheDelivery.Act6
{
    /// <summary>
    /// O CARRO DIRIGÍVEL DO ATO 6 (2026-12-01). O mesmo carro do cais (Tocus), agora com física de arcade:
    /// suspensão por 4 raios (um por roda), tração nas rodas de trás, aderência lateral por roda (as da frente viram
    /// com A/D) e velocidade máxima de ~50 km/h. A Clear vai sentada no banco: a câmera fica nos olhos do motorista e o
    /// mouse olha em volta (limitado). A GASOLINA é o tempo de motor ligado (<see cref="fuelSeconds"/>, 4 min): nos
    /// últimos 15 s o motor engasga (a força falha e o som cai) e então morre — o carro desliza até parar. Um
    /// marcador pequeno de combustível fica no canto da tela (ponteiro + luz da reserva).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class DrivableCar : MonoBehaviour
    {
        [Header("Carro")]
        [SerializeField] private Transform seat;
        [SerializeField] private Light[] headlights;
        [SerializeField] private float mass = 1250f;
        [SerializeField] private float engineForce = 6200f;
        [SerializeField] private float brakeForce = 11000f;
        [SerializeField] private float maxSpeed = 14f;          // ~50 km/h
        [SerializeField] private float maxReverse = 4f;
        [SerializeField] private float maxSteer = 30f;           // graus, devagar
        [SerializeField] private float minSteer = 11f;           // graus, na velocidade máxima
        [SerializeField] private float grip = 7f;                // 1/s — quanto da derrapagem lateral é corrigida
        [Header("Suspensão")]
        [SerializeField] private Vector2 wheelHalfTrack = new Vector2(0.72f, 1.32f);
        [SerializeField] private float rayHeight = 0.6f;
        [SerializeField] private float suspensionLength = 0.7f;
        [SerializeField] private float spring = 32000f;
        [SerializeField] private float damper = 2600f;
        [Header("Gasolina")]
        [Tooltip("Tempo de motor ligado até a gasolina acabar (s). O usuário pediu no máximo 4 minutos.")]
        [SerializeField] private float fuelSeconds = 240f;
        [SerializeField] private float sputterSeconds = 15f;
        [Header("Som")]
        [SerializeField] private AudioSource engine;
        [SerializeField] private AudioClip engineLoop, starter;
        [Header("Olhar (mouse)")]
        [SerializeField] private float lookSensitivity = 0.09f;
        [SerializeField] private Vector2 yawLimit = new Vector2(-110f, 110f);
        [SerializeField] private Vector2 pitchLimit = new Vector2(-35f, 45f);

        private Rigidbody rb;
        private readonly Vector3[] wheelLocal = new Vector3[4];
        private readonly float[] lastComp = new float[4];
        private PlayerController driver;
        private float lookYaw, lookPitch, steerSmoothed;
        private float fuelUsed;
        private bool engineOn;
        private RectTransform needle; private Image reserveLamp; private GameObject gauge;

        /// <summary>Entrada externa (demos/roteiro): x = esterço −1..1, y = acelerador −1..1. Null = teclado/controle.</summary>
        public Vector2? ScriptedInput { get; set; }
        public bool EngineOn => engineOn;
        public bool OutOfFuel { get; private set; }
        public float Speed => rb != null ? rb.linearVelocity.magnitude : 0f;
        public float ForwardSpeed => rb != null ? Vector3.Dot(rb.linearVelocity, transform.forward) : 0f;
        public float FuelLeft01 => Mathf.Clamp01(1f - fuelUsed / Mathf.Max(1f, fuelSeconds));
        public float FuelSecondsLeft => Mathf.Max(0f, fuelSeconds - fuelUsed);
        public bool OnReserve => FuelSecondsLeft < 60f;
        public PlayerController Driver => driver;
        /// <summary>Testes: encurta a gasolina.</summary>
        public float FuelSeconds { get => fuelSeconds; set => fuelSeconds = value; }

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.mass = mass; rb.linearDamping = 0.05f; rb.angularDamping = 1.2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.centerOfMass = new Vector3(0f, 0.35f, 0.1f);
            wheelLocal[0] = new Vector3(-wheelHalfTrack.x, rayHeight, wheelHalfTrack.y);   // FL
            wheelLocal[1] = new Vector3(wheelHalfTrack.x, rayHeight, wheelHalfTrack.y);    // FR
            wheelLocal[2] = new Vector3(-wheelHalfTrack.x, rayHeight, -wheelHalfTrack.y);  // RL
            wheelLocal[3] = new Vector3(wheelHalfTrack.x, rayHeight, -wheelHalfTrack.y);   // RR
        }

        // ------------------------------------------------------------------ motorista
        /// <summary>Senta a Clear no banco (sem animação: o Ato 6 começa com ela já dirigindo).</summary>
        public void SeatDriver(PlayerController pc)
        {
            driver = pc;
            var cc = pc.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false;
            pc.CanMove = false; pc.CanLookOverride = false;
            pc.transform.SetParent(transform, true);
            pc.transform.localRotation = Quaternion.identity;
            pc.transform.position = seat.position - transform.up * pc.EyeHeight;
            var head = pc.CameraHolder;
            head.localPosition = new Vector3(0f, pc.EyeHeight, 0f); head.localRotation = Quaternion.identity;
            lookYaw = 0f; lookPitch = 6f;
            var body = pc.GetComponentInChildren<FirstPersonBody>(true); if (body != null) body.gameObject.SetActive(false);
            var cam = head.GetComponentInChildren<Camera>(); if (cam != null) cam.nearClipPlane = Mathf.Min(cam.nearClipPlane, 0.05f);
            BuildGauge();
        }

        /// <summary>A Clear desce do carro (pela porta do motorista) e volta a andar.</summary>
        public IEnumerator ExitDriver()
        {
            if (driver == null) yield break;
            var pc = driver; driver = null;
            var head = pc.CameraHolder;
            // vira o olhar para a porta, levanta e sai
            Vector3 outside = transform.TransformPoint(new Vector3(-1.7f, 0f, 0.2f));
            if (Physics.Raycast(outside + Vector3.up * 3f, Vector3.down, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore)) outside = hit.point;
            Quaternion fromRot = head.rotation; Vector3 fromPos = head.position;
            Vector3 toPos = outside + Vector3.up * pc.StandEyeHeight;
            Quaternion toRot = Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, Vector3.up));
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / 1.6f);
                head.SetPositionAndRotation(Vector3.Lerp(fromPos, toPos, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.15f, Quaternion.Slerp(fromRot, toRot, u));
                yield return null;
            }
            pc.transform.SetParent(null, true);
            pc.transform.SetPositionAndRotation(outside, Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, Vector3.up)));
            head.localPosition = new Vector3(0f, pc.StandEyeHeight, 0f); head.localRotation = Quaternion.identity;
            var cc = pc.GetComponent<CharacterController>(); if (cc != null) cc.enabled = true;
            var body = pc.GetComponentInChildren<FirstPersonBody>(true); if (body != null) body.gameObject.SetActive(true);
            pc.SyncCameraState(0f, pc.StandEyeHeight);
            pc.CanMove = true;
            if (gauge != null) gauge.SetActive(false);
        }

        // ------------------------------------------------------------------ motor
        public void StartEngine(bool withStarter = false)
        {
            engineOn = true; OutOfFuel = false;
            if (engine != null)
            {
                if (withStarter && starter != null) engine.PlayOneShot(starter, 0.8f);
                engine.clip = engineLoop; engine.loop = true; engine.volume = 0.55f; engine.Play();
            }
            foreach (var l in headlights) if (l != null) l.enabled = true;
        }

        private void KillEngine()
        {
            engineOn = false; OutOfFuel = true;
            if (engine != null) StartCoroutine(FadeEngine());
        }

        private IEnumerator FadeEngine()
        {
            float v0 = engine.volume, p0 = engine.pitch;
            for (float t = 0f; t < 1.2f; t += Time.deltaTime) { engine.volume = Mathf.Lerp(v0, 0f, t / 1.2f); engine.pitch = Mathf.Lerp(p0, 0.45f, t / 1.2f); yield return null; }
            engine.Stop(); engine.pitch = 1f;
        }

        // ------------------------------------------------------------------ física
        private float sputterMul = 1f, sputterTimer;

        private void FixedUpdate()
        {
            Vector2 input = ReadInput();
            float throttle = input.y, steerIn = input.x;
            float dt = Time.fixedDeltaTime;

            if (engineOn)
            {
                fuelUsed += dt;
                float left = fuelSeconds - fuelUsed;
                if (left <= sputterSeconds)
                {
                    // engasgos: a força cai a quase nada por instantes, cada vez mais longos
                    sputterTimer -= dt;
                    if (sputterTimer <= 0f)
                    {
                        float severity = 1f - Mathf.Clamp01(left / sputterSeconds);
                        bool cough = Random.value < 0.35f + 0.5f * severity;
                        sputterMul = cough ? Random.Range(0f, 0.25f) : Random.Range(0.7f, 1f);
                        sputterTimer = cough ? Random.Range(0.15f, 0.45f + severity) : Random.Range(0.3f, 1.2f - severity * 0.8f);
                    }
                }
                else sputterMul = 1f;
                if (left <= 0f) KillEngine();
            }
            float power = engineOn ? sputterMul : 0f;

            float fwd = ForwardSpeed;
            float speed01 = Mathf.Clamp01(Mathf.Abs(fwd) / maxSpeed);
            float steerMax = Mathf.Lerp(maxSteer, minSteer, speed01);
            steerSmoothed = Mathf.MoveTowards(steerSmoothed, steerIn * steerMax, 90f * dt);

            Vector3 up = transform.up;
            int grounded = 0;
            for (int i = 0; i < 4; i++)
            {
                Vector3 origin = transform.TransformPoint(wheelLocal[i]);
                if (!Physics.Raycast(origin, -up, out var hit, suspensionLength, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.rigidbody == rb)
                { lastComp[i] = 0f; continue; }
                grounded++;
                float comp = suspensionLength - hit.distance;
                float compVel = (comp - lastComp[i]) / dt; lastComp[i] = comp;
                rb.AddForceAtPosition(up * (spring * comp + damper * compVel), origin);

                bool front = i < 2;
                Vector3 wheelFwd = front ? Quaternion.AngleAxis(steerSmoothed, up) * transform.forward : transform.forward;
                wheelFwd = Vector3.ProjectOnPlane(wheelFwd, hit.normal).normalized;
                Vector3 wheelRight = Vector3.Cross(hit.normal, wheelFwd);
                Vector3 v = rb.GetPointVelocity(hit.point);
                float vLat = Vector3.Dot(v, wheelRight), vLong = Vector3.Dot(v, wheelFwd);
                // aderência lateral (o carro não escorrega de lado) e rolamento
                rb.AddForceAtPosition(-wheelRight * vLat * grip * mass * 0.25f, hit.point);
                rb.AddForceAtPosition(-wheelFwd * vLong * 0.25f * mass * 0.25f, hit.point);
                // tração atrás; freio em todas
                if (!front && power > 0f)
                {
                    if (throttle > 0f && fwd < maxSpeed) rb.AddForceAtPosition(wheelFwd * throttle * engineForce * 0.5f * power, hit.point);
                    if (throttle < 0f && fwd < 0.5f && fwd > -maxReverse) rb.AddForceAtPosition(wheelFwd * throttle * engineForce * 0.3f * power, hit.point);
                }
                if (throttle < 0f && fwd > 0.5f) rb.AddForceAtPosition(-wheelFwd * Mathf.Sign(vLong) * Mathf.Min(brakeForce * 0.25f, Mathf.Abs(vLong) * mass * 2f), hit.point);
                if (!engineOn && Mathf.Abs(vLong) > 0.05f) rb.AddForceAtPosition(-wheelFwd * Mathf.Sign(vLong) * mass * 0.6f, hit.point);   // sem motor: freio-motor até parar
            }
            if (grounded == 0) rb.AddForce(Vector3.down * mass * 4f);   // não decola em lombadas
        }

        private Vector2 ReadInput()
        {
            if (ScriptedInput.HasValue) return ScriptedInput.Value;
            if (driver == null) return Vector2.zero;
            Vector2 v = Vector2.zero;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) v.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) v.x -= 1f;
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                v.x += pad.leftStick.x.ReadValue();
                v.y += pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
            }
            return Vector2.ClampMagnitude(v, 1.4f);
        }

        private void Update()
        {
            if (engine != null && engineOn)
            {
                float s = Mathf.Clamp01(Mathf.Abs(ForwardSpeed) / maxSpeed);
                engine.pitch = Mathf.Lerp(0.75f, 1.45f, s) * Mathf.Lerp(0.6f, 1f, sputterMul);
                engine.volume = Mathf.Lerp(0.42f, 0.7f, s) * Mathf.Lerp(0.35f, 1f, sputterMul);
            }
            if (gauge != null && gauge.activeSelf)
            {
                needle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-60f, 60f, FuelLeft01));
                bool blink = OnReserve && (Time.time % 1.2f) < 0.7f;
                reserveLamp.color = new Color(1f, 0.62f, 0.1f, OnReserve ? (blink ? 0.95f : 0.25f) : 0.08f);
            }
        }

        private void LateUpdate()
        {
            if (driver == null) return;
            var head = driver.CameraHolder;
            var mouse = Mouse.current;
            if (mouse != null && Time.timeScale > 0f && !TheDelivery.UI.PauseMenu.IsPaused)
            {
                Vector2 d = mouse.delta.ReadValue();
                lookYaw = Mathf.Clamp(lookYaw + d.x * lookSensitivity, yawLimit.x, yawLimit.y);
                lookPitch = Mathf.Clamp(lookPitch - d.y * lookSensitivity, pitchLimit.x, pitchLimit.y);
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 r = pad.rightStick.ReadValue();
                lookYaw = Mathf.Clamp(lookYaw + r.x * 120f * Time.deltaTime, yawLimit.x, yawLimit.y);
                lookPitch = Mathf.Clamp(lookPitch - r.y * 90f * Time.deltaTime, pitchLimit.x, pitchLimit.y);
            }
            driver.transform.SetPositionAndRotation(seat.position - transform.up * driver.EyeHeight, transform.rotation);
            head.localPosition = new Vector3(0f, driver.EyeHeight, 0f);
            head.localRotation = Quaternion.Euler(lookPitch, lookYaw, 0f);
        }

        // ------------------------------------------------------------------ marcador de gasolina
        private void BuildGauge()
        {
            if (gauge != null) { gauge.SetActive(true); return; }
            gauge = new GameObject("MarcadorGasolina", typeof(RectTransform));
            var canvas = gauge.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 20;
            var scaler = gauge.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
            Image Img(string n, Transform p, Color c, Vector2 pos, Vector2 size, Vector2 pivot)
            {
                var go = new GameObject(n, typeof(RectTransform), typeof(Image)); go.transform.SetParent(p, false);
                var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f); rt.pivot = pivot;
                rt.anchoredPosition = pos; rt.sizeDelta = size; var im = go.GetComponent<Image>(); im.color = c; im.raycastTarget = false; return im;
            }
            var dial = Img("Mostrador", gauge.transform, new Color(0f, 0f, 0f, 0.45f), new Vector2(150f, 90f), new Vector2(170f, 90f), new Vector2(0.5f, 0f));
            Img("E", dial.transform, new Color(0.85f, 0.2f, 0.15f, 0.9f), new Vector2(14f, 10f), new Vector2(18f, 6f), new Vector2(0f, 0f));
            Img("F", dial.transform, new Color(0.9f, 0.9f, 0.9f, 0.9f), new Vector2(138f, 10f), new Vector2(18f, 6f), new Vector2(0f, 0f));
            var n = Img("Ponteiro", dial.transform, new Color(1f, 0.55f, 0.12f, 0.95f), new Vector2(85f, 8f), new Vector2(4f, 70f), new Vector2(0.5f, 0f));
            needle = n.rectTransform;
            reserveLamp = Img("Reserva", dial.transform, new Color(1f, 0.62f, 0.1f, 0.08f), new Vector2(76f, 34f), new Vector2(18f, 18f), new Vector2(0f, 0f));
        }
    }
}
