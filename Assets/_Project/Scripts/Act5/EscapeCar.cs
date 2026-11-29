using System.Collections;
using TheDelivery.Interaction;
using TheDelivery.Player;
using TheDelivery.UI;
using TMPro;
using UnityEngine;

namespace TheDelivery.Act5
{
    public sealed class EscapeCar : MonoBehaviour, IInteractable
    {
        [SerializeField] private Transform seat;
        [SerializeField] private Renderer windshield;
        [SerializeField] private Transform doorLeaf, doorGlass, hinge;
        [SerializeField] private Transform leftHand, rightHand;
        [SerializeField] private MeshFilter cabin;
        [SerializeField] private Material steeringFinish;
        [SerializeField] private LineRenderer[] wires;
        [SerializeField] private CableContact cableContact;
        [SerializeField] private Light dashLight;
        [SerializeField] private Light[] headlights;
        [SerializeField] private Renderer[] headlightLenses;
        [SerializeField] private GameObject beltModel;
        [SerializeField] private AudioClip beltDraw, beltLatch;
        [SerializeField] private AudioSource motor, foley, harbor;
        [SerializeField] private AudioClip cranking, driving, unlatch, shut, rustle, wireSnap;
        public bool Available { get; set; }
        public PlayerInteraction Driver { get; private set; }
        public string InteractionPrompt => "Entrar no carro";
        public bool CanInteract => Available && Driver == null;
        // Coordenadas locais do Tocus. O chicote sai por baixo do painel, à direita da coluna.
        private static readonly Vector3 HarnessMount = new Vector3(-.118f, .588f, .723f);
        private static readonly Vector3 WireWorkPoint = new Vector3(-.108f, .585f, .425f);
        private static readonly Vector3 DoorPull = new Vector3(.15f, .013f, -.46f);
        private Vector3 WorkEye => seat.localPosition + new Vector3(.187f,-.197f,.034f);
        private Vector3 Lap(bool left) => seat.localPosition + new Vector3(left ? -.12f : .14f, -.65f, .17f);
        private float cruiseSpeed;
        private Transform steeringPivot;
        private Mesh stationaryCabin, movableWheel;
        private Quaternion steering = Quaternion.identity, roadHeading;
        private Vector3 departurePoint;
        private float distanceAlongRoad;
        private static readonly Vector3 WheelCentre = new Vector3(-.34713f,.80612f,.5501f);
        private static readonly Vector3 ColumnAxis = new Vector3(0f,-.39f,.92f).normalized;
        private static readonly Vector3 LeftGrip = new Vector3(-.497f,.818f,.5555f);
        private static readonly Vector3 RightGrip = new Vector3(-.197f,.818f,.5555f);
        private SkinnedMeshRenderer leftSkin, rightSkin;
        private DrivingArm leftArm, rightArm;
        private Camera cabinCamera;
        private DriverSeatBelt belt;
        private float previousNearClip;
        // Ordem das poses nos dois modelos das mãos da Clear.
        private const int WheelGripShape = 0;
        private const int WireReleaseShape = 1;

        private void Awake()
        {
            PrepareSteeringWheel();
            belt = new DriverSeatBelt(beltModel, transform, foley, beltDraw, beltLatch);
            leftSkin = leftHand.GetComponentInChildren<SkinnedMeshRenderer>(true);
            rightSkin = rightHand.GetComponentInChildren<SkinnedMeshRenderer>(true);
            leftArm = new DrivingArm(leftSkin.transform);
            rightArm = new DrivingArm(rightSkin.transform);
            leftSkin.SetBlendShapeWeight(WheelGripShape, 0f);
            rightSkin.SetBlendShapeWeight(WheelGripShape, 0f);
            leftSkin.SetBlendShapeWeight(WireReleaseShape, 0f);
            rightSkin.SetBlendShapeWeight(WireReleaseShape, 0f);
        }

        private void PrepareSteeringWheel()
        {
            // The Tocus interior contains the rim, spokes and hub in one material slot.
            var original = cabin.sharedMesh;
            int slot = System.Array.IndexOf(cabin.GetComponent<MeshRenderer>().sharedMaterials, steeringFinish);
            var triangles = original.GetTriangles(slot);
            stationaryCabin = Instantiate(original);
            stationaryCabin.SetTriangles(System.Array.Empty<int>(), slot, false);
            cabin.sharedMesh = stationaryCabin;
            movableWheel = Instantiate(original);
            movableWheel.subMeshCount = 1;
            movableWheel.SetTriangles(triangles, 0);

            steeringPivot = new GameObject("Eixo do volante").transform;
            steeringPivot.SetParent(transform, false);
            steeringPivot.localPosition = WheelCentre;
            var wheel = new GameObject("Volante");
            wheel.transform.SetParent(cabin.transform, false);
            wheel.transform.SetParent(steeringPivot, true);
            wheel.AddComponent<MeshFilter>().sharedMesh = movableWheel;
            wheel.AddComponent<MeshRenderer>().sharedMaterial = steeringFinish;
        }

        private void OnDestroy()
        {
            Destroy(stationaryCabin);
            Destroy(movableWheel);
        }

        private void Start()
        {
            RouteWires(LooseEnd(0), LooseEnd(1), false);
        }

        public void Interact(PlayerInteraction source)
        {
            if (!CanInteract || source == null) return;
            Driver = source;
            source.InteractionEnabled = false;
            source.GetComponentInParent<PlayerController>().CanMove = false;
        }

        private static float Ease(float t) => Mathf.SmoothStep(0f, 1f, t);

        public IEnumerator Board(PlayerController player, PhoneFlashlight phone)
        {
            foreach (var cue in new[] { unlatch, shut, rustle, wireSnap, cranking, driving, beltDraw, beltLatch })
                cue.LoadAudioData();
            var head = player.CameraHolder;
            player.GetComponent<CharacterController>().enabled = false;
            var formerEye = head.position;
            var formerLook = head.rotation;
            player.transform.SetParent(transform, true);
            player.transform.SetPositionAndRotation(seat.position - Vector3.up * player.EyeHeight, transform.rotation);
            head.SetPositionAndRotation(formerEye, formerLook);

            doorLeaf.SetParent(hinge,true);
            doorGlass.SetParent(hinge,true);
            Vector3 start = transform.InverseTransformPoint(formerEye);
            Vector3 outside = new Vector3(-1.72f,1.48f,-.34f);
            Vector3 doorway = new Vector3(-.92f,1.25f,-.31f);
            Vector3 seated = transform.InverseTransformPoint(seat.position);
            Vector3 doorFocus = new Vector3(-.04f, .27f, -.36f);
            Vector3 latchPoint = hinge.TransformPoint(doorFocus);
            Quaternion latchLook = Quaternion.LookRotation(latchPoint - formerEye);
            const float reachLatch = .65f;
            for (float t = 0f; t < reachLatch; t += Time.deltaTime)
            {
                float u = Ease(t / reachLatch);
                head.rotation = Quaternion.Slerp(formerLook, latchLook, u);
                if (phone != null) phone.Raise = 1f - u;
                yield return null;
            }
            foley.PlayOneShot(unlatch,.85f);
            const float openTime = 1.65f;
            for (float t=0; t<openTime; t+=Time.deltaTime)
            {
                float u=Ease(t/openTime);
                hinge.localRotation=Quaternion.Euler(0,60f*u,0);
                var eye=transform.TransformPoint(Vector3.Lerp(start,outside,u));
                head.SetPositionAndRotation(eye,Quaternion.LookRotation(hinge.TransformPoint(doorFocus)-eye));
                yield return null;
            }
            hinge.localRotation=Quaternion.Euler(0,60f,0);
            if (phone != null) phone.gameObject.SetActive(false);
            var entryLook=head.rotation;
            // O vidro inclinado da porta fica a menos de 30 cm dos olhos no banco.
            cabinCamera = head.GetComponentInChildren<Camera>();
            previousNearClip = cabinCamera.nearClipPlane;
            cabinCamera.nearClipPlane = Mathf.Min(previousNearClip, .03f);
            windshield.enabled=false;
            yield return new WaitForSeconds(.32f);
            const float sitTime = 2.05f;
            bool brushedSeat = false;
            for(float t=0;t<sitTime;t+=Time.deltaTime)
            {
                float u=Ease(t/sitTime);
                Vector3 eye=Vector3.Lerp(Vector3.Lerp(outside,doorway,u),Vector3.Lerp(doorway,seated,u),u);
                float duck=Mathf.Sin(Mathf.PI*u);
                eye+=new Vector3(0f,-.19f,.046f)*duck;
                if (!brushedSeat && u >= .54f)
                {
                    foley.PlayOneShot(rustle,.5f);
                    brushedSeat = true;
                }
                head.SetPositionAndRotation(transform.TransformPoint(eye),
                    Quaternion.Slerp(entryLook,seat.rotation,u)*Quaternion.Euler(3f*duck,0f,3.4f*duck));
                yield return null;
            }
            head.SetPositionAndRotation(seat.position,seat.rotation);
            belt.SeatDriver();
            var cabinLight = Instantiate(dashLight, transform);
            cabinLight.name = "Luz de cortesia";
            cabinLight.transform.localPosition = new Vector3(-.17f, 1.285f, .24f);
            cabinLight.range = 1.15f;
            const float domeIntensity = .18f;
            cabinLight.intensity = domeIntensity;
            cabinLight.enabled = true;
            // Primeiro ela olha, depois inclina o tronco e alcança o apoio de braço.
            Vector3 lean = new Vector3(-.117f,-.064f,.064f);
            const float lookBack = .7f;
            for (float t=0f; t<lookBack; t+=Time.deltaTime)
            {
                float u=t/lookBack;
                PoseDoorPull(head, lean*Ease(u), Ease((u-.12f)/.88f), Ease(u/.8f));
                yield return null;
            }
            const float pullTime = .82f;
            for (float t=0f; t<pullTime; t+=Time.deltaTime)
            {
                float u=t/pullTime;
                hinge.localRotation=Quaternion.Euler(0,60f*(1-u*u),0);
                PoseDoorPull(head,lean*(1f-.74f*Ease(u)),1f,1f);
                yield return null;
            }
            hinge.localRotation=Quaternion.identity;
            foley.PlayOneShot(shut,.88f);
            harbor.volume*=.28f;
            for (float t=0f; t<.7f; t+=Time.deltaTime)
            {
                float u=Ease(t/.7f);
                PoseDoorPull(head,lean*(.26f*(1f-u)),1f-u,1f);
                yield return null;
            }
            PoseDoorPull(head,Vector3.zero,0f,1f);
            float panelIntensity = dashLight.intensity;
            yield return belt.Fasten(head, seat, rightHand, leftHand, rightSkin, leftSkin,
                WireReleaseShape, Lap(false));
            var beltLook=head.rotation;
            var leftRest = leftHand.localRotation;
            var rightRest = rightHand.localRotation;
            dashLight.intensity = 0f;
            dashLight.enabled = true;
            Vector3 closeEye=WorkEye;
            Quaternion closeLook=transform.rotation*Quaternion.LookRotation(WireWorkPoint-closeEye);
            const float findWires = 1.5f;
            for(float t=0;t<findWires;t+=Time.deltaTime)
            {
                float u=t/findWires;
                float leanIn=Ease((u-.09f)/.91f);
                cabinLight.intensity = domeIntensity * (1f - leanIn);
                dashLight.intensity = panelIntensity * leanIn;
                head.position=transform.TransformPoint(Vector3.Lerp(seated,closeEye,leanIn));
                head.rotation=Quaternion.Slerp(beltLook,closeLook,Ease(u/.88f));
                PoseHands(0f,u);
                float turnWrist = Ease(u / .38f);
                leftHand.localRotation = Quaternion.Slerp(leftRest, leftHand.localRotation, turnWrist);
                rightHand.localRotation = Quaternion.Slerp(rightRest, rightHand.localRotation, turnWrist);
                yield return null;
            }
            head.SetPositionAndRotation(transform.TransformPoint(closeEye),closeLook);
            dashLight.intensity = panelIntensity;
            Destroy(cabinLight.gameObject);
            PoseHands(0,1);
        }

        private void PoseDoorPull(Transform head, Vector3 lean, float reach, float look)
        {
            var pull=transform.InverseTransformPoint(hinge.TransformPoint(DoorPull));
            var eye=seat.localPosition+lean;
            var gaze=transform.rotation*Quaternion.LookRotation(pull+Vector3.up*.12f-eye);
            head.SetPositionAndRotation(transform.TransformPoint(eye),Quaternion.Slerp(seat.rotation,gaze,look));
            leftHand.gameObject.SetActive(true);
            leftHand.localPosition=Vector3.Lerp(Lap(true),pull,reach)
                +Vector3.up*(.047f*Mathf.Sin(reach*Mathf.PI));
            Vector3 elbow=seat.localPosition+lean+new Vector3(-.09f,-.33f,-.16f);
            leftHand.localRotation=Quaternion.LookRotation(leftHand.localPosition-elbow,Vector3.up)
                *Quaternion.Euler(0f,0f,-19f*reach);
            leftSkin.SetBlendShapeWeight(WireReleaseShape,Mathf.Lerp(74f,12f,Ease((reach-.55f)/.45f)));
        }

        private bool PoseHands(float progress, float reach, bool attempting = false)
        {
            float press = Ease(progress);
            Vector3 brace = WireWorkPoint + new Vector3(-.044f + .017f * press, .005f * press, -.012f);
            Vector3 free = WireWorkPoint + new Vector3(.042f, -.021f, .011f);
            Vector3 gather = Vector3.Lerp(free, brace + new Vector3(.030f, -.012f, 0f), press);
            gather += new Vector3(.006f, .010f, -.025f) * Mathf.Sin(press * Mathf.PI);
            Vector3 leftEnd = TakeWire(leftHand, true, brace, Ease(reach / .83f), press);
            Vector3 rightEnd = TakeWire(rightHand, false, gather, Ease((reach - .15f) / .85f), press);
            return RouteWires(leftEnd, rightEnd, attempting);
        }

        private static Vector3 WireRoot(int index)
        {
            float lane = index - 1;
            return HarnessMount + new Vector3(lane * .011f, 0f, -lane * .006f);
        }

        private static Vector3 LooseEnd(int index)
        {
            float lane = index - 1;
            return WireRoot(index) + new Vector3(lane * .012f, -.11f + lane * .015f, -.108f + lane * .013f);
        }

        private Vector3 TakeWire(Transform hand, bool left, Vector3 grip, float reach, float press)
        {
            int index = left ? 0 : 1;
            Vector3 rest = LooseEnd(index);
            Vector3 pinchOffset = new Vector3(left ? -.006f : 0f, .008f, .008f);
            float pickUp = Ease(reach / .62f);
            float drawOut = Ease((reach - .62f) / .38f);
            Vector3 end = Vector3.Lerp(rest, grip + pinchOffset, drawOut);
            hand.localPosition = Vector3.Lerp(Lap(left), end - pinchOffset, pickUp)
                + new Vector3(left ? -.026f : .019f, .026f, -.033f) * Mathf.Sin(pickUp * Mathf.PI);
            var wrist = left ? new Vector3(-16f, 37f, -31f) : new Vector3(-4f, -20f, 36f);
            wrist += left ? new Vector3(4f, 3f, 9f) * press : new Vector3(-7f, -9f, -18f) * press;
            hand.localRotation = Quaternion.Euler(wrist + new Vector3(15f, 0f, left ? -12f : 11f) * (1f - pickUp));
            var skin = left ? leftSkin : rightSkin;
            skin.SetBlendShapeWeight(WireReleaseShape,74f*(1f-Ease((reach-.49f)/.16f)));
            return end;
        }

        private bool RouteWires(Vector3 leftEnd, Vector3 rightEnd, bool attempting)
        {
            for (int i = 0; i < wires.Length; i++)
            {
                var wire = wires[i];
                Vector3 root = WireRoot(i);
                Vector3 end = i == 0 ? leftEnd : i == 1 ? rightEnd : LooseEnd(i);
                // A capa emerge da face inferior do painel. A barriga cede ao puxar o fio.
                float slack = Mathf.Lerp(.052f, .019f, Mathf.InverseLerp(.12f, .31f, Vector3.Distance(root, end)));
                Vector3 bend = new Vector3(.006f * (i - 1), -slack, .014f);
                for (int j = 0; j < wire.positionCount; j++)
                {
                    float u = (float)j / (wire.positionCount - 1);
                    wire.SetPosition(j, Vector3.Lerp(root, end, u) + bend * (4f * u * (1f - u)));
                }
            }
            float leftLift = Ease(Vector3.Distance(leftEnd, LooseEnd(0)) / .13f);
            float rightLift = Ease(Vector3.Distance(rightEnd, LooseEnd(1)) / .13f);
            return cableContact.SetTips(leftEnd, rightEnd, leftLift, rightLift, attempting);
        }

        public IEnumerator StartAndDrive(TextMeshProUGUI prompt)
        {
            prompt.fontSize=34;prompt.alignment=TextAlignmentOptions.Bottom;
            prompt.margin=new Vector4(0,0,0,90);prompt.alpha=1;
            string key=Driver.GetInteractKeyDisplay();
            bool released=false, working=false;
            float held=0;
            float poseProgress=0f, seatedTime=0f;
            var holder=Driver.GetComponentInParent<PlayerController>().CameraHolder;
            const float bringTipsTogether = 2.35f;
            const float required = 3.85f;
            motor.clip=cranking;motor.loop=false;
            while(held<required)
            {
                if(PauseMenu.IsPaused){yield return null;continue;}
                bool pressed=Driver.InteractHeld;
                if(!pressed)released=true;
                if(released && pressed)
                {
                    if(!working){foley.PlayOneShot(rustle,.44f);working=true;}
                    held=Mathf.Min(required, held+Time.deltaTime);
                }
                else {held=0;working=false;if(motor.isPlaying)motor.Stop();}
                seatedTime+=Time.deltaTime;
                poseProgress=Mathf.MoveTowards(poseProgress,Mathf.Clamp01(held/bringTipsTogether),Time.deltaTime*2.8f);
                float breath=Mathf.Sin(seatedTime*1.75f);
                var eye=WorkEye+new Vector3(.014f*poseProgress,.003f*breath-.012f*poseProgress,.019f*poseProgress);
                var attention=WireWorkPoint+new Vector3(.009f*(1f-poseProgress),.003f*breath,0f);
                holder.SetPositionAndRotation(transform.TransformPoint(eye),
                    transform.rotation*Quaternion.LookRotation(attention-eye));
                if (PoseHands(poseProgress,1,working && held > bringTipsTogether*.6f))
                {
                    foley.PlayOneShot(wireSnap,.85f);
                    motor.Play();
                }
                prompt.text=held>0?$"Ligação direta   {Mathf.FloorToInt(Mathf.Clamp01(held/required)*100)}%":$"Segure [{key}] para fazer a ligação direta";
                yield return null;
            }
            prompt.alpha=0;prompt.margin=Vector4.zero;prompt.alignment=TextAlignmentOptions.Center;prompt.fontSize=64;
            motor.Stop();motor.clip=driving;motor.volume=.48f;motor.pitch=.78f;motor.loop=true;motor.Play();
            yield return ReleaseWires(holder);
            Vector3 drivingEye = seat.position - transform.forward * .045f;
            Quaternion drivingLook = transform.rotation * Quaternion.Euler(9f, 0f, 0f);
            var tilted = holder.rotation;
            var close = holder.position;
            var fromLeft = leftHand.localPosition;
            var fromRight = rightHand.localPosition;
            var leftRotation = leftHand.localRotation;
            var rightRotation = rightHand.localRotation;
            float cabinLight = dashLight.intensity;
            // A origem da pose WheelGrip fica no centro da seção do aro, às 9 e às 3.
            const float handsToWheel = 2.1f;
            for (float t = 0f; t < handsToWheel; t += Time.deltaTime)
            {
                float progress = t / handsToWheel;
                float u = Ease(progress);
                ReachForWheel(leftHand, leftSkin, fromLeft, leftRotation, LeftGrip, true, Ease(progress / .73f));
                ReachForWheel(rightHand, rightSkin, fromRight, rightRotation, RightGrip, false, Ease((progress - .22f) / .78f));
                Vector3 lift=transform.up*(.019f*Mathf.Sin(Mathf.PI*u));
                holder.SetPositionAndRotation(Vector3.Lerp(close, drivingEye, u)+lift,
                    Quaternion.Slerp(tilted, drivingLook, Ease(progress/.83f)));
                dashLight.intensity = Mathf.Lerp(cabinLight, cabinLight * .42f, u);
                yield return null;
            }
            ReachForWheel(leftHand, leftSkin, fromLeft, leftRotation, LeftGrip, true, 1f);
            ReachForWheel(rightHand, rightSkin, fromRight, rightRotation, RightGrip, false, 1f);
            holder.SetPositionAndRotation(drivingEye, drivingLook);
            yield return TurnOnLowBeams();
            float roadTime=0f;
            for (; roadTime<.85f; roadTime+=Time.deltaTime)
            {
                PoseDriver(holder,roadTime,0f,0f);
                yield return null;
            }
            const float accelerateTime = 6.2f;
            const float roadSpeed = 13.5f;
            departurePoint = transform.position;
            roadHeading = transform.rotation;
            distanceAlongRoad = 0f;
            for(float t=0;t<accelerateTime;t+=Time.deltaTime)
            {
                float throttle = Ease(t / accelerateTime);
                cruiseSpeed = roadSpeed * throttle;
                motor.pitch = Mathf.Lerp(.78f,1.12f,throttle);
                motor.volume = Mathf.Lerp(.48f,.84f,throttle);
                PoseDriver(holder,roadTime,4f*throttle*(1f-throttle), Ease(t / 1.35f));
                roadTime+=Time.deltaTime;
                yield return null;
            }
            cruiseSpeed=roadSpeed;
            for (float t=0f;t<1.1f;t+=Time.deltaTime)
            {
                PoseDriver(holder,roadTime,0f,1f);
                roadTime+=Time.deltaTime;
                yield return null;
            }
        }

        private IEnumerator TurnOnLowBeams()
        {
            var rim = leftHand.localPosition;
            var wrist = leftHand.localRotation;
            const float turn = .46f, settle = .40f;
            bool lit = false;
            for (float t = 0f;; t += Time.deltaTime)
            {
                float reach = Ease(t / turn) * (1f - Ease((t - turn - .12f) / settle));
                leftHand.localPosition = rim + new Vector3(-.032f,-.024f,.047f) * reach;
                leftHand.localRotation = wrist * Quaternion.Euler(4f*reach, 12f*reach, -18f*reach);
                leftSkin.SetBlendShapeWeight(WheelGripShape, 100f - 68f*reach);
                leftSkin.SetBlendShapeWeight(WireReleaseShape, 36f*reach);
                if (!lit && t >= turn)
                {
                    SwitchOnHeadlights();
                    lit = true;
                }
                if (t >= turn + .12f + settle) break;
                yield return null;
            }
        }

        private void SwitchOnHeadlights()
        {
            var properties = new MaterialPropertyBlock();
            int emission = Shader.PropertyToID("_EmissionColor");
            for (int i = 0; i < headlights.Length; i++)
            {
                var lamp = headlights[i];
                lamp.enabled = true;
                var lens = headlightLenses[i];
                lens.GetPropertyBlock(properties);
                properties.SetColor(emission, lamp.color * 3.6f);
                lens.SetPropertyBlock(properties);
            }
        }

        private IEnumerator ReleaseWires(Transform head)
        {
            var left = leftHand.localPosition;
            var right = rightHand.localPosition;
            var leftWrist = leftHand.localRotation;
            var rightWrist = rightHand.localRotation;
            var leftEnd = wires[0].GetPosition(wires[0].positionCount-1);
            var rightEnd = wires[1].GetPosition(wires[1].positionCount-1);
            var lowEye = transform.InverseTransformPoint(head.position);
            var lowLook = head.rotation;
            const float releaseTime = .7f;
            for (float t=0f;;t+=Time.deltaTime)
            {
                float u=Mathf.Clamp01(t/releaseTime);
                float letLeft=Ease((u-.22f)/.78f), letRight=Ease(u/.8f);
                leftHand.localPosition=left+new Vector3(-.027f,-.021f,-.043f)*letLeft;
                rightHand.localPosition=right+new Vector3(.037f,-.032f,-.051f)*letRight;
                leftSkin.SetBlendShapeWeight(WireReleaseShape,86f*letLeft);
                rightSkin.SetBlendShapeWeight(WireReleaseShape,86f*letRight);
                leftHand.localRotation=Quaternion.Slerp(leftWrist,leftWrist*Quaternion.Euler(-3f,-8f,9f),letLeft);
                rightHand.localRotation=Quaternion.Slerp(rightWrist,rightWrist*Quaternion.Euler(6f,9f,-11f),letRight);
                RouteWires(DropWire(leftEnd,0,letLeft),DropWire(rightEnd,1,letRight),false);
                // O olhar deixa o painel antes de ela levantar os braços.
                float glance=Ease((u-.35f)/.65f);
                head.SetPositionAndRotation(transform.TransformPoint(lowEye+new Vector3(-.012f,.019f,-.009f)*glance),
                    Quaternion.Slerp(lowLook,transform.rotation*Quaternion.Euler(9f,0f,0f),.17f*glance));
                if(u>=1f)break;
                yield return null;
            }
        }

        private static Vector3 DropWire(Vector3 held, int index, float u)
        {
            return Vector3.Lerp(held,LooseEnd(index),u)
                +Vector3.down*(.032f*Mathf.Sin(Mathf.PI*u));
        }

        private void PoseDriver(Transform head, float time, float acceleration, float leanForward)
        {
            float breath=Mathf.Sin(time*1.65f);
            Vector3 offset=new Vector3(0f,.003f*breath-.007f*acceleration,-.045f + .12f*leanForward - .012f*acceleration);
            head.SetPositionAndRotation(transform.TransformPoint(seat.localPosition+offset),
                transform.rotation*Quaternion.Euler(9f-.95f*acceleration-.19f*breath,0f,0f));
            // Os punhos cedem sob o peso dos braços, girando em torno da seção do aro.
            Vector3 tangent=new Vector3(0f,.92f,.39f);
            leftHand.localPosition = WheelCentre + steering * (LeftGrip - WheelCentre);
            rightHand.localPosition = WheelCentre + steering * (RightGrip - WheelCentre);
            leftHand.localRotation=steering*Quaternion.AngleAxis(2.6f*acceleration+.35f*breath,tangent)*WheelRotation(-1f);
            rightHand.localRotation=steering*Quaternion.AngleAxis(-1.9f*acceleration-.25f*breath,tangent)*WheelRotation(1f);
            Quaternion undoTurn = transform.rotation * Quaternion.Inverse(steering) * Quaternion.Inverse(transform.rotation);
            leftArm.Pose(undoTurn, steeringPivot.position);
            rightArm.Pose(undoTurn, steeringPivot.position);
        }

        private sealed class DrivingArm
        {
            private readonly Transform skin, forearm, upperArm;
            private readonly Vector3 elbowBind, shoulderBind;

            public DrivingArm(Transform skin)
            {
                this.skin = skin;
                forearm = skin.Find("Forearm");
                upperArm = skin.Find("UpperArm");
                elbowBind = upperArm.localPosition;
                shoulderBind = skin.Find("ShoulderGuide").localPosition;
            }

            public void Pose(Quaternion undoTurn, Vector3 column)
            {
                Vector3 wrist = forearm.position;
                Vector3 fore = undoTurn * skin.TransformVector(elbowBind - forearm.localPosition);
                Vector3 upper = undoTurn * skin.TransformVector(shoulderBind - elbowBind);
                Vector3 restWrist = column + undoTurn * (wrist - column);
                Vector3 shoulder = restWrist + fore + upper + .18f * (wrist - restWrist);
                Vector3 reach = shoulder - wrist;
                Vector3 axis = reach.normalized;
                float a = fore.magnitude, b = upper.magnitude;
                // Allow a little shoulder travel before locking or folding the elbow.
                float distance = Mathf.Clamp(reach.magnitude,
                    Mathf.Sqrt(a*a + b*b + .52f*a*b), Mathf.Sqrt(a*a + b*b + 1.73f*a*b));
                shoulder = wrist + axis * distance;
                float along = (a*a - b*b + distance*distance) / (2f*distance);
                Vector3 bend = Vector3.ProjectOnPlane(fore, (fore + upper).normalized);
                bend = Vector3.ProjectOnPlane(bend, axis).normalized;
                Vector3 elbow = wrist + axis * along + bend * Mathf.Sqrt(Mathf.Max(0f, a*a - along*along));
                Quaternion rest = undoTurn * skin.rotation;
                forearm.rotation = Quaternion.FromToRotation(fore, elbow - wrist) * rest;
                upperArm.SetPositionAndRotation(elbow, Quaternion.FromToRotation(upper, shoulder - elbow) * rest);
            }
        }

        public IEnumerator FadeDeparture(CanvasGroup black)
        {
            const float fadeTime = 1.8f;
            float volume = motor.volume;
            for (float t = 0f; t < fadeTime; t += Time.deltaTime)
            {
                black.alpha = t / fadeTime;
                motor.volume = volume * (1f - black.alpha);
                yield return null;
            }
            black.alpha = 1f;
            motor.Stop();
            cruiseSpeed = 0f;
            RestoreCameraClip();
        }

        private void OnDisable() => RestoreCameraClip();

        private void RestoreCameraClip()
        {
            if (cabinCamera == null) return;
            cabinCamera.nearClipPlane = previousNearClip;
            cabinCamera = null;
        }

        private static void ReachForWheel(Transform hand, SkinnedMeshRenderer skin, Vector3 from, Quaternion rotation,
            Vector3 grip, bool left, float t)
        {
            // Recolhe o punho antes de subir pela frente do volante, contornando os raios.
            float side = left ? -1f : 1f;
            Vector3 withdraw = from + new Vector3(side*.042f,-.012f,-.14f);
            Vector3 besideRim = grip + new Vector3(side*.085f,-.084f,-.12f);
            float v=1f-t;
            hand.localPosition=v*v*v*from+3f*v*v*t*withdraw+3f*v*t*t*besideRim+t*t*t*grip;
            // O dorso fica do lado de fora e os polegares apontam para cima.
            float closeFingers=Ease((t-.55f)/.45f);
            skin.SetBlendShapeWeight(WireReleaseShape,86f*(1f-closeFingers));
            skin.SetBlendShapeWeight(WheelGripShape,100f*closeFingers);
            hand.localRotation = Quaternion.Slerp(rotation, WheelRotation(side), t);
        }

        private static Quaternion WheelRotation(float side) =>
            Quaternion.LookRotation(new Vector3(0f, -.39f, .92f), Vector3.right * side);

        private void Update()
        {
            if (cruiseSpeed <= 0f) return;
            distanceAlongRoad += cruiseSpeed * Time.deltaTime;
            // Integrate a smooth rise and fall in the lane-change slope. The tangent drives
            // the chassis and the curvature drives the steering, even at variable frame rates.
            const float turnIn = 6f, unwind = 10f, laneOffset = 1.65f;
            const float peakSlope = 2f * laneOffset / (turnIn + unwind);
            bool entering = distanceAlongRoad < turnIn;
            float length = entering ? turnIn : unwind;
            float u = Mathf.Clamp01((distanceAlongRoad - (entering ? 0f : turnIn)) / length);
            float integral = u*u*u*(1f - .5f*u);
            float left = peakSlope * (entering ? turnIn*integral : .5f*turnIn + unwind*(u-integral));
            float slope = peakSlope * (entering ? Ease(u) : 1f-Ease(u));
            float curvature = peakSlope * (entering ? 1f : -1f) * 6f*u*(1f-u)
                / (length * Mathf.Pow(1f+slope*slope, 1.5f));
            var position = departurePoint + roadHeading * new Vector3(-left,0f,distanceAlongRoad);
            var heading = roadHeading * Quaternion.LookRotation(new Vector3(-slope,0f,1f));
            transform.SetPositionAndRotation(position, heading);
            const float wheelbase = 2.6f, steeringRatio = 6f;
            float wheelAngle = Mathf.Atan(wheelbase*curvature) * Mathf.Rad2Deg * steeringRatio;
            steering = Quaternion.AngleAxis(wheelAngle,ColumnAxis);
            steeringPivot.localRotation = steering;
        }
    }
}
