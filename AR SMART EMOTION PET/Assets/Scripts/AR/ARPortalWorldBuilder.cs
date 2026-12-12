using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARSmartPet.AR
{
    public enum PortalInteractKind
    {
        Pond,
        GoldenApple,
        RedApple,
        FireflyFlower,
        ToyBall,
        TreasureChest
    }

    /// <summary>
    /// Đánh dấu các điểm tương tác bên trong thế giới Khu Vườn AR Portal
    /// (Hồ Nước, Táo Vàng, Táo Đỏ trên cao, Hoa & Đom Đóm, Quả Bóng, Rương Kho Báu).
    /// Collider chỉ được bật khi người dùng đã bước vào bên trong cổng.
    /// </summary>
    public class ARPortalInteractable : MonoBehaviour
    {
        public PortalInteractKind Kind { get; private set; }
        public int SlotIndex { get; private set; }
        public Vector3 AnchorWorldPos => transform.position;
        private Action<ARPortalInteractable> _onTap;

        public void Setup(PortalInteractKind kind, Action<ARPortalInteractable> onTap, int slotIndex = 0)
        {
            Kind = kind;
            SlotIndex = slotIndex;
            _onTap = onTap;
        }

        public void TriggerTap()
        {
            _onTap?.Invoke(this);
        }
    }

    /// <summary>
    /// Dựng toàn bộ hình học 3D cho Cổng AR Portal & Khu Vườn Cổ Tích bằng Procedural Low-Poly URP:
    /// - Khung vòm cổng gỗ hoa ngoài trời (không dùng stencil).
    /// - Bộ 3 Mask hình vòm (FrontDoorMask, BackExitMask, NearClipBridgeBox) chống flicker near-clip.
    /// - Khu vườn bên trong dùng ARPortalWorldLit & ARPortalSkyDome + hệ thống tương tác đầy đủ:
    ///   2 Cây Táo Đỏ (quả treo cao), Cây Táo Vàng, 3 Cụm Hoa + Đom Đóm bay đậu, Quả Bóng 3D, Hồ Nước, Rương Xu.
    /// </summary>
    public class ARPortalWorldBuilder
    {
        public class AppleFruitSlot
        {
            public GameObject AppleRoot;
            public SphereCollider Collider;
            public bool IsGolden;
            public float RegrowAt;
        }

        public class InteractiveFireflyAgent
        {
            public GameObject Root;
            public Transform Visual;
            public SphereCollider Collider;
            public int CurrentFlowerIdx;
            public int TargetFlowerIdx;
            public bool IsPerched;
            public float StateTimer;
            public float FlightDuration;
            public Vector3 StartLocal;
            public Vector3 EndLocal;
            public float RespawnAt;
        }

        public const float DoorWidth = 1.04f;
        public const float DoorHalfWidth = DoorWidth * 0.5f;
        public const float DoorRectHeight = 1.38f;
        public const float DoorArchRadius = DoorHalfWidth;
        public const float DoorTotalHeight = DoorRectHeight + DoorArchRadius;

        public readonly List<Material> StencilWorldMaterials = new List<Material>();
        public readonly List<Material> CreatedMaterials = new List<Material>();
        public readonly List<Mesh> CreatedMeshes = new List<Mesh>();
        public readonly List<Collider> InteriorColliders = new List<Collider>();
        public readonly List<Transform> AnimatedFireflies = new List<Transform>();
        public readonly List<Vector3> FireflyBaseLocals = new List<Vector3>();

        public readonly List<AppleFruitSlot> AppleSlots = new List<AppleFruitSlot>();
        public readonly List<Vector3> FlowerPerchLocals = new List<Vector3>();
        public readonly List<InteractiveFireflyAgent> FireflyAgents = new List<InteractiveFireflyAgent>();

        public GameObject FrontDoorMask { get; private set; }
        public GameObject BackExitMask { get; private set; }
        public GameObject NearClipBridgeBox { get; private set; }
        public GameObject InsideBackSceneryRoot { get; private set; }

        public Transform ToyBallRoot { get; private set; }
        public Transform ToyBallSphereVisual { get; private set; }
        public Transform ChestLidPivot { get; private set; }
        public Transform ChestCoinsVisual { get; private set; }
        public Transform WaterRippleVisual { get; private set; }
        public Vector3 PetInsideSpawnLocal => new Vector3(0f, 0f, -2.05f);

        private Shader _maskShader;
        private Shader _worldLitShader;
        private Shader _skyDomeShader;
        private Shader _outsideLitShader;
        private Transform _worldRoot;
        private Action<ARPortalInteractable> _onInteractTap;
        private bool _interiorCollidersActive;

        public void Build(
            Transform portalRoot,
            Action<ARPortalInteractable> onInteractTap,
            GameObject[] customInteriorPrefabs = null)
        {
            _onInteractTap = onInteractTap;
            LoadShaders();

            BuildOutsideArchFrame(portalRoot);
            BuildArchMasks(portalRoot);

            GameObject worldObj = new GameObject("PortalInteriorWorld");
            worldObj.transform.SetParent(portalRoot, false);
            _worldRoot = worldObj.transform;

            BuildSkyDome(_worldRoot);
            BuildFrontForest(_worldRoot);
            BuildBackSceneryForInside(_worldRoot);
            BuildInteractiveSpots(_worldRoot);
            BuildAmbientFireflies(_worldRoot);
            SpawnCustomInteriorPrefabs(_worldRoot, customInteriorPrefabs);

            SetStencilCompare(CompareFunction.Equal);
            SetInteriorCollidersEnabled(false);
            if (InsideBackSceneryRoot != null) InsideBackSceneryRoot.SetActive(false);
            if (BackExitMask != null) BackExitMask.SetActive(false);
            if (NearClipBridgeBox != null) NearClipBridgeBox.SetActive(false);
        }

        public void SetStencilCompare(CompareFunction compare)
        {
            int val = (int)compare;
            for (int i = 0; i < StencilWorldMaterials.Count; i++)
            {
                if (StencilWorldMaterials[i] != null)
                {
                    StencilWorldMaterials[i].SetInt("_StencilComp", val);
                }
            }
        }

        public void SetInteriorCollidersEnabled(bool enabled)
        {
            _interiorCollidersActive = enabled;
            for (int i = 0; i < InteriorColliders.Count; i++)
            {
                Collider col = InteriorColliders[i];
                if (col == null) continue;
                if (!col.gameObject.activeInHierarchy)
                {
                    col.enabled = false;
                    continue;
                }
                col.enabled = enabled;
            }
        }

        public void SetAppleSlotVisible(int slotIdx, bool visible)
        {
            if (slotIdx < 0 || slotIdx >= AppleSlots.Count) return;
            AppleFruitSlot slot = AppleSlots[slotIdx];
            if (slot.AppleRoot != null)
            {
                slot.AppleRoot.SetActive(visible);
            }
            if (slot.Collider != null)
            {
                slot.Collider.enabled = visible && _interiorCollidersActive;
            }
        }

        public void SetFireflyAgentVisible(int agentIdx, bool visible)
        {
            if (agentIdx < 0 || agentIdx >= FireflyAgents.Count) return;
            InteractiveFireflyAgent ag = FireflyAgents[agentIdx];
            if (ag.Root != null)
            {
                ag.Root.SetActive(visible);
            }
            if (ag.Collider != null)
            {
                ag.Collider.enabled = visible && _interiorCollidersActive;
            }
        }

        public void TickVisualAnimations(float time, float deltaTime)
        {
            for (int i = 0; i < AnimatedFireflies.Count; i++)
            {
                Transform tf = AnimatedFireflies[i];
                if (tf == null) continue;
                Vector3 basePos = FireflyBaseLocals[i];
                float phase = i * 1.37f;
                tf.localPosition = new Vector3(
                    basePos.x + Mathf.Sin(time * 1.15f + phase) * 0.22f,
                    basePos.y + Mathf.Sin(time * 1.9f + phase * 0.7f) * 0.13f,
                    basePos.z + Mathf.Cos(time * 1.05f + phase) * 0.22f
                );
            }

            TickInteractiveFlowerFireflies(time, deltaTime);

            if (WaterRippleVisual != null)
            {
                float pulse = 1f + Mathf.Sin(time * 2.2f) * 0.045f;
                WaterRippleVisual.localScale = new Vector3(1.15f * pulse, 0.015f, 0.90f * pulse);
            }
        }

        private void TickInteractiveFlowerFireflies(float time, float dt)
        {
            if (FlowerPerchLocals.Count == 0) return;

            for (int i = 0; i < FireflyAgents.Count; i++)
            {
                InteractiveFireflyAgent ag = FireflyAgents[i];
                if (ag.Root == null) continue;

                if (!ag.Root.activeSelf)
                {
                    if (time >= ag.RespawnAt)
                    {
                        SetFireflyAgentVisible(i, true);
                        ag.IsPerched = false;
                        ag.CurrentFlowerIdx = (ag.CurrentFlowerIdx + 1) % FlowerPerchLocals.Count;
                        ag.TargetFlowerIdx = (ag.CurrentFlowerIdx + 1) % FlowerPerchLocals.Count;
                        ag.StartLocal = FlowerPerchLocals[ag.CurrentFlowerIdx] + new Vector3(0f, 0.35f, 0f);
                        ag.EndLocal = FlowerPerchLocals[ag.TargetFlowerIdx];
                        ag.FlightDuration = 2.2f;
                        ag.StateTimer = 0f;
                    }
                    else
                    {
                        continue;
                    }
                }

                ag.StateTimer += dt;
                if (ag.IsPerched)
                {
                    Vector3 perch = FlowerPerchLocals[ag.CurrentFlowerIdx];
                    float bob = Mathf.Sin(time * 4.2f + i * 2.1f) * 0.045f;
                    ag.Root.transform.localPosition = perch + new Vector3(
                        Mathf.Sin(time * 2.0f + i) * 0.03f,
                        0.08f + bob,
                        Mathf.Cos(time * 2.0f + i) * 0.03f
                    );

                    if (ag.StateTimer >= 2.6f + (i % 2) * 0.9f)
                    {
                        ag.IsPerched = false;
                        ag.StateTimer = 0f;
                        ag.FlightDuration = 2.1f + (i % 2) * 0.5f;
                        ag.StartLocal = ag.Root.transform.localPosition;
                        ag.TargetFlowerIdx = (ag.CurrentFlowerIdx + 1 + (i % 2)) % FlowerPerchLocals.Count;
                        if (ag.TargetFlowerIdx == ag.CurrentFlowerIdx)
                        {
                            ag.TargetFlowerIdx = (ag.CurrentFlowerIdx + 1) % FlowerPerchLocals.Count;
                        }
                        ag.EndLocal = FlowerPerchLocals[ag.TargetFlowerIdx] + new Vector3(0f, 0.08f, 0f);
                    }
                }
                else
                {
                    float t = Mathf.Clamp01(ag.StateTimer / Mathf.Max(0.2f, ag.FlightDuration));
                    float smooth = Mathf.SmoothStep(0f, 1f, t);
                    Vector3 pos = Vector3.Lerp(ag.StartLocal, ag.EndLocal, smooth);
                    pos.y += Mathf.Sin(t * Mathf.PI) * 0.38f;
                    pos.x += Mathf.Sin(t * Mathf.PI * 2f + i) * 0.10f;
                    ag.Root.transform.localPosition = pos;

                    if (t >= 1f)
                    {
                        ag.IsPerched = true;
                        ag.StateTimer = 0f;
                        ag.CurrentFlowerIdx = ag.TargetFlowerIdx;
                    }
                }
            }
        }

        public void Dispose()
        {
            for (int i = 0; i < CreatedMaterials.Count; i++)
            {
                if (CreatedMaterials[i] != null) UnityEngine.Object.Destroy(CreatedMaterials[i]);
            }
            CreatedMaterials.Clear();
            StencilWorldMaterials.Clear();

            for (int i = 0; i < CreatedMeshes.Count; i++)
            {
                if (CreatedMeshes[i] != null) UnityEngine.Object.Destroy(CreatedMeshes[i]);
            }
            CreatedMeshes.Clear();

            InteriorColliders.Clear();
            AnimatedFireflies.Clear();
            FireflyBaseLocals.Clear();
            AppleSlots.Clear();
            FlowerPerchLocals.Clear();
            FireflyAgents.Clear();
        }

        private void LoadShaders()
        {
            _maskShader = Resources.Load<Shader>("Shaders/ARPortalMask") ?? Shader.Find("Custom/ARPortalMask");
            _worldLitShader = Resources.Load<Shader>("Shaders/ARPortalWorldLit") ?? Shader.Find("Custom/ARPortalWorldLit");
            _skyDomeShader = Resources.Load<Shader>("Shaders/ARPortalSkyDome") ?? Shader.Find("Custom/ARPortalSkyDome");
            _outsideLitShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        }

        private void BuildOutsideArchFrame(Transform parent)
        {
            GameObject frameRoot = new GameObject("PortalArchFrame");
            frameRoot.transform.SetParent(parent, false);

            Material woodDark = CreateOutsideLitMat(new Color(0.38f, 0.22f, 0.11f));
            Material woodWarm = CreateOutsideLitMat(new Color(0.56f, 0.34f, 0.17f));
            Material stoneMat = CreateOutsideLitMat(new Color(0.56f, 0.58f, 0.60f));
            Material leafMat = CreateOutsideLitMat(new Color(0.20f, 0.64f, 0.26f));
            Material flowerPink = CreateOutsideLitMat(new Color(1.0f, 0.45f, 0.68f));
            Material flowerGold = CreateOutsideLitMat(new Color(1.0f, 0.84f, 0.24f));
            Material lanternGlow = CreateOutsideLitMat(new Color(1.0f, 0.88f, 0.42f), emission: new Color(1.0f, 0.78f, 0.28f) * 1.4f);

            CreatePart(frameRoot.transform, PrimitiveType.Cube, "ThresholdStep",
                new Vector3(0f, 0.015f, 0f), Vector3.zero, new Vector3(1.38f, 0.03f, 0.26f), stoneMat, withCollider: false);

            float pillarX = DoorHalfWidth + 0.075f;
            CreatePart(frameRoot.transform, PrimitiveType.Cube, "LeftPillar",
                new Vector3(-pillarX, DoorRectHeight * 0.5f, 0f), Vector3.zero, new Vector3(0.15f, DoorRectHeight, 0.16f), woodDark, false);
            CreatePart(frameRoot.transform, PrimitiveType.Cube, "RightPillar",
                new Vector3(pillarX, DoorRectHeight * 0.5f, 0f), Vector3.zero, new Vector3(0.15f, DoorRectHeight, 0.16f), woodDark, false);

            CreatePart(frameRoot.transform, PrimitiveType.Cube, "LeftBase",
                new Vector3(-pillarX, 0.09f, 0f), Vector3.zero, new Vector3(0.22f, 0.18f, 0.22f), stoneMat, false);
            CreatePart(frameRoot.transform, PrimitiveType.Cube, "RightBase",
                new Vector3(pillarX, 0.09f, 0f), Vector3.zero, new Vector3(0.22f, 0.18f, 0.22f), stoneMat, false);

            int archSegs = 13;
            float archMidRadius = DoorArchRadius + 0.075f;
            for (int i = 0; i < archSegs; i++)
            {
                float t = (i + 0.5f) / archSegs;
                float angle = Mathf.Lerp(Mathf.PI, 0f, t);
                float px = Mathf.Cos(angle) * archMidRadius;
                float py = DoorRectHeight + Mathf.Sin(angle) * archMidRadius;
                float rotZ = (angle - Mathf.PI * 0.5f) * Mathf.Rad2Deg;

                CreatePart(frameRoot.transform, PrimitiveType.Cube, $"ArchSeg_{i}",
                    new Vector3(px, py, 0f), new Vector3(0f, 0f, rotZ),
                    new Vector3(0.16f, 0.16f, 0.16f), i % 2 == 0 ? woodWarm : woodDark, false);

                if (i % 2 == 0)
                {
                    float leafR = archMidRadius + 0.08f;
                    CreatePart(frameRoot.transform, PrimitiveType.Sphere, $"VineLeaf_{i}",
                        new Vector3(Mathf.Cos(angle) * leafR, DoorRectHeight + Mathf.Sin(angle) * leafR, 0.06f),
                        Vector3.zero, new Vector3(0.13f, 0.10f, 0.10f), leafMat, false);
                }
                if (i == 2 || i == 6 || i == 10)
                {
                    float flR = archMidRadius + 0.11f;
                    CreatePart(frameRoot.transform, PrimitiveType.Sphere, $"ArchFlower_{i}",
                        new Vector3(Mathf.Cos(angle) * flR, DoorRectHeight + Mathf.Sin(angle) * flR, 0.09f),
                        Vector3.zero, new Vector3(0.09f, 0.09f, 0.07f), i == 6 ? flowerGold : flowerPink, false);
                }
            }

            for (int side = -1; side <= 1; side += 2)
            {
                float lx = side * (pillarX + 0.11f);
                float ly = DoorRectHeight - 0.12f;
                CreatePart(frameRoot.transform, PrimitiveType.Cube, $"LanternArm_{side}",
                    new Vector3(side * (pillarX + 0.055f), ly + 0.08f, 0.04f), Vector3.zero,
                    new Vector3(0.14f, 0.035f, 0.035f), woodDark, false);
                CreatePart(frameRoot.transform, PrimitiveType.Sphere, $"LanternOrb_{side}",
                    new Vector3(lx, ly, 0.04f), Vector3.zero, new Vector3(0.09f, 0.12f, 0.09f), lanternGlow, false);

                CreatePart(frameRoot.transform, PrimitiveType.Sphere, $"SideBush_{side}",
                    new Vector3(side * (pillarX + 0.15f), 0.08f, 0.07f), Vector3.zero,
                    new Vector3(0.20f, 0.14f, 0.18f), leafMat, false);
                CreatePart(frameRoot.transform, PrimitiveType.Sphere, $"SideFlower_{side}",
                    new Vector3(side * (pillarX + 0.17f), 0.15f, 0.11f), Vector3.zero,
                    new Vector3(0.06f, 0.06f, 0.06f), side < 0 ? flowerPink : flowerGold, false);
            }
        }

        private void BuildArchMasks(Transform parent)
        {
            Mesh frontArchMesh = CreateArchPlaneMesh(DoorHalfWidth, DoorRectHeight, 16, facePositiveZ: true);
            Mesh backArchMesh = CreateArchPlaneMesh(DoorHalfWidth, DoorRectHeight, 16, facePositiveZ: false);
            Mesh bridgeTunnelMesh = CreateArchTunnelMesh(DoorHalfWidth, DoorRectHeight, 16, zFront: 0.15f, zBack: -0.15f);

            Material frontMaskMat = CreateMaskMat(CullMode.Back);
            Material backMaskMat = CreateMaskMat(CullMode.Back);
            Material bridgeMat = CreateMaskMat(CullMode.Front);

            FrontDoorMask = CreateMeshObject("FrontDoorMask", parent, frontArchMesh, frontMaskMat);
            BackExitMask = CreateMeshObject("BackExitMask", parent, backArchMesh, backMaskMat);
            NearClipBridgeBox = CreateMeshObject("NearClipBridgeBox", parent, bridgeTunnelMesh, bridgeMat);
        }

        private void BuildSkyDome(Transform parent)
        {
            GameObject skyObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            skyObj.name = "PortalSkyDome";
            Collider col = skyObj.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            skyObj.transform.SetParent(parent, false);
            skyObj.transform.localPosition = new Vector3(0f, 1.5f, -3.5f);
            skyObj.transform.localScale = Vector3.one * 24f;

            Material skyMat = new Material(_skyDomeShader != null ? _skyDomeShader : _worldLitShader);
            skyMat.SetInt("_StencilComp", (int)CompareFunction.Equal);
            CreatedMaterials.Add(skyMat);
            StencilWorldMaterials.Add(skyMat);

            MeshRenderer mr = skyObj.GetComponent<MeshRenderer>();
            mr.sharedMaterial = skyMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void BuildFrontForest(Transform parent)
        {
            Material grassMain = CreateWorldMat(new Color(0.32f, 0.72f, 0.30f));
            Material grassDark = CreateWorldMat(new Color(0.22f, 0.56f, 0.24f));
            Material grassHill = CreateWorldMat(new Color(0.27f, 0.64f, 0.28f));
            Material pathStone = CreateWorldMat(new Color(0.76f, 0.72f, 0.62f));
            Material trunkMat = CreateWorldMat(new Color(0.45f, 0.28f, 0.14f));
            Material leafBright = CreateWorldMat(new Color(0.28f, 0.76f, 0.28f));
            Material leafDeep = CreateWorldMat(new Color(0.18f, 0.58f, 0.24f));
            Material houseWall = CreateWorldMat(new Color(0.95f, 0.84f, 0.64f));
            Material houseRoof = CreateWorldMat(new Color(0.88f, 0.34f, 0.24f));
            Material houseTrim = CreateWorldMat(new Color(0.48f, 0.28f, 0.14f));
            Material mushroomCap = CreateWorldMat(new Color(0.94f, 0.24f, 0.24f));
            Material whiteMat = CreateWorldMat(new Color(0.98f, 0.96f, 0.92f));

            CreatePart(parent, PrimitiveType.Cube, "ForestFloor",
                new Vector3(0f, -0.05f, -5.02f), Vector3.zero, new Vector3(14f, 0.10f, 10.0f), grassMain, false);

            for (int i = 0; i < 9; i++)
            {
                float z = -0.35f - i * 0.42f;
                float x = Mathf.Sin(i * 0.55f) * 0.14f;
                float w = 0.38f + (i % 2) * 0.08f;
                CreatePart(parent, PrimitiveType.Cylinder, $"PathStone_{i}",
                    new Vector3(x, 0.01f, z), new Vector3(0f, i * 24f, 0f), new Vector3(w, 0.018f, 0.26f), pathStone, false);
            }

            Vector3[] hillPos =
            {
                new Vector3(-3.8f, 0.25f, -3.2f),
                new Vector3(3.8f, 0.28f, -3.4f),
                new Vector3(-2.8f, 0.45f, -6.8f),
                new Vector3(0.4f, 0.55f, -7.6f),
                new Vector3(3.2f, 0.42f, -6.5f)
            };
            Vector3[] hillScale =
            {
                new Vector3(3.2f, 1.1f, 3.6f),
                new Vector3(3.4f, 1.2f, 3.8f),
                new Vector3(4.2f, 1.5f, 3.4f),
                new Vector3(5.2f, 1.8f, 3.6f),
                new Vector3(4.0f, 1.4f, 3.4f)
            };
            for (int i = 0; i < hillPos.Length; i++)
            {
                CreatePart(parent, PrimitiveType.Sphere, $"BgHill_{i}",
                    hillPos[i], Vector3.zero, hillScale[i], i % 2 == 0 ? grassHill : grassDark, false);
            }

            // Đại Thụ Cổ Thụ + Nhà Tổ Chim của Pip ở góc trái-sau sân
            GameObject homeTree = new GameObject("GreatNestTree");
            homeTree.transform.SetParent(parent, false);
            homeTree.transform.localPosition = new Vector3(-0.95f, 0f, -4.55f);

            CreatePart(homeTree.transform, PrimitiveType.Cylinder, "MainTrunk",
                new Vector3(0f, 1.25f, 0f), Vector3.zero, new Vector3(0.62f, 1.30f, 0.62f), trunkMat, false);
            CreatePart(homeTree.transform, PrimitiveType.Cube, "BranchHolder",
                new Vector3(0.42f, 1.38f, 0.14f), new Vector3(0f, 0f, -22f), new Vector3(0.65f, 0.14f, 0.14f), trunkMat, false);

            Vector3[] canopyOffsets =
            {
                new Vector3(0f, 2.75f, 0f),
                new Vector3(-0.70f, 2.35f, 0.25f),
                new Vector3(0.74f, 2.40f, -0.15f),
                new Vector3(0.10f, 3.25f, 0.15f),
                new Vector3(-0.25f, 2.45f, -0.68f)
            };
            Vector3[] canopyScales =
            {
                new Vector3(2.1f, 1.35f, 2.1f),
                new Vector3(1.55f, 1.15f, 1.55f),
                new Vector3(1.55f, 1.10f, 1.55f),
                new Vector3(1.45f, 1.05f, 1.45f),
                new Vector3(1.40f, 1.05f, 1.40f)
            };
            for (int i = 0; i < canopyOffsets.Length; i++)
            {
                CreatePart(homeTree.transform, PrimitiveType.Sphere, $"Canopy_{i}",
                    canopyOffsets[i], Vector3.zero, canopyScales[i], i % 2 == 0 ? leafBright : leafDeep, false);
            }

            GameObject birdHouse = new GameObject("BirdHouse");
            birdHouse.transform.SetParent(homeTree.transform, false);
            birdHouse.transform.localPosition = new Vector3(0.56f, 1.58f, 0.22f);
            birdHouse.transform.localRotation = Quaternion.Euler(0f, 24f, 0f);

            CreatePart(birdHouse.transform, PrimitiveType.Cube, "HouseBody",
                new Vector3(0f, 0.18f, 0f), Vector3.zero, new Vector3(0.36f, 0.34f, 0.36f), houseWall, false);
            CreatePart(birdHouse.transform, PrimitiveType.Cube, "RoofLeft",
                new Vector3(-0.11f, 0.42f, 0f), new Vector3(0f, 0f, 36f), new Vector3(0.30f, 0.05f, 0.44f), houseRoof, false);
            CreatePart(birdHouse.transform, PrimitiveType.Cube, "RoofRight",
                new Vector3(0.11f, 0.42f, 0f), new Vector3(0f, 0f, -36f), new Vector3(0.30f, 0.05f, 0.44f), houseRoof, false);
            CreatePart(birdHouse.transform, PrimitiveType.Cylinder, "DoorHole",
                new Vector3(0f, 0.20f, 0.18f), new Vector3(90f, 0f, 0f), new Vector3(0.13f, 0.02f, 0.13f), houseTrim, false);
            CreatePart(birdHouse.transform, PrimitiveType.Cube, "PerchStick",
                new Vector3(0f, 0.08f, 0.24f), Vector3.zero, new Vector3(0.14f, 0.03f, 0.14f), houseTrim, false);

            Vector3[] treeCoords =
            {
                new Vector3(-2.65f, 0f, -2.05f),
                new Vector3(2.65f, 0f, -2.15f),
                new Vector3(-3.15f, 0f, -4.05f),
                new Vector3(3.15f, 0f, -4.15f),
                new Vector3(-2.35f, 0f, -5.85f),
                new Vector3(1.95f, 0f, -5.65f),
                new Vector3(-0.15f, 0f, -6.35f)
            };
            float[] treeScales = { 0.85f, 0.92f, 1.15f, 1.08f, 1.25f, 1.12f, 1.30f };
            for (int i = 0; i < treeCoords.Length; i++)
            {
                BuildSmallForestTree(parent, $"ForestTree_{i}", treeCoords[i], treeScales[i], trunkMat, i % 2 == 0 ? leafBright : leafDeep);
            }

            Vector3[] mushroomSpots =
            {
                new Vector3(-1.05f, 0f, -1.25f),
                new Vector3(1.05f, 0f, -1.35f),
                new Vector3(-1.45f, 0f, -3.85f)
            };
            for (int i = 0; i < mushroomSpots.Length; i++)
            {
                Vector3 mp = mushroomSpots[i];
                CreatePart(parent, PrimitiveType.Cylinder, $"MushStem_{i}",
                    mp + new Vector3(0f, 0.06f, 0f), Vector3.zero, new Vector3(0.06f, 0.06f, 0.06f), whiteMat, false);
                CreatePart(parent, PrimitiveType.Sphere, $"MushCap_{i}",
                    mp + new Vector3(0f, 0.13f, 0f), Vector3.zero, new Vector3(0.18f, 0.10f, 0.18f), mushroomCap, false);
            }
        }

        private void BuildBackSceneryForInside(Transform parent)
        {
            GameObject backRoot = new GameObject("InsideBackSceneryRoot");
            backRoot.transform.SetParent(parent, false);
            InsideBackSceneryRoot = backRoot;

            Material grassMain = CreateWorldMat(new Color(0.32f, 0.72f, 0.30f));
            Material grassHill = CreateWorldMat(new Color(0.26f, 0.62f, 0.27f));
            Material trunkMat = CreateWorldMat(new Color(0.45f, 0.28f, 0.14f));
            Material leafBright = CreateWorldMat(new Color(0.28f, 0.76f, 0.28f));
            Material leafDeep = CreateWorldMat(new Color(0.18f, 0.58f, 0.24f));

            CreatePart(backRoot.transform, PrimitiveType.Cube, "BackGrassFloor",
                new Vector3(0f, -0.05f, 3.52f), Vector3.zero, new Vector3(14f, 0.10f, 7.0f), grassMain, false);

            CreatePart(backRoot.transform, PrimitiveType.Sphere, "BackHillLeft",
                new Vector3(-3.6f, 0.30f, 2.8f), Vector3.zero, new Vector3(3.6f, 1.2f, 4.2f), grassHill, false);
            CreatePart(backRoot.transform, PrimitiveType.Sphere, "BackHillRight",
                new Vector3(3.6f, 0.30f, 2.8f), Vector3.zero, new Vector3(3.6f, 1.2f, 4.2f), grassHill, false);
            CreatePart(backRoot.transform, PrimitiveType.Sphere, "BackHillFar",
                new Vector3(0f, 0.45f, 6.2f), Vector3.zero, new Vector3(8.0f, 1.6f, 3.0f), grassHill, false);

            Vector3[] backTrees =
            {
                new Vector3(-2.3f, 0f, 1.6f),
                new Vector3(2.3f, 0f, 1.6f),
                new Vector3(-3.0f, 0f, 3.8f),
                new Vector3(3.0f, 0f, 3.8f),
                new Vector3(0f, 0f, 5.4f)
            };
            for (int i = 0; i < backTrees.Length; i++)
            {
                BuildSmallForestTree(backRoot.transform, $"BackTree_{i}", backTrees[i], 0.95f + (i % 2) * 0.2f,
                    trunkMat, i % 2 == 0 ? leafBright : leafDeep);
            }
        }

        private void BuildInteractiveSpots(Transform parent)
        {
            Material rockMat = CreateWorldMat(new Color(0.60f, 0.62f, 0.65f));
            Material waterMat = CreateWorldMat(new Color(0.20f, 0.78f, 0.94f), emission: new Color(0.06f, 0.26f, 0.34f));
            Material rippleMat = CreateWorldMat(new Color(0.55f, 0.94f, 1.0f), emission: new Color(0.14f, 0.36f, 0.42f));
            Material lilyMat = CreateWorldMat(new Color(0.24f, 0.72f, 0.32f));
            Material lotusMat = CreateWorldMat(new Color(1.0f, 0.56f, 0.76f));

            Material trunkMat = CreateWorldMat(new Color(0.46f, 0.28f, 0.14f));
            Material canopyMat = CreateWorldMat(new Color(0.24f, 0.72f, 0.28f));
            Material canopyRich = CreateWorldMat(new Color(0.19f, 0.64f, 0.25f));
            Material redAppleMat = CreateWorldMat(new Color(0.95f, 0.20f, 0.18f), emission: new Color(0.18f, 0.02f, 0.02f));
            Material goldAppleMat = CreateWorldMat(new Color(1.0f, 0.82f, 0.16f), emission: new Color(0.50f, 0.34f, 0.02f));
            Material leafSmallMat = CreateWorldMat(new Color(0.26f, 0.80f, 0.30f));

            Material chestWood = CreateWorldMat(new Color(0.54f, 0.30f, 0.12f));
            Material chestGold = CreateWorldMat(new Color(0.98f, 0.80f, 0.18f), emission: new Color(0.32f, 0.22f, 0.02f));

            // 1. Hồ Nước Tiên Cảnh (bên phải)
            GameObject pondRoot = new GameObject("PortalPondSpot");
            pondRoot.transform.SetParent(parent, false);
            pondRoot.transform.localPosition = new Vector3(1.22f, 0f, -2.35f);
            AddInteractableCollider(pondRoot, PortalInteractKind.Pond, new Vector3(0f, 0.12f, 0f), 0.72f);

            CreatePart(pondRoot.transform, PrimitiveType.Cylinder, "WaterPool",
                new Vector3(0f, 0.02f, 0f), Vector3.zero, new Vector3(1.22f, 0.02f, 0.96f), waterMat, false);
            GameObject rippleObj = CreatePart(pondRoot.transform, PrimitiveType.Cylinder, "WaterRipple",
                new Vector3(0f, 0.026f, 0f), Vector3.zero, new Vector3(1.15f, 0.015f, 0.90f), rippleMat, false);
            WaterRippleVisual = rippleObj.transform;

            for (int i = 0; i < 10; i++)
            {
                float ang = i * (Mathf.PI * 2f / 10f);
                Vector3 rp = new Vector3(Mathf.Cos(ang) * 0.62f, 0.045f, Mathf.Sin(ang) * 0.48f);
                CreatePart(pondRoot.transform, PrimitiveType.Sphere, $"PondRock_{i}",
                    rp, Vector3.zero, new Vector3(0.18f, 0.09f, 0.16f), rockMat, false);
            }
            CreatePart(pondRoot.transform, PrimitiveType.Cylinder, "LilyPad",
                new Vector3(-0.18f, 0.036f, 0.12f), Vector3.zero, new Vector3(0.22f, 0.01f, 0.22f), lilyMat, false);
            CreatePart(pondRoot.transform, PrimitiveType.Sphere, "LotusFlower",
                new Vector3(-0.18f, 0.065f, 0.12f), Vector3.zero, new Vector3(0.09f, 0.07f, 0.09f), lotusMat, false);

            // 2. Cây Táo Vàng (bên trái phía trước — từng quả trên cao có collider riêng để Pip nhảy lên ăn!)
            BuildFruitTreeWithHighApples(
                parent,
                "PortalGoldenAppleTree",
                new Vector3(-1.25f, 0f, -1.95f),
                treeScale: 1.05f,
                isGolden: true,
                trunkMat,
                canopyMat,
                goldAppleMat,
                leafSmallMat,
                new[]
                {
                    new Vector3(0.32f, 0.88f, 0.44f),
                    new Vector3(-0.30f, 1.02f, 0.38f),
                    new Vector3(0.06f, 1.24f, 0.48f)
                }
            );

            // 3. Hai Cây Táo Đỏ trĩu quả trên tán cao (bên trái-giữa & bên phải-sau hồ)
            BuildFruitTreeWithHighApples(
                parent,
                "PortalRedAppleTree_Left",
                new Vector3(-1.72f, 0f, -3.25f),
                treeScale: 1.18f,
                isGolden: false,
                trunkMat,
                canopyRich,
                redAppleMat,
                leafSmallMat,
                new[]
                {
                    new Vector3(0.38f, 0.90f, 0.42f),
                    new Vector3(0.12f, 1.16f, 0.50f),
                    new Vector3(-0.28f, 1.04f, 0.44f),
                    new Vector3(0.46f, 1.12f, 0.08f)
                }
            );

            BuildFruitTreeWithHighApples(
                parent,
                "PortalRedAppleTree_Right",
                new Vector3(1.62f, 0f, -3.55f),
                treeScale: 1.15f,
                isGolden: false,
                trunkMat,
                canopyMat,
                redAppleMat,
                leafSmallMat,
                new[]
                {
                    new Vector3(-0.36f, 0.92f, 0.42f),
                    new Vector3(-0.08f, 1.18f, 0.48f),
                    new Vector3(0.28f, 1.02f, 0.42f),
                    new Vector3(-0.44f, 1.10f, 0.10f)
                }
            );

            // 4. Ba Cụm Hoa Rực Rỡ + Đom Đóm Bay & Đậu Tương Tác
            BuildFlowerClustersAndFireflies(parent);

            // 5. Quả Bóng Đồ Chơi 3D trên bãi cỏ trung tâm
            BuildGardenToyBall(parent);

            // 6. Rương Kho Báu (giữa sân sau — điểm kiếm Xu chủ lực)
            GameObject chestRoot = new GameObject("PortalTreasureChestSpot");
            chestRoot.transform.SetParent(parent, false);
            chestRoot.transform.localPosition = new Vector3(0.32f, 0f, -3.85f);
            chestRoot.transform.localRotation = Quaternion.Euler(0f, -14f, 0f);
            AddInteractableCollider(chestRoot, PortalInteractKind.TreasureChest, new Vector3(0f, 0.24f, 0f), 0.62f);

            CreatePart(chestRoot.transform, PrimitiveType.Cube, "ChestBase",
                new Vector3(0f, 0.16f, 0f), Vector3.zero, new Vector3(0.58f, 0.32f, 0.40f), chestWood, false);
            CreatePart(chestRoot.transform, PrimitiveType.Cube, "ChestBandL",
                new Vector3(-0.18f, 0.16f, 0f), Vector3.zero, new Vector3(0.06f, 0.34f, 0.42f), chestGold, false);
            CreatePart(chestRoot.transform, PrimitiveType.Cube, "ChestBandR",
                new Vector3(0.18f, 0.16f, 0f), Vector3.zero, new Vector3(0.06f, 0.34f, 0.42f), chestGold, false);
            CreatePart(chestRoot.transform, PrimitiveType.Cube, "ChestLock",
                new Vector3(0f, 0.24f, 0.21f), Vector3.zero, new Vector3(0.10f, 0.12f, 0.04f), chestGold, false);

            GameObject lidPivot = new GameObject("ChestLidPivot");
            lidPivot.transform.SetParent(chestRoot.transform, false);
            lidPivot.transform.localPosition = new Vector3(0f, 0.32f, -0.20f);
            lidPivot.transform.localRotation = Quaternion.Euler(-16f, 0f, 0f);
            ChestLidPivot = lidPivot.transform;
            CreatePart(lidPivot.transform, PrimitiveType.Cube, "ChestLid",
                new Vector3(0f, 0.06f, 0.20f), Vector3.zero, new Vector3(0.60f, 0.14f, 0.42f), chestWood, false);

            GameObject coins = new GameObject("ChestCoins");
            coins.transform.SetParent(chestRoot.transform, false);
            coins.transform.localPosition = new Vector3(0f, 0.32f, 0f);
            ChestCoinsVisual = coins.transform;
            for (int i = 0; i < 4; i++)
            {
                CreatePart(coins.transform, PrimitiveType.Cylinder, $"Coin_{i}",
                    new Vector3((i - 1.5f) * 0.10f, (i % 2) * 0.03f, 0.03f),
                    new Vector3(12f * i, 0f, 0f), new Vector3(0.11f, 0.02f, 0.11f), chestGold, false);
            }
        }

        private void BuildFruitTreeWithHighApples(
            Transform parent,
            string treeName,
            Vector3 localPos,
            float treeScale,
            bool isGolden,
            Material trunkMat,
            Material canopyMat,
            Material appleMat,
            Material leafMat,
            Vector3[] appleLocalOffsets)
        {
            GameObject treeRoot = new GameObject(treeName);
            treeRoot.transform.SetParent(parent, false);
            treeRoot.transform.localPosition = localPos;
            treeRoot.transform.localScale = Vector3.one * treeScale;

            CreatePart(treeRoot.transform, PrimitiveType.Cylinder, "TreeTrunk",
                new Vector3(0f, 0.50f, 0f), Vector3.zero, new Vector3(0.24f, 0.52f, 0.24f), trunkMat, false);
            CreatePart(treeRoot.transform, PrimitiveType.Sphere, "TreeCrownMain",
                new Vector3(0f, 1.12f, 0f), Vector3.zero, new Vector3(1.18f, 0.88f, 1.18f), canopyMat, false);
            CreatePart(treeRoot.transform, PrimitiveType.Sphere, "TreeCrownSide",
                new Vector3(0.30f, 0.98f, 0.18f), Vector3.zero, new Vector3(0.76f, 0.64f, 0.76f), canopyMat, false);
            CreatePart(treeRoot.transform, PrimitiveType.Sphere, "TreeCrownTop",
                new Vector3(-0.14f, 1.44f, 0.06f), Vector3.zero, new Vector3(0.72f, 0.58f, 0.72f), canopyMat, false);

            PortalInteractKind kind = isGolden ? PortalInteractKind.GoldenApple : PortalInteractKind.RedApple;

            for (int i = 0; i < appleLocalOffsets.Length; i++)
            {
                int slotIndex = AppleSlots.Count;
                GameObject appleNode = new GameObject($"HighApple_{slotIndex}");
                appleNode.transform.SetParent(treeRoot.transform, false);
                appleNode.transform.localPosition = appleLocalOffsets[i];

                CreatePart(appleNode.transform, PrimitiveType.Sphere, "AppleBody",
                    Vector3.zero, Vector3.zero, Vector3.one * 0.165f, appleMat, false);
                CreatePart(appleNode.transform, PrimitiveType.Cylinder, "Stem",
                    new Vector3(0f, 0.095f, 0f), new Vector3(0f, 0f, 10f), new Vector3(0.022f, 0.032f, 0.022f), trunkMat, false);
                CreatePart(appleNode.transform, PrimitiveType.Sphere, "Leaf",
                    new Vector3(0.038f, 0.105f, 0f), new Vector3(0f, 0f, -24f), new Vector3(0.065f, 0.022f, 0.038f), leafMat, false);

                SphereCollider sc = AddInteractableCollider(appleNode, kind, Vector3.zero, 0.25f, slotIndex);
                AppleSlots.Add(new AppleFruitSlot
                {
                    AppleRoot = appleNode,
                    Collider = sc,
                    IsGolden = isGolden,
                    RegrowAt = 0f
                });
            }
        }

        private void BuildFlowerClustersAndFireflies(Transform parent)
        {
            Material stemMat = CreateWorldMat(new Color(0.20f, 0.64f, 0.24f));
            Material centerGold = CreateWorldMat(new Color(1.0f, 0.86f, 0.20f), emission: new Color(0.24f, 0.16f, 0.02f));
            Material petalPink = CreateWorldMat(new Color(1.0f, 0.44f, 0.70f));
            Material petalYellow = CreateWorldMat(new Color(1.0f, 0.90f, 0.28f));
            Material petalLavender = CreateWorldMat(new Color(0.68f, 0.46f, 0.98f));
            Material[] clusterPetals = { petalPink, petalYellow, petalLavender };

            Vector3[] clusterBases =
            {
                new Vector3(-0.62f, 0f, -1.48f),
                new Vector3(0.62f, 0f, -2.95f),
                new Vector3(-0.34f, 0f, -2.92f)
            };

            for (int c = 0; c < clusterBases.Length; c++)
            {
                GameObject cluster = new GameObject($"FlowerCluster_{c}");
                cluster.transform.SetParent(parent, false);
                cluster.transform.localPosition = clusterBases[c];

                // Đệm lá xanh dưới chân khóm hoa
                CreatePart(cluster.transform, PrimitiveType.Sphere, "BushBase",
                    new Vector3(0f, 0.08f, 0f), Vector3.zero, new Vector3(0.48f, 0.16f, 0.48f), stemMat, false);

                Vector3[] flowerStems =
                {
                    new Vector3(0f, 0.52f, 0f),
                    new Vector3(-0.14f, 0.40f, 0.09f),
                    new Vector3(0.15f, 0.44f, -0.08f)
                };

                for (int f = 0; f < flowerStems.Length; f++)
                {
                    Vector3 head = flowerStems[f];
                    CreatePart(cluster.transform, PrimitiveType.Cylinder, $"Stem_{f}",
                        new Vector3(head.x, head.y * 0.5f, head.z), Vector3.zero,
                        new Vector3(0.035f, head.y * 0.5f, 0.035f), stemMat, false);

                    CreatePart(cluster.transform, PrimitiveType.Sphere, $"Center_{f}",
                        head, Vector3.zero, new Vector3(0.10f, 0.07f, 0.10f), centerGold, false);

                    for (int p = 0; p < 5; p++)
                    {
                        float ang = p * (Mathf.PI * 2f / 5f);
                        Vector3 pOff = new Vector3(Mathf.Cos(ang) * 0.085f, -0.005f, Mathf.Sin(ang) * 0.085f);
                        CreatePart(cluster.transform, PrimitiveType.Sphere, $"Petal_{f}_{p}",
                            head + pOff, Vector3.zero, new Vector3(0.095f, 0.038f, 0.095f), clusterPetals[c], false);
                    }
                }

                // Tọa độ nhụy bông hoa cao nhất để đom đóm bay tới đậu
                Vector3 perchLocal = clusterBases[c] + new Vector3(0f, 0.56f, 0f);
                FlowerPerchLocals.Add(perchLocal);

                // Bấm thẳng vào khóm hoa cũng kích hoạt bắt đom đóm gần khóm hoa đó (slot âm -(c+1) để phân biệt với agent)
                AddInteractableCollider(cluster, PortalInteractKind.FireflyFlower, new Vector3(0f, 0.45f, 0f), 0.36f, -(c + 1));
            }

            // 2 Con Đom Đóm Phát Sáng lớn bay & đậu giữa 3 khóm hoa (chạm vào Pip nhảy bật lên bắt!)
            Material fireflyCore = CreateWorldMat(new Color(1.0f, 0.95f, 0.35f), emission: new Color(1.0f, 0.88f, 0.22f) * 1.8f);
            Material fireflyWing = CreateWorldMat(new Color(0.88f, 0.98f, 1.0f), emission: new Color(0.35f, 0.55f, 0.65f));

            for (int i = 0; i < 2; i++)
            {
                int startFlower = i % FlowerPerchLocals.Count;
                GameObject ffRoot = new GameObject($"InteractiveFirefly_{i}");
                ffRoot.transform.SetParent(parent, false);
                ffRoot.transform.localPosition = FlowerPerchLocals[startFlower] + new Vector3(0f, 0.10f, 0f);

                GameObject core = CreatePart(ffRoot.transform, PrimitiveType.Sphere, "GlowBody",
                    Vector3.zero, Vector3.zero, Vector3.one * 0.095f, fireflyCore, false);
                CreatePart(ffRoot.transform, PrimitiveType.Sphere, "WingL",
                    new Vector3(-0.065f, 0.035f, 0f), new Vector3(0f, 0f, 22f), new Vector3(0.085f, 0.018f, 0.045f), fireflyWing, false);
                CreatePart(ffRoot.transform, PrimitiveType.Sphere, "WingR",
                    new Vector3(0.065f, 0.035f, 0f), new Vector3(0f, 0f, -22f), new Vector3(0.085f, 0.018f, 0.045f), fireflyWing, false);

                SphereCollider sc = AddInteractableCollider(ffRoot, PortalInteractKind.FireflyFlower, Vector3.zero, 0.28f, i);
                FireflyAgents.Add(new InteractiveFireflyAgent
                {
                    Root = ffRoot,
                    Visual = core.transform,
                    Collider = sc,
                    CurrentFlowerIdx = startFlower,
                    TargetFlowerIdx = (startFlower + 1) % FlowerPerchLocals.Count,
                    IsPerched = i == 0,
                    StateTimer = 0f,
                    FlightDuration = 2.2f,
                    StartLocal = FlowerPerchLocals[startFlower] + new Vector3(0f, 0.12f, 0f),
                    EndLocal = FlowerPerchLocals[(startFlower + 1) % FlowerPerchLocals.Count] + new Vector3(0f, 0.10f, 0f),
                    RespawnAt = 0f
                });
            }
        }

        private void BuildGardenToyBall(Transform parent)
        {
            Material ballWhite = CreateWorldMat(new Color(0.98f, 0.97f, 0.94f));
            Material ballRed = CreateWorldMat(new Color(0.95f, 0.26f, 0.24f));
            Material ballBlue = CreateWorldMat(new Color(0.20f, 0.58f, 0.96f));
            Material ballYellow = CreateWorldMat(new Color(1.0f, 0.82f, 0.18f));
            Material shadowDiscMat = CreateWorldMat(new Color(0.14f, 0.32f, 0.14f));

            GameObject ballRoot = new GameObject("PortalToyBallSpot");
            ballRoot.transform.SetParent(parent, false);
            ballRoot.transform.localPosition = new Vector3(0.46f, 0f, -1.42f);
            ToyBallRoot = ballRoot.transform;

            CreatePart(ballRoot.transform, PrimitiveType.Cylinder, "BallContactShadow",
                new Vector3(0f, 0.012f, 0f), Vector3.zero, new Vector3(0.28f, 0.005f, 0.28f), shadowDiscMat, false);

            GameObject spherePivot = new GameObject("BallSpherePivot");
            spherePivot.transform.SetParent(ballRoot.transform, false);
            spherePivot.transform.localPosition = new Vector3(0f, 0.135f, 0f);
            ToyBallSphereVisual = spherePivot.transform;

            CreatePart(spherePivot.transform, PrimitiveType.Sphere, "BallMain",
                Vector3.zero, Vector3.zero, Vector3.one * 0.26f, ballWhite, false);
            CreatePart(spherePivot.transform, PrimitiveType.Sphere, "StripeRed",
                Vector3.zero, Vector3.zero, new Vector3(0.272f, 0.10f, 0.272f), ballRed, false);
            CreatePart(spherePivot.transform, PrimitiveType.Sphere, "StripeBlue",
                Vector3.zero, new Vector3(0f, 0f, 90f), new Vector3(0.270f, 0.09f, 0.270f), ballBlue, false);
            CreatePart(spherePivot.transform, PrimitiveType.Sphere, "CapTop",
                new Vector3(0f, 0.085f, 0f), Vector3.zero, new Vector3(0.14f, 0.11f, 0.14f), ballYellow, false);

            AddInteractableCollider(ballRoot, PortalInteractKind.ToyBall, new Vector3(0f, 0.14f, 0f), 0.32f);
        }

        private void BuildAmbientFireflies(Transform parent)
        {
            Material glowMat = CreateWorldMat(new Color(1.0f, 0.94f, 0.42f), emission: new Color(1.0f, 0.88f, 0.24f) * 1.4f);
            Vector3[] spots =
            {
                new Vector3(-1.0f, 1.35f, -3.4f),
                new Vector3(1.2f, 0.85f, -2.5f),
                new Vector3(0.25f, 1.25f, -4.1f),
                new Vector3(-1.5f, 1.15f, -2.2f)
            };

            for (int i = 0; i < spots.Length; i++)
            {
                GameObject ff = CreatePart(parent, PrimitiveType.Sphere, $"AmbientFirefly_{i}",
                    spots[i], Vector3.zero, Vector3.one * 0.048f, glowMat, false);
                AnimatedFireflies.Add(ff.transform);
                FireflyBaseLocals.Add(spots[i]);
            }
        }

        private void SpawnCustomInteriorPrefabs(Transform parent, GameObject[] customPrefabs)
        {
            if (customPrefabs == null || customPrefabs.Length == 0) return;

            for (int i = 0; i < customPrefabs.Length; i++)
            {
                GameObject prefab = customPrefabs[i];
                if (prefab == null) continue;

                GameObject instance = UnityEngine.Object.Instantiate(prefab, parent, false);
                float angle = Mathf.Lerp(-65f, 65f, customPrefabs.Length == 1 ? 0.5f : (float)i / (customPrefabs.Length - 1));
                float rad = angle * Mathf.Deg2Rad;
                float dist = 3.2f + (i % 2) * 0.8f;
                instance.transform.localPosition = new Vector3(Mathf.Sin(rad) * dist, 0f, -Mathf.Cos(rad) * dist);

                foreach (Collider col in instance.GetComponentsInChildren<Collider>(true))
                {
                    col.enabled = false;
                }

                foreach (Renderer rend in instance.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] mats = rend.sharedMaterials;
                    Material[] cloned = new Material[mats.Length];
                    for (int m = 0; m < mats.Length; m++)
                    {
                        Material src = mats[m];
                        Color baseColor = Color.white;
                        Texture baseTex = null;
                        if (src != null)
                        {
                            if (src.HasProperty("_BaseColor")) baseColor = src.GetColor("_BaseColor");
                            else if (src.HasProperty("_Color")) baseColor = src.GetColor("_Color");
                            if (src.HasProperty("_BaseMap")) baseTex = src.GetTexture("_BaseMap");
                            else if (src.HasProperty("_MainTex")) baseTex = src.GetTexture("_MainTex");
                        }
                        cloned[m] = CreateWorldMat(baseColor, texture: baseTex);
                    }
                    rend.sharedMaterials = cloned;
                }
            }
        }

        private void BuildSmallForestTree(Transform parent, string name, Vector3 localPos, float scale, Material trunkMat, Material leafMat)
        {
            GameObject tree = new GameObject(name);
            tree.transform.SetParent(parent, false);
            tree.transform.localPosition = localPos;
            tree.transform.localScale = Vector3.one * scale;

            CreatePart(tree.transform, PrimitiveType.Cylinder, "Trunk",
                new Vector3(0f, 0.52f, 0f), Vector3.zero, new Vector3(0.20f, 0.55f, 0.20f), trunkMat, false);
            CreatePart(tree.transform, PrimitiveType.Sphere, "Crown1",
                new Vector3(0f, 1.28f, 0f), Vector3.zero, new Vector3(1.10f, 0.92f, 1.10f), leafMat, false);
            CreatePart(tree.transform, PrimitiveType.Sphere, "Crown2",
                new Vector3(0f, 1.72f, 0f), Vector3.zero, new Vector3(0.74f, 0.68f, 0.74f), leafMat, false);
        }

        private SphereCollider AddInteractableCollider(
            GameObject target,
            PortalInteractKind kind,
            Vector3 center,
            float radius,
            int slotIndex = 0)
        {
            SphereCollider sc = target.AddComponent<SphereCollider>();
            sc.center = center;
            sc.radius = radius;
            sc.isTrigger = true;
            InteriorColliders.Add(sc);

            ARPortalInteractable interactable = target.AddComponent<ARPortalInteractable>();
            interactable.Setup(kind, _onInteractTap, slotIndex);
            return sc;
        }

        private GameObject CreatePart(
            Transform parent,
            PrimitiveType type,
            string name,
            Vector3 localPos,
            Vector3 localEuler,
            Vector3 localScale,
            Material mat,
            bool withCollider)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (!withCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.Destroy(col);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go;
        }

        private GameObject CreateMeshObject(string name, Transform parent, Mesh mesh, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        private Material CreateMaskMat(CullMode cullMode)
        {
            Material mat = new Material(_maskShader != null ? _maskShader : _outsideLitShader);
            mat.SetInt("_CullMode", (int)cullMode);
            CreatedMaterials.Add(mat);
            return mat;
        }

        private Material CreateWorldMat(Color baseColor, Color emission = default, Texture texture = null)
        {
            Material mat = new Material(_worldLitShader != null ? _worldLitShader : _outsideLitShader);
            mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission);
            if (texture != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", texture);
            mat.SetInt("_StencilComp", (int)CompareFunction.Equal);
            CreatedMaterials.Add(mat);
            StencilWorldMaterials.Add(mat);
            return mat;
        }

        private Material CreateOutsideLitMat(Color baseColor, Color emission = default)
        {
            Material mat = new Material(_outsideLitShader);
            mat.color = baseColor;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (emission != default && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            CreatedMaterials.Add(mat);
            return mat;
        }

        private Mesh CreateArchPlaneMesh(float halfWidth, float rectHeight, int arcSegments, bool facePositiveZ)
        {
            Mesh mesh = new Mesh { name = facePositiveZ ? "ArchMaskFront" : "ArchMaskBack" };
            int arcVertCount = arcSegments + 1;
            Vector3[] verts = new Vector3[2 + arcVertCount + 1];
            verts[0] = new Vector3(-halfWidth, 0f, 0f);
            verts[1] = new Vector3(halfWidth, 0f, 0f);
            for (int i = 0; i <= arcSegments; i++)
            {
                float angle = Mathf.Lerp(0f, Mathf.PI, (float)i / arcSegments);
                verts[2 + i] = new Vector3(Mathf.Cos(angle) * halfWidth, rectHeight + Mathf.Sin(angle) * halfWidth, 0f);
            }
            int centerIdx = verts.Length - 1;
            verts[centerIdx] = new Vector3(0f, rectHeight * 0.5f, 0f);

            int[] ring = new int[2 + arcVertCount];
            ring[0] = 0;
            ring[1] = 1;
            for (int i = 0; i <= arcSegments; i++)
            {
                ring[2 + i] = 2 + i;
            }

            List<int> tris = new List<int>(ring.Length * 3);
            for (int i = 0; i < ring.Length; i++)
            {
                int a = ring[i];
                int b = ring[(i + 1) % ring.Length];
                if (facePositiveZ)
                {
                    tris.Add(centerIdx);
                    tris.Add(a);
                    tris.Add(b);
                }
                else
                {
                    tris.Add(centerIdx);
                    tris.Add(b);
                    tris.Add(a);
                }
            }

            mesh.vertices = verts;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            CreatedMeshes.Add(mesh);
            return mesh;
        }

        private Mesh CreateArchTunnelMesh(float halfWidth, float rectHeight, int arcSegments, float zFront, float zBack)
        {
            Mesh mesh = new Mesh { name = "ArchMaskTunnel" };
            List<Vector3> ringProfile = new List<Vector3>(2 + arcSegments + 1)
            {
                new Vector3(-halfWidth, 0f, 0f),
                new Vector3(halfWidth, 0f, 0f)
            };
            for (int i = 0; i <= arcSegments; i++)
            {
                float angle = Mathf.Lerp(0f, Mathf.PI, (float)i / arcSegments);
                ringProfile.Add(new Vector3(Mathf.Cos(angle) * halfWidth, rectHeight + Mathf.Sin(angle) * halfWidth, 0f));
            }

            int n = ringProfile.Count;
            Vector3[] verts = new Vector3[n * 2 + 2];
            for (int i = 0; i < n; i++)
            {
                Vector3 p = ringProfile[i];
                verts[i] = new Vector3(p.x, p.y, zFront);
                verts[n + i] = new Vector3(p.x, p.y, zBack);
            }
            int frontCenter = n * 2;
            int backCenter = n * 2 + 1;
            verts[frontCenter] = new Vector3(0f, rectHeight * 0.5f, zFront);
            verts[backCenter] = new Vector3(0f, rectHeight * 0.5f, zBack);

            List<int> tris = new List<int>(n * 12);
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                tris.Add(frontCenter);
                tris.Add(i);
                tris.Add(next);

                tris.Add(backCenter);
                tris.Add(n + next);
                tris.Add(n + i);

                tris.Add(i);
                tris.Add(n + next);
                tris.Add(next);

                tris.Add(i);
                tris.Add(n + i);
                tris.Add(n + next);
            }

            mesh.vertices = verts;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            CreatedMeshes.Add(mesh);
            return mesh;
        }
    }
}
