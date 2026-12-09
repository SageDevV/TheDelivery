using System;
using TheDelivery.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TheDelivery.Act7
{
    /// <summary>
    /// ATO 7 — O REVÓLVER .38 EM PRIMEIRA PESSOA. Botão esquerdo atira (cadência de revólver de ação dupla),
    /// botão direito firma a mira (menos tremor, leve zoom), R recarrega. A mira treme de verdade: o tremor é aplicado
    /// na própria câmera (o ponto no centro da tela vai junto), maior andando/correndo e logo depois de cada tiro.
    /// Recuo: a câmera e a arma saltam para cima e voltam. A bala é um raycast do centro da tela; acertar a
    /// <see cref="CreatureHitbox"/> passa o golpe para a <see cref="CreatureHealth"/>.
    /// </summary>
    public sealed class PlayerGun : MonoBehaviour
    {
        [Header("Tiro")]
        [SerializeField] private float cadence = 0.72f;
        [SerializeField] private int cylinder = 6;
        [SerializeField] private int reserve = 18;
        [SerializeField] private float reloadSeconds = 2.3f;
        [SerializeField] private float range = 60f;

        [Header("Mira instável (graus)")]
        [SerializeField] private float swayIdle = 1.3f;
        [SerializeField] private float swayMoving = 2.6f;
        [SerializeField] private float swayRunning = 4.2f;
        [SerializeField] private float swaySteady = 0.35f;
        [SerializeField] private float spread = 0.6f;

        [Header("Recuo")]
        [SerializeField] private float recoilPitch = 7.5f;
        [SerializeField] private float recoilYaw = 2.2f;
        [SerializeField] private float recoilRecover = 7f;

        public int Loaded { get; private set; }
        public int Reserve => reserve;
        public bool Reloading { get; private set; }
        /// <summary>Disparou (posição da arma) — o diretor avisa o Lenin do barulho.</summary>
        public event Action<Vector3> Fired;

        private PlayerController pc;
        private Camera cam;
        private Transform view;     // raiz do modelo na mão
        private Transform muzzle;
        private Light flash;
        private AudioSource src;
        private AudioClip shotClip, handlingClip, dryClip;
        private float nextShot, steady, recoilP, recoilY, kick, reloadEnd, flashT;
        private float baseFov;
        private Vector2 noiseSeed;
        private Material holeMat;
        private RectTransform hud;
        private Image dot;
        private Image[] pips;

        public static PlayerGun Equip(PlayerController player, GameObject worldModel, AudioClip shot, AudioClip handling)
        {
            var cam = player.GetComponentInChildren<Camera>();
            if (cam == null) cam = Camera.main;
            var gun = player.gameObject.GetComponent<PlayerGun>() ?? player.gameObject.AddComponent<PlayerGun>();
            gun.Setup(player, cam, worldModel, shot, handling);
            return gun;
        }

        private void Setup(PlayerController player, Camera camera, GameObject worldModel, AudioClip shot, AudioClip handling)
        {
            pc = player; cam = camera; shotClip = shot; handlingClip = handling;
            Loaded = cylinder;
            baseFov = cam.fieldOfView;
            noiseSeed = new Vector2(UnityEngine.Random.value * 100f, UnityEngine.Random.value * 100f);

            // modelo na mão: cópia da malha do revólver do armário
            var root = new GameObject("RevolverNaMao").transform;
            root.SetParent(cam.transform, false);
            view = root;
            var model = new GameObject("Modelo");
            model.transform.SetParent(root, false);
            var srcMf = worldModel != null ? worldModel.GetComponentInChildren<MeshFilter>(true) : null;
            var srcMr = worldModel != null ? worldModel.GetComponentInChildren<MeshRenderer>(true) : null;
            float barrelEnd = 0.2f;
            if (srcMf != null)
            {
                model.AddComponent<MeshFilter>().sharedMesh = srcMf.sharedMesh;
                var mr = model.AddComponent<MeshRenderer>();
                mr.sharedMaterials = srcMr != null ? srcMr.sharedMaterials : new Material[0];
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                barrelEnd = srcMf.sharedMesh.bounds.max.z;
            }
            model.transform.localScale = Vector3.one * 1.05f;
            muzzle = new GameObject("Boca").transform;
            muzzle.SetParent(model.transform, false);
            muzzle.localPosition = new Vector3(0f, 0.01f, barrelEnd + 0.02f);

            var fl = new GameObject("Clarao");
            fl.transform.SetParent(muzzle, false);
            flash = fl.AddComponent<Light>();
            flash.type = LightType.Point; flash.range = 9f; flash.intensity = 0f; flash.color = new Color(1f, 0.78f, 0.45f);
            flash.shadows = LightShadows.None; flash.enabled = false;

            src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 0f;

            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit != null) { holeMat = new Material(unlit); holeMat.SetColor("_BaseColor", new Color(0.03f, 0.03f, 0.03f)); }

            BuildHud();
            view.localPosition = new Vector3(0.20f, -0.32f, 0.30f);   // entra subindo
            view.localRotation = Quaternion.Euler(25f, 0f, 0f);
            if (handlingClip != null) src.PlayOneShot(handlingClip, 0.9f);
        }

        private void BuildHud()
        {
            var cgo = new GameObject("HUD_Revolver");
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 40;
            cgo.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            hud = cgo.GetComponent<RectTransform>();
            dot = NewImage(hud, "Ponto", new Vector2(5f, 5f), new Color(1f, 1f, 1f, 0.8f));
            dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            dot.rectTransform.anchoredPosition = Vector2.zero;
            pips = new Image[cylinder];
            for (int i = 0; i < cylinder; i++)
            {
                var p = NewImage(hud, "Bala" + i, new Vector2(7f, 16f), new Color(0.85f, 0.75f, 0.5f, 0.85f));
                p.rectTransform.anchorMin = p.rectTransform.anchorMax = new Vector2(1f, 0f);
                p.rectTransform.anchoredPosition = new Vector2(-40f - i * 12f, 36f);
                pips[i] = p;
            }
        }

        private static Image NewImage(RectTransform parent, string n, Vector2 size, Color c)
        {
            var go = new GameObject(n, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = c; img.raycastTarget = false;
            img.rectTransform.sizeDelta = size;
            return img;
        }

        private void OnDestroy()
        {
            if (view != null) Destroy(view.gameObject);
            if (hud != null) Destroy(hud.gameObject);
            if (cam != null) { cam.transform.localRotation = Quaternion.identity; cam.fieldOfView = baseFov; }
        }

        // ------------------------------------------------------------------ entrada (também usada pelo vídeo de demonstração)

        /// <summary>Firmar a mira (botão direito). Lido do mouse/gamepad; o vídeo de demo pode forçar.</summary>
        public bool? ForceSteady { get; set; }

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
            view.gameObject.SetActive(!(PlayerHiding.Instance != null && PlayerHiding.Instance.IsHidden));
            if (hud != null) hud.gameObject.SetActive(!blocked);

            var mouse = Mouse.current; var kb = Keyboard.current; var gp = Gamepad.current;
            bool fire = !blocked && ((mouse != null && mouse.leftButton.wasPressedThisFrame) || (gp != null && gp.rightTrigger.wasPressedThisFrame));
            bool aim = !blocked && (ForceSteady ?? ((mouse != null && mouse.rightButton.isPressed) || (gp != null && gp.leftTrigger.isPressed)));
            bool reload = !blocked && ((kb != null && kb.rKey.wasPressedThisFrame) || (gp != null && gp.buttonWest.wasPressedThisFrame));

            if (fire) TryFire();
            if (reload) StartReload();
            if (Reloading && Time.time >= reloadEnd) FinishReload();

            // tremor: ruído lento + respiração; firmar leva ~0,4 s para fazer efeito
            steady = Mathf.MoveTowards(steady, aim ? 1f : 0f, Time.deltaTime * 2.5f);
            float amp = pc != null && pc.IsRunning ? swayRunning : pc != null && pc.IsMoving ? swayMoving : swayIdle;
            amp = Mathf.Lerp(amp, swaySteady, steady) + kick * 1.6f;
            float t = Time.time * 0.55f;
            float sx = (Mathf.PerlinNoise(noiseSeed.x + t, 0.3f) - 0.5f) * 2f * amp + Mathf.Sin(Time.time * 1.7f) * amp * 0.15f;
            float sy = (Mathf.PerlinNoise(0.7f, noiseSeed.y + t) - 0.5f) * 2f * amp * 0.7f + Mathf.Sin(Time.time * 1.1f) * amp * 0.2f;

            recoilP = Mathf.Lerp(recoilP, 0f, 1f - Mathf.Exp(-recoilRecover * Time.deltaTime));
            recoilY = Mathf.Lerp(recoilY, 0f, 1f - Mathf.Exp(-recoilRecover * Time.deltaTime));
            kick = Mathf.MoveTowards(kick, 0f, Time.deltaTime * 1.4f);
            cam.transform.localRotation = Quaternion.Euler(-recoilP + sy, recoilY + sx, 0f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, baseFov - 7f * steady, 1f - Mathf.Exp(-8f * Time.deltaTime));

            // a arma: mão direita, sobe para o centro ao firmar, salta no recuo, desce recarregando
            Vector3 hip = new Vector3(0.17f, -0.17f, 0.36f), ads = new Vector3(0.035f, -0.115f, 0.33f);
            Vector3 pos = Vector3.Lerp(hip, ads, steady) + new Vector3(0f, recoilP * 0.004f, -recoilP * 0.006f);
            Quaternion rot = Quaternion.Euler(-recoilP * 2.2f + (Reloading ? 35f : 0f), -2f * (1f - steady) - recoilY, Reloading ? -25f : 0f);
            if (Reloading) pos += new Vector3(-0.04f, -0.06f, 0f);
            view.localPosition = Vector3.Lerp(view.localPosition, pos, 1f - Mathf.Exp(-14f * Time.deltaTime));
            view.localRotation = Quaternion.Slerp(view.localRotation, rot, 1f - Mathf.Exp(-14f * Time.deltaTime));

            if (flash.enabled)
            {
                flashT -= Time.deltaTime;
                flash.intensity = Mathf.Max(0f, flashT / 0.07f) * 7f;
                if (flashT <= 0f) flash.enabled = false;
            }
            for (int i = 0; i < pips.Length; i++) pips[i].enabled = i < Loaded;
            if (dot != null) dot.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.55f, 0.9f, steady));
        }

        public bool TryFire()
        {
            if (Reloading || Time.time < nextShot) return false;
            if (Loaded <= 0)
            {
                if (reserve > 0) StartReload();
                else if (handlingClip != null) src.PlayOneShot(handlingClip, 0.25f);
                return false;
            }
            nextShot = Time.time + cadence;
            Loaded--;
            if (shotClip != null) src.PlayOneShot(shotClip, 1f);
            flash.enabled = true; flashT = 0.07f;
            recoilP += recoilPitch * Mathf.Lerp(1f, 0.75f, steady);
            recoilY += UnityEngine.Random.Range(-recoilYaw, recoilYaw);
            kick = 1f;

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
                BulletHole(h.point, h.normal, h.collider.transform);
                break;
            }
            Fired?.Invoke(muzzle.position);
            return true;
        }

        private void StartReload()
        {
            if (Reloading || Loaded >= cylinder || reserve <= 0) return;
            Reloading = true;
            reloadEnd = Time.time + reloadSeconds;
            if (handlingClip != null) src.PlayOneShot(handlingClip, 0.95f);
        }

        private void FinishReload()
        {
            Reloading = false;
            int n = Mathf.Min(cylinder - Loaded, reserve);
            Loaded += n; reserve -= n;
        }

        private void BulletHole(Vector3 p, Vector3 n, Transform parent)
        {
            if (holeMat == null) return;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = "Furo";
            q.transform.SetPositionAndRotation(p + n * 0.004f, Quaternion.LookRotation(-n) * Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f)));
            q.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.025f, 0.04f);
            q.transform.SetParent(parent, true);
            q.GetComponent<Renderer>().sharedMaterial = holeMat;
            q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
