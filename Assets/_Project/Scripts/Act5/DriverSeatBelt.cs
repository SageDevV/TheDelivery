using System.Collections;
using UnityEngine;

namespace TheDelivery.Act5
{
    internal sealed class DriverSeatBelt
    {
        private readonly Transform car, tongue, clothes;
        private readonly SkinnedMeshRenderer strap, jacket, face;
        private readonly AudioSource reel, buckle;
        private readonly Vector3 parked, draw, aligned, latched;
        private readonly Vector3 lapGuide, raisedGuide;
        private readonly int drawShape, alignedShape, latchedShape, slackShape, shoulderShape;
        private readonly Quaternion tongueRotation;

        public DriverSeatBelt(GameObject model, Transform car, AudioSource foley, AudioClip webbing, AudioClip click)
        {
            this.car = car;
            var rig = Object.Instantiate(model, car, false).transform;
            tongue = rig.Find("Tongue");
            clothes = rig.Find("SeatedClothes");
            jacket = clothes.GetComponent<SkinnedMeshRenderer>();
            face = rig.Find("DriverHead").GetComponent<SkinnedMeshRenderer>();
            // Preserve the seated head for shadows while the driving camera is at eye level.
            face.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            face.enabled = false;
            shoulderShape = jacket.sharedMesh.GetBlendShapeIndex("ReachAcross");
            jacket.SetBlendShapeWeight(jacket.sharedMesh.GetBlendShapeIndex("FirstPersonCollar"), 100f);
            clothes.gameObject.SetActive(false);
            strap = rig.Find("Webbing").GetComponent<SkinnedMeshRenderer>();
            drawShape = strap.sharedMesh.GetBlendShapeIndex("Draw");
            alignedShape = strap.sharedMesh.GetBlendShapeIndex("Aligned");
            latchedShape = strap.sharedMesh.GetBlendShapeIndex("Latched");
            slackShape = strap.sharedMesh.GetBlendShapeIndex("TakeUpSlack");
            Vector3 Marker(string name) => car.InverseTransformPoint(rig.Find(name).position);
            parked = Marker("Parked");
            draw = Marker("Draw");
            aligned = Marker("Aligned");
            latched = Marker("Latched");
            lapGuide = Marker("LapGuide");
            raisedGuide = Marker("LapGuideRaised");
            tongueRotation = Quaternion.Inverse(car.rotation) * tongue.rotation;
            reel = AddFoley(rig.Find("ShoulderGuide"), foley, webbing);
            reel.loop = true;
            reel.volume = 0f;
            buckle = AddFoley(rig.Find("Latched"), foley, click);
            buckle.volume = .86f;
            Pose(0f, 0f, 0f, out _);
        }

        private static AudioSource AddFoley(Transform at, AudioSource foley, AudioClip clip)
        {
            var source = at.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.clip = clip;
            source.spatialBlend = .56f;
            source.dopplerLevel = 0f;
            source.outputAudioMixerGroup = foley.outputAudioMixerGroup;
            return source;
        }

        public void SeatDriver()
        {
            clothes.gameObject.SetActive(true);
            face.enabled = true;
        }

        public void UnseatDriver()
        {
            if (reel != null && reel.isPlaying) reel.Stop();
            if (buckle != null && buckle.isPlaying) buckle.Stop();
            if (clothes != null) clothes.gameObject.SetActive(false);
            if (face != null) face.enabled = false;
            Pose(0f, 0f, 0f, out _);
        }

        private Vector3 Pose(float pull, float insert, float slack, out Quaternion turn)
        {
            float rest = 1f - pull;
            float arc = 2f * rest * pull;
            float atSlot = pull * pull;
            // The bar, pinching fingers and both runs of fabric follow the same curve.
            Vector3 grip = parked * rest * rest + draw * arc
                + Vector3.Lerp(aligned, latched, insert) * atSlot;
            strap.SetBlendShapeWeight(drawShape, 100f * arc);
            strap.SetBlendShapeWeight(alignedShape, 100f * atSlot * (1f - insert));
            strap.SetBlendShapeWeight(latchedShape, 100f * atSlot * insert);
            strap.SetBlendShapeWeight(slackShape, 100f * slack);
            float lift = Mathf.Sin(pull * Mathf.PI);
            turn = Quaternion.Euler(17f * lift, -82f * rest, -19f * lift);
            tongue.SetPositionAndRotation(car.TransformPoint(grip), car.rotation * turn * tongueRotation);
            return grip;
        }

        public IEnumerator Fasten(Transform head, Transform seat, Transform right, Transform left,
            SkinnedMeshRenderer rightSkin, SkinnedMeshRenderer leftSkin, int openShape, Vector3 lap)
        {
            const float pullStarts = 1.12f, pressStarts = 2.82f, pressEnds = 3.09f;
            const float finish = 4.60f;
            var fromLook = head.rotation;
            var leftRest = left.localPosition;
            var leftWrist = left.localRotation;
            var previousGrip = parked;
            float previousLift = 0f;
            bool clicked = false;
            right.gameObject.SetActive(true);
            reel.Play();
            for (float time = 0f;; time += Time.deltaTime)
            {
                float reach = Phase(time, .10f, .99f);
                float pull = Phase(time, pullStarts, 2.77f);
                float insert = Phase(time, pressStarts, pressEnds);
                float release = Phase(time, pressEnds + .18f, 4.07f);
                float guide = Phase(time, 2.61f, 3.29f) * (1f - Phase(time, 3.91f, 4.51f));
                float lift = Phase(time, 3.30f, 3.59f) * (1f - Phase(time, 3.66f, 3.94f));
                Vector3 grip = Pose(pull, insert, lift, out var turn);
                float shoulder = reach * (1f - Phase(time, 1.62f, 2.88f));
                jacket.SetBlendShapeWeight(shoulderShape, 100f * shoulder);

                // Fingers on the outboard edge leave the blade and buckle visible from the driver's eyes.
                var pinch = grip + turn * new Vector3(.026f,.006f,0f);
                right.localPosition = Vector3.Lerp(lap, pinch, reach * (1f - release))
                    + new Vector3(-.033f,.050f,.13f) * Mathf.Sin(reach * Mathf.PI)
                    + new Vector3(-.050f,.043f,-.065f) * Mathf.Sin(release * Mathf.PI);
                var reachingElbow = Vector3.Lerp(new Vector3(.17f,-.60f,-.18f), new Vector3(.11f,-.36f,.17f),reach);
                var elbow = seat.localPosition + Vector3.Lerp(reachingElbow,
                    new Vector3(.115f,-.35f,-.085f), pull);
                right.localRotation = Quaternion.LookRotation(right.localPosition - elbow) *
                    Quaternion.Euler(0f, 6f * insert, Mathf.Lerp(-34f,-3f,pull) + 3f * insert);
                float pinchClosed = Phase(time, .86f, pullStarts) * (1f - Phase(time, pressEnds+.05f, pressEnds+.32f));
                rightSkin.SetBlendShapeWeight(openShape, 74f * (1f - pinchClosed));

                var cloth = Vector3.Lerp(lapGuide, raisedGuide, lift);
                left.localPosition = Vector3.Lerp(leftRest, cloth + Vector3.up * .006f, guide)
                    + new Vector3(-.019f,.032f,.025f) * Mathf.Sin(guide * Mathf.PI);
                var leftElbow = seat.localPosition + new Vector3(-.17f,-.38f,-.14f);
                var guideWrist = Quaternion.LookRotation(left.localPosition - leftElbow) * Quaternion.Euler(0f,0f,-25f);
                left.localRotation = Quaternion.Slerp(leftWrist, guideWrist, guide);
                leftSkin.SetBlendShapeWeight(openShape, 74f - 57f * guide * Phase(time, 3.13f, 3.32f));

                PoseLook(head, seat, fromLook, time, shoulder);
                if (Time.deltaTime > 0f)
                {
                    float travel = (grip - previousGrip).magnitude + (raisedGuide-lapGuide).magnitude * Mathf.Abs(lift-previousLift);
                    float speed = Mathf.Clamp01(travel / (Time.deltaTime * .52f));
                    reel.volume = Mathf.MoveTowards(reel.volume, .75f * speed, Time.deltaTime * 8f);
                    reel.pitch = Mathf.Lerp(.83f, 1.09f, speed);
                }
                previousGrip = grip;
                previousLift = lift;
                // The pawl catches in the last two millimetres of travel, before the fingers let go.
                if (!clicked && (grip - latched).sqrMagnitude <= .002f * .002f)
                {
                    buckle.Play();
                    clicked = true;
                }
                if (time >= finish) break;
                yield return null;
            }
            reel.Stop();
        }

        private void PoseLook(Transform head, Transform seat, Quaternion fromLook, float time, float shoulder)
        {
            float glance = Phase(time, 1.00f, 2.75f);
            float rise = Phase(time, 3.94f, 4.60f);
            var lean = new Vector3(.025f,-.015f,.064f) * shoulder
                + new Vector3(-.012f,-.075f,.13f) * glance * (1f - rise);
            var eye = seat.localPosition + lean;
            // Turn through the dashboard side of the cabin. The gaze reaches the slot before the hand.
            Vector3 toShoulder = parked + new Vector3(.018f,-.015f,.027f) - eye;
            Vector3 toBuckle = latched + new Vector3(-.010f,-.008f,.035f) - eye;
            float yaw = Mathf.Lerp(Mathf.Atan2(toShoulder.x,toShoulder.z),Mathf.Atan2(toBuckle.x,toBuckle.z),glance);
            float pitch = Mathf.Lerp(Mathf.Asin(-toShoulder.normalized.y),Mathf.Asin(-toBuckle.normalized.y),glance);
            float dip = Mathf.Sin(Mathf.PI * glance);
            var look = car.rotation * Quaternion.Euler(pitch * Mathf.Rad2Deg + 23f * dip * dip,
                yaw * Mathf.Rad2Deg, -2f * shoulder);
            look = Quaternion.Slerp(fromLook, look, Phase(time,0f,.67f));
            head.SetPositionAndRotation(car.TransformPoint(eye), Quaternion.Slerp(look,seat.rotation,.34f * rise));
        }

        private static float Phase(float time, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, time));
    }
}
