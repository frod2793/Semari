using System.Collections;
using System.Reflection;
using System.Linq;
using Fusion;
using GW_Devpirot.Network;
using GW_Devpirot.Player;
using GW_Devpirot.Systems;
using GW_Devpirot.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Assert = NUnit.Framework.Assert;

namespace GW_Devpirot.Tests
{
    public sealed class PostureNetworkPlayModeTests
    {
        private GameObject m_environment;
        private NetworkRunner m_runner;
        private NetworkManager m_manager;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            m_environment = new GameObject("PostureNetworkTest");
            var managerGo = new GameObject("Manager");
            managerGo.transform.SetParent(m_environment.transform);
            m_manager = managerGo.AddComponent<NetworkManager>();
            m_manager.IsTestMode = true;
            m_runner = m_environment.AddComponent<NetworkRunner>();
            m_runner.ProvideInput = true;
            typeof(NetworkManager).GetField("m_runner", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(m_manager, m_runner);
            var start = m_runner.StartGame(new StartGameArgs { GameMode = GameMode.Single,
                SceneManager = m_environment.AddComponent<NetworkSceneManagerDefault>() });
            while (!start.IsCompleted) yield return null;
            Assert.That(start.Result.Ok, Is.True);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (m_runner != null)
            {
                var shutdown = m_runner.Shutdown();
                while (!shutdown.IsCompleted) yield return null;
            }
            Object.Destroy(m_environment);
            yield return null;
        }

        [UnityTest]
        public IEnumerator UnreadyHost_StartRequestShowsReadyMessage()
        {
            var go = new GameObject("WaitingRoom", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(m_environment.transform);
            var model = new RoomWaitingPanelViewModel(m_manager, new SessionContextService());
            try
            {
                var view = go.AddComponent<RoomWaitingPanelView>();
                view.Construct(model);
                view.Initialize(null);
                view.func_OnStartGameButtonClick();
                yield return new WaitForSecondsRealtime(0.25f);
                var message = go.transform.Find("StartReadyMessage");
                Assert.That(message, Is.Not.Null, "An unready host's actual start request must reach the view.");
                Assert.That(message.GetComponent<CanvasGroup>().alpha, Is.GreaterThan(0.9f));
                Assert.That(message.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("레디하세요"));
            }
            finally { Object.DestroyImmediate(go); model.Dispose(); }
        }

        [UnityTest]
        public IEnumerator Walking_AllCharactersMaintainSpeedAndBoundedCadence()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(m_environment.transform);
            floor.transform.position = new Vector3(1000f, -0.1f, 1000f);
            floor.transform.localScale = new Vector3(20f, 0.2f, 20f);
            var inputGo = new GameObject("WalkingInput");
            inputGo.transform.SetParent(m_environment.transform);
            var input = inputGo.AddComponent<PlayerInputHandler>();
            input.enabled = false;
            m_manager.LocalInput = input;
            m_runner.AddCallbacks(m_manager);
            foreach (string character in new[] { "Dog", "Cat", "Monkey" })
            {
                string path = character == "Monkey" ? "Assets/_Game/Prefabs/Player.prefab"
                    : "Assets/_Game/Prefabs/Players/Player_" + character + ".prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var spawned = m_runner.Spawn(prefab.GetComponent<NetworkObject>(), new Vector3(1000f, 0.01f, 1000f),
                    Quaternion.identity, m_runner.LocalPlayer, (runner, obj) => {
                        foreach (var behaviour in obj.GetComponentsInChildren<MonoBehaviour>(true))
                            if (!(behaviour is SimpleNetworkPlayerController) && !(behaviour is PlayerAnimationView)) behaviour.enabled = false;
                    });
                SetInput(input, "MoveInput", Vector2.up);
                yield return new WaitForSeconds(0.35f);
                var animator = spawned.GetComponentInChildren<Animator>();
                float phase = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                float simulationTime = (float)m_runner.SimulationTime;
                float renderTime = Time.time;
                int frame = Time.frameCount;
                Vector3 before = spawned.transform.position;
                yield return new WaitForSeconds(0.9f);
                float actualSpeed = (spawned.transform.position - before).magnitude / ((float)m_runner.SimulationTime - simulationTime);
                float cadence = (animator.GetCurrentAnimatorStateInfo(0).normalizedTime - phase) / (Time.time - renderTime);
                Assert.That(Time.frameCount, Is.GreaterThan(frame + 5), "The live game must advance frames.");
                Assert.That(actualSpeed, Is.EqualTo(4f).Within(0.2f), character + " walking speed changed.");
                Assert.That(cadence, Is.InRange(1f, 4f), character + " gait is too slow or excessively fast.");
                Assert.That(animator.GetCurrentAnimatorClipInfo(0).Any(info => info.clip.name == "Walk_" + character), Is.True);
                SetInput(input, "MoveInput", Vector2.zero);
                m_runner.Despawn(spawned);
                yield return null;
            }
            m_runner.RemoveCallbacks(m_manager);
        }

        [UnityTest]
        public IEnumerator CardThrowRpc_ReachesBothPlayableCharacterAnimators()
        {
            foreach (string character in new[] { "Cat", "Dog" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Players/Player_" + character + ".prefab");
                var actor = m_runner.Spawn(prefab.GetComponent<NetworkObject>(), new Vector3(1000f, 10f, 1000f),
                    Quaternion.identity, m_runner.LocalPlayer, (runner, obj) => {
                        foreach (var behaviour in obj.GetComponentsInChildren<MonoBehaviour>(true))
                            if (!(behaviour is SimpleNetworkPlayerController) && !(behaviour is PlayerAnimationView)
                                && !(behaviour is PlayerInteractionController)) behaviour.enabled = false;
                    });
                var animator = actor.GetComponentInChildren<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var interaction = actor.GetComponentInChildren<PlayerInteractionController>();
                yield return null;
                typeof(PlayerInteractionController).GetMethod("RPC_PlayThrowCardAnimation", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(interaction, null);
                yield return new WaitForSeconds(0.1f);
                int layer = animator.GetLayerIndex("Card Upper Body");
                Assert.That(layer, Is.GreaterThanOrEqualTo(0), character + " card layer missing.");
                Assert.That(animator.GetLayerWeight(layer), Is.GreaterThan(0.9f), character + " RPC did not activate card motion.");
                Assert.That(animator.GetCurrentAnimatorStateInfo(layer).shortNameHash,
                    Is.EqualTo(Animator.StringToHash("ThrowCard")), character + " RPC did not reach the actual Animator.");
                m_runner.Despawn(actor);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator CarryVisual_ResolvesLiveHeldObjectAndReleasesOwnedPose()
        {
            var summaryRows = new System.Collections.Generic.List<string>();
            const string summaryPath = "/tmp/gw-carry-ik/runtime-carry-summary.json";
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(summaryPath));
            System.IO.File.WriteAllText(summaryPath, "{\"completed\":false,\"reports\":[]}");
            const string failurePath = "/tmp/gw-carry-ik/runtime-first-failure.json";
            System.IO.File.WriteAllText(failurePath, "{\"captured\":false}");
            bool capturedFailure = false;
            int headOwnedSamples = 0, headDisableChecks = 0, headExternalWriterChecks = 0;
            bool headWrittenMismatch = false;
            /// <summary>[기능]: 소지 머리 포즈의 실제 소유 필드를 읽습니다. [작성자]: 윤승종</summary>
            object ReadHead(PlayerAnimationView target, string name) => typeof(PlayerAnimationView)
                .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
            bool headCheckPending = false;
            string headCheckError = null;
            /// <summary>[기능]: 실제 보정이 관측된 프레임의 모든 LateUpdate가 끝난 뒤 원복 소유권을 검사합니다. [작성자]: 윤승종</summary>
            IEnumerator CheckObservedHead(PlayerAnimationView view, Transform ownedHead, Quaternion original, Quaternion written, int observedFrame, bool externalWriter)
            {
                yield return new WaitForEndOfFrame();
                bool disabled = false, wroteExternal = false;
                try
                {
                    Assert.That(Time.frameCount, Is.EqualTo(observedFrame), "실제 머리 보정 관측 프레임을 놓쳤습니다.");
                    Assert.That(ReadHead(view, "m_carryHead"), Is.SameAs(ownedHead), "관측된 머리 회전 소유권이 사라졌습니다.");
                    Assert.That(ownedHead.localRotation, Is.EqualTo(written), "실제 소지 머리 회전과 소유 기록이 다릅니다.");
                    Assert.That(Quaternion.Angle(original, written), Is.GreaterThan(0f), "회전 변화 없는 소유 기록은 원복 검증이 아닙니다.");
                    if (externalWriter)
                    {
                        ownedHead.localRotation = Quaternion.AngleAxis(5f, Vector3.up) * written;
                        wroteExternal = true;
                        var external = ownedHead.localRotation;
                        typeof(PlayerAnimationView).GetMethod("ResetCarryPresentation", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, null);
                        Assert.That(ownedHead.localRotation, Is.EqualTo(external), "해제가 외부 작성자의 머리 회전을 덮었습니다.");
                        headExternalWriterChecks++;
                    }
                    else
                    {
                        disabled = true;
                        view.enabled = false;
                        Assert.That(Quaternion.Angle(ownedHead.localRotation, original), Is.LessThan(.1f), "비활성화 후 소지 머리 비틀림이 남았습니다.");
                        headDisableChecks++;
                    }
                    Assert.That(ReadHead(view, "m_carryHead"), Is.Null, "머리 회전 소유권이 해제되지 않았습니다.");
                    Assert.That(Time.frameCount, Is.EqualTo(observedFrame), "Animator 재평가가 원복 실패를 가렸습니다.");
                }
                catch (System.Exception exception) { headCheckError = exception.ToString(); }
                finally
                {
                    if (wroteExternal && ownedHead != null) { ownedHead.localRotation = original; }
                    if (disabled && view != null) { view.enabled = true; }
                    headCheckPending = false;
                }
            }
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(m_environment.transform);
            floor.transform.position = new Vector3(1000f, 9.9f, 1000f);
            floor.transform.localScale = new Vector3(20f, 0.2f, 20f);
            var inputGo = new GameObject("CarryInput");
            inputGo.transform.SetParent(m_environment.transform);
            var input = inputGo.AddComponent<PlayerInputHandler>();
            input.enabled = false;
            input.SetInteractForAutomation(true);
            m_manager.LocalInput = input;
            m_runner.AddCallbacks(m_manager);
            foreach (string itemName in new[] { "LabSmallKeyBlue", "LabLaptopBlack", "LabCrate" })
            foreach (string character in new[] { "Cat", "Dog" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Players/Player_" + character + ".prefab");
                var actor = m_runner.Spawn(prefab.GetComponent<NetworkObject>(), new Vector3(1000f, 10.01f, 1000f),
                    Quaternion.identity, m_runner.LocalPlayer, (runner, obj) => {
                        foreach (var behaviour in obj.GetComponentsInChildren<MonoBehaviour>(true))
                            if (!(behaviour is SimpleNetworkPlayerController) && !(behaviour is PlayerAnimationView)
                                && !(behaviour is PlayerInteractionController)) behaviour.enabled = false;
                    });
                var interaction = actor.GetComponentInChildren<PlayerInteractionController>();
                var view = actor.GetComponentInChildren<PlayerAnimationView>();
                // 테스트 액터는 카메라 밖에 있습니다. 실제 Native IK 평가를 관측하도록 컬링만 해제합니다.
                var carryAnimator = actor.GetComponentInChildren<Animator>();
                carryAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                bool applied = false;
                int pendingHandMask = 0, appliedHandMask = 0;
                string lastStage = "no native callback";
                float nearestRejection = float.PositiveInfinity;
                string leftCandidate = "none", leftChain = "none", postGeometry = "none";
                var localBefore = new Vector3[4];
                var maximumLocalShift = new float[2];
                var recentMasks = new System.Collections.Generic.Queue<string>();
                var carryTimeline = new System.Collections.Generic.Queue<string>();
                var lastResults = new Vector4[2]; var lastElapsed = new double[2]; var lastPostFrames = new[] { -1, -1 };
                var intervalCount = new int[2]; var intervalTotal = new double[2]; var intervalMax = new double[2];
                Transform summaryItem = null;
                var failureGoals = new CarryFailureGoal[2];
                var originalShoulders = new Vector3[2]; var originalClavicles = new Vector3[2]; var plannedShoulders = new Vector3[2];
                /// <summary>[기능]: 기존 검사 시점의 실제 후처리 결과와 표시·물리 좌표를 성공 여부와 무관하게 누적 저장합니다. [작성자]: 윤승종</summary>
                void SaveRuntimeSample(string phase, bool requestedCrouch, bool observed)
                {
                    var networkBody = summaryItem != null ? summaryItem.GetComponent("NetworkRigidbody3D") : null;
                    var visual = networkBody != null ? networkBody.GetType().GetProperty("InterpolationTarget").GetValue(networkBody) as Transform : null;
                    var body = summaryItem != null ? summaryItem.GetComponent<Rigidbody>() : null;
                    var owned = typeof(PlayerAnimationView).GetField("m_carryPresentation", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view) as Transform;
                    var savedPosition = (Vector3)typeof(PlayerAnimationView).GetField("m_carryPresentationLocalPosition", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
                    var savedRotation = (Quaternion)typeof(PlayerAnimationView).GetField("m_carryPresentationLocalRotation", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
                    var row = new CarryRuntimeSummaryRow {
                        character = character, item = itemName, phase = phase, requestedCrouch = requestedCrouch, observed = observed,
                        actualPosture = actor.GetComponent<SimpleNetworkPlayerController>().Posture.ToString(), frame = Time.frameCount,
                        mask = appliedHandMask, leftPostFrame = lastPostFrames[0], rightPostFrame = lastPostFrames[1],
                        leftResult = new[] { lastResults[0].x, lastResults[0].y, lastResults[0].z, lastResults[0].w },
                        rightResult = new[] { lastResults[1].x, lastResults[1].y, lastResults[1].z, lastResults[1].w },
                        leftSolverMs = lastElapsed[0], rightSolverMs = lastElapsed[1],
                        intervalCounts = (int[])intervalCount.Clone(), intervalTotalMs = (double[])intervalTotal.Clone(), intervalMaxMs = (double[])intervalMax.Clone(),
                        actorPosition = Numeric(actor.transform.position), physicalPosition = body != null ? Numeric(body.position) : null,
                        rootPosition = summaryItem != null ? Numeric(summaryItem.position) : null,
                        visualPosition = visual != null ? Numeric(visual.position) : null,
                        visualLocalPosition = visual != null ? Numeric(visual.localPosition) : null,
                        visualLocalRotation = visual != null ? new[] { visual.localRotation.x, visual.localRotation.y, visual.localRotation.z, visual.localRotation.w } : null,
                        savedLocalPosition = Numeric(savedPosition), savedLocalRotation = new[] { savedRotation.x, savedRotation.y, savedRotation.z, savedRotation.w },
                        viewOwnsPresentation = owned != null, anchor = Numeric(interaction.CarryAnchorPosition),
                        note = "result=[predicted exact mixed clearance,crossings,candidateCount,reconstructionError]; actual BakeMesh contracts are separate Native evidence; frame IDs expose stale observations"
                            + "; headOwnedSamples=" + headOwnedSamples + "; headDisableChecks=" + headDisableChecks
                            + "; headExternalWriterChecks=" + headExternalWriterChecks
                    };
                    summaryRows.Add(JsonUtility.ToJson(row));
                    System.IO.File.WriteAllText(summaryPath, "{\"completed\":false,\"reports\":[" + string.Join(",", summaryRows) + "]}");
                    if (!observed || (phase != "acquisition" && phase != "settled")) { return; }
                    for (int side = 0; side < 2; side++)
                    {
                        if ((appliedHandMask & (1 << side)) == 0) { continue; }
                        string context = character + "/" + itemName + " phase=" + phase
                            + " crouching=" + requestedCrouch + " side=" + side;
                        Assert.That(lastPostFrames[side], Is.GreaterThanOrEqualTo(Time.frameCount - 1),
                            context + " 소지 후처리 결과가 현재 관측 프레임보다 오래됐습니다.");
                        Assert.That(lastResults[side].x, Is.GreaterThanOrEqualTo(0f),
                            context + " 실제 혼합 스킨 후보가 몸통 안에 있습니다.");
                        Assert.That(lastResults[side].y, Is.EqualTo(0f),
                            context + " 실제 혼합 스킨 후보가 몸통과 교차합니다.");
                    }
                }
                /// <summary>[기능]: Unity 벡터의 수치 성분만 JSON에 기록합니다. [작성자]: 윤승종</summary>
                float[] Numeric(Vector3 point) => new[] { point.x, point.y, point.z };
                /// <summary>[기능]: 동일 Native 프레임의 실제 플레이어·물체·anchor 위치와 실행 시간을 실패 증거로 보존합니다. [작성자]: 윤승종</summary>
                void RecordCarryTimeline(string stage)
                {
                    string itemPose = "missing";
                    if (interaction.TryGetHeldVisualObject(out var currentHeld))
                    {
                        var renderer = currentHeld.GetComponentInChildren<Renderer>();
                        itemPose = currentHeld.transform.position.ToString("F9") + " rotation=" + currentHeld.transform.rotation.ToString("F9")
                            + " boundsCenter=" + (renderer != null ? renderer.bounds.center.ToString("F9") : "none");
                    }
                    carryTimeline.Enqueue("frame=" + Time.frameCount + " tick=" + m_runner.Tick + " stage=" + stage
                        + " delta=" + Time.deltaTime.ToString("R") + " real=" + Time.realtimeSinceStartupAsDouble.ToString("R")
                        + " root=" + actor.transform.position.ToString("F9") + " model=" + carryAnimator.transform.position.ToString("F9")
                        + " item=" + itemPose + " anchor=" + interaction.CarryAnchorPosition.ToString("F9"));
                    while (carryTimeline.Count > 12) carryTimeline.Dequeue();
                }
                view.CarryIKAnchorDiagnostic = (plannedAnchor, requestedHand, actualSurface) =>
                    RecordCarryTimeline("anchorPlan planned=" + plannedAnchor.ToString("F9") + " requested=" + requestedHand.ToString("F9")
                        + " surface=" + actualSurface.ToString("F9"));
                view.CarryIKCandidateDiagnostic = (face, orientation, wrist, height, reach, front) => {
                    if (view.CarryIKDiagnosticSurfaceSide != 0) return;
                    float rejection = Mathf.Max(height, Mathf.Max(reach, front));
                    if (rejection >= nearestRejection) return;
                    nearestRejection = rejection;
                    leftCandidate = "face=" + face + " orientation=" + orientation + " wrist=" + wrist.ToString("F9")
                        + " height=" + height.ToString("R") + " reach=" + reach.ToString("R") + " front=" + front.ToString("R");
                };
                view.CarryIKArmDiagnostic = (side, hint, plannedShoulder) => {
                    plannedShoulders[side] = plannedShoulder;
                    if (side != 1) return; // 오른손은 왼손 누락 프레임에도 적용되므로 같은 Native 입력의 왼팔을 기록합니다.
                    var upper = carryAnimator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                    var lower = carryAnimator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                    var hand = carryAnimator.GetBoneTransform(HumanBodyBones.LeftHand);
                    leftChain = "shoulder=" + upper.position.ToString("F9") + " elbow=" + lower.position.ToString("F9")
                        + " hand=" + hand.position.ToString("F9") + " length="
                        + (Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position)).ToString("R")
                        + " lowerLocal=" + lower.localPosition.ToString("F9") + " handLocal=" + hand.localPosition.ToString("F9");
                };
                view.CarryIKPostNativeDiagnostic = (side, beforeCorrection, result, elapsed) => {
                    var lower = carryAnimator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                    var hand = carryAnimator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                    if (beforeCorrection)
                    {
                        localBefore[side * 2] = lower.localPosition; localBefore[side * 2 + 1] = hand.localPosition;
                        return;
                    }
                    lastResults[side] = result; lastElapsed[side] = elapsed; lastPostFrames[side] = Time.frameCount;
                    var observedHead = ReadHead(view, "m_carryHead") as Transform;
                    if (observedHead != null)
                    {
                        headOwnedSamples++;
                        headWrittenMismatch |= !observedHead.localRotation.Equals((Quaternion)ReadHead(view, "m_carryHeadWrittenRotation"));
                        if (!headCheckPending && headCheckError == null && (headDisableChecks == 0 || headExternalWriterChecks == 0))
                        {
                            headCheckPending = true;
                            m_runner.StartCoroutine(CheckObservedHead(view, observedHead,
                                (Quaternion)ReadHead(view, "m_carryHeadOriginalRotation"),
                                (Quaternion)ReadHead(view, "m_carryHeadWrittenRotation"), Time.frameCount, headDisableChecks > 0));
                        }
                    }
                    if (!capturedFailure && (result.x < 0f || result.y != 0f))
                    {
                        // 오른손 후처리와 다음 Animator 평가 전에 최초 실패의 실제 포즈를 동결합니다.
                        SaveCarryFailure(view, carryAnimator, character, itemName, side, result, elapsed, failureGoals[side], failurePath);
                        capturedFailure = true;
                    }
                    intervalCount[side]++; intervalTotal[side] += elapsed; intervalMax[side] = System.Math.Max(intervalMax[side], elapsed);
                    float shift = Mathf.Max(Vector3.Distance(localBefore[side * 2], lower.localPosition), Vector3.Distance(localBefore[side * 2 + 1], hand.localPosition));
                    maximumLocalShift[side] = Mathf.Max(maximumLocalShift[side], shift);
                    RecordCarryTimeline("postNative side=" + side + " solverMs=" + elapsed.ToString("R") + " candidates=" + result.z + " clearance=" + result.x.ToString("R") + " crosses=" + result.y + " reconstruction=" + result.w.ToString("R"));
                    postGeometry = "side=" + side + " lowerBefore=" + localBefore[side * 2].ToString("F9")
                        + " lowerAfter=" + lower.localPosition.ToString("F9") + " handBefore=" + localBefore[side * 2 + 1].ToString("F9")
                        + " handAfter=" + hand.localPosition.ToString("F9") + " localShift=" + shift.ToString("R")
                        + " maxLeft=" + maximumLocalShift[0].ToString("R") + " maxRight=" + maximumLocalShift[1].ToString("R");
                };
                view.CarryIKDiagnostics = (side, requested, target, rotation, reach, contact, normal) => {
                    pendingHandMask |= 1 << side;
                    if (!capturedFailure) { failureGoals[side] = new CarryFailureGoal {
                        requested = requested, target = target, rotation = rotation, reach = reach, contact = contact, normal = normal,
                        originalShoulder = originalShoulders[side], originalClavicle = originalClavicles[side], plannedShoulder = plannedShoulders[side]
                    }; }
                };
                view.CarryIKDiagnosticTrace = stage => {
                    lastStage = stage;
                    if (stage == "ik.begin" || stage == "carry.enter" || stage == "carry.applied") RecordCarryTimeline(stage);
                    if (stage == "carry.enter") { pendingHandMask = 0; nearestRejection = float.PositiveInfinity; leftCandidate = "none"; }
                    if (stage == "carry.enter" && !capturedFailure)
                    {
                        for (int side = 0; side < 2; side++)
                        {
                            originalShoulders[side] = carryAnimator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm).position;
                            originalClavicles[side] = carryAnimator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftShoulder : HumanBodyBones.RightShoulder).position;
                        }
                    }
                    if (stage == "carry.applied")
                    {
                        applied = true; appliedHandMask = pendingHandMask;
                        recentMasks.Enqueue("frame=" + Time.frameCount + " mask=" + pendingHandMask + " left=" + leftCandidate);
                        while (recentMasks.Count > 8) recentMasks.Dequeue();
                    }
                };
                Assert.That(interaction.TryGetHeldVisualObject(out _), Is.False);
                // 첫 Interact 입력은 이미 소지한 물건을 던집니다. 실제 입력이 정착한 뒤 집어 소지 이동을 검사합니다.
                yield return new WaitForSeconds(0.3f);
                var itemPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Items/Lab/" + itemName + ".prefab");
                var item = m_runner.Spawn(itemPrefab.GetComponent<NetworkObject>(), actor.transform.position + Vector3.forward);
                summaryItem = item.transform;
                Assert.That(interaction.TryAcquireNetworkObjectForAutomation(item), Is.True, character + " acquire failed.");
                Assert.That(interaction.TryGetHeldVisualObject(out var held), Is.True);
                Assert.That(held.Id, Is.EqualTo(item.Id), "Resolve the actual live object, not a cached expected ID.");
                yield return new WaitForSeconds(0.2f);
                var cooperative = item.GetComponentInChildren<GW_Devpirot.Items.CooperativeCarryState>();
                if (cooperative != null && cooperative.RequiredCarrierCount > 1)
                {
                    // 한 명뿐인 실제 Runner에서는 공동 운반이 시작되지 않습니다. 대기를 능동 소지로 판정하지 않습니다.
                    SaveRuntimeSample("cooperativeInactive", false, true);
                    SaveRuntimeSample("cooperativeInactiveCrouchNotExercised", true, false);
                    Assert.That((bool)cooperative.IsCarryActive, Is.False);
                    Assert.That(interaction.TryGetHeldVisualObject(out held), Is.True);
                    Assert.That(held.Id, Is.EqualTo(item.Id));
                    Assert.That(applied, Is.False, character + "/" + itemName + " must not pose as active carry while waiting for carriers.");
                    interaction.ReleaseHeldObject(Vector3.forward);
                    m_runner.Despawn(item);
                    m_runner.Despawn(actor);
                    yield return null;
                    continue;
                }
                SaveRuntimeSample("acquisition", false, true);
                Assert.That(applied, Is.True, character + " runtime carry IK was never applied: " + lastStage);
                foreach (bool crouching in new[] { false, true })
                {
                    System.Array.Clear(intervalCount, 0, 2); System.Array.Clear(intervalTotal, 0, 2); System.Array.Clear(intervalMax, 0, 2);
                    if (crouching)
                    {
                        SetInput(input, "MoveInput", Vector2.zero);
                        SetInput(input, "CrouchInput", true);
                        yield return new WaitForSeconds(0.2f);
                        // 기존 입력 규칙은 웅크림 시작 시 물건을 놓습니다. 자세가 정착한 뒤 실제 물건을 다시 집습니다.
                        Assert.That(interaction.TryGetHeldVisualObject(out _), Is.False);
                        Assert.That(interaction.TryAcquireNetworkObjectForAutomation(item), Is.True);
                    }
                    applied = false;
                    SetInput(input, "CrouchInput", crouching);
                    SetInput(input, "MoveInput", Vector2.up);
                    Vector3 before = actor.transform.position;
                    yield return new WaitForSeconds(0.3f);
                    Assert.That(Vector3.Distance(before, actor.transform.position), Is.GreaterThan(0.05f),
                        character + " held-object movement must actually move the player.");
                    Assert.That(actor.GetComponent<SimpleNetworkPlayerController>().Posture,
                        Is.EqualTo(crouching ? PlayerPosture.Crouching : PlayerPosture.Standing));
                    Assert.That(interaction.TryGetHeldVisualObject(out held), Is.True,
                        character + " crouching=" + crouching + " held object missing; interact=" + input.InteractInput
                        + " itemValid=" + item.IsValid + " active=" + item.gameObject.activeInHierarchy);
                    Assert.That(applied, Is.True, character + " crouching=" + crouching + " moving carry IK was never applied: " + lastStage);
                    Assert.That(held.Id, Is.EqualTo(item.Id));
                    SaveRuntimeSample("settled", crouching, true);
                    Assert.That(appliedHandMask, Is.EqualTo(itemName == "LabSmallKeyBlue" ? 2 : 3),
                        character + "/" + itemName + " crouching=" + crouching + " actual carry hand count mismatch."
                        + " root=" + actor.transform.position.ToString("F9") + " item=" + held.transform.position.ToString("F9")
                        + " anchor=" + interaction.CarryAnchorPosition.ToString("F9")
                        + " anchorLag=" + Vector3.Distance(held.transform.position, interaction.CarryAnchorPosition).ToString("R")
                        + " leftChain=" + leftChain + " postGeometry=" + postGeometry + " recent=" + string.Join(" | ", recentMasks)
                        + " timeline=" + string.Join(" | ", carryTimeline));
                }
                SetInput(input, "MoveInput", Vector2.zero);
                SetInput(input, "CrouchInput", false);
                SaveRuntimeSample("beforeRelease", false, true);
                interaction.enabled = false;
                Assert.That(interaction.TryGetHeldVisualObject(out _), Is.False);
                interaction.enabled = true;
                interaction.ReleaseHeldObject(Vector3.forward);
                Assert.That(interaction.TryGetHeldVisualObject(out _), Is.False);
                yield return null;
                Assert.That(ReadHead(view, "m_carryHead"), Is.Null, "실제 소지 해제 후 머리 회전 소유권이 남았습니다.");
                SaveRuntimeSample("afterRelease", false, true);
                Assert.That((bool)typeof(PlayerAnimationView).GetField("m_handIKActive", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(view), Is.False, "Release must relinquish the owned hand pose.");
                Assert.That(interaction.TryAcquireNetworkObjectForAutomation(item), Is.True);
                m_runner.Despawn(item);
                Assert.That(interaction.TryGetHeldVisualObject(out _), Is.False, "Despawned IDs must never resolve as held visuals.");
                m_runner.Despawn(actor);
                yield return null;
            }
            input.SetInteractForAutomation(false);
            m_runner.RemoveCallbacks(m_manager);
            Assert.That(headCheckError, Is.Null, headCheckError);
            Assert.That(headCheckPending, Is.False, "관측 프레임의 머리 원복 검사가 완료되지 않았습니다.");
            Assert.That(headOwnedSamples, Is.GreaterThan(0), "실제 소지 LateUpdate의 머리 보정을 관측하지 못했습니다.");
            Assert.That(headWrittenMismatch, Is.False, "실제 소지 머리 회전이 소유 기록과 다릅니다.");
            Assert.That(headDisableChecks, Is.GreaterThan(0), "실제 소유 머리 회전의 비활성화 원복을 검사하지 못했습니다.");
            Assert.That(headExternalWriterChecks, Is.GreaterThan(0), "외부 작성자 머리 회전 보존을 검사하지 못했습니다.");
            Assert.That(capturedFailure, Is.False, "활성 소지 프레임에서 스킨 기하 실패가 기록되었습니다: " + failurePath);
            System.IO.File.WriteAllText(summaryPath, "{\"completed\":true,\"reports\":[" + string.Join(",", summaryRows) + "]}");
        }

        /// <summary>[기능]: 기존 소지 테스트의 숫자 관측만 직렬화하며 제품 판정을 변경하지 않습니다. [작성자]: 윤승종</summary>
        [System.Serializable]
        private sealed class CarryRuntimeSummaryRow
        {
            public string character, item, phase, actualPosture, note;
            public bool requestedCrouch, observed, viewOwnsPresentation;
            public int frame, mask, leftPostFrame, rightPostFrame;
            public float[] leftResult, rightResult, actorPosition, physicalPosition, rootPosition, visualPosition,
                visualLocalPosition, visualLocalRotation, savedLocalPosition, savedLocalRotation, anchor;
            public double leftSolverMs, rightSolverMs;
            public int[] intervalCounts;
            public double[] intervalTotalMs, intervalMaxMs;
        }

        /// <summary>[기능]: 판정 변경 없이 최초 실패의 예측·실제 스킨과 표면을 기존 run_script 검증기에 전달합니다. [작성자]: 윤승종</summary>
        private static void SaveCarryFailure(PlayerAnimationView view, Animator animator, string character, string item,
            int side, Vector4 result, double elapsed, CarryFailureGoal goal, string path)
        {
            /// <summary>[기능]: 진단에 필요한 기존 스킨 캐시 필드만 읽습니다. [작성자]: 윤승종</summary>
            object Field(object target, string name) => target.GetType().GetField(name,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(target);
            var origin = (Vector3)Field(view, "m_carryGeometryOrigin");
            var hand = animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var skins = new System.Collections.Generic.List<CarryFailureSkin>();
            foreach (object cache in (IEnumerable)Field(view, "m_carryBodySkins"))
            {
                var weights = (BoneWeight1[])Field(cache, "m_weights");
                if (weights == null) { continue; }
                var renderer = (SkinnedMeshRenderer)Field(cache, "m_renderer");
                var bones = (Transform[])Field(cache, "m_bones");
                var offsets = (int[])Field(cache, "m_offsets");
                var handVertices = new bool[offsets.Length - 1];
                for (int v = 0; v < handVertices.Length; v++)
                {
                    float weight = 0f;
                    for (int w = offsets[v]; w < offsets[v + 1]; w++)
                    { if (bones[weights[w].boneIndex] != null && bones[weights[w].boneIndex].IsChildOf(hand)) { weight += weights[w].weight; } }
                    handVertices[v] = weight >= .5f;
                }
                var baked = new Mesh();
                try
                {
                    renderer.BakeMesh(baked);
                    Matrix4x4 matrix = renderer.localToWorldMatrix;
                    matrix.m03 -= origin.x; matrix.m13 -= origin.y; matrix.m23 -= origin.z;
                    skins.Add(new CarryFailureSkin {
                        name = renderer.name, actual = baked.vertices.Select(matrix.MultiplyPoint3x4).ToArray(),
                        predicted = (Vector3[])Field(cache, "m_candidate"), triangles = baked.triangles,
                        bodyTriangles = (int[])Field(cache, "m_triangles"),
                        changedVertices = ((int[][])Field(cache, "m_changedVertices"))[side],
                        armEdges = ((int[][])Field(cache, "m_armEdges"))[side],
                        armVertices = ((bool[][])Field(cache, "m_armVertices"))[side],
                        distalVertices = ((bool[][])Field(cache, "m_distalVertices"))[side], handVertices = handVertices,
                        offsets = offsets, boneIndices = weights.Select(w => w.boneIndex).ToArray(),
                        weights = weights.Select(w => w.weight).ToArray(), boneNames = bones.Select(b => b != null ? b.name : "missing").ToArray()
                    });
                }
                finally { Object.DestroyImmediate(baked); }
            }
            var held = (Transform)Field(view, "m_carryVisualItem");
            var surfaces = held.GetComponentsInChildren<Renderer>().Where(r => r.enabled
                && !(r is ParticleSystemRenderer) && !(r is TrailRenderer)).Select(r => {
                    Matrix4x4 matrix = r.localToWorldMatrix;
                    matrix.m03 -= origin.x; matrix.m13 -= origin.y; matrix.m23 -= origin.z;
                    return new CarryFailureSurface { name = r.name, center = r.localBounds.center, extents = r.localBounds.extents,
                        origin = matrix.GetColumn(3), axisX = matrix.GetColumn(0), axisY = matrix.GetColumn(1), axisZ = matrix.GetColumn(2) };
                }).ToArray();
            var snapshot = new CarryFailureSnapshot {
                captured = true, character = character, item = item, side = side, frame = Time.frameCount,
                result = result, solverMs = elapsed, origin = origin,
                shoulder = animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm).position - origin,
                elbow = animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm).position - origin,
                wrist = hand.position - origin, goal = goal,
                clavicle = animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftShoulder : HumanBodyBones.RightShoulder).position - origin,
                head = animator.GetBoneTransform(HumanBodyBones.Head).position - origin,
                neck = animator.GetBoneTransform(HumanBodyBones.Neck).position - origin,
                upperSkinRadius = ((float[])Field(view, "m_carryUpperSkinRadius"))[side],
                skins = skins.ToArray(), surfaces = surfaces
            };
            System.IO.File.WriteAllText(path, JsonUtility.ToJson(snapshot));
        }

        /// <summary>[기능]: 최초 실패 프레임의 손목 고정 기하를 직렬화합니다. [작성자]: 윤승종</summary>
        [System.Serializable]
        private sealed class CarryFailureSnapshot
        {
            public bool captured;
            public string character, item;
            public int side, frame;
            public Vector4 result;
            public double solverMs;
            public Vector3 origin, shoulder, elbow, wrist, clavicle, head, neck;
            public float upperSkinRadius;
            public CarryFailureGoal goal;
            public CarryFailureSkin[] skins;
            public CarryFailureSurface[] surfaces;
        }

        /// <summary>[기능]: 동일 토폴로지의 실제·예측 정점과 원래 가중치 분류를 보존합니다. [작성자]: 윤승종</summary>
        [System.Serializable]
        private sealed class CarryFailureSkin
        {
            public string name;
            public Vector3[] actual, predicted;
            public int[] triangles, bodyTriangles, armEdges, changedVertices, offsets, boneIndices;
            public bool[] armVertices, distalVertices, handVertices;
            public float[] weights;
            public string[] boneNames;
        }

        /// <summary>[기능]: 원래 Renderer 표면을 원점 상대 좌표로 보존합니다. [작성자]: 윤승종</summary>
        [System.Serializable]
        private sealed class CarryFailureSurface
        {
            public string name;
            public Vector3 center, extents, origin, axisX, axisY, axisZ;
        }

        /// <summary>[기능]: 같은 Native 프레임에 제품이 선택한 실제 IK 표면 목표를 기록합니다. [작성자]: 윤승종</summary>
        [System.Serializable]
        private sealed class CarryFailureGoal
        {
            public Vector3 requested, target, contact, normal;
            public Vector3 originalShoulder, originalClavicle, plannedShoulder;
            public Quaternion rotation;
            public float reach;
        }

        [UnityTest]
        public IEnumerator SeatedMovement_InputMovesPlayerAndUsesMovingClip()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(m_environment.transform);
            floor.transform.position = new Vector3(1000f, -0.1f, 1000f);
            floor.transform.localScale = new Vector3(20f, 0.2f, 20f);
            var inputGo = new GameObject("SeatedInput");
            inputGo.transform.SetParent(m_environment.transform);
            var input = inputGo.AddComponent<PlayerInputHandler>();
            input.enabled = false;
            m_manager.LocalInput = input;
            m_runner.AddCallbacks(m_manager);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Players/Player_Dog.prefab");
            var spawned = m_runner.Spawn(prefab.GetComponent<NetworkObject>(), new Vector3(1000f, 0.01f, 1000f),
                Quaternion.identity, m_runner.LocalPlayer, (runner, obj) => {
                    foreach (var behaviour in obj.GetComponentsInChildren<MonoBehaviour>(true))
                        if (!(behaviour is SimpleNetworkPlayerController) && !(behaviour is PlayerAnimationView)) behaviour.enabled = false;
                });
            var player = spawned.GetComponent<SimpleNetworkPlayerController>();
            yield return new WaitForSeconds(0.3f);
            SetInput(input, "SitInput", true);
            yield return new WaitForSeconds(0.3f);
            SetInput(input, "SitInput", false);
            Assert.That(player.Posture, Is.EqualTo(PlayerPosture.Sitting));
            Vector3 before = spawned.transform.position;
            SetInput(input, "MoveInput", Vector2.up);
            yield return new WaitForSeconds(0.6f);
            Assert.That(Vector3.Distance(before, spawned.transform.position), Is.GreaterThan(0.05f), "Seated input must produce actual movement.");
            var animator = spawned.GetComponentInChildren<Animator>();
            Assert.That(animator.GetCurrentAnimatorClipInfo(0).Any(info => info.clip.name.StartsWith("SitMove")), Is.True);
            m_runner.Despawn(spawned);
            m_runner.RemoveCallbacks(m_manager);
        }

        [UnityTest]
        public IEnumerator NetworkInput_TogglesSitProneAndCrawl()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(m_environment.transform);
            floor.transform.position = new Vector3(1000f, -0.1f, 1000f);
            floor.transform.localScale = new Vector3(20f, 0.2f, 20f);
            var inputGo = new GameObject("LocalPostureInput");
            inputGo.transform.SetParent(m_environment.transform);
            var input = inputGo.AddComponent<PlayerInputHandler>();
            input.enabled = false;
            m_manager.LocalInput = input;
            m_runner.AddCallbacks(m_manager);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Players/Player_Dog.prefab");
            var spawned = m_runner.Spawn(prefab.GetComponent<NetworkObject>(), new Vector3(1000f, 0.01f, 1000f),
                Quaternion.identity, m_runner.LocalPlayer, (runner, obj) => {
                    foreach (var behaviour in obj.GetComponentsInChildren<MonoBehaviour>(true))
                        if (!(behaviour is SimpleNetworkPlayerController) && !(behaviour is PlayerAnimationView)) behaviour.enabled = false;
                });
            var player = spawned.GetComponent<SimpleNetworkPlayerController>();
            yield return new WaitForSeconds(0.3f);
            SetInput(input, "SitInput", true);
            yield return new WaitForSeconds(0.3f);
            Assert.That(player.Posture, Is.EqualTo(PlayerPosture.Sitting));
            SetInput(input, "SitInput", false);
            yield return new WaitForSeconds(0.1f);
            SetInput(input, "ProneInput", true);
            yield return new WaitForSeconds(0.3f);
            Assert.That(player.Posture, Is.EqualTo(PlayerPosture.Prone));
            SetInput(input, "ProneInput", false);
            Vector3 before = spawned.transform.position;
            SetInput(input, "MoveInput", Vector2.up);
            yield return new WaitForSeconds(0.4f);
            Assert.That(Vector3.Distance(before, spawned.transform.position), Is.GreaterThan(0.05f));
            Assert.That(spawned.GetComponentInChildren<Animator>().GetInteger("Posture"), Is.EqualTo(3));
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetParent(m_environment.transform);
            wall.transform.position = spawned.transform.position + new Vector3(0f, 1f, 0.8f);
            wall.transform.localScale = new Vector3(4f, 2f, 0.2f);
            yield return new WaitForSeconds(1f);
            Assert.That(spawned.GetComponentInChildren<Animator>().GetFloat("Speed"), Is.LessThan(0.05f),
                "A character blocked by a wall must stop its travel animation.");
            Object.DestroyImmediate(wall);
            SetInput(input, "MoveInput", Vector2.zero);
            SetInput(input, "ProneInput", true);
            yield return new WaitForSeconds(0.3f);
            Assert.That(player.Posture, Is.EqualTo(PlayerPosture.Standing));
            m_runner.Despawn(spawned);
            m_runner.RemoveCallbacks(m_manager);
        }

        private static void SetInput(PlayerInputHandler input, string property, object value)
            => typeof(PlayerInputHandler).GetProperty(property).SetValue(input, value);

        [UnityTest]
        public IEnumerator SpawnedPosture_CapsuleHeightAndCeilingClearance()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Players/Player_Dog.prefab");
            var spawned = m_runner.Spawn(prefab.GetComponent<NetworkObject>(), new Vector3(1000f, 0f, 1000f), Quaternion.identity,
                onBeforeSpawned: (runner, obj) => {
                    foreach (var behaviour in obj.GetComponentsInChildren<MonoBehaviour>(true))
                        if (!(behaviour is SimpleNetworkPlayerController) && !(behaviour is PlayerAnimationView)) behaviour.enabled = false;
                });
            var player = spawned.GetComponent<SimpleNetworkPlayerController>();
            var capsule = spawned.GetComponent<CharacterController>();
            player.Posture = PlayerPosture.Prone;
            yield return null;
            Assert.That(capsule.height, Is.EqualTo(0.55f).Within(0.01f));
            Assert.That(capsule.radius * 2f, Is.LessThanOrEqualTo(capsule.height));
            var ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ceiling.transform.SetParent(m_environment.transform);
            ceiling.transform.position = spawned.transform.position + Vector3.up * 1f;
            ceiling.transform.localScale = new Vector3(3f, 0.2f, 3f);
            Physics.SyncTransforms();
            var canRaise = typeof(SimpleNetworkPlayerController).GetMethod("CanRaiseTo", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That((bool)canRaise.Invoke(player, new object[] { 1.8f }), Is.False);
            Object.DestroyImmediate(ceiling);
            Physics.SyncTransforms();
            Assert.That((bool)canRaise.Invoke(player, new object[] { 1.8f }), Is.True);
            m_runner.Despawn(spawned);
        }
    }
}
