using System.Collections.Generic;
using System.Linq;
using TheDelivery.Act5;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    internal static class ShipDockSetup
    {
        const string Project = "Assets/_Project/";
        static T Asset<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(Project + path);

        public static Mesh UnletteredGate(Mesh original)
        {
            const string path = Project + "Models/Ship/Meshes/GateLeafPlain.asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved) return saved;
            // No FBX do kit, as duas inscrições são letras em relevo a 12 cm da origem.
            var vertices = original.vertices;
            bool Letter(int i)
            {
                var v = vertices[i];
                return Mathf.Abs(Mathf.Abs(v.z) - 0.12f) < 0.0045f && Mathf.Abs(v.x) < 1.5f &&
                    (Mathf.Abs(v.y - 1.5f) < 0.25f || Mathf.Abs(v.y - 2.5f) < 0.25f);
            }
            int[] tri = original.triangles;
            var kept = new List<int>(tri.Length);
            for (int i = 0; i < tri.Length; i += 3)
            {
                if (Letter(tri[i]) && Letter(tri[i + 1]) && Letter(tri[i + 2])) continue;
                kept.Add(tri[i]); kept.Add(tri[i + 1]); kept.Add(tri[i + 2]);
            }
            if (kept.Count == tri.Length) return original;
            var mesh = Object.Instantiate(original);
            mesh.name = "GateLeafPlain";
            mesh.SetTriangles(kept, 0);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static Transform Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        public static EscapeCar Build(Transform ship)
        {
            var dock = Group(ship, "Cais");
            dock.gameObject.AddComponent<Unity.AI.Navigation.NavMeshModifier>().ignoreFromBuild = true;
            var hull = Asset<Material>("Materials/Surfaces/ShipHullPlate.mat");
            var steel = Asset<Material>("Materials/Surfaces/ShipDeckPlate.mat");
            var concrete = Asset<Material>("Materials/Surfaces/StorageConcrete.mat");
            var asphalt = Asset<Material>("Materials/Surfaces/StreetAsphalt.mat");
            var endRail = ship.Find("Deck/Rail_E");
            if (endRail) Object.DestroyImmediate(endRail.gameObject);
            foreach (int side in new[] { -1, 1 })
            {
                Box(dock, "Amurada", new Vector3(39.95f,.55f,-8f + side * 3.8f), new Vector3(.1f,1.1f,4.4f), hull);
                Box(dock, "Guarda-corpo", new Vector3(43,.52f,-8f + side * 1.55f), new Vector3(6,1.04f,.11f), hull);
                Box(dock, "Mureta", new Vector3(78,.55f,-8f + side * 6), new Vector3(64,1.1f,.35f), concrete);
                Box(dock, "Parapeito", new Vector3(46.1f,.55f,-8f + side * 3.8f), new Vector3(.2f,1.1f,4.4f), concrete);
            }
            Box(dock, "Passarela", new Vector3(43,-.1f,-8), new Vector3(6,.2f,3.2f), steel);

            // Seções curtas mantêm a escala da textura do pavimento ao longo da estrada.
            for (int x = 50; x < 218; x += 8)
                Box(dock, "Pista do cais", new Vector3(x,-.3f,-8), new Vector3(8,.6f,12), asphalt);
            var lampPrefab = Asset<GameObject>("Prefabs/StreetLight_01.prefab");
            foreach (int x in new[] { 49, 63, 81, 99, 122, 150, 182 })
            {
                var pole = (GameObject)PrefabUtility.InstantiatePrefab(lampPrefab, dock);
                pole.transform.position = new Vector3(x,0,-3.1f);
                var light = Group(pole.transform, "Luz de sódio").gameObject.AddComponent<Light>();
                light.transform.position = new Vector3(x,4.6f,-4.2f);
                light.color = new Color(1f,.70f,.40f);
                light.range = 16f; light.intensity = 11f;
            }
            var cargoMesh = AssetDatabase.LoadAllAssetsAtPath(Project+"Models/Ship/Cargo.fbx").OfType<Mesh>().First(m=>m.name=="ContainerClosed");
            foreach (int x in new[] { 51, 70, 85, 102 })
            {
                var crate = Group(dock, "Contêiner").gameObject;
                crate.transform.position = new Vector3(x,0,-12.4f);
                crate.transform.rotation = Quaternion.Euler(0,90,0);
                crate.AddComponent<MeshFilter>().sharedMesh = cargoMesh;
                crate.AddComponent<MeshRenderer>().sharedMaterial = Asset<Material>("Models/Ship/Cargo_Mat.mat");
                var col = crate.AddComponent<BoxCollider>();
                col.center = cargoMesh.bounds.center; col.size = cargoMesh.bounds.size;
            }
            PrefabUtility.InstantiatePrefab(Asset<GameObject>("Prefabs/Pier/PierToCar.prefab"), dock);
            return BuildCar(dock);
        }

        // Pino comum às duas dobradiças, na costura dianteira da porta do motorista.
        internal static Transform BuildDriverDoorHinge(Transform car)
        {
            var hinge = Group(car, "Eixo da porta do motorista");
            hinge.localPosition = new Vector3(-.758f, .64f, .909f);
            var steel = AssetDatabase.LoadAssetAtPath<Material>("Assets/Imports/Car_Low/Tocus/Materials/Tocus_Chrome.mat");
            var enamel = Asset<Material>("Materials/DockCar/Body.mat");
            void Part(Transform parent, string name, PrimitiveType shape, Vector3 offset, Vector3 size, Material material)
            {
                var part = GameObject.CreatePrimitive(shape);
                Object.DestroyImmediate(part.GetComponent<Collider>());
                part.name = name;
                part.transform.SetParent(parent, false);
                part.transform.localPosition = offset;
                part.transform.localScale = size;
                part.GetComponent<Renderer>().sharedMaterial = material;
            }
            foreach (float y in new[] { -.145f, .115f })
            {
                var axis = hinge.localPosition + Vector3.up * y;
                Part(car, "Suporte do montante", PrimitiveType.Cube, axis + new Vector3(.025f, 0, .019f),
                    new Vector3(.07f, .068f, .045f), enamel);
                Part(car, "Pino fixo", PrimitiveType.Cylinder, axis,
                    new Vector3(.019f, .04f, .019f), steel);
                Part(hinge, "Mancal da porta", PrimitiveType.Cylinder, Vector3.up * y,
                    new Vector3(.03f, .021f, .03f), steel);
                Part(hinge, "Suporte da porta", PrimitiveType.Cube, new Vector3(0, y, -.034f),
                    new Vector3(.026f, .04f, .078f), enamel);
            }
            return hinge;
        }

        static EscapeCar BuildCar(Transform dock)
        {
            var root = Group(dock, "Carro abandonado");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Imports/Car_Low/Tocus/Prafab/Tocus.prefab"), root);
            var finishes = new Dictionary<string,Material>
            {
                {"Tocus_Salon", Asset<Material>("Materials/DockCar/Cabin.mat")},
                {"Tocus_Steering_wheel", Asset<Material>("Materials/DockCar/Wheel.mat")},
                {"Tocus_Body", Asset<Material>("Materials/DockCar/Body.mat")}
            };
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] && finishes.TryGetValue(materials[i].name, out var finish))
                        materials[i] = finish;
                renderer.sharedMaterials = materials;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            Renderer Part(string name) => model.transform.Find("Tocus_"+name).GetComponent<Renderer>();
            Vector3 nose = Part("Bamper_Front").bounds.center - Part("Bamper_Back").bounds.center;
            model.transform.rotation = Quaternion.Inverse(Quaternion.LookRotation(Vector3.ProjectOnPlane(nose,Vector3.up)));
            model.transform.position -= Vector3.up * Part("Wheel_Left_Font").bounds.min.y;
            root.SetPositionAndRotation(new Vector3(60,0,-9.65f),Quaternion.Euler(0,90,0));
            var car = root.gameObject.AddComponent<EscapeCar>();
            var door = Part("Door_Left_Front").bounds.center;
            var seat = Group(root, "Olhos do motorista");
            Vector3 localDoor = root.InverseTransformPoint(door);
            seat.localPosition = new Vector3(localDoor.x * .53f, 1.18f, localDoor.z - .36f);
            seat.localRotation = Quaternion.Euler(15f,0,0);
            var shell = Group(root, "Carroceria").gameObject;
            shell.layer = LayerMask.NameToLayer("GeneralObjects");
            var body = shell.AddComponent<BoxCollider>();
            body.center = new Vector3(0,.68f,0); body.size = new Vector3(1.67f,1.36f,4.3f);
            var handle = Group(root, "Porta do motorista").gameObject;
            handle.layer = LayerMask.NameToLayer("Interactable");
            handle.transform.localPosition = new Vector3(Mathf.Sign(localDoor.x)*.89f,.97f,localDoor.z);
            var col = handle.AddComponent<BoxCollider>();
            col.isTrigger = true; col.size = new Vector3(.2f,.95f,1.2f);
            var audio = root.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false; audio.spatialBlend = .4f; audio.volume = .55f;
            var so = new SerializedObject(car);
            so.FindProperty("cabin").objectReferenceValue = Part("Salon").GetComponent<MeshFilter>();
            so.FindProperty("steeringFinish").objectReferenceValue = finishes["Tocus_Steering_wheel"];
            so.FindProperty("seat").objectReferenceValue = seat;
            so.FindProperty("windshield").objectReferenceValue = Part("Win_Front");
            so.FindProperty("motor").objectReferenceValue = audio;
            so.FindProperty("cranking").objectReferenceValue = Asset<AudioClip>("SoundEffects/DockCarStarter.wav");
            so.FindProperty("driving").objectReferenceValue = Asset<AudioClip>("SoundEffects/DockCarEngine.wav");
            var lamps = so.FindProperty("headlights"); lamps.arraySize = 2;
            var lenses = so.FindProperty("headlightLenses"); lenses.arraySize = 2;
            var dippedBeam = Asset<Texture2D>("Materials/DockCar/DippedBeam.png");
            for (int i=0; i<2; i++)
            {
                var light = Group(root, "Farol").gameObject.AddComponent<Light>();
                var lens = Part(i==0?"Light_Front_Left":"Light_Front_Right");
                light.transform.position = lens.bounds.center + root.forward*.14f;
                light.transform.localRotation = Quaternion.Euler(3.6f, i==0 ? -4f : 4f, 0f);
                light.type=LightType.Spot; light.range=62; light.spotAngle=68; light.innerSpotAngle=46;
                light.intensity=560; light.cookie=dippedBeam;
                light.color=new Color(1,.91f,.73f); light.enabled=false;
                lamps.GetArrayElementAtIndex(i).objectReferenceValue = light;
                lenses.GetArrayElementAtIndex(i).objectReferenceValue = lens;
            }
            var contact = root.gameObject.AddComponent<CableContact>();
            var effects = new SerializedObject(contact);
            effects.FindProperty("copper").objectReferenceValue = Asset<Material>("Materials/DockCar/Copper.mat");
            effects.FindProperty("spark").objectReferenceValue = Asset<Material>("Materials/DockCar/Spark.mat");
            effects.ApplyModifiedPropertiesWithoutUndo();
            so.FindProperty("cableContact").objectReferenceValue = contact;
            so.FindProperty("hinge").objectReferenceValue = BuildDriverDoorHinge(root);
            so.FindProperty("doorLeaf").objectReferenceValue = Part("Door_Left_Front").transform;
            so.FindProperty("doorGlass").objectReferenceValue = Part("Win_Door_Left_Front").transform;
            so.FindProperty("unlatch").objectReferenceValue = Asset<AudioClip>("SoundEffects/DockCarDoorOpen.wav");
            so.FindProperty("shut").objectReferenceValue = Asset<AudioClip>("SoundEffects/DockCarDoorShut.wav");
            so.FindProperty("beltModel").objectReferenceValue = Asset<GameObject>("Models/Clear/DriverSeatBelt.fbx");
            so.FindProperty("beltLatch").objectReferenceValue = Asset<AudioClip>("SoundEffects/DockBeltLatch.wav");
            so.FindProperty("beltDraw").objectReferenceValue = Asset<AudioClip>("SoundEffects/DockBeltDraw.wav");
            so.FindProperty("rustle").objectReferenceValue = Asset<AudioClip>("SoundEffects/ClearClothRustle_02.wav");
            so.FindProperty("wireSnap").objectReferenceValue = Asset<AudioClip>("SoundEffects/FlickerBuzz_02.wav");
            var foley = root.gameObject.AddComponent<AudioSource>();
            foley.playOnAwake = false; foley.spatialBlend = .15f;
            so.FindProperty("foley").objectReferenceValue = foley;
            var harbor = root.gameObject.AddComponent<AudioSource>();
            harbor.clip = Asset<AudioClip>("SoundEffects/RoadWind.ogg");
            harbor.spatialBlend = 1; harbor.minDistance = 6; harbor.maxDistance = 29;
            harbor.rolloffMode = AudioRolloffMode.Linear; harbor.volume = .24f; harbor.loop = true;
            so.FindProperty("harbor").objectReferenceValue = harbor;
            var dash = Group(root,"Luz do painel").gameObject.AddComponent<Light>();
            dash.transform.localPosition = seat.localPosition + new Vector3(.12f,-.29f,.08f);
            dash.color = new Color(1f,.81f,.61f); dash.intensity = .23f; dash.range = .88f;
            dash.enabled = false;
            so.FindProperty("dashLight").objectReferenceValue = dash;
            foreach(string side in new[]{"Left","Right"})
            {
                var hand = Group(root,side+" Hand");
                var modelAsset = Asset<GameObject>("Models/Clear/Clear"+side+"Hand.fbx");
                var handModel = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset,hand);
                var skin = handModel.GetComponentInChildren<SkinnedMeshRenderer>();
                skin.sharedMaterial = Asset<Material>("Models/Clear/Clear_Mat.mat");
                for (int pose=0; pose<skin.sharedMesh.blendShapeCount; pose++)
                    skin.SetBlendShapeWeight(pose, 0f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
                hand.gameObject.SetActive(false);
                so.FindProperty(side.ToLowerInvariant()+"Hand").objectReferenceValue = hand;
            }
            var wires = so.FindProperty("wires");
            wires.arraySize = 3;
            for(int i=0;i<3;i++)
            {
                var wire = Group(root,"Chicote "+i).gameObject.AddComponent<LineRenderer>();
                wire.useWorldSpace = false; wire.positionCount = 12;
                wire.widthMultiplier = .005f; wire.numCapVertices = 4;
                wire.generateLightingData = true;
                wire.sharedMaterial = Asset<Material>("Materials/Ship/"+(i==1?"Ship_Rust":"Ship_Dark")+".mat");
                for(int j=0;j<wire.positionCount;j++) wire.SetPosition(j,seat.localPosition+new Vector3(.17f,-.43f,.43f));
                wires.GetArrayElementAtIndex(i).objectReferenceValue = wire;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return car;
        }
    }
}
