using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GW_Devpirot.Player;
using GW_Devpirot.Editor;
using Object = UnityEngine.Object;

// Preview의 실제 Native callback을 사용합니다. 네트워크 생성 없이 시각 입력만 주입합니다.
public static class VerifyCarryHandIK
{
    public static object Run() => Inspect(false);
    public static object InspectSurfaceGrips() => Inspect(false);
    public static object InspectCarrySetup() => Inspect(false, false, false, true);
    /// <summary>[기능]: Native 이후 실제 본 로컬 스킨의 축 회전 보정과 손목 보존을 기존 96조건에서 검증합니다. [작성자]: 윤승종</summary>
    public static object InspectCarryNativeTwistCorrection() => Inspect(false, inspectPose: true, inspectArms: true, inspectSwivels: true, inspectSkinPrediction: true, inspectNativeTwist: true);
    /// <summary>[기능]: 본 로컬 스킨 재구성과 회전 예측의 오차를 기존 96조건에서 관측합니다. [작성자]: 윤승종</summary>
    public static object InspectProductArmSkinPrediction() => Inspect(false, inspectPose: true, inspectArms: true, inspectSwivels: true, inspectSkinPrediction: true);
    /// <summary>[기능]: 제품의 실제 손목에서 기존 굽힘 검사 전체를 실행합니다. [작성자]: 윤승종</summary>
    public static object InspectProductArmSwivels() => Inspect(false, inspectPose: true, inspectArms: true, inspectSwivels: true);
    public static object InspectCarryTransitionPose() => Inspect(false, false, false, false, true, false, false, false, false, false, false, true);
    public static object InspectMovingFiniteClearanceAllDirections() => Inspect(false, inspectPose: true, inspectMoving: true, inspectBodyFrames: true, inspectAnchorFrames: true, inspectRightReach: true, inspectClearanceBend: true, inspectAllDirections: true);
    public static object InspectMovingFiniteClearance() => InspectMovingClearanceBend();
    public static object InspectMovingClearanceBend() => Inspect(false, inspectPose: true, inspectMoving: true, inspectBodyFrames: true, inspectAnchorFrames: true, inspectRightReach: true, inspectClearanceBend: true);
    public static object InspectMovingRightBends() => Inspect(false, inspectPose: true, inspectMoving: true, inspectBodyFrames: true, inspectAnchorFrames: true, inspectRightReach: true, inspectMovingBends: true);
    public static object InspectMovingReachableRight() => Inspect(false, inspectPose: true, inspectMoving: true, inspectBodyFrames: true, inspectAnchorFrames: true, inspectRightReach: true);
    public static object InspectMovingAnchorFrames() => Inspect(false, inspectPose: true, inspectMoving: true, inspectBodyFrames: true, inspectAnchorFrames: true);
    public static object InspectMovingFinalBends() => Inspect(false, inspectPose: true, inspectMoving: true, inspectBodyFrames: true, inspectFinalBends: true);
    public static object InspectMovingBodyFrames() => Inspect(false, inspectPose: true, inspectMoving: true, inspectBodyFrames: true);
    public static object InspectMovingCarryPose() => Inspect(false, inspectPose: true, inspectMoving: true);
    public static object InspectCarryPose() => Inspect(false, false, false, false, true);
    public static object InspectArmDeformation() => Inspect(false, false, false, false, true, true);
    public static object InspectArmClearancePlanes() => Inspect(false, false, false, false, false, true, true);
    public static object InspectRearGripMargin() => Inspect(false, inspectArms: true, inspectSwivels: true, inspectGeometry: true, inspectLeftSwivels: true, inspectHandDirections: true, inspectIntermediateGrips: true, inspectRearMargin: true);
    public static object InspectIntermediateHandDirections() => Inspect(false, false, false, false, false, true, false, true, true, true, true, false, true);
    public static object InspectDiagonalHandDirections() => Inspect(false, false, false, false, false, true, false, true, true, true, true);
    public static object InspectGeometryTwoArms() => Inspect(false, false, false, false, false, true, false, true, true, true);
    public static object InspectCarryReachCandidates() => Inspect(false, false, false, false, false, true, false, true, true);
    public static object InspectArmSwivels() => Inspect(false, false, false, false, false, true, false, true);
    public static object InspectCandidates() => Inspect(true);
    public static object InspectGripCandidates() => Inspect(true, true);
    public static object InspectShoulderBaselines() => Inspect(true, true, true);

    /// <summary>[기능]: 기존 runtime 테스트의 최초 실패를 동결한 정점으로 재생하고 교차 원인과 손 표면을 분리합니다. [작성자]: 윤승종</summary>
    public static object InspectFirstRuntimeFailure() => AnalyzeFirstRuntimeFailure(false);

    /// <summary>[기능]: 동결된 실제 실패에서 손목·길이를 고정한 굽힘/상완 roll의 결합 안전 후보 존재만 비저장 검사합니다. [작성자]: 윤승종</summary>
    public static object InspectFirstRuntimeFeasibleAngles() => AnalyzeFirstRuntimeFailure(true);

    /// <summary>[기능]: 실제 실패 기하와 선택적인 비저장 해 존재 진단을 같은 교차식으로 분석합니다. [작성자]: 윤승종</summary>
    private static object AnalyzeFirstRuntimeFailure(bool inspectFeasibility)
    {
        const string source = "/tmp/gw-carry-ik/runtime-first-failure.json";
        string output = inspectFeasibility ? "/tmp/gw-carry-ik/runtime-first-failure-feasibility.json"
            : "/tmp/gw-carry-ik/runtime-first-failure-diagnostic.json";
        var snapshot = JObject.Parse(File.ReadAllText(source));
        if ((bool?)snapshot["captured"] != true) { throw new InvalidOperationException("최초 실패 프레임이 아직 저장되지 않았습니다."); }
        var skins = snapshot["skins"].Select(skin => new {
            name = (string)skin["name"], actual = skin["actual"].Select(ReadVector).ToArray(),
            predicted = skin["predicted"].Select(ReadVector).ToArray(),
            body = skin["bodyTriangles"].ToObject<int[]>(), triangles = skin["triangles"].ToObject<int[]>(),
            edges = skin["armEdges"].ToObject<int[]>(), arm = skin["armVertices"].ToObject<bool[]>(),
            distal = skin["distalVertices"].ToObject<bool[]>(), hand = skin["handVertices"].ToObject<bool[]>(),
            changed = new HashSet<int>(skin["changedVertices"].ToObject<int[]>()),
            offsets = skin["offsets"].ToObject<int[]>(), bones = skin["boneIndices"].ToObject<int[]>(),
            weights = skin["weights"].ToObject<float[]>(), boneNames = skin["boneNames"].ToObject<string[]>()
        }).ToArray();
        var surfaces = snapshot["surfaces"].Select(surface => {
            var matrix = Matrix4x4.identity;
            matrix.SetColumn(0, ReadVector(surface["axisX"])); matrix.SetColumn(1, ReadVector(surface["axisY"]));
            matrix.SetColumn(2, ReadVector(surface["axisZ"]));
            Vector3 origin = ReadVector(surface["origin"]); matrix.SetColumn(3, new Vector4(origin.x, origin.y, origin.z, 1f));
            return new { name = (string)surface["name"], matrix, inverse = matrix.inverse,
                bounds = new Bounds(ReadVector(surface["center"]), ReadVector(surface["extents"]) * 2f) };
        }).ToArray();
        Vector3 shoulder = ReadVector(snapshot["shoulder"]), elbow = ReadVector(snapshot["elbow"]), wrist = ReadVector(snapshot["wrist"]);
        Vector3 root = ReadVector(snapshot["origin"]);
        Vector3 plannedShoulder = ReadVector(snapshot["goal"]["plannedShoulder"]) - root;
        Vector3 originalShoulder = ReadVector(snapshot["goal"]["originalShoulder"]) - root;
        Vector3 originalClavicle = ReadVector(snapshot["goal"]["originalClavicle"]) - root;
        Vector3 actualClavicle = ReadVector(snapshot["clavicle"]);
        float maximumPredictionError = 0f;
        foreach (var skin in skins)
        for (int v = 0; v < skin.actual.Length; v++)
        { maximumPredictionError = Mathf.Max(maximumPredictionError, Vector3.Distance(skin.actual[v], skin.predicted[v])); }
        string sourceHash;
        using (var sha = System.Security.Cryptography.SHA256.Create())
        { sourceHash = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(source))).Replace("-", "").ToLowerInvariant(); }
        var report = new {
            source, sourceSha256 = sourceHash,
            character = (string)snapshot["character"], item = (string)snapshot["item"], side = (int)snapshot["side"], frame = (int)snapshot["frame"],
            productResult = snapshot["result"], solverMs = (double)snapshot["solverMs"], maximumPredictionError,
            origin = snapshot["origin"], goalWorld = snapshot["goal"],
            shoulderPlan = new { originalShoulder = V(originalShoulder), plannedShoulder = V(plannedShoulder), actualShoulder = V(shoulder),
                originalClavicle = V(originalClavicle), actualClavicle = V(actualClavicle),
                planError = Vector3.Distance(plannedShoulder, shoulder), originalLength = Vector3.Distance(originalShoulder, originalClavicle),
                plannedLength = Vector3.Distance(plannedShoulder, originalClavicle), actualLength = Vector3.Distance(shoulder, actualClavicle),
                upperSkinRadius = (float)snapshot["upperSkinRadius"] },
            predicted = Analyze(false), actualBakeMesh = Analyze(true),
            feasibility = inspectFeasibility ? FindFeasibleAngles() : null,
            replay = "최초 post-Native 실패 callback의 동결 기하 재생. 새로운 Animator 실행이나 원래 실패 수치 재현을 주장하지 않습니다.",
            limits = "원래 signed-distance/교차 식과 proximal 출구 규칙 유지. 열린 weighted body의 inside는 계약 분류이며 닫힌 체적 증명이 아닙니다. 손 고정 교차도 상대 body 삼각형이 가변이면 불가능해 증명이 아닙니다.",
            assetsModified = false
        };
        File.WriteAllText(output, JsonConvert.SerializeObject(report, Formatting.Indented));
        return new { reportPath = output, source, maximumPredictionError, assetsModified = false };

        /// <summary>[기능]: Unity JSON 벡터를 같은 float 성분으로 읽습니다. [작성자]: 윤승종</summary>
        Vector3 ReadVector(JToken value) => new Vector3((float)value["x"], (float)value["y"], (float)value["z"]);

        /// <summary>[기능]: 동일 후보 또는 실제 BakeMesh에서 범주별 교차와 손 고정 제약을 계산합니다. [작성자]: 윤승종</summary>
        JObject Analyze(bool actual, Vector3[][] candidatePoints = null, Vector3? candidateElbow = null)
        {
            var points = candidatePoints ?? skins.Select(skin => actual ? skin.actual : skin.predicted).ToArray();
            Vector3 armElbow = candidateElbow ?? elbow;
            var exits = new List<float>(); var entries = new List<float>();
            var upperHits = Crossings(shoulder, armElbow, exits, entries);
            var lowerHits = Crossings(armElbow, wrist);
            bool proximalExitOnly = entries.Count == 0 && exits.Select(t => Mathf.RoundToInt(t * 100000f)).Distinct().Count() <= 1;
            float exitT = exits.Count == 0 ? 0f : exits.Max();
            Vector3 upperAxis = armElbow - shoulder;
            var edgeHits = new List<object>(); var negativeVertices = new List<object>(); var handSurface = new List<object>();
            float minimum = float.PositiveInfinity; int edgeCount = 0, measured = 0;
            int fixedHandInvariantBodyCrossings = 0;
            for (int skin = 0; skin < skins.Length; skin++)
            {
                var data = skins[skin]; var evaluated = new bool[points[skin].Length];
                for (int v = 0; v < evaluated.Length; v++)
                {
                    if (!data.arm[v]) { continue; }
                    float along = upperAxis.sqrMagnitude > 0f ? Vector3.Dot(points[skin][v] - shoulder, upperAxis) / upperAxis.sqrMagnitude : 0f;
                    evaluated[v] = data.distal[v] || !proximalExitOnly || along >= exitT;
                    if (!evaluated[v]) { continue; }
                    var distance = SignedDistance(points[skin][v]); measured++; minimum = Mathf.Min(minimum, distance.signed);
                    if (distance.signed < 0f) { negativeVertices.Add(new { skin, vertex = v, point = V(points[skin][v]), hand = data.hand[v], signed = distance.signed, witness = distance.witness }); }
                    if (!data.hand[v]) { continue; }
                    var contact = surfaces.Select(surface => {
                        Vector3 local = surface.inverse.MultiplyPoint3x4(points[skin][v]);
                        float nearest = float.PositiveInfinity;
                        for (int axis = 0; axis < 3; axis++)
                        {
                            Vector3 face = surface.bounds.ClosestPoint(local);
                            face[axis] = local[axis] >= surface.bounds.center[axis] ? surface.bounds.max[axis] : surface.bounds.min[axis];
                            nearest = Mathf.Min(nearest, Vector3.Distance(points[skin][v], surface.matrix.MultiplyPoint3x4(face)));
                        }
                        return new { surface.name, local = V(local), insideItem = surface.bounds.Contains(local), distance = nearest };
                    }).ToArray();
                    handSurface.Add(new { skin, vertex = v, point = V(points[skin][v]), bodySigned = distance.signed,
                        bodyWitness = distance.witness, invariantUnderArmSearch = !data.changed.Contains(v), contact });
                }
                for (int edge = 0; edge < data.edges.Length; edge += 2)
                {
                    int a = data.edges[edge], b = data.edges[edge + 1];
                    if (!evaluated[a] || !evaluated[b]) { continue; }
                    var hits = Crossings(points[skin][a], points[skin][b]);
                    if (hits.Count == 0) { continue; }
                    bool fixedSource = !data.changed.Contains(a) && !data.changed.Contains(b);
                    bool handEdge = data.hand[a] && data.hand[b];
                    int invariantHits = handEdge && fixedSource ? hits.Count(hit => !(bool)hit["bodyChangesUnderArmSearch"]) : 0;
                    fixedHandInvariantBodyCrossings += invariantHits; edgeCount += hits.Count;
                    edgeHits.Add(new { skin, a, b, start = V(points[skin][a]), end = V(points[skin][b]), handEdge,
                        fixedSource, invariantHits, sourceWeights = new[] { Influences(skin, a), Influences(skin, b) }, hits });
                }
            }
            var wristDistance = SignedDistance(wrist);
            return JObject.FromObject(new { shoulder = V(shoulder), elbow = V(armElbow), wrist = V(wrist), proximalExitOnly, exitT,
                wristBodySigned = wristDistance.signed, wristBodyWitness = wristDistance.witness,
                upperEntryCount = entries.Count, upperExitCount = exits.Count, upperRuleViolation = proximalExitOnly ? 0 : 1,
                upperHits, lowerCenterlineCount = lowerHits.Count, lowerHits, skinEdgeCount = edgeCount, edgeHits,
                totalCrossings = (proximalExitOnly ? 0 : 1) + lowerHits.Count + edgeCount,
                productCrossingDifference = (proximalExitOnly ? 0 : 1) + lowerHits.Count + edgeCount - (float)snapshot["result"]["y"],
                measured, minimumSigned = minimum, negativeVertices, handSurface, fixedHandInvariantBodyCrossings,
                fixedHandInvariantBodyObstruction = fixedHandInvariantBodyCrossings > 0 });

            /// <summary>[기능]: 기존 양면 선분 교차식을 사용하고 모든 대상 삼각형과 가중치를 기록합니다. [작성자]: 윤승종</summary>
            List<Dictionary<string, object>> Crossings(Vector3 start, Vector3 end, List<float> outExits = null, List<float> outEntries = null)
            {
                var hits = new List<Dictionary<string, object>>();
                for (int body = 0; body < skins.Length; body++)
                for (int triangle = 0; triangle < skins[body].body.Length; triangle += 3)
                {
                    var ids = skins[body].body;
                    if (!SegmentTriangle(start, end, points[body][ids[triangle]], points[body][ids[triangle + 1]], points[body][ids[triangle + 2]], out float t, out float facing)) { continue; }
                    if (facing > 0f) { outExits?.Add(t); } else { outEntries?.Add(t); }
                    var hit = Triangle(body, triangle);
                    hit["t"] = t; hit["facing"] = facing; hit["point"] = V(Vector3.Lerp(start, end, t));
                    hit["kind"] = facing > 0f ? "exit" : "entry"; hits.Add(hit);
                }
                return hits;
            }

            /// <summary>[기능]: 기존 유한 삼각형 signed-distance 계약을 변경 없이 재생하고 최근접/첫 교차를 기록합니다. [작성자]: 윤승종</summary>
            (float signed, object witness) SignedDistance(Vector3 point)
            {
                float nearest = float.PositiveInfinity, signedPlane = 0f; Vector3 centroid = Vector3.zero;
                int nearestBody = -1, nearestTriangle = -1;
                for (int body = 0; body < skins.Length; body++)
                for (int triangle = 0; triangle < skins[body].body.Length; triangle += 3)
                {
                    var ids = skins[body].body;
                    Vector3 a = points[body][ids[triangle]], b = points[body][ids[triangle + 1]], c = points[body][ids[triangle + 2]];
                    float squared = PointTriangleDistanceSquared(point, a, b, c);
                    if (squared >= nearest) { continue; }
                    nearest = squared; signedPlane = Vector3.Dot(point - a, Vector3.Cross(b - a, c - a).normalized);
                    centroid = (a + b + c) / 3f; nearestBody = body; nearestTriangle = triangle;
                }
                float distance = Mathf.Sqrt(nearest);
                object nearestWitness = nearestBody < 0 ? null : Triangle(nearestBody, nearestTriangle);
                if (signedPlane >= 0f) { return (distance, new { nearestWitness, signedPlane, classification = "positiveNearestPlane" }); }
                if (Mathf.Sqrt(Mathf.Max(0f, nearest - signedPlane * signedPlane)) <= .00001f)
                { return (-distance, new { nearestWitness, signedPlane, classification = "negativeFaceProjection" }); }
                float length = Mathf.Max(3f, Vector3.Distance(centroid, point) + .01f);
                var hits = Crossings(point, point + (centroid - point).normalized * length);
                float first = float.PositiveInfinity, firstFacing = 0f; bool observed = false;
                foreach (var hit in hits)
                {
                    float d = (float)hit["t"] * length, facing = (float)hit["facing"];
                    if (d > first + .00001f) { continue; }
                    firstFacing = observed && Mathf.Abs(d - first) <= .00001f ? Mathf.Max(firstFacing, facing) : facing;
                    first = Mathf.Min(first, d); observed = true;
                }
                return (observed && firstFacing < -.00001f ? distance : -distance,
                    new { nearestWitness, signedPlane, observed, first, firstFacing, hits, classification = "finiteFirstCrossing" });
            }

            /// <summary>[기능]: 원본 삼각형 번호와 정점 가중치를 포함한 교차 대상을 식별합니다. [작성자]: 윤승종</summary>
            Dictionary<string, object> Triangle(int body, int triangle)
            {
                int[] ids = skins[body].body.Skip(triangle).Take(3).ToArray();
                int sourceTriangle = -1;
                for (int t = 0; t < skins[body].triangles.Length; t += 3)
                { if (skins[body].triangles[t] == ids[0] && skins[body].triangles[t + 1] == ids[1] && skins[body].triangles[t + 2] == ids[2]) { sourceTriangle = t / 3; break; } }
                return new Dictionary<string, object> {
                    { "skin", body }, { "name", skins[body].name }, { "bodyTriangle", triangle / 3 }, { "sourceTriangle", sourceTriangle },
                    { "vertices", ids }, { "positions", ids.Select(v => V(points[body][v])).ToArray() },
                    { "weights", ids.Select(v => Influences(body, v)).ToArray() },
                    { "bodyChangesUnderArmSearch", ids.Any(v => skins[body].changed.Contains(v)) }
                };
            }
        }

        /// <summary>[기능]: 순수 상완/전완 정점을 실제 본축 변환으로만 옮겨 고정 손목에서의 제한된 결합 해를 검사합니다. [작성자]: 윤승종</summary>
        object FindFeasibleAngles()
        {
            // 현재 snapshot은 52개 변경 정점 모두 단일 본 100%입니다. 혼합 정점은 근사하지 않고 지원 범위를 명시합니다.
            foreach (var skin in skins)
            foreach (int v in skin.changed)
            {
                if (skin.offsets[v + 1] - skin.offsets[v] != 1 || skin.weights[skin.offsets[v]] != 1f)
                { return new { status = "unsupported_mixed_weights", skin.name, vertex = v }; }
            }
            var points = skins.Select(skin => (Vector3[])skin.actual.Clone()).ToArray();
            Vector3 upperAxis = elbow - shoulder, lowerAxis = wrist - elbow, axis = (wrist - shoulder).normalized;
            int evaluated = 0; Vector2 bestAngles = Vector2.zero;
            JObject best = null; float bestClearance = float.NegativeInfinity; int bestCrossings = int.MaxValue;
            for (int swivel = 0; swivel < 24; swivel++)
            for (int roll = 0; roll < 24; roll++)
            {
                float swivelAngle = ((swivel + 1) / 2) * 15f * (swivel % 2 == 1 ? 1f : -1f);
                float rollAngle = ((roll + 1) / 2) * 15f * (roll % 2 == 1 ? 1f : -1f);
                Vector3 candidateElbow = shoulder + Quaternion.AngleAxis(swivelAngle, axis) * upperAxis;
                Quaternion upperDelta = Quaternion.AngleAxis(rollAngle, (candidateElbow - shoulder).normalized)
                    * Quaternion.FromToRotation(upperAxis, candidateElbow - shoulder);
                Quaternion lowerDelta = Quaternion.FromToRotation(lowerAxis, wrist - candidateElbow);
                for (int skin = 0; skin < skins.Length; skin++)
                foreach (int v in skins[skin].changed)
                {
                    points[skin][v] = skins[skin].distal[v]
                        ? candidateElbow + lowerDelta * (skins[skin].actual[v] - elbow)
                        : shoulder + upperDelta * (skins[skin].actual[v] - shoulder);
                }
                JObject sample = Analyze(true, points, candidateElbow); evaluated++;
                int crosses = (int)sample["totalCrossings"]; float clearance = (float)sample["minimumSigned"];
                if (crosses < bestCrossings || (crosses == bestCrossings && clearance > bestClearance))
                { best = sample; bestAngles = new Vector2(swivelAngle, rollAngle); bestCrossings = crosses; bestClearance = clearance; }
                if (crosses == 0 && clearance >= 0f)
                { return new { status = "feasible_frozen_geometry", evaluated, swivelAngle, upperRoll = rollAngle,
                    report = sample, scope = "동일 snapshot의 손목/손회전/두 팔길이 고정. 실제 Animator/양손 표면 재검증 필요; 제품 각도표로 사용 금지." }; }
            }
            return new { status = "no_safe_sample_not_infeasibility_proof", evaluated, bestSwivel = bestAngles.x,
                bestUpperRoll = bestAngles.y, report = best,
                scope = "15도 24x24 굽힘+상완 roll 표본만. 전완 roll/쇄골/표면 위치는 고정이며 전역 해 부재를 증명하지 않습니다." };
        }

        /// <summary>[기능]: 저장된 전체 본 가중치에서 정점의 기여 목록을 읽습니다. [작성자]: 윤승종</summary>
        object[] Influences(int skin, int vertex)
        {
            var data = skins[skin];
            return Enumerable.Range(data.offsets[vertex], data.offsets[vertex + 1] - data.offsets[vertex])
                .Select(w => (object)new { bone = data.boneNames[data.bones[w]], weight = data.weights[w] }).ToArray();
        }
    }

    private static object Inspect(bool inspectCandidates, bool inspectGrips = false, bool inspectShoulders = false, bool inspectSetup = false, bool inspectPose = false, bool inspectArms = false, bool inspectPlanes = false, bool inspectSwivels = false, bool inspectGeometry = false, bool inspectLeftSwivels = false, bool inspectHandDirections = false, bool inspectTransitions = false, bool inspectIntermediateGrips = false, bool inspectRearMargin = false, bool inspectMoving = false, bool inspectBodyFrames = false, bool inspectFinalBends = false, bool inspectAnchorFrames = false, bool inspectRightReach = false, bool inspectMovingBends = false, bool inspectClearanceBend = false, bool inspectAllDirections = false, bool inspectSkinPrediction = false, bool inspectNativeTwist = false)
    {
        if (EditorApplication.isPlaying) { throw new InvalidOperationException("EditMode 전용 검사입니다."); }
        bool productArmSwivels = inspectPose && inspectSwivels && !inspectGeometry;
        string output = "/tmp/gw-carry-ik/" + (inspectNativeTwist ? "native-twist-correction-" : inspectSkinPrediction ? "arm-skin-prediction-" : productArmSwivels ? "product-arm-swivels-" : inspectClearanceBend ? "moving-clearance-bend-" : inspectMovingBends ? "moving-right-bends-" : inspectRightReach ? "moving-right-reach-" : inspectAnchorFrames ? "moving-anchor-frames-" : inspectFinalBends ? "moving-final-bends-" : inspectBodyFrames ? "moving-body-frames-" : inspectMoving ? "moving-carry-" : inspectRearMargin ? "rear-grip-margin-" : inspectIntermediateGrips ? "intermediate-grips-" : inspectTransitions ? "carry-transitions-" : inspectHandDirections ? "arm-hand-directions-" : inspectLeftSwivels ? "arm-bilateral-" : inspectGeometry ? "arm-geometry-" : inspectSwivels ? "arm-swivels-" : inspectPlanes ? "arm-planes-" : inspectArms ? "arms-" : inspectPose ? "pose-" : inspectSetup ? "setup-" : inspectShoulders ? "shoulders-" : inspectCandidates ? "candidates-" : "") + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");
        Directory.CreateDirectory(output);
        var active = SceneManager.GetActiveScene();
        var original = Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i))
            .Select(s => new { scene = s, dirty = s.isDirty, roots = s.GetRootGameObjects().Select(g => g.GetInstanceID()).OrderBy(x => x).ToArray() }).ToArray();
        var reports = new List<object>(); var failures = new List<string>(); var observations = new List<string>();
        var variants = new Dictionary<string, Vector2> { { "baseline", new Vector2(.9f, .9f) } };
        if (inspectCandidates)
        {
            variants.Add("forwardBend", new Vector2(0f, .7f));
            variants.Add("mildOutside", new Vector2(.3f, .7f));
            variants.Add("inwardBend", new Vector2(-.3f, .7f));
            variants.Add("forwardHold", new Vector2(.9f, .9f));
            variants.Add("forwardBoth", new Vector2(0f, .9f));
        }
        if (inspectBodyFrames)
        {
            variants.Add("chestFrame", new Vector2(.9f, .9f));
            variants.Add("neckFrame", new Vector2(.9f, .9f));
        }
        if (inspectFinalBends)
        {
            variants.Clear();
            foreach (string name in new[] { "chestFinal", "neckFinal", "neckFinalGrip5mm" }) { variants.Add(name, new Vector2(.9f, .9f)); }
        }
        if (inspectAnchorFrames)
        {
            variants.Clear();
            foreach (string name in new[] { "chestTiltHorizontal", "neckTiltHorizontal", "neckTiltCurrentSurface" }) { variants.Add(name, new Vector2(.9f, .9f)); }
        }
        if (inspectRightReach)
        {
            variants.Clear();
            foreach (string name in new[] { "neckReach", "neckReachLowerQuarter" }) { variants.Add(name, new Vector2(.9f, .9f)); }
        }
        if (inspectMovingBends)
        {
            variants.Clear();
            foreach (string name in new[] { "neckRight0", "neckRight270", "neckRightRadial" }) { variants.Add(name, new Vector2(.9f, .9f)); }
        }
        if (inspectClearanceBend)
        {
            variants.Clear(); variants.Add("neckFiniteClearance", new Vector2(.9f, .9f));
        }
        var gripVariants = new Dictionary<string, Vector2>();
        if (inspectGrips)
        {
            variants.Clear();
            foreach (string family in new[] { "inward", "forwardHold" })
            foreach (string grip in new[] { "control", "depth", "frontPriority" })
            {
                string name = family + "_" + grip;
                variants.Add(name, family == "inward" ? new Vector2(-.3f, .7f) : new Vector2(.9f, .9f));
                gripVariants.Add(name, grip == "control" ? new Vector2(.35f, .1f) : grip == "depth" ? new Vector2(.55f, .1f) : new Vector2(.75f, 1f));
            }
        }
        if (inspectShoulders)
        {
            foreach (string key in variants.Keys.Where(key => !key.EndsWith("frontPriority")).ToArray()) { variants.Remove(key); }
            variants.Add("nativeBaselines", new Vector2(.9f, .7f));
            gripVariants.Add("nativeBaselines", new Vector2(.35f, .1f));
        }
        const string armReferencePath = "/tmp/gw-carry-ik/arms-20261002T083147380Z/diagnostic.json";
        var armReference = inspectPlanes ? Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(armReferencePath)) : null;
        if (inspectPlanes)
        {
            variants.Clear();
            foreach (string name in new[] { "baseline", "measuredSurfaceNormal", "spineRadial" }) { variants.Add(name, new Vector2(.9f, .9f)); }
        }
        if (inspectRearMargin)
        {
            variants.Clear();
            foreach (int angle in new[] { 85, 90, 95 }) { variants.Add("rearMargin" + angle, new Vector2(angle, 3f)); }
        }
        else if (inspectHandDirections)
        {
            variants.Clear();
            for (int orientation = 0; orientation < 4; orientation++)
            for (int angle = inspectIntermediateGrips ? 60 : 0; angle < (inspectIntermediateGrips ? 211 : 360); angle += 30)
            { variants.Add("hand" + orientation + "_left" + angle, new Vector2(angle, orientation)); }
        }
        else if (inspectLeftSwivels)
        {
            variants.Clear();
            for (int angle = 0; angle < 360; angle += 15) { variants.Add("geometry2_left" + angle, new Vector2(angle, 2f)); }
        }
        else if (inspectGeometry)
        {
            variants.Clear();
            for (int geometry = 0; geometry < 4; geometry++)
            for (int angle = 180; angle <= 255; angle += 15)
            { variants.Add("geometry" + geometry + "_swivel" + angle, new Vector2(angle, geometry)); }
        }
        else if (inspectSwivels)
        {
            for (int angle = 0; angle < 360; angle += 30) { variants.Add("swivel" + angle, new Vector2(angle, 0f)); }
        }
        if (inspectSkinPrediction)
        {
            variants.Clear(); variants.Add("baseline", new Vector2(.9f, .9f)); variants.Add("swivel195", new Vector2(195f, 0f));
        }
        const string swivelReferencePath = "/tmp/gw-carry-ik/arm-swivels-20261002T105653248Z/diagnostic.json";
        var swivelReference = inspectGeometry && !inspectLeftSwivels ? Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(swivelReferencePath)) : null;
        var leftReferenceAngles = new Dictionary<string, float>();
        if (inspectGeometry && !inspectLeftSwivels)
        {
            foreach (string character in new[] { "Cat", "Dog" })
            {
                var safe = swivelReference["swivelSamples"].Where(r => (string)r["character"] == character && (int)r["side"] == 0 && (bool)r["sampledFeasible"]).ToArray();
                float Angle(Newtonsoft.Json.Linq.JToken row) => float.Parse(((string)row["variant"]).Substring(6), System.Globalization.CultureInfo.InvariantCulture);
                var paths = from a in safe.Where(r => (string)r["test"] == "large")
                            from b in safe.Where(r => (string)r["test"] == "rotated")
                            from c in safe.Where(r => (string)r["test"] == "rotated90")
                            select new { a, b, c, travel = Mathf.Abs(Mathf.DeltaAngle(Angle(a), Angle(b))) + Mathf.Abs(Mathf.DeltaAngle(Angle(b), Angle(c))) };
                var path = paths.OrderBy(p => p.travel).First();
                foreach (var row in new[] { path.a, path.b, path.c }) { leftReferenceAngles.Add(character + "/" + (string)row["test"], Angle(row)); }
            }
        }
        const string geometryReferencePath = "/tmp/gw-carry-ik/arm-geometry-20261002T110240763Z/diagnostic.json";
        float commonRightAngle = 0f;
        if (inspectLeftSwivels)
        {
            var reference = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(geometryReferencePath));
            // 양 캐릭터/세 회전에 공통 통과하는 각도 중 최악 여유가 가장 큰 각도. 실패를 면제하지 않습니다.
            var common = reference["swivelSamples"].Where(r => (int)r["side"] == 1 && ((string)r["variant"]).StartsWith("geometry2_swivel"))
                .GroupBy(r => (string)r["variant"]).Where(g => g.Count() == 6 && g.All(r => (bool)r["sampledFeasible"]))
                .OrderByDescending(g => g.Min(r => (float)r["minSkinSigned"])).First();
            commonRightAngle = float.Parse(common.Key.Substring("geometry2_swivel".Length), System.Globalization.CultureInfo.InvariantCulture);
        }
        var summaries = new List<object>(); var conditionSummaries = new List<object>();
        foreach (var variant in variants)
        foreach (string character in new[] { "Cat", "Dog" })
        {
            Vector2 gripSettings = inspectGrips ? gripVariants[variant.Key] : new Vector2(.75f, 1f);
            int failureStart = failures.Count, observationStart = observations.Count;
            string scope = variant.Key + "/" + character;
            string captureOutput = inspectCandidates || inspectPlanes || inspectSwivels || inspectBodyFrames ? output + "/" + variant.Key : output; Directory.CreateDirectory(captureOutput);
            var scene = EditorSceneManager.NewPreviewScene();
            var footMeshes = new List<Mesh>(); var bodyMeshes = new List<Mesh>(); var snapshotMeshes = new List<Mesh>();
            try
            {
                var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Players/Player_" + character + ".prefab"));
                SceneManager.MoveGameObjectToScene(model, scene); model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) { behaviour.enabled = false; }
                foreach (var body in model.GetComponentsInChildren<Rigidbody>(true)) { body.isKinematic = true; }
                var animator = model.GetComponentInChildren<Animator>(true);
                var view = model.GetComponentInChildren<PlayerAnimationView>(true);
                var bridge = model.GetComponentInChildren<NetworkCharacterBridge>(true);
                var interaction = model.GetComponentInChildren<PlayerInteractionController>(true);
                var holdPoint = (Transform)typeof(PlayerInteractionController).GetField("m_holdPoint", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(interaction);
                if (holdPoint == null) { throw new InvalidOperationException("실제 HoldPoint 누락"); }
                var originalHoldLocal = holdPoint.localPosition; var originalHoldRotation = holdPoint.localRotation;
                Invoke(view, "Awake");
                var awakeSetup = CarrySetupSnapshot();
                // 제품 검사는 저장된 Native Idle 기준을 읽기만 합니다. 진단의 현재 FK로 값을 주입하지 않습니다.
                if (!inspectBodyFrames)
                {
                    var calibration = new SerializedObject(view);
                    bool referenceMatches = calibration.FindProperty("m_carryCalibrationAvatar").objectReferenceValue == animator.avatar
                        && calibration.FindProperty("m_carryCalibrationController").objectReferenceValue == animator.runtimeAnimatorController
                        && calibration.FindProperty("m_carryCalibrationNeck").objectReferenceValue == animator.GetBoneTransform(HumanBodyBones.Neck);
                    if (!referenceMatches) { throw new InvalidOperationException("저장된 제품 Native Idle 교정 참조 누락/불일치"); }
                }
                string carryStage = "not_evaluated";
                var carryTrace = new List<string>();
                var measuredBodyNormals = new Vector3[2];
                var bendGuards = new List<object>();
                object anchorPlan = null;
                view.CarryIKAnchorDiagnostic = (planned, wrist, surface) => anchorPlan = new {
                    plannedPosition = V(planned), currentSurfaceWrist = V(wrist), currentSurface = V(surface),
                        primaryRequested = V(view.CarryIKPrimaryReachDiagnostic.requested),
                        primaryDistance = view.CarryIKPrimaryReachDiagnostic.distance,
                        poseReach = view.CarryIKPrimaryReachDiagnostic.poseReach, physicalReach = view.CarryIKPrimaryReachDiagnostic.reach };
                Quaternion appliedCarryFrame = animator.transform.rotation;
                if (inspectMovingBends)
                {
                    view.CarryIKDiagnosticBend = (side, center, axis) => {
                        if (side != 1) { return null; }
                        Vector3 up = appliedCarryFrame * Vector3.up;
                        if (variant.Key.EndsWith("Radial"))
                        {
                            var spine = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
                            return Vector3.ProjectOnPlane(center - spine.position, up);
                        }
                        Vector3 zero = Vector3.ProjectOnPlane(appliedCarryFrame * Vector3.forward, axis);
                        if (zero.sqrMagnitude < .000001f) { zero = Vector3.ProjectOnPlane(up, axis); }
                        return Quaternion.AngleAxis(variant.Key.EndsWith("270") ? 270f : 0f, axis) * zero.normalized;
                    };
                }
                if (inspectAnchorFrames)
                {
                    view.CarryIKDiagnosticHorizontalAnchor = true;
                    view.CarryIKDiagnosticReachableRight = inspectRightReach;
                    view.CarryIKDiagnosticClavicleDrop = variant.Key.EndsWith("LowerQuarter") ? .25f : 0f;
                    view.CarryIKDiagnosticCurrentSurface = (inspectRightReach || variant.Key.EndsWith("CurrentSurface"));
                    view.CarryIKAnchorDiagnostic = (planned, wrist, surface) => anchorPlan = new {
                        plannedPosition = V(planned), currentSurfaceWrist = V(wrist), currentSurface = V(surface),
                        primaryRequested = V(view.CarryIKPrimaryReachDiagnostic.requested),
                        primaryDistance = view.CarryIKPrimaryReachDiagnostic.distance,
                        poseReach = view.CarryIKPrimaryReachDiagnostic.poseReach, physicalReach = view.CarryIKPrimaryReachDiagnostic.reach };
                }
                if (inspectFinalBends)
                {
                    view.CarryIKDiagnosticFinalBendGuard = true;
                    view.CarryIKDiagnosticContactClearance = variant.Key.EndsWith("Grip5mm") ? .005f : .0005f;
                    view.CarryIKBendGuardDiagnostic = (side, before, after, allowedHeight, residual) =>
                        bendGuards.Add(new { side, before = V(before), after = V(after), changeDegrees = Vector3.Angle(before, after),
                            allowedHeight, residual, feasible = residual <= .00001f });
                }
                if (inspectPlanes)
                {
                    view.CarryIKDiagnosticBend = (side, center, axis) => {
                        if (variant.Key == "baseline") { return null; }
                        if (variant.Key == "measuredSurfaceNormal") { return measuredBodyNormals[side]; }
                        var spine = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
                        return Vector3.ProjectOnPlane(center - spine.position, animator.transform.up);
                    };
                }
                Vector3 leftReferenceAxis = Vector3.zero, leftReferenceBend = Vector3.zero;
                if (inspectGeometry) { view.CarryIKDiagnosticGeometry = inspectHandDirections ? 2 : (int)variant.Value.y; }
                if (inspectHandDirections) { view.CarryIKDiagnosticLeftOrientation = (int)variant.Value.y; }
                if (inspectSwivels && variant.Key != "baseline")
                {
                    view.CarryIKDiagnosticBend = (side, center, axis) => {
                        if (inspectGeometry && !inspectLeftSwivels && side == 0)
                        { return Quaternion.FromToRotation(leftReferenceAxis, axis) * leftReferenceBend; }
                        var zero = Vector3.ProjectOnPlane(animator.transform.forward, axis);
                        if (zero.sqrMagnitude < .000001f) { zero = Vector3.ProjectOnPlane(animator.transform.up, axis); }
                        return Quaternion.AngleAxis(inspectLeftSwivels && side == 1 ? commonRightAngle : variant.Value.x, axis) * zero.normalized;
                    };
                }
                var armInputs = new Dictionary<int, (Vector3 hint, Vector3 shoulder, Vector3 plannedShoulder, Vector3 elbow, Vector3 wrist, object chain, Quaternion upperRotation, Quaternion lowerRotation, Vector3 upperScale, Vector3 lowerScale)>();
                view.CarryIKArmDiagnostic = (side, hint, plannedShoulder) => {
                    var upper = animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                    var lower = animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                    var hand = animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                    armInputs[side] = (hint, upper.position, plannedShoulder, lower.position, hand.position, ArmChain(side), upper.rotation, lower.rotation, upper.lossyScale, lower.lossyScale);
                };
                var gripCandidates = new List<object>();
                view.CarryIKCandidateDiagnostic = (face, orientation, wrist, heightExcess, reachExcess, frontDeficit) =>
                    gripCandidates.Add(new { side = view.CarryIKDiagnosticSurfaceSide, fallback = view.CarryIKDiagnosticSurfaceFallback, face, orientation, wrist = V(wrist), heightExcess, reachExcess, frontDeficit, accepted = heightExcess <= 0f && reachExcess <= 0f && frontDeficit <= 0f });
                view.CarryIKDiagnosticTrace = stage => { carryStage = stage; carryTrace.Add(stage); };
                if (inspectCandidates) { view.CarryIKDiagnosticPose = variant.Value; }
                if (inspectGrips) { view.CarryIKDiagnosticGrip = gripSettings; }
                animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var relay = animator.gameObject.AddComponent<EditModeIKRelay>(); relay.Bind(view, animator); animator.Rebind();
                var item = Box("Held visual", Vector3.zero, Vector3.one * .12f); item.GetComponent<Collider>().enabled = false;
                var replacement = Box("Replacement", Vector3.zero, Vector3.one * .1f); replacement.GetComponent<Collider>().enabled = false;
                var ground = Box("Ground", new Vector3(0, -.05f, 0), new Vector3(5, .1f, 5));
                var cameraObject = new GameObject("Carry review camera", typeof(Camera)); SceneManager.MoveGameObjectToScene(cameraObject, scene);
                var camera = cameraObject.GetComponent<Camera>(); camera.scene = scene; camera.clearFlags = CameraClearFlags.SolidColor;
                camera.cameraType = CameraType.Preview; camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
                camera.backgroundColor = new Color(.15f, .18f, .22f); camera.orthographic = true; camera.orthographicSize = 1.05f;
                var lightObject = new GameObject("Carry review light", typeof(Light)); SceneManager.MoveGameObjectToScene(lightObject, scene);
                lightObject.GetComponent<Light>().type = LightType.Directional; lightObject.transform.rotation = Quaternion.Euler(35, -25, 0);
                Transform input = null; view.CarryIKDiagnosticItem = () => input;
                var targets = new Dictionary<int, (Vector3 requested, Vector3 target, Quaternion rotation, float reach, Vector3 contact, Vector3 normal)>();
                view.CarryIKDiagnostics = (side, requested, target, rotation, reach, contact, normal) => targets[side] = (requested, target, rotation, reach, contact, normal);
                // flat Idle의 발/발가락 skin weight>=.5와 하위15% sole을 고정한 뒤 실제 Native 결과를 BakeMesh합니다.
                animator.SetBool("Grounded", true); animator.Play("Locomotion", 0, 0); animator.Update(0); Invoke(view, "LateUpdate");
                object carryBodyFrame = null;
                if (inspectBodyFrames)
                {
                    // 축 하드코딩 없이 같은 Avatar/Controller Native Idle을 기준으로 현재 FK 몸축의 차이를 측정합니다.
                    var frameBone = variant.Key.StartsWith("neck") ? animator.GetBoneTransform(HumanBodyBones.Neck)
                        : animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
                    if (frameBone == null) { throw new InvalidOperationException("소지 몸축 기준 본 누락"); }
                    Quaternion idleLocal = Quaternion.Inverse(animator.transform.rotation) * frameBone.rotation;
                    view.CarryIKDiagnosticFrame = () => {
                        Quaternion currentLocal = Quaternion.Inverse(animator.transform.rotation) * frameBone.rotation;
                        Quaternion delta = currentLocal * Quaternion.Inverse(idleLocal);
                        Quaternion appliedDelta = delta;
                        if (inspectAnchorFrames)
                        {
                            Vector3 tiltedUp = delta * Vector3.up;
                            Vector3 sagittalUp = new Vector3(0f, tiltedUp.y, tiltedUp.z);
                            appliedDelta = sagittalUp.sqrMagnitude > .000001f ? Quaternion.FromToRotation(Vector3.up, sagittalUp.normalized) : Quaternion.identity;
                        }
                        Quaternion applied = animator.transform.rotation * (variant.Key == "baseline" ? Quaternion.identity : appliedDelta);
                        appliedCarryFrame = applied;
                        carryBodyFrame = new { referenceBone = frameBone.name, idleLocalRotation = Q(idleLocal),
                            currentLocalRotation = Q(currentLocal), deltaRotation = Q(delta), deltaDegrees = Quaternion.Angle(Quaternion.identity, delta),
                            modelRotation = Q(animator.transform.rotation), appliedRotation = Q(applied),
                            forward = V(applied * Vector3.forward), up = V(applied * Vector3.up), right = V(applied * Vector3.right),
                            fkBones = new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head }
                                .Select(h => new { humanBone = h.ToString(), bone = animator.GetBoneTransform(h) }).Where(v => v.bone != null)
                                .Select(v => new { v.humanBone, position = V(v.bone.position), rotation = Q(v.bone.rotation) }).ToArray() };
                        return applied;
                    };
                }
                var footSkins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.gameObject.activeInHierarchy).ToArray();
                var footSamples = new List<(int skin, int vertex, int side, float y)>();
                var bodyColliders = new List<MeshCollider>();
                var snapshotRenderers = new List<MeshRenderer>();
                var handSkinSamples = new List<(int skin, int vertex, int side, Vector3 local)>();
                var handBones = new[] { animator.GetBoneTransform(HumanBodyBones.LeftHand), animator.GetBoneTransform(HumanBodyBones.RightHand) };
                var bodyInfluences = new List<object[]>();
                var supportSkinSamples = new List<(int skin, int vertex)>();
                var armSkinSamples = new List<(int skin, int vertex, int side, bool distal)>();
                var rigidArmSamples = new List<(int skin, int vertex, int side, int segment, Vector3 local)>();
                var contactSkinSamples = new List<(int skin, int vertex, int side)>();
                var leftForearm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                var arms = new[] { animator.GetBoneTransform(HumanBodyBones.LeftUpperArm), animator.GetBoneTransform(HumanBodyBones.RightUpperArm) };
                var torsoBones = new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck }
                    .Select(animator.GetBoneTransform).Where(b => b != null).ToArray();
                var head = animator.GetBoneTransform(HumanBodyBones.Head);
                for (int skinIndex = 0; skinIndex < footSkins.Length; skinIndex++)
                {
                    var skin = footSkins[skinIndex]; var mesh = new Mesh(); footMeshes.Add(mesh); skin.BakeMesh(mesh);
                    var vertices = mesh.vertices; var counts = skin.sharedMesh.GetBonesPerVertex(); var weights = skin.sharedMesh.GetAllBoneWeights(); int offset = 0;
                    var bodyVertices = new bool[vertices.Length]; var influences = new object[vertices.Length];
                    for (int vertex = 0; vertex < vertices.Length; vertex++)
                    {
                        for (int side = 0; side < 2; side++)
                        {
                            var foot = animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot); float weight = 0;
                            for (int influence = 0; influence < counts[vertex]; influence++)
                            { var w = weights[offset + influence]; var bone = skin.bones[w.boneIndex]; if (bone != null && bone.IsChildOf(foot)) { weight += w.weight; } }
                            if (weight >= .5f) { footSamples.Add((skinIndex, vertex, side, skin.transform.TransformPoint(vertices[vertex]).y)); }
                        }
                        float bodyWeight = 0, armWeight = 0, supportWeight = 0; var rawWeights = new List<object>();
                        for (int influence = 0; influence < counts[vertex]; influence++)
                        {
                            var w = weights[offset + influence]; var bone = skin.bones[w.boneIndex];
                            if (bone != null && (torsoBones.Contains(bone) || (head != null && bone.IsChildOf(head)))) { bodyWeight += w.weight; }
                            if (bone != null && arms.Any(arm => arm != null && bone.IsChildOf(arm))) { armWeight += w.weight; }
                            if (bone != null && bone.IsChildOf(leftForearm)) { supportWeight += w.weight; }
                            rawWeights.Add(new { bone = bone != null ? bone.name : null, weight = w.weight });
                        }
                        for (int side = 0; side < 2; side++)
                        {
                            float handWeight = 0;
                            for (int influence = 0; influence < counts[vertex]; influence++)
                            { var w = weights[offset + influence]; if (skin.bones[w.boneIndex] == handBones[side]) { handWeight += w.weight; } }
                            float limbWeight = 0f, distalWeight = 0f, contactWeight = 0f, pureUpper = 0f, pureLower = 0f;
                            var lowerArm = animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                            for (int influence = 0; influence < counts[vertex]; influence++)
                            {
                                var w = weights[offset + influence]; var bone = skin.bones[w.boneIndex];
                                if (bone == null) { continue; }
                                if (bone == arms[side]) { pureUpper += w.weight; }
                                if (bone == lowerArm) { pureLower += w.weight; }
                                if (bone.IsChildOf(arms[side])) { limbWeight += w.weight; }
                                if (bone.IsChildOf(lowerArm)) { distalWeight += w.weight; }
                                if (bone.IsChildOf(handBones[side])) { contactWeight += w.weight; }
                            }
                            if (inspectSkinPrediction && (pureUpper >= .999f || pureLower >= .999f))
                            {
                                bool isUpper = pureUpper >= .999f; var bone = isUpper ? arms[side] : lowerArm;
                                rigidArmSamples.Add((skinIndex, vertex, side, isUpper ? 0 : 1,
                                    bone.InverseTransformPoint(skin.transform.TransformPoint(vertices[vertex]))));
                            }
                            if (limbWeight >= .5f) { armSkinSamples.Add((skinIndex, vertex, side, distalWeight >= .5f)); }
                            if (contactWeight >= .5f) { contactSkinSamples.Add((skinIndex, vertex, side)); }
                            if (handWeight >= .999f) { handSkinSamples.Add((skinIndex, vertex, side, handBones[side].InverseTransformPoint(skin.transform.TransformPoint(vertices[vertex])))); }
                        }
                        if (supportWeight >= .5f) { supportSkinSamples.Add((skinIndex, vertex)); }
                        influences[vertex] = new { vertex, bodyWeight, armWeight, rawWeights };
                        bodyVertices[vertex] = bodyWeight >= .5f;
                        offset += counts[vertex];
                    }
                    bodyInfluences.Add(influences);
                    var triangles = skin.sharedMesh.triangles; var selected = new List<int>();
                    for (int t = 0; t < triangles.Length; t += 3)
                    {
                        if (bodyVertices[triangles[t]] && bodyVertices[triangles[t + 1]] && bodyVertices[triangles[t + 2]])
                        { selected.Add(triangles[t]); selected.Add(triangles[t + 1]); selected.Add(triangles[t + 2]); }
                    }
                    var bodyMesh = new Mesh(); bodyMesh.vertices = vertices; bodyMesh.triangles = selected.ToArray(); bodyMeshes.Add(bodyMesh);
                    var bodyObject = new GameObject("Carry body intersection", typeof(MeshCollider)); bodyObject.transform.SetParent(skin.transform, false);
                    bodyColliders.Add(bodyObject.GetComponent<MeshCollider>());
                    var snapshot = new GameObject("Frozen Native skin", typeof(MeshFilter), typeof(MeshRenderer)); SceneManager.MoveGameObjectToScene(snapshot, scene);
                    var snapshotMesh = new Mesh(); snapshotMeshes.Add(snapshotMesh); snapshot.GetComponent<MeshFilter>().sharedMesh = snapshotMesh;
                    var snapshotRenderer = snapshot.GetComponent<MeshRenderer>(); snapshotRenderer.sharedMaterials = skin.sharedMaterials; snapshotRenderer.enabled = false;
                    snapshotRenderers.Add(snapshotRenderer);
                }
                int supportStride = Mathf.Max(1, Mathf.CeilToInt(supportSkinSamples.Count / 12f));
                supportSkinSamples = supportSkinSamples.Where((sample, index) => index % supportStride == 0).ToList();
                if (inspectShoulders)
                {
                    var leftHandSkin = handSkinSamples.Where(sample => sample.side == 0).ToArray();
                    int handStride = Mathf.Max(1, Mathf.CeilToInt(leftHandSkin.Length / 4f));
                    supportSkinSamples.AddRange(leftHandSkin.Where((sample, index) => index % handStride == 0).Select(sample => (sample.skin, sample.vertex)));
                    supportSkinSamples = supportSkinSamples.Distinct().ToList();
                }
                var bodyTriangles = bodyMeshes.Select(mesh => mesh.triangles).ToArray();
                var skinTriangles = footSkins.Select(skin => skin.sharedMesh.triangles).ToArray();
                if (bodyTriangles.Sum(triangles => triangles.Length) == 0) { throw new InvalidOperationException("몸통 스킨 삼각형 누락"); }
                var soleBands = Enumerable.Range(0, 2).Select(side => {
                    var y = footSamples.Where(v => v.side == side).Select(v => v.y).ToArray();
                    if (y.Length == 0) { throw new InvalidOperationException("발 스킨 표본 누락"); }
                    return y.Min() + (y.Max() - y.Min()) * .15f;
                }).ToArray();
                var clearanceBends = new List<object>();
                if (!inspectClearanceBend)
                {
                    view.CarryIKClearanceDiagnostic = (angle, score, elbow, wrist, worstPoint) =>
                        clearanceBends.Add(new { source = "product", angle, predictedEnvelopeClearance = score,
                            elbow = V(elbow), wrist = V(wrist), worstPoint = V(worstPoint) });
                }
                if (inspectClearanceBend)
                {
                    var constrainCarryBend = (Func<Vector3, Vector3, Vector3, Vector3, Vector3, float, float, Vector3>)Delegate.CreateDelegate(
                        typeof(Func<Vector3, Vector3, Vector3, Vector3, Vector3, float, float, Vector3>),
                        typeof(PlayerAnimationView).GetMethod("ConstrainCarryBend", BindingFlags.Static | BindingFlags.NonPublic));
                    // 같은 현재 FK 몸통/머리 mesh에서 양팔의 굽힘 원을 평가합니다. 실제 Native 스킨 계약은 뒤에서 별도 판정합니다.
                    view.CarryIKDiagnosticBend = (side, center, axis) => {
                        var upper = animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                        var lower = animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                        var hand = animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                        float upperLength = Vector3.Distance(upper.position, lower.position), lowerLength = Vector3.Distance(lower.position, hand.position);
                        // center는 제품의 예정 어깨/실제 표면 wrist로 만든 두뼈 원 중심입니다.
                        // Protract는 Transform을 아직 바꾸지 않으므로 원의 축방향 거리로 예정 shoulder를 역산하지 않습니다.
                        var clavicle = animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftShoulder : HumanBodyBones.RightShoulder);
                        Vector3 up = appliedCarryFrame * Vector3.up, right = appliedCarryFrame * Vector3.right, forward = appliedCarryFrame * Vector3.forward;
                        Vector3 vector = upper.position - clavicle.position, vertical = Vector3.Project(vector, up);
                        Vector3 horizontal = vector - vertical;
                        Vector3 shoulder = clavicle.position + vertical + (right * Mathf.Sign(Vector3.Dot(horizontal, right)) + forward).normalized * horizontal.magnitude;
                        float along = Vector3.Dot(center - shoulder, axis);
                        float radius = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
                        float distance = along + Mathf.Sqrt(Mathf.Max(0f, lowerLength * lowerLength - radius * radius));
                        Vector3 wrist = shoulder + axis * distance;
                        if (side == 1)
                        {
                            var itemRenderer = input != null ? input.GetComponentInChildren<Renderer>() : null;
                            Vector3 size = itemRenderer != null ? itemRenderer.bounds.size : Vector3.zero;
                            bool twoHands = Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > Vector3.Distance(arms[0].position, arms[1].position);
                            if (twoHands) { return Vector3.ProjectOnPlane(forward, axis); }
                            var spine = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
                            return Vector3.ProjectOnPlane(center - spine.position, up);
                        }
                        var radii = (float[])typeof(PlayerAnimationView).GetField("m_carryUpperSkinRadius", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
                        var worlds = new Vector3[footSkins.Length][];
                        for (int skin = 0; skin < footSkins.Length; skin++)
                        {
                            footSkins[skin].BakeMesh(footMeshes[skin]);
                            worlds[skin] = footMeshes[skin].vertices.Select(footSkins[skin].transform.TransformPoint).ToArray();
                        }
                        Vector3 zero = Vector3.ProjectOnPlane(forward, axis).normalized;
                        if (zero.sqrMagnitude < .000001f) { zero = Vector3.ProjectOnPlane(up, axis).normalized; }
                        Vector3 bestBend = zero; float bestScore = float.NegativeInfinity, bestAngle = 0f;
                        List<object> bestScoreSamples = null;
                        for (int angle = 0; angle < 360; angle += 15)
                        {
                            Vector3 bend = Quaternion.AngleAxis(angle, axis) * zero;
                            // Native head침투 2.56mm / along .412 => 축 하강 약6.22mm 필요.
                            // 기울어진 몸축/full radius 대신 모델 수직과 실제 반경10%(8.74mm)의 제작 여유만 적용합니다.
                            bend = constrainCarryBend(bend, axis, shoulder, center, animator.transform.up, radius, radii[side] * .1f);
                            Vector3 elbow = center + bend * radius;
                            float score = float.PositiveInfinity;
                            var scoreSamples = new List<object>();
                            foreach (Vector3 point in new[] { Vector3.Lerp(shoulder, elbow, .4f), Vector3.Lerp(shoulder, elbow, .7f), elbow,
                                Vector3.Lerp(elbow, wrist, .35f), Vector3.Lerp(elbow, wrist, .7f) })
                            {
                                float nearest = float.PositiveInfinity, signed = 0f;
                                Vector3 nearestCentroid = Vector3.zero;
                                for (int skin = 0; skin < bodyTriangles.Length; skin++)
                                for (int tri = 0; tri < bodyTriangles[skin].Length; tri += 3)
                                {
                                    var indices = bodyTriangles[skin]; var world = worlds[skin];
                                    Vector3 a = world[indices[tri]], b = world[indices[tri + 1]], c = world[indices[tri + 2]];
                                    float squared = PointTriangleDistanceSquared(point, a, b, c);
                                    if (squared >= nearest) { continue; }
                                    nearest = squared; signed = Vector3.Dot(point - a, Vector3.Cross(b - a, c - a).normalized);
                                    nearestCentroid = (a + b + c) / 3f;
                                }
                                float finiteDistance = Mathf.Sqrt(nearest);
                                float featureOutside = Mathf.Sqrt(Mathf.Max(0f, nearest - signed * signed));
                                float finiteSigned = signed >= 0f ? finiteDistance : -finiteDistance;
                                float? firstFacing = null; float firstDistance = float.PositiveInfinity;
                                if (signed < 0f && featureOutside > .00001f)
                                {
                                    Vector3 direction = (nearestCentroid - point).normalized;
                                    float rayLength = Mathf.Max(3f, Vector3.Distance(nearestCentroid, point) + .01f);
                                    for (int skin = 0; skin < bodyTriangles.Length; skin++)
                                    for (int tri = 0; tri < bodyTriangles[skin].Length; tri += 3)
                                    {
                                        var ids = bodyTriangles[skin]; var world = worlds[skin];
                                        if (!SegmentTriangle(point, point + direction * rayLength, world[ids[tri]], world[ids[tri + 1]], world[ids[tri + 2]], out float hitT, out float facing)) { continue; }
                                        float hitDistance = hitT * rayLength;
                                        if (hitDistance > firstDistance + .00001f) { continue; }
                                        if (Mathf.Abs(hitDistance - firstDistance) <= .00001f && firstFacing.HasValue)
                                        { firstFacing = Mathf.Max(firstFacing.Value, facing); }
                                        else { firstFacing = facing; }
                                        firstDistance = Mathf.Min(firstDistance, hitDistance);
                                    }
                                    // 유한 feature 바깥이며 실제 표면의 첫 교차가 진입일 때만 외부 거리로 바꿉니다.
                                    // exit/tangent/무관측은 음수 유지. 점수만 수정하며 Native 계약은 그대로입니다.
                                    if (firstFacing.HasValue && firstFacing.Value < -.00001f) { finiteSigned = finiteDistance; }
                                }
                                score = Mathf.Min(score, finiteSigned - radii[side]);
                                scoreSamples.Add(new { point = V(point), finiteDistance, infinitePlaneSigned = signed, featureOutside,
                                    nearestCentroid = V(nearestCentroid), firstFacing, firstDistance = firstFacing.HasValue ? (float?)firstDistance : null,
                                    finiteSigned, envelopeClearance = finiteSigned - radii[side] });
                            }
                            if (score > bestScore) { bestScore = score; bestBend = bend; bestAngle = angle; bestScoreSamples = scoreSamples; }
                        }
                        clearanceBends.Add(new { side, angle = bestAngle, predictedEnvelopeClearance = bestScore, skinRadius = radii[side],
                            shoulder = V(shoulder), wrist = V(wrist), center = V(center), radius,
                            selectedBend = V(bestBend), selectedElbow = V(center + bestBend * radius), scoreSamples = bestScoreSamples,
                            verticalGuardUp = V(animator.transform.up), verticalGuardMargin = radii[side] * .1f,
                            shoulderHeightResidual = Vector3.Dot(center + bestBend * radius - shoulder, animator.transform.up) + radii[side] * .1f,
                            note = "현재 FK 몸통/머리 거리로 힌트만 선택; envelope는 Native 스킨 PASS를 대체하지 않음" });
                        return bestBend;
                    };
                }
                foreach (string test in productArmSwivels ? new[] { "small", "rotated", "rotated75" } : inspectMoving ? (from posture in new[] { "walk", "crouch" } from size in new[] { "small", "large" } from direction in Enumerable.Range(0, inspectBodyFrames && !inspectAllDirections ? 1 : 4) select posture + "_" + size + "_" + direction).ToArray() : inspectRearMargin ? new[] { "rotated15", "rotated30" } : inspectIntermediateGrips ? new[] { "rotated15", "rotated30", "rotated75" } : inspectTransitions ? new[] { "small", "large", "rotated15", "rotated30", "rotated", "rotated60", "rotated75", "rotated90", "terrainLarge" } : inspectHandDirections ? new[] { "rotated" } : inspectSwivels ? new[] { "large", "rotated", "rotated90" } : inspectArms ? new[] { "small", "large", "rotated90" } : inspectPose ? new[] { "small", "large", "rotated", "rotated90", "terrainLarge" } : inspectSetup ? new[] { "small", "large", "release" } : inspectShoulders ? (variant.Key == "nativeBaselines" ? new[] { "originalIdle", "noitem", "pickup", "throw" } : new[] { "large", "rotated90" }) : inspectCandidates ? new[] { "large", "rotated90", "terrainLarge" } : new[] { "noitem", "small", "large", "rotated", "rotated90", "replacement", "release", "bag", "invalid", "throw", "pickup", "disable", "characterSwap", "unreachable", "terrainLarge" })
                {
                    if (inspectGeometry && !inspectLeftSwivels)
                    {
                        string referenceVariant = "swivel" + leftReferenceAngles[character + "/" + test].ToString("0", System.Globalization.CultureInfo.InvariantCulture);
                        var reference = swivelReference["reports"].First(r => (string)r["character"] == character && (string)r["test"] == test && (string)r["variant"] == referenceVariant && (int)r["frame"] == 1);
                        var arm = reference["armDeformation"]["armRows"].First(r => (int)r["side"] == 0);
                        Vector3 ReadVector(Newtonsoft.Json.Linq.JToken v) => new Vector3((float)v[0], (float)v[1], (float)v[2]);
                        var shoulder = ReadVector(arm["plannedShoulder"]);
                        var wrist = ReadVector(reference["hands"].First(h => (int)h["side"] == 0)["target"]);
                        leftReferenceAxis = (wrist - shoulder).normalized;
                        leftReferenceBend = Vector3.ProjectOnPlane(ReadVector(arm["requestedHint"]) - shoulder, leftReferenceAxis).normalized;
                    }
                    Invoke(view, "OnEnable"); Invoke(view, "CancelThrowCard");
                    if (inspectAnchorFrames) { view.CarryIKDiagnosticCurrentSurface = false; } // 공통 최초 획득 포즈 이후 현재 표면 추종을 비교
                    if (inspectPlanes)
                    {
                        measuredBodyNormals[0] = measuredBodyNormals[1] = Vector3.zero;
                        var referenceRow = armReference["reports"].First(row => (string)row["character"] == character && (string)row["test"] == test && (int)row["frame"] == 7);
                        foreach (var arm in referenceRow["armSkinContract"])
                        {
                            int side = (int)arm["side"];
                            foreach (var witness in arm["witnesses"].GroupBy(w => (string)w["nearSkin"] + "/" + (string)w["nearTriangle"])
                                .Select(group => group.OrderByDescending(w => (float)w["unsignedDistance"]).First()))
                            {
                                var vertices = witness["nearestBodyVertices"].Select(v => new Vector3((float)v[0], (float)v[1], (float)v[2])).ToArray();
                                measuredBodyNormals[side] += Vector3.Cross(vertices[1] - vertices[0], vertices[2] - vertices[0]).normalized * (float)witness["unsignedDistance"];
                            }
                            measuredBodyNormals[side].Normalize();
                        }
                    }
                    float itemYaw = test == "rotated" ? 45f : test.StartsWith("rotated")
                        ? float.Parse(test.Substring(7), System.Globalization.CultureInfo.InvariantCulture) : 0f;
                    view.CarryIKDiagnosticItemRotationOffset = test.StartsWith("rotated") ? Quaternion.Euler(0, itemYaw, 0) : (Quaternion?)null;
                    if (inspectShoulders) { Set(view, "m_enablePoseCorrection", test != "originalIdle"); }
                    int conditionFailureStart = failures.Count, conditionObservationStart = observations.Count, conditionReportStart = reports.Count;
                    Set(bridge, "m_characterId", character == "Cat" ? 1 : 2);
                    animator.SetBool("Grounded", true); animator.SetBool("Jump", false); animator.SetBool("FreeFall", false);
                    bool movingCrouch = inspectMoving && test.StartsWith("crouch_");
                    Vector2 moveDirection = inspectMoving ? new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right }[int.Parse(test.Substring(test.LastIndexOf('_') + 1))] : Vector2.zero;
                    string moveState = movingCrouch ? "CrouchLocomotion" : "Locomotion";
                    animator.SetInteger("Posture", movingCrouch ? 1 : 0); animator.SetBool("Crouch", movingCrouch);
                    animator.SetFloat("Speed", inspectMoving ? 1f : 0f); animator.SetFloat("MotionSpeed", 1f);
                    if (inspectMoving)
                    {
                        // ImprovePlayerMotions.VerifyWalkGrounding/ObserveNativeGait의 실제 제품 배속 + EditMode damping 보완과 동일합니다.
                        float speed = movingCrouch ? 2f : 4f;
                        animator.SetFloat("AnimSpeed", 1f);
                        view.UpdateMoveState(speed, speed, true, movingCrouch, false, new Vector3(moveDirection.x, 0f, moveDirection.y) * speed);
                        animator.SetFloat("VelocityX", moveDirection.x); animator.SetFloat("VelocityZ", moveDirection.y);
                        animator.SetFloat("Speed", 1f);
                    }
                    animator.Play(moveState, 0, 0); input = null; animator.Update(0); Invoke(view, "LateUpdate");
                    var movingState = animator.GetCurrentAnimatorStateInfo(0);
                    // StateInfo.length에는 Native state 배속이 이미 반영됩니다. 다시 speedMultiplier로 나누면 주기를 잘라냅니다.
                    float cycleSeconds = inspectMoving ? movingState.length / Mathf.Max(.001f, Mathf.Abs(animator.speed)) : 0f;
                    if (inspectMoving && (!float.IsFinite(cycleSeconds) || cycleSeconds <= 0f || cycleSeconds > 10f))
                    { throw new InvalidOperationException("이동 Animator 주기 관측 실패: " + cycleSeconds); }
                    bool large = inspectMoving ? test.Contains("_large_") : test == "large" || test.StartsWith("rotated") || test == "terrainLarge";
                    item.SetActive(true); replacement.SetActive(false); item.transform.rotation = Quaternion.identity;
                    item.transform.localScale = large ? new Vector3(.55f, .3f, .25f) : Vector3.one * .12f;
                    item.transform.SetPositionAndRotation(interaction.CarryAnchorPosition, holdPoint.rotation);
                    replacement.transform.position = item.transform.position; input = item.transform;
                    ground.transform.rotation = Quaternion.Euler(0, 0, test == "terrainLarge" ? 10f : 0);
                    if (test.StartsWith("rotated")) { item.transform.rotation = Quaternion.Euler(0, itemYaw, 0); }
                    if (test == "unreachable") { item.transform.position += Vector3.forward * 2f; }
                    Physics.SyncTransforms();
                    input = null; animator.Update(0f); Invoke(view, "LateUpdate");
                    var footBones = new[] { animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot) };
                    var baselineFeet = footBones.Select(b => b.position).ToArray();
                    var acquisitionAnchorBefore = interaction.CarryAnchorPosition;
                    input = inspectShoulders && !large ? null : item.transform; animator.Update(1f / 60f); Invoke(view, "LateUpdate"); // baseline에는 carry 사전 획득을 넣지 않습니다.
                    var acquisitionAnchorAfter = interaction.CarryAnchorPosition;
                    if (inspectAnchorFrames) { view.CarryIKDiagnosticCurrentSurface = (inspectRightReach || variant.Key.EndsWith("CurrentSurface")); }
                    if (test == "replacement") { replacement.SetActive(true); item.SetActive(false); input = replacement.transform; }
                    if (test == "noitem" || test == "release" || test == "bag") { input = null; }
                    if (test == "invalid") { item.SetActive(false); }
                    if (test == "disable") { Invoke(view, "OnDisable"); }
                    if (test == "characterSwap") { Set(bridge, "m_characterId", 0); }
                    if (test == "throw") { view.PlayThrowCard(); }
                    if (test == "pickup") { animator.Play("PickUp", 0, inspectShoulders ? 0f : .25f); }
                    if (inspectShoulders && !large) { item.SetActive(false); }
                    bool carryExpected = inspectMoving || test.StartsWith("rotated") || new[] { "small", "large", "replacement", "unreachable", "terrainLarge" }.Contains(test);
                    Vector3 firstAnchor = interaction.CarryAnchorPosition;
                    float cycleStartPhase = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                    for (int frame = 0; frame < (inspectRearMargin || productArmSwivels ? 8 : inspectSetup || inspectPlanes || inspectSwivels ? 2 : carryExpected || inspectShoulders ? 8 : 1); frame++)
                    {
                        float sampleStep = inspectMoving ? cycleSeconds / 8f : 1f / 120f;
                        int integrationSteps = inspectMoving ? Mathf.Max(1, Mathf.CeilToInt(sampleStep * 120f)) : 1;
                        float nativeStep = sampleStep / integrationSteps;
                        // 보고는 주기당 8표본, Native/anchor는 1/120초 이하 간격으로 계속 진행합니다.
                        for (int tick = 1; tick < integrationSteps; tick++)
                        {
                            input.SetPositionAndRotation(interaction.CarryAnchorPosition, holdPoint.rotation);
                            animator.Update(nativeStep); Invoke(view, "LateUpdate");
                        }
                        var anchorBefore = interaction.CarryAnchorPosition;
                        if (carryExpected && test != "unreachable")
                        {
                            // 서버 UpdateHeldObjectPosition의 일반 소지 배치를 재현. 실제 네트워크 tick은 아닙니다.
                            input.SetPositionAndRotation(anchorBefore, holdPoint.rotation * Quaternion.Euler(0, itemYaw, 0));
                        }
                        targets.Clear(); bendGuards.Clear(); clearanceBends.Clear(); anchorPlan = null; relay.ResetCallbackCount(); carryStage = "not_evaluated"; carryTrace.Clear(); gripCandidates.Clear(); armInputs.Clear();
                        var trackedItem = input != null ? input : item.transform;
                        var beforeItem = trackedItem.position; var beforeRotation = trackedItem.rotation;
                        float[] baselineTimes = { 0f, .07f, .14f, .21f, .28f, .35f, .42f, .6f };
                        float sampleSeconds = inspectShoulders && !large ? baselineTimes[frame] : (frame + 1) * sampleStep;
                        animator.Update(inspectShoulders && !large ? baselineTimes[frame] - (frame == 0 ? 0f : baselineTimes[frame - 1]) : nativeStep);
                        if (inspectMoving)
                        {
                            if (!animator.GetCurrentAnimatorStateInfo(0).IsName(moveState)) { failures.Add(scope + "/" + test + ": moving Native state mismatch"); }
                            if (animator.GetFloat("WalkSprintBlend") != 0f || animator.GetCurrentAnimatorClipInfo(0).Any(c => c.weight > .00001f && c.clip.name.Contains("Sprint")))
                            { failures.Add(scope + "/" + test + ": moving walk contains Sprint"); }
                        }
                        object armDeformation = null;
                        if (inspectArms || inspectPose)
                        {
                            var armRows = new List<object>();
                            foreach (var pair in armInputs)
                            {
                                int side = pair.Key; var inputArm = pair.Value;
                                var upper = animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                                var lower = animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                                var hand = animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                                Vector3 axis = (hand.position - upper.position).normalized;
                                Vector3 requestedBend = Vector3.ProjectOnPlane(inputArm.hint - upper.position, axis);
                                Vector3 nativeBend = Vector3.ProjectOnPlane(lower.position - upper.position, axis);
                                armRows.Add(new { side, inputChain = inputArm.chain, nativeChain = ArmChain(side), requestedHint = V(inputArm.hint),
                                    nativeElbow = V(lower.position), hintError = Vector3.Distance(inputArm.hint, lower.position),
                                    shoulderShift = Vector3.Distance(inputArm.shoulder, upper.position),
                                    plannedShoulder = V(inputArm.plannedShoulder), plannedShoulderError = Vector3.Distance(inputArm.plannedShoulder, upper.position),
                                    inputLengths = new[] { Vector3.Distance(inputArm.shoulder, inputArm.elbow), Vector3.Distance(inputArm.elbow, inputArm.wrist) },
                                    nativeLengths = new[] { Vector3.Distance(upper.position, lower.position), Vector3.Distance(lower.position, hand.position) },
                                    swivelError = Vector3.SignedAngle(requestedBend, nativeBend, axis),
                                    hintRadius = requestedBend.magnitude, nativeRadius = nativeBend.magnitude });
                            }
                            using (var handler = new HumanPoseHandler(animator.avatar, animator.transform))
                            {
                                var pose = new HumanPose(); handler.GetHumanPose(ref pose);
                                var muscles = Enumerable.Range(0, HumanTrait.MuscleCount).Where(i => HumanTrait.MuscleName[i].Contains("Arm")
                                    || HumanTrait.MuscleName[i].Contains("Shoulder") || HumanTrait.MuscleName[i].Contains("Forearm"))
                                    .Select(i => new { name = HumanTrait.MuscleName[i], value = pose.muscles[i] }).ToArray();
                                armDeformation = new { armRows, muscles };
                            }
                        }
                        var nativeSetup = CarrySetupSnapshot();
                        var nativeGripCandidates = gripCandidates.ToArray();
                        float plannedItemRotationError = Quaternion.Angle(view.CarryIKPlannedItemRotation, trackedItem.rotation);
                        var nativeCarryTrace = carryTrace.ToArray(); string nativeCarryStage = carryStage;
                        int expectedCount = carryExpected ? (large ? 2 : 1) : 0;
                        if (relay.CallbackCount == 0 || relay.LastError != null) { observations.Add(scope + "/" + test + ": " + relay.LastError); }
                        if (targets.Count != expectedCount) { failures.Add(scope + "/" + test + ": carry targets " + targets.Count + "/" + expectedCount); }
                        var nativeTwistCorrections = new List<object>();
                        if (inspectNativeTwist && carryExpected)
                        {
                            // Native 회전을 예측하지 않습니다. 완료된 실제 본을 축 회전하고 자식의 월드 포즈를 복원합니다.
                            // 손목/팔꿈치/손 회전의 보존 오차도 따로 기록하며 기존 실제 스킨 계약은 그대로 검사합니다.
                            long twistStart = System.Diagnostics.Stopwatch.GetTimestamp();
                            Vector3 originalAnchor = interaction.CarryAnchorPosition;
                            Vector3 originalItemPosition = trackedItem.position; Quaternion originalItemRotation = trackedItem.rotation;
                            Vector3 leftFootBefore = footBones[0].position, rightFootBefore = footBones[1].position;
                            var measureSkin = (Func<Vector3>)Delegate.CreateDelegate(typeof(Func<Vector3>), view,
                                typeof(PlayerAnimationView).GetMethod("MeasureCarrySkinGeometryError", BindingFlags.Instance | BindingFlags.NonPublic));
                            var beforeHands = new Vector3[2]; var beforeRotations = new Quaternion[2]; var beforeElbows = new Vector3[2];
                            var beforeLengths = new Vector2[2];
                            view.CarryIKPostNativeDiagnostic = (side, before, result, solverElapsedMs) =>
                            {
                                var upper = animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                                var lower = animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                                var hand = handBones[side];
                                if (before)
                                {
                                    beforeHands[side] = hand.position; beforeRotations[side] = hand.rotation; beforeElbows[side] = lower.position;
                                    beforeLengths[side] = new Vector2(Vector3.Distance(upper.position, lower.position), Vector3.Distance(lower.position, hand.position));
                                    return;
                                }
                                Vector3 skinErrors = measureSkin();
                                if (!float.IsFinite(result.w) || !float.IsFinite(skinErrors.x) || result.w > .00001f || skinErrors.x > .00001f)
                                { observations.Add(scope + "/" + test + "/frame" + frame + ": weighted skin reconstruction mismatch"); }
                                float handPositionDelta = Vector3.Distance(beforeHands[side], hand.position);
                                float handRotationDelta = Quaternion.Angle(beforeRotations[side], hand.rotation);
                                float lengthDelta = Mathf.Max(Mathf.Abs(beforeLengths[side].x - Vector3.Distance(upper.position, lower.position)),
                                    Mathf.Abs(beforeLengths[side].y - Vector3.Distance(lower.position, hand.position)));
                                if (handPositionDelta > .00001f || handRotationDelta > .1f || lengthDelta > .00001f)
                                { failures.Add(scope + "/" + test + "/frame" + frame + ": post-Native skin correction changed hand pose or bone length"); }
                                nativeTwistCorrections.Add(new { side, predictedClearance = result.x, predictedCrossings = result.y,
                                    evaluatedCandidates = result.z, reconstructionError = result.w, actualMixedError = skinErrors.x,
                                    pureVertexError = skinErrors.y, mixedVertexError = skinErrors.z, solverElapsedMs,
                                    handPositionDelta, handRotationDelta, lengthDelta,
                                    beforeElbow = V(beforeElbows[side]), afterElbow = V(lower.position) });
                            };
                            try { Invoke(view, "LateUpdate"); }
                            finally { view.CarryIKPostNativeDiagnostic = null; }
                            if (nativeTwistCorrections.Count != targets.Count)
                            { observations.Add(scope + "/" + test + "/frame" + frame + ": product LateUpdate hand mask mismatch"); }
                            float anchorDelta = Vector3.Distance(originalAnchor, interaction.CarryAnchorPosition);
                            float itemDelta = Vector3.Distance(originalItemPosition, trackedItem.position);
                            float itemRotationDelta = Quaternion.Angle(originalItemRotation, trackedItem.rotation);
                            float footDeltaAfterTwist = Mathf.Max(Vector3.Distance(leftFootBefore, footBones[0].position), Vector3.Distance(rightFootBefore, footBones[1].position));
                            nativeTwistCorrections.Add(new { preservation = true, anchorDelta, itemDelta, itemRotationDelta, footDeltaAfterTwist,
                                elapsedMs = (System.Diagnostics.Stopwatch.GetTimestamp() - twistStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency });
                            if (anchorDelta > .00001f || itemDelta > .00001f || itemRotationDelta > .1f || footDeltaAfterTwist > .00001f)
                            { failures.Add(scope + "/" + test + "/frame" + frame + ": post-Native twist anchor/item/foot pose changed"); }
                        }
                        else { Invoke(view, "LateUpdate"); }
                        var hands = new List<object>();
                        foreach (var entry in targets)
                        {
                            bool left = entry.Key == 0; var target = entry.Value;
                            var hand = animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                            var upper = animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                            var finger = hand.GetComponentsInChildren<Transform>(true)
                            .Where(b => b != hand && b.name.IndexOf("Finger", StringComparison.OrdinalIgnoreCase) >= 0 && (b.position - hand.position).sqrMagnitude > .000001f)
                            .OrderBy(b => (b.position - hand.position).sqrMagnitude).FirstOrDefault();
                            float error = Vector3.Distance(hand.position, target.target);
                            float? rotationError = finger == null ? (float?)null : Vector3.Angle(finger.position - hand.position, target.rotation * Vector3.forward);
                            if (finger == null) { observations.Add(scope + "/" + test + ": 실제 손가락 child축 누락"); }
                            // Humanoid finger mapping이 없는 Cat/Dog: 실측 goal→bone 교정 축과 실제 손 본 회전으로 손등을 측정합니다.
                            var measuredGoalToBone = new Quaternion(.70710678f, 0, -.70710678f, 0);
                            Vector3 palm = hand.rotation * (Quaternion.Inverse(measuredGoalToBone) * Vector3.up);
                            float palmAngle = Vector3.Angle(palm, target.rotation * Vector3.up);
                            var activeRenderer = input.GetComponent<Renderer>();
                            var localHand = activeRenderer.transform.InverseTransformPoint(hand.position);
                            var localRequested = activeRenderer.transform.InverseTransformPoint(target.contact);
                            var box = activeRenderer.localBounds; var closest = box.ClosestPoint(localHand);
                            int faceAxis = 0; float faceError = float.PositiveInfinity;
                            for (int axis = 0; axis < 3; axis++)
                            {
                                float distance = Mathf.Abs(Mathf.Abs(localRequested[axis] - box.center[axis]) - box.extents[axis]);
                                if (distance < faceError) { faceError = distance; faceAxis = axis; }
                            }
                            closest[faceAxis] = localRequested[faceAxis] >= box.center[faceAxis] ? box.max[faceAxis] : box.min[faceAxis];
                            float selectedFaceSigned = Vector3.Dot(hand.position - target.contact, target.normal);
                            float surfaceDistance = float.PositiveInfinity, deepestInside = 0f;
                            var skinContacts = new List<object>(); int contactSamples = 0;
                            foreach (var skin in footSkins.Select((renderer, index) => new { renderer, index })) { skin.renderer.BakeMesh(footMeshes[skin.index]); }
                            var handVertices = footMeshes.Select(mesh => mesh.vertices).ToArray();
                            foreach (var sample in contactSkinSamples.Where(sample => sample.side == entry.Key))
                            {
                                var world = footSkins[sample.skin].transform.TransformPoint(handVertices[sample.skin][sample.vertex]);
                                var local = activeRenderer.transform.InverseTransformPoint(world);
                                bool inside = box.Contains(local); float nearestFace = float.PositiveInfinity;
                                for (int axis = 0; axis < 3; axis++)
                                {
                                    var onFace = box.ClosestPoint(local);
                                    onFace[axis] = local[axis] >= box.center[axis] ? box.max[axis] : box.min[axis];
                                    nearestFace = Mathf.Min(nearestFace, Vector3.Distance(world, activeRenderer.transform.TransformPoint(onFace)));
                                }
                                surfaceDistance = Mathf.Min(surfaceDistance, nearestFace);
                                if (inside) { deepestInside = Mathf.Max(deepestInside, nearestFace); }
                                contactSamples++;
                                if ((inside && nearestFace > .00001f) || nearestFace < .001f)
                                { if (skinContacts.Count < 12) { skinContacts.Add(new { sample.skin, sample.vertex, world = V(world), inside, nearestFace }); } }
                            }
                            int itemSkinEdgeCrossings = 0; var itemEdgeWitnesses = new List<object>();
                            for (int skinIndex = 0; skinIndex < footSkins.Length; skinIndex++)
                            {
                                var selected = new HashSet<int>(contactSkinSamples.Where(sample => sample.side == entry.Key && sample.skin == skinIndex).Select(sample => sample.vertex));
                                if (selected.Count == 0) { continue; }
                                var triangles = skinTriangles[skinIndex];
                                for (int triangle = 0; triangle < triangles.Length; triangle += 3)
                                {
                                    if (!selected.Contains(triangles[triangle]) || !selected.Contains(triangles[triangle + 1]) || !selected.Contains(triangles[triangle + 2])) { continue; }
                                    for (int edge = 0; edge < 3; edge++)
                                    {
                                        int a = triangles[triangle + edge], b = triangles[triangle + (edge + 1) % 3];
                                        var start = activeRenderer.transform.InverseTransformPoint(footSkins[skinIndex].transform.TransformPoint(handVertices[skinIndex][a]));
                                        var end = activeRenderer.transform.InverseTransformPoint(footSkins[skinIndex].transform.TransformPoint(handVertices[skinIndex][b]));
                                        var margin = new Vector3(.00001f / activeRenderer.transform.TransformVector(Vector3.right).magnitude,
                                            .00001f / activeRenderer.transform.TransformVector(Vector3.up).magnitude, .00001f / activeRenderer.transform.TransformVector(Vector3.forward).magnitude);
                                        if (!SegmentBoxInterior(start, end, box, margin)) { continue; }
                                        itemSkinEdgeCrossings++;
                                        if (itemEdgeWitnesses.Count < 8) { itemEdgeWitnesses.Add(new { skinIndex, triangle = triangle / 3, a, b, start = V(start), end = V(end) }); }
                                    }
                                }
                            }
                            bool reachableContact = itemSkinEdgeCrossings == 0 && (!left || faceError < .0001f) && Vector3.Distance(target.requested, target.target) < .01f
                                && contactSamples > 0 && surfaceDistance <= .01f && deepestInside <= .005f;
                            bool primaryGrip = !left;
                            float primaryGripDistance = Vector3.Distance(beforeItem, hand.position);
                            bool primaryGripPass = primaryGrip && error <= .01f && reachableContact;
                            if (test != "unreachable" && !reachableContact) { failures.Add(scope + "/" + test + ": actual hand skin/surface contact or penetration " + surfaceDistance + "/" + deepestInside); }
                            if (palmAngle > 20f) { failures.Add(scope + "/" + test + ": palm axis " + palmAngle); }
                            if (error > .01f || (rotationError.HasValue && rotationError.Value > 15f)) { failures.Add(scope + "/" + test + ": hand " + entry.Key + " error=" + error + " fingerAngle=" + rotationError); }
                            if (Vector3.Distance(upper.position, target.target) > target.reach * (primaryGrip ? 1.001f : .981f)) { failures.Add(scope + "/" + test + ": reach exceeded"); }
                            hands.Add(new { side = entry.Key, requested = V(target.requested), target = V(target.target), target.reach, rotation = Q(target.rotation), actual = V(hand.position), actualRotation = Q(hand.rotation),
                                    requestedFrontDepth = Vector3.Dot(target.requested - (animator.GetBoneTransform(HumanBodyBones.LeftUpperArm).position + animator.GetBoneTransform(HumanBodyBones.RightUpperArm).position) * .5f, animator.transform.forward),
                                requiredFrontDepth = gripSettings.x * Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.LeftUpperArm).position, animator.GetBoneTransform(HumanBodyBones.RightUpperArm).position),
                                error, rotationError, fingerAxisBone = finger != null ? finger.name : null, primaryGrip, primaryGripDistance, primaryGripPass, gripContract = "actual hand BakeMesh surface contact <=1cm and item penetration <=5mm", contact = V(target.contact), contactNormal = V(target.normal), contactSamples, deepestInside, skinContacts, itemSkinEdgeCrossings, itemEdgeWitnesses, palm = V(palm), palmAngle, faceAxis, faceError, selectedFaceSigned, surfaceDistance, reachableContact, unreachableDistance = Vector3.Distance(target.requested, target.target) });
                        }
                        float footDelta = footBones.Select((b, i) => Vector3.Distance(b.position, baselineFeet[i])).Max();
                        if (test == "terrainLarge" && (footDelta > .005f || view.TerrainFootRaycastCount == 0))
                        { failures.Add(scope + "/" + test + ": terrain coexistence " + footDelta + "/rays=" + view.TerrainFootRaycastCount); }
                        if (test == "pickup" && (!inspectShoulders || frame == 0) && animator.GetCurrentAnimatorStateInfo(0).shortNameHash != Animator.StringToHash("PickUp"))
                        { observations.Add(scope + "/pickup: actual state missing"); }
                        var weights = relay.LastWeights;
                        if (!carryExpected && test != "pickup" && (weights.PosL != 0 || weights.PosR != 0 || weights.RotL != 0 || weights.RotR != 0 || weights.HintL != 0 || weights.HintR != 0))
                        { failures.Add(scope + "/" + test + ": residual IK weights"); }
                        if (carryExpected && !large && (weights.PosL != 0 || weights.RotL != 0 || weights.HintL != 0)) { failures.Add(scope + "/" + test + ": small item left hand owned"); }
                        bool itemPreserved = trackedItem.position == beforeItem && trackedItem.rotation == beforeRotation;
                        if (!itemPreserved) { failures.Add(scope + "/" + test + ": item physically moved"); }
                        if (!carryExpected && ((holdPoint.localPosition - originalHoldLocal).sqrMagnitude > .00000001f || Quaternion.Angle(holdPoint.localRotation, originalHoldRotation) > .001f))
                        { failures.Add(scope + "/" + test + ": residual grip offset"); }
                        var feet = (float[])typeof(PlayerAnimationView).GetField("m_terrainFootWeights", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
                        object terrainContact = test == "terrainLarge" ? MeasureFeet() : null;
                        var skinPrediction = new List<object>();
                        var bodyHits = new List<object>(); object supportClearance = null; object shoulderEvidence = null; object armSkinContract = null;
                        if (carryExpected || inspectShoulders)
                        {
                            for (int skin = 0; skin < footSkins.Length; skin++)
                            {
                                footSkins[skin].BakeMesh(footMeshes[skin]); bodyMeshes[skin].vertices = footMeshes[skin].vertices;
                                bodyMeshes[skin].RecalculateBounds(); bodyColliders[skin].sharedMesh = null;
                                if (bodyTriangles[skin].Length != 0) { bodyColliders[skin].sharedMesh = bodyMeshes[skin]; }
                            }
                            var upper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm).position;
                            var elbow = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm).position;
                            var wrist = animator.GetBoneTransform(HumanBodyBones.LeftHand).position;
                            CheckSegment("upperArm", Vector3.Lerp(upper, elbow, .15f), elbow);
                            CheckSegment("forearm", elbow, wrist);
                            var skinWorld = footMeshes.Select((mesh, skin) => mesh.vertices.Select(footSkins[skin].transform.TransformPoint).ToArray()).ToArray();
                            if (inspectSkinPrediction && !inspectNativeTwist)
                            {
                                // 실제 본 재구성은 캐시 검증 대조군이며 예측 입력으로 사용하지 않습니다.
                                Invoke(view, "UpdateCarryBodyGeometry");
                                var bodyDistance = (Func<Vector3, float>)Delegate.CreateDelegate(typeof(Func<Vector3, float>), view,
                                    typeof(PlayerAnimationView).GetMethod("CarryBodySignedDistance", BindingFlags.Instance | BindingFlags.NonPublic));
                                foreach (var pair in armInputs)
                                {
                                    int side = pair.Key; var fk = pair.Value;
                                    if (!targets.TryGetValue(side, out var target)) { continue; }
                                    Vector3 oldNormal = Vector3.Cross(fk.elbow - fk.shoulder, fk.wrist - fk.elbow);
                                    Vector3 newNormal = Vector3.Cross(fk.hint - fk.plannedShoulder, target.target - fk.hint);
                                    if (oldNormal.sqrMagnitude < 1e-10f || newNormal.sqrMagnitude < 1e-10f)
                                    { observations.Add(scope + "/" + test + ": skin prediction bend plane degenerate"); continue; }
                                    for (int segment = 0; segment < 2; segment++)
                                    {
                                        var bone = animator.GetBoneTransform(side == 0
                                            ? (segment == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.LeftLowerArm)
                                            : (segment == 0 ? HumanBodyBones.RightUpperArm : HumanBodyBones.RightLowerArm));
                                        Vector3 oldAxis = segment == 0 ? fk.elbow - fk.shoulder : fk.wrist - fk.elbow;
                                        Vector3 newAxis = segment == 0 ? fk.hint - fk.plannedShoulder : target.target - fk.hint;
                                        Quaternion predictedRotation = Quaternion.LookRotation(newAxis, newNormal)
                                            * Quaternion.Inverse(Quaternion.LookRotation(oldAxis, oldNormal))
                                            * (segment == 0 ? fk.upperRotation : fk.lowerRotation);
                                        Vector3 predictedStart = segment == 0 ? fk.plannedShoulder : fk.hint;
                                        var predictedMatrix = Matrix4x4.TRS(predictedStart, predictedRotation, segment == 0 ? fk.upperScale : fk.lowerScale);
                                        var points = new List<object>(); float maxPredictionError = 0f, maxReconstructionError = 0f;
                                        foreach (var sample in rigidArmSamples.Where(x => x.side == side && x.segment == segment))
                                        {
                                            Vector3 actual = skinWorld[sample.skin][sample.vertex];
                                            Vector3 reconstructed = bone.TransformPoint(sample.local);
                                            Vector3 predicted = predictedMatrix.MultiplyPoint3x4(sample.local);
                                            float error = Vector3.Distance(predicted, actual), controlError = Vector3.Distance(reconstructed, actual);
                                            maxPredictionError = Mathf.Max(maxPredictionError, error); maxReconstructionError = Mathf.Max(maxReconstructionError, controlError);
                                            points.Add(new { sample.skin, sample.vertex, local = V(sample.local), actual = V(actual), predicted = V(predicted),
                                                error, controlError, predictedBodyDistance = bodyDistance(predicted), actualBodyDistance = bodyDistance(actual) });
                                        }
                                        skinPrediction.Add(new { side, segment, predictedRotation = Q(predictedRotation), actualRotation = Q(bone.rotation),
                                            rotationError = Quaternion.Angle(predictedRotation, bone.rotation),
                                            startError = Vector3.Distance(predictedStart, bone.position), maxPredictionError, maxReconstructionError, points });
                                    }
                                }
                            }
                            var probes = new List<Vector3> { elbow, (elbow + wrist) * .5f, wrist };
                            probes.AddRange(supportSkinSamples.Select(sample => skinWorld[sample.skin][sample.vertex]));
                            float minSquared = float.PositiveInfinity, elbowSquared = float.PositiveInfinity;
                            Vector3 nearestProbe = elbow;
                            for (int probe = 0; probe < probes.Count; probe++)
                            for (int skin = 0; skin < bodyMeshes.Count; skin++)
                            {
                                var triangles = bodyTriangles[skin]; var world = skinWorld[skin];
                                for (int triangle = 0; triangle < triangles.Length; triangle += 3)
                                {
                                    float distance = PointTriangleDistanceSquared(probes[probe], world[triangles[triangle]], world[triangles[triangle + 1]], world[triangles[triangle + 2]]);
                                    if (probe == 0) { elbowSquared = Mathf.Min(elbowSquared, distance); }
                                    if (distance < minSquared) { minSquared = distance; nearestProbe = probes[probe]; }
                                }
                            }
                            if (inspectShoulders || carryExpected)
                            {
                                var fullUpper = Crossings(upper, elbow);
                                var fullForearm = Crossings(elbow, wrist);
                                var surfaceProbes = new List<object>();
                                foreach (var sample in supportSkinSamples)
                                {
                                    var point = skinWorld[sample.skin][sample.vertex];
                                    float nearestSquared = float.PositiveInfinity, signedPlaneDistance = 0f;
                                    int nearestSkin = -1, nearestTriangle = -1;
                                    for (int skin = 0; skin < bodyMeshes.Count; skin++)
                                    {
                                        var triangles = bodyTriangles[skin]; var world = skinWorld[skin];
                                        for (int t = 0; t < triangles.Length; t += 3)
                                        {
                                            var a = world[triangles[t]]; var b = world[triangles[t + 1]]; var c = world[triangles[t + 2]];
                                            float distance = PointTriangleDistanceSquared(point, a, b, c);
                                            if (distance >= nearestSquared) { continue; }
                                            nearestSquared = distance; nearestSkin = skin; nearestTriangle = t / 3;
                                            signedPlaneDistance = Vector3.Dot(point - a, Vector3.Cross(b - a, c - a).normalized);
                                        }
                                    }
                                    surfaceProbes.Add(new { skin = footSkins[sample.skin].name, sample.vertex, point = V(point),
                                        unsignedDistance = Mathf.Sqrt(nearestSquared), signedPlaneDistance, nearestSkin, nearestTriangle,
                                        probeWeights = bodyInfluences[sample.skin][sample.vertex],
                                        positiveX = Crossings(point, point + Vector3.right * 3f),
                                        positiveY = Crossings(point, point + Vector3.up * 3f),
                                        positiveZ = Crossings(point, point + Vector3.forward * 3f) });
                                }
                                shoulderEvidence = new { upper = V(upper), elbow = V(elbow), wrist = V(wrist), fullUpper, fullForearm, surfaceProbes,
                                    note = "전체 상완 t=0 어깨~1 팔꿈치. normalDot<0 entry/>0 exit는 삼각형 winding 기준이며 열린 weighted torso에서 inside 확정 불가. bodyHits는 기존15% 제외 raw 교차. InspectShoulderBaselines는 기존 raw 실패 유지. surface grip 검사는 단일 proximal exit와 distal 스킨/전완 재침투를 armSkinContract로 별도 판정." };
                                if (!inspectShoulders)
                                {
                                    var armContracts = new List<object>();
                                    for (int side = large ? 0 : 1; side < 2; side++)
                                    {
                                        var shoulderPoint = arms[side].position;
                                        var elbowPoint = animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm).position;
                                        var wristPoint = handBones[side].position;
                                        var exits = new List<float>(); var entries = new List<float>();
                                        var upperCrossings = Crossings(shoulderPoint, elbowPoint, exits, entries);
                                        var forearmCrossings = Crossings(elbowPoint, wristPoint);
                                        var distinctExits = exits.Select(t => Mathf.RoundToInt(t * 100000f)).Distinct().ToArray();
                                        bool proximalExitOnly = entries.Count == 0 && distinctExits.Length <= 1;
                                        float exitT = exits.Count == 0 ? 0f : exits.Max();
                                        var upperCrossSections = new List<object>();
                                        float minSkinSigned = float.PositiveInfinity;
                                        int negativeSkinCount = 0, measuredSkinCount = 0, consistentInsideCount = 0, proximalSkinExcluded = 0;
                                        var finiteExteriorEvidence = new List<object>();
                                        var distalVertices = Enumerable.Range(0, footSkins.Length).Select(_ => new HashSet<int>()).ToArray();
                                        var witnesses = new List<object>();
                                        foreach (var sample in armSkinSamples.Where(sample => sample.side == side))
                                        {
                                            Vector3 point = skinWorld[sample.skin][sample.vertex], axis = elbowPoint - shoulderPoint;
                                            float along = Vector3.Dot(point - shoulderPoint, axis) / axis.sqrMagnitude;
                                            // 관절에서 나오는 단일 연속구간만 분리. 전완/손과 출구 이후 상완 스킨은 전부 검사합니다.
                                            if (!sample.distal && proximalExitOnly && along < exitT) { proximalSkinExcluded++; continue; }
                                            distalVertices[sample.skin].Add(sample.vertex);
                                            measuredSkinCount++; float nearest = float.PositiveInfinity, signed = 0f;
                                            int nearSkin = -1, nearTriangle = -1;
                                            for (int skin = 0; skin < bodyMeshes.Count; skin++)
                                            {
                                                var triangles = bodyTriangles[skin]; var world = skinWorld[skin];
                                                for (int t = 0; t < triangles.Length; t += 3)
                                                {
                                                    var a = world[triangles[t]]; var b = world[triangles[t + 1]]; var c = world[triangles[t + 2]];
                                                    float distance = PointTriangleDistanceSquared(point, a, b, c);
                                                    if (distance >= nearest) { continue; }
                                                    nearest = distance; signed = Vector3.Dot(point - a, Vector3.Cross(b - a, c - a).normalized);
                                                    nearSkin = skin; nearTriangle = t / 3;
                                                }
                                            }
                                            if (inspectSwivels && !sample.distal)
                                            {
                                                var radial = point - (shoulderPoint + axis * along);
                                                upperCrossSections.Add(new { sample.skin, sample.vertex, along, point = V(point), radial = V(radial),
                                                    radius = radial.magnitude, signed, nearSkin, nearTriangle });
                                            }
                                            if (signed >= -.00001f) { minSkinSigned = Mathf.Min(minSkinSigned, signed); continue; } // 기존 10um 수치 오차 유지
                                            var counts = new int[3];
                                            foreach (int rayAxis in new[] { 0, 1, 2 })
                                            {
                                                var direction = Vector3.zero; direction[rayAxis] = 3f;
                                                var rayExits = new List<float>(); var rayEntries = new List<float>();
                                                Crossings(point, point + direction, rayExits, rayEntries);
                                                counts[rayAxis] = rayExits.Concat(rayEntries).Select(t => Mathf.RoundToInt(t * 300000f)).Distinct().Count();
                                            }
                                            bool skinInside = counts.All(count => count % 2 == 1);
                                            if (skinInside) { consistentInsideCount++; }
                                            // 최근접 삼각형 밖의 점에 무한 평면 부호를 내부 판정으로 확장하지 않습니다.
                                            // 원래 3축 inside와 독립된 축/실제 삼각형 중심 ray 최초 교차가 모두 entry이며 두 비평행 방향이 관측될 때만 외부 증거를 인정합니다.
                                            float featureOutside = Mathf.Sqrt(Mathf.Max(0f, nearest - signed * signed));
                                            var exteriorDirections = new List<Vector3> { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                                            if (!skinInside && featureOutside > .00001f && nearSkin >= 0)
                                            {
                                                var nearIds = bodyTriangles[nearSkin]; var nearWorld = skinWorld[nearSkin]; int nearIndex = nearTriangle * 3;
                                                Vector3 nearestCentroid = (nearWorld[nearIds[nearIndex]] + nearWorld[nearIds[nearIndex + 1]] + nearWorld[nearIds[nearIndex + 2]]) / 3f;
                                                Vector3 firstDirection = (nearestCentroid - point).normalized;
                                                Vector3 secondDirection = Vector3.zero; float mostIndependent = 0f;
                                                for (int skin = 0; skin < bodyTriangles.Length; skin++)
                                                for (int triangle = 0; triangle < bodyTriangles[skin].Length; triangle += 3)
                                                {
                                                    var ids = bodyTriangles[skin]; var world = skinWorld[skin];
                                                    Vector3 direction = ((world[ids[triangle]] + world[ids[triangle + 1]] + world[ids[triangle + 2]]) / 3f - point).normalized;
                                                    float independence = Vector3.Cross(firstDirection, direction).sqrMagnitude;
                                                    if (independence <= mostIndependent) { continue; }
                                                    mostIndependent = independence; secondDirection = direction;
                                                }
                                                if (firstDirection.sqrMagnitude > .5f) { exteriorDirections.Add(firstDirection); exteriorDirections.Add(-firstDirection); }
                                                if (secondDirection.sqrMagnitude > .5f) { exteriorDirections.Add(secondDirection); exteriorDirections.Add(-secondDirection); }
                                            }
                                            var firstFacings = new float?[exteriorDirections.Count]; var firstDistances = new float?[exteriorDirections.Count];
                                            if (!skinInside && featureOutside > .00001f)
                                            {
                                                for (int ray = 0; ray < exteriorDirections.Count; ray++)
                                                {
                                                    Vector3 direction = exteriorDirections[ray] * 3f;
                                                    float first = float.PositiveInfinity;
                                                    for (int skin = 0; skin < bodyTriangles.Length; skin++)
                                                    for (int triangle = 0; triangle < bodyTriangles[skin].Length; triangle += 3)
                                                    {
                                                        var ids = bodyTriangles[skin]; var world = skinWorld[skin];
                                                        if (!SegmentTriangle(point, point + direction, world[ids[triangle]], world[ids[triangle + 1]], world[ids[triangle + 2]], out float hitT, out float facing)) { continue; }
                                                        if (hitT > first + .000003333f) { continue; }
                                                        // 공유 edge 동시 교차 중 exit/tangent가 있으면 외부 증명을 허용하지 않습니다.
                                                        if (Mathf.Abs(hitT - first) <= .000003333f && firstFacings[ray].HasValue)
                                                        { firstFacings[ray] = Mathf.Max(firstFacings[ray].Value, facing); }
                                                        else { firstFacings[ray] = facing; }
                                                        first = Mathf.Min(first, hitT); firstDistances[ray] = first * 3f;
                                                    }
                                                }
                                            }
                                            int observedAxes = Enumerable.Range(0, 3).Count(i => firstFacings[i * 2].HasValue || firstFacings[i * 2 + 1].HasValue);
                                            float independentEntryAngle = 0f;
                                            for (int firstRay = 0; firstRay < firstFacings.Length; firstRay++)
                                            for (int secondRay = firstRay + 1; secondRay < firstFacings.Length; secondRay++)
                                            {
                                                if (!firstFacings[firstRay].HasValue || !firstFacings[secondRay].HasValue) { continue; }
                                                float angle = Vector3.Angle(exteriorDirections[firstRay], exteriorDirections[secondRay]);
                                                independentEntryAngle = Mathf.Max(independentEntryAngle, Mathf.Min(angle, 180f - angle));
                                            }
                                            bool finiteExterior = !skinInside && featureOutside > .00001f && independentEntryAngle >= 5f
                                                && firstFacings.Where(f => f.HasValue).All(f => f.Value < -.00001f);
                                            minSkinSigned = Mathf.Min(minSkinSigned, finiteExterior ? Mathf.Sqrt(nearest) : signed);
                                            if (finiteExterior)
                                            {
                                                if (finiteExteriorEvidence.Count < 12) { finiteExteriorEvidence.Add(new { sample.skin, sample.vertex, point = V(point),
                                                    unsignedDistance = Mathf.Sqrt(nearest), infinitePlaneSigned = signed, featureOutside, firstFacings, firstDistances, observedAxes, independentEntryAngle, exteriorDirections = exteriorDirections.Select(V).ToArray(),
                                                    classification = "finiteFeatureOutsideAndIndependentFirstEntries" }); }
                                                continue;
                                            }
                                            negativeSkinCount++;
                                            if (witnesses.Count < 12) { witnesses.Add(new { sample.skin, sample.vertex, sample.distal, point = V(point), along, upperAxisRadial = V(point - (shoulderPoint + axis * along)), upperAxisRadius = (point - (shoulderPoint + axis * along)).magnitude,
                                                unsignedDistance = Mathf.Sqrt(nearest), signed, planeProjectionOutsideDistance = Mathf.Sqrt(Mathf.Max(0f, nearest - signed * signed)), nearSkin, nearTriangle,
                                                firstFacings, firstDistances, independentEntryAngle, exteriorDirections = exteriorDirections.Select(V).ToArray(),
                                                skinWeights = bodyInfluences[sample.skin][sample.vertex],
                                                nearestBodyVertices = bodyTriangles[nearSkin].Skip(nearTriangle * 3).Take(3).Select(v => V(skinWorld[nearSkin][v])).ToArray(),
                                                nearestBodyWeights = bodyTriangles[nearSkin].Skip(nearTriangle * 3).Take(3).Select(v => bodyInfluences[nearSkin][v]).ToArray(),
                                                fullSkinRays = inspectClearanceBend ? Enumerable.Range(0, 6).Select(rayIndex => {
                                                    Vector3 rayDirection = Vector3.zero; rayDirection[rayIndex / 2] = rayIndex % 2 == 0 ? 3f : -3f;
                                                    var hits = new List<object>();
                                                    for (int fullSkin = 0; fullSkin < skinTriangles.Length; fullSkin++)
                                                    for (int triangle = 0; triangle < skinTriangles[fullSkin].Length; triangle += 3)
                                                    {
                                                        var ids = skinTriangles[fullSkin]; var world = skinWorld[fullSkin];
                                                        int va = ids[triangle], vb = ids[triangle + 1], vc = ids[triangle + 2];
                                                        if (!SegmentTriangle(point, point + rayDirection, world[va], world[vb], world[vc], out float hitT, out float facing)) { continue; }
                                                        // 자기 정점 출발점은 수치 관측에서 별도 표시; hit를 PASS/FAIL 변경에 사용하지 않습니다.
                                                        hits.Add(new { fullSkin, triangle = triangle / 3, hitT, distance = hitT * 3f, facing,
                                                            sourceVertexTriangle = fullSkin == sample.skin && (va == sample.vertex || vb == sample.vertex || vc == sample.vertex),
                                                            weights = new[] { bodyInfluences[fullSkin][va], bodyInfluences[fullSkin][vb], bodyInfluences[fullSkin][vc] } });
                                                    }
                                                    return new { direction = V(rayDirection.normalized), hits };
                                                }).ToArray() : null,
                                                rayCounts = counts,
                                                skinInside, classification = skinInside ? "threeRayInsideEvidence" : "openMeshAmbiguousStillFail" }); }
                                        }
                                        int skinBodyEdgeCrossings = 0; var skinEdgeWitnesses = new List<object>();
                                        for (int skin = 0; skin < footSkins.Length; skin++)
                                        {
                                            var triangles = skinTriangles[skin]; var visited = new HashSet<ulong>();
                                            for (int triangle = 0; triangle < triangles.Length; triangle += 3)
                                            for (int edge = 0; edge < 3; edge++)
                                            {
                                                int a = triangles[triangle + edge], b = triangles[triangle + (edge + 1) % 3];
                                                if (!distalVertices[skin].Contains(a) || !distalVertices[skin].Contains(b)) { continue; }
                                                ulong key = ((ulong)(uint)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b);
                                                if (!visited.Add(key)) { continue; }
                                                var crossings = Crossings(skinWorld[skin][a], skinWorld[skin][b]);
                                                if (crossings.Count == 0) { continue; }
                                                skinBodyEdgeCrossings += crossings.Count;
                                                if (skinEdgeWitnesses.Count < 8) { skinEdgeWitnesses.Add(new { skin, a, b, crossings }); }
                                            }
                                        }
                                        bool pass = proximalExitOnly && forearmCrossings.Count == 0 && measuredSkinCount > 0 && negativeSkinCount == 0 && skinBodyEdgeCrossings == 0;
                                        if (!pass) { failures.Add(scope + "/" + test + "/frame" + frame + ": arm " + side + " distal skin/torso contract"); }
                                        armContracts.Add(new { side, pass, shoulder = V(shoulderPoint), nativeElbow = V(elbowPoint), nativeWrist = V(wristPoint), proximalExitOnly, exitT, upperCrossings, forearmCrossings, measuredSkinCount,
                                            negativeSkinCount, minSkinSigned, upperCrossSections, consistentInsideCount, proximalSkinExcluded, finiteExteriorEvidence, witnesses, skinBodyEdgeCrossings, skinEdgeWitnesses });
                                    }
                                    armSkinContract = armContracts;
                                }
                                List<object> Crossings(Vector3 start, Vector3 end, List<float> exits = null, List<float> entries = null)
                                {
                                    var found = new List<(float t, object evidence)>();
                                    for (int skin = 0; skin < bodyMeshes.Count; skin++)
                                    {
                                        var triangles = bodyTriangles[skin]; var world = skinWorld[skin];
                                        for (int triangle = 0; triangle < triangles.Length; triangle += 3)
                                        {
                                            int a = triangles[triangle], b = triangles[triangle + 1], c = triangles[triangle + 2];
                                            if (!SegmentTriangle(start, end, world[a], world[b], world[c], out float t, out float normalDot)) { continue; }
                                            if (normalDot > 0f) { exits?.Add(t); } else { entries?.Add(t); }
                                            var ids = new[] { a, b, c };
                                            found.Add((t, new { t, distance = t * Vector3.Distance(start, end), point = V(Vector3.Lerp(start, end, t)), normalDot,
                                                crossing = normalDot < 0f ? "entryByWinding" : "exitByWinding", skin = footSkins[skin].name,
                                                triangleIndex = triangle / 3, vertices = ids, weights = ids.Select(id => bodyInfluences[skin][id]).ToArray() }));
                                        }
                                    }
                                    return found.OrderBy(hit => hit.t).Select(hit => hit.evidence).ToList();
                                }
                            }
                            supportClearance = new { nativeElbow = V(elbow), nativeWrist = V(wrist), skinSampleCount = supportSkinSamples.Count,
                                unsignedElbowDistance = Mathf.Sqrt(elbowSquared), unsignedSkinAndCenterMinimum = Mathf.Sqrt(minSquared), nearestProbe = V(nearestProbe),
                                note = "실제 BakeMesh 몸통 삼각형까지의 unsigned 거리. 내부/외부 PASS 근거가 아니며 기존 교차0 계약을 별도 유지." };
                            if (inspectShoulders && bodyHits.Count != 0) { failures.Add(scope + "/" + test + "/frame" + frame + ": support arm body intersection " + bodyHits.Count); }
                            void CheckSegment(string segment, Vector3 start, Vector3 end)
                            {
                                for (int direction = 0; direction < 2; direction++)
                                {
                                    Vector3 origin = direction == 0 ? start : end, destination = direction == 0 ? end : start;
                                    var delta = destination - origin;
                                    if (delta.sqrMagnitude < .000001f) { continue; }
                                    foreach (var collider in bodyColliders)
                                    {
                                        if (collider.sharedMesh != null && collider.Raycast(new Ray(origin, delta.normalized), out var hit, delta.magnitude))
                                        {
                                            int skinIndex = bodyColliders.IndexOf(collider);
                                            var triangles = bodyTriangles[skinIndex]; int index = hit.triangleIndex * 3;
                                            var triangleVertices = index >= 0 && index + 2 < triangles.Length ? new[] { triangles[index], triangles[index + 1], triangles[index + 2] } : Array.Empty<int>();
                                            bodyHits.Add(new { segment, direction, start = V(start), end = V(end), point = V(hit.point), hit.distance,
                                                hit.triangleIndex, barycentric = V(hit.barycentricCoordinate), skin = footSkins[skinIndex].name, triangleVertices,
                                                triangleWeights = triangleVertices.Select(v => bodyInfluences[skinIndex][v]).ToArray() });
                                        }
                                    }
                                }
                            }
                        }
                        var nativeAnchorAfter = interaction.CarryAnchorPosition; var nativeItemAfter = trackedItem.position; var nativeItemRotation = trackedItem.rotation;
                        int cardLayer = animator.GetLayerIndex("Card Upper Body");
                        object nativeAnimation = new { movement = new { requestedState = moveState, direction = new[] { moveDirection.x, moveDirection.y }, cycleSeconds, cycleStartPhase,
                            phaseAdvance = animator.GetCurrentAnimatorStateInfo(0).normalizedTime - cycleStartPhase,
                            posture = animator.GetInteger("Posture"), crouch = animator.GetBool("Crouch"), speed = animator.GetFloat("Speed"),
                            velocityX = animator.GetFloat("VelocityX"), velocityZ = animator.GetFloat("VelocityZ"), animSpeed = animator.GetFloat("AnimSpeed"), walkSprintBlend = animator.GetFloat("WalkSprintBlend"),
                            clips = animator.GetCurrentAnimatorClipInfo(0).Select(c => new { name = c.clip.name, c.weight }).ToArray() }, baseState = animator.GetCurrentAnimatorStateInfo(0).fullPathHash,
                            baseTime = animator.GetCurrentAnimatorStateInfo(0).normalizedTime,
                            cardState = cardLayer >= 0 ? animator.GetCurrentAnimatorStateInfo(cardLayer).fullPathHash : 0,
                            cardTime = cardLayer >= 0 ? animator.GetCurrentAnimatorStateInfo(cardLayer).normalizedTime : 0f,
                            cardWeight = cardLayer >= 0 ? animator.GetLayerWeight(cardLayer) : 0f };
                        int nativeCallbacks = relay.CallbackCount, nativeState = animator.GetCurrentAnimatorStateInfo(0).shortNameHash, nativeTerrainRays = view.TerrainFootRaycastCount;
                        object captureEvidence = (inspectRearMargin || productArmSwivels ? frame == 0 || frame == 7 : inspectPlanes || inspectSwivels ? frame == 1 : inspectShoulders ? frame == 0 || frame == 2 || frame == 7 : (!inspectCandidates && frame == 0) || frame == (carryExpected ? 7 : 0)) ? FreezeCapture(test, frame) : null;
                        reports.Add(new { variant = variant.Key, elbowOutside = variant.Value.x, holdForward = variant.Value.y, gripFront = gripSettings.x, gripPreference = gripSettings.y, character, test, frame, sampleSeconds, captureEvidence, carryBodyFrame, anchorPlan, clearanceBends = clearanceBends.ToArray(), bendGuards = bendGuards.ToArray(),
                            productionContactClearance = view.CarryIKDiagnosticContactClearance ?? .0005f, armDeformation, measuredBodyNormals = measuredBodyNormals.Select(V).ToArray(), awakeSetup, nativeSetup, nativeCarryStage, nativeCarryTrace, nativeGripCandidates, plannedItemRotationError,
                            itemPlacement = test.StartsWith("rotated") ? "actual anchor position + synthetic rotation stress" : "actual anchor position/rotation through existing placement rule", acquisitionAnchorBefore = V(acquisitionAnchorBefore), acquisitionAnchorAfter = V(acquisitionAnchorAfter),
                            anchorBefore = V(anchorBefore), anchorAfter = V(nativeAnchorAfter),
                            anchorStep = V(nativeAnchorAfter - anchorBefore), itemAnchorLag = V(nativeAnchorAfter - nativeItemAfter),
                            itemAnchorRotationLag = Quaternion.Angle(holdPoint.rotation * Quaternion.Euler(0, itemYaw, 0), nativeItemRotation),
                            holdParent = holdPoint.parent != null ? holdPoint.parent.name : null, holdLocal = V(holdPoint.localPosition), holdLocalRotation = Q(holdPoint.localRotation),
                            itemBefore = V(beforeItem), itemAfter = V(nativeItemAfter), itemRotationBefore = Q(beforeRotation), itemRotationAfter = Q(nativeItemRotation), anchorDrift = Vector3.Distance(firstAnchor, nativeAnchorAfter), terrainContact,
                            bodyHits, supportClearance, shoulderEvidence, armSkinContract, skinPrediction, nativeTwistCorrections,
                            armSkinPoseStage = "Native → product LateUpdate → actual BakeMesh", bodyIntersectionTested = carryExpected || inspectShoulders, bodyIntersectionLimit = "weighted torso/head actual triangles; full arm segments, all distal weighted vertices and mesh edges; open-mesh ambiguous negative skin fails; not a closed-volume certificate",
                            expectedCount, hands, weights, itemPreserved, footDelta, feet = (float[])feet.Clone(), callbacks = nativeCallbacks,
                            nativeState, nativeAnimation, terrainRays = nativeTerrainRays });

                    }
                    if (inspectMoving)
                    {
                        float phaseAdvance = animator.GetCurrentAnimatorStateInfo(0).normalizedTime - cycleStartPhase;
                        if (Mathf.Abs(phaseAdvance - 1f) > .01f) { observations.Add(scope + "/" + test + ": expected full Native cycle, actual " + phaseAdvance); }
                    }
                    conditionSummaries.Add(new { variant = variant.Key, character, test, samples = reports.Count - conditionReportStart,
                        failureCount = failures.Count - conditionFailureStart, observationFailureCount = observations.Count - conditionObservationStart });
                }
                object ArmChain(int side)
                {
                    var names = side == 0
                        ? new[] { HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand }
                        : new[] { HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand };
                    return names.Select(name => {
                        var bone = animator.GetBoneTransform(name);
                        return new { humanBone = name.ToString(), exists = bone != null, bone = bone != null ? bone.name : null,
                            position = bone != null ? V(bone.position) : null, rotation = bone != null ? Q(bone.rotation) : null,
                            localRotation = bone != null ? Q(bone.localRotation) : null };
                    }).ToArray();
                }
                object CarrySetupSnapshot()
                {
                    object Read(string name) => typeof(PlayerAnimationView).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
                    var resolved = Read("m_carryInteraction") as PlayerInteractionController;
                    var cached = (List<Vector3>[])Read("m_carryHandSkin");
                    string Path(Transform node)
                    {
                        if (node == null) { return null; }
                        string path = node.name;
                        while (node.parent != null) { node = node.parent; path = node.name + "/" + path; }
                        return path;
                    }
                    var owner = view.GetComponentInParent<SimpleNetworkPlayerController>();
                    return new { view = Path(view.transform), animator = Path(animator.transform), animator.isHuman,
                        owner = owner != null ? Path(owner.transform) : null,
                        parentInteraction = view.GetComponentInParent<PlayerInteractionController>() != null,
                        resolvedInteraction = resolved != null ? Path(resolved.transform) : null,
                        resolvedMatchesPrefabInteraction = resolved == interaction,
                        resolvedEnabled = resolved != null && resolved.isActiveAndEnabled,
                        cacheCounts = cached.Select(points => points.Count).ToArray(),
                        upperSkinRadii = (float[])((float[])Read("m_carryUpperSkinRadius")).Clone(),
                        plannedItemRotation = Q(view.CarryIKPlannedItemRotation),
                        fixtureRotationOffset = Q(view.CarryIKDiagnosticItemRotationOffset ?? Quaternion.identity),
                        activeAnimatorRendererCount = animator.GetComponentsInChildren<SkinnedMeshRenderer>(false).Length,
                        allAnimatorRendererCount = animator.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length,
                        renderers = animator.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(skin => new {
                            path = Path(skin.transform), skin.enabled, skin.gameObject.activeInHierarchy,
                            mesh = skin.sharedMesh != null ? skin.sharedMesh.name : null, boneCount = skin.bones.Length,
                            leftHandMapped = skin.bones.Any(bone => bone != null && bone.IsChildOf(animator.GetBoneTransform(HumanBodyBones.LeftHand))),
                            rightHandMapped = skin.bones.Any(bone => bone != null && bone.IsChildOf(animator.GetBoneTransform(HumanBodyBones.RightHand))) }).ToArray(),
                        handBones = new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand }.Select(bone => Path(animator.GetBoneTransform(bone))).ToArray(),
                        cachedHandBones = new[] { "m_leftHand", "m_rightHand" }.Select(name => Path(Read(name) as Transform)).ToArray() };
                }
                object FreezeCapture(string testName, int sampleFrame)
                {
                    var enabled = footSkins.Select(r => r.enabled).ToArray();
                    var boneBefore = handBones.Select(b => b.position).ToArray();
                    var skinEvidence = new List<object>(); float maxRenderTransformError = 0;
                    try
                    {
                        for (int skin = 0; skin < footSkins.Length; skin++)
                        {
                            footSkins[skin].BakeMesh(snapshotMeshes[skin]);
                            var source = footSkins[skin].transform; var frozen = snapshotRenderers[skin].transform;
                            frozen.SetPositionAndRotation(source.position, source.rotation); frozen.localScale = source.lossyScale;
                            footSkins[skin].enabled = false; snapshotRenderers[skin].enabled = enabled[skin];
                        }
                        var baked = snapshotMeshes.Select(mesh => mesh.vertices).ToArray();
                        for (int side = 0; side < 2; side++)
                        {
                            var samples = handSkinSamples.Where(p => p.side == side).ToArray();
                            if (samples.Length == 0) { observations.Add(scope + "/" + testName + ": rigid hand skin samples missing"); continue; }
                            var actual = new Vector3[samples.Length]; float maxBoneSkinError = 0;
                            for (int i = 0; i < samples.Length; i++)
                            {
                                var sample = samples[i]; actual[i] = footSkins[sample.skin].transform.TransformPoint(baked[sample.skin][sample.vertex]);
                                maxBoneSkinError = Mathf.Max(maxBoneSkinError, Vector3.Distance(actual[i], handBones[side].TransformPoint(sample.local)));
                                maxRenderTransformError = Mathf.Max(maxRenderTransformError, Vector3.Distance(actual[i], snapshotRenderers[sample.skin].transform.TransformPoint(baked[sample.skin][sample.vertex])));
                            }
                            var center = actual.Aggregate(Vector3.zero, (sum, p) => sum + p) / actual.Length;
                            skinEvidence.Add(new { side, count = samples.Length, bone = V(boneBefore[side]), skinCenter = V(center),
                                skinCenterBoneDistance = Vector3.Distance(center, boneBefore[side]), maxBoneSkinError,
                                sampleWorld = actual.Take(8).Select(V).ToArray() });
                            if (maxBoneSkinError > .005f) { observations.Add(scope + "/" + testName + ": BakeMesh/rigid hand bone mismatch " + maxBoneSkinError); }
                        }
                        if (maxRenderTransformError > .0001f) { observations.Add(scope + "/" + testName + ": snapshot render transform mismatch"); }
                        foreach (bool side in new[] { false, true })
                        {
                            camera.transform.position = side ? new Vector3(3.4f, 1, 0) : new Vector3(0, 1, 3.4f);
                            camera.transform.LookAt(new Vector3(0, .75f, 0));
                            Capture(camera, captureOutput + "/" + character + "_" + testName + "_frame" + sampleFrame + (side ? "_side.png" : "_front.png"));
                        }
                        return new { method = "same Native pose BakeMesh frozen as root MeshRenderer; original skins hidden only while rendering",
                            skinEvidence, maxRenderTransformError, postRenderBoneDrift = handBones.Select((bone, side) => Vector3.Distance(bone.position, boneBefore[side])).ToArray() };
                    }
                    finally
                    { for (int skin = 0; skin < footSkins.Length; skin++) { footSkins[skin].enabled = enabled[skin]; snapshotRenderers[skin].enabled = false; } }
                }
                object MeasureFeet()
                {
                    var sole = new[] { float.PositiveInfinity, float.PositiveInfinity };
                    var foot = new[] { float.PositiveInfinity, float.PositiveInfinity }; var hits = new int[2]; int missing = 0;
                    var baked = new Vector3[footSkins.Length][];
                    for (int i = 0; i < footSkins.Length; i++) { footSkins[i].BakeMesh(footMeshes[i]); baked[i] = footMeshes[i].vertices; }
                    foreach (var sample in footSamples)
                    {
                        var world = footSkins[sample.skin].transform.TransformPoint(baked[sample.skin][sample.vertex]);
                        if (!ground.GetComponent<Collider>().Raycast(new Ray(world + Vector3.up, Vector3.down), out var hit, 2f)) { missing++; continue; }
                        float height = Vector3.Dot(world - hit.point, hit.normal); hits[sample.side]++;
                        foot[sample.side] = Mathf.Min(foot[sample.side], height);
                        if (sample.y <= soleBands[sample.side]) { sole[sample.side] = Mathf.Min(sole[sample.side], height); }
                    }
                    bool contact = missing == 0 && Enumerable.Range(0, 2).All(side => hits[side] > 0 && foot[side] >= -.005f && sole[side] <= .01f);
                    if (!contact) { failures.Add(scope + "/terrainLarge: Native skin sole/penetration contract"); }
                    return new { sole, foot, hits, missing, contact, method = "Native BakeMesh, fixed Idle lower15% sole, actual ground collider point/normal" };
                }
                GameObject Box(string name, Vector3 position, Vector3 scale)
                { var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; SceneManager.MoveGameObjectToScene(go, scene); go.transform.position = position; go.transform.localScale = scale; return go; }
            }
            catch (Exception error) { observations.Add(scope + ": " + error); }
            finally { foreach (var mesh in footMeshes) { Object.DestroyImmediate(mesh); } foreach (var mesh in bodyMeshes) { Object.DestroyImmediate(mesh); } foreach (var mesh in snapshotMeshes) { Object.DestroyImmediate(mesh); } EditorSceneManager.ClosePreviewScene(scene); }
            summaries.Add(new { variant = variant.Key, character, elbowOutside = variant.Value.x, holdForward = variant.Value.y, gripFront = gripSettings.x, gripPreference = gripSettings.y,
                failureCount = failures.Count - failureStart, observationFailureCount = observations.Count - observationStart,
                numericPass = failures.Count == failureStart && observations.Count == observationStart, visualAcceptancePending = true });
        }
        var goalPreservation = new List<object>();
        if (inspectPlanes || (inspectSwivels && !inspectGeometry))
        {
            var rows = Newtonsoft.Json.Linq.JArray.FromObject(reports);
            foreach (var row in rows.Where(row => (string)row["variant"] != "baseline"))
            {
                var baseline = rows.FirstOrDefault(other => (string)other["variant"] == "baseline" && (string)other["character"] == (string)row["character"]
                    && (string)other["test"] == (string)row["test"] && (int)other["frame"] == (int)row["frame"]);
                if (baseline == null) { observations.Add("arm plane baseline row missing"); continue; }
                float maxTargetDelta = 0f, maxContactDelta = 0f;
                foreach (var hand in row["hands"])
                {
                    var oldHand = baseline["hands"].FirstOrDefault(other => (int)other["side"] == (int)hand["side"]);
                    if (oldHand == null) { continue; }
                    for (int axis = 0; axis < 3; axis++)
                    {
                        maxTargetDelta = Mathf.Max(maxTargetDelta, Mathf.Abs((float)hand["target"][axis] - (float)oldHand["target"][axis]));
                        maxContactDelta = Mathf.Max(maxContactDelta, Mathf.Abs((float)hand["contact"][axis] - (float)oldHand["contact"][axis]));
                    }
                }
                goalPreservation.Add(new { variant = (string)row["variant"], character = (string)row["character"], test = (string)row["test"],
                    frame = (int)row["frame"], maxTargetDelta, maxContactDelta,
                    baselineGoalCount = baseline["hands"].Count(), goalCount = row["hands"].Count(),
                    note = "목표 생성코드는 동일. 실제 Native endpoint 오차가 다음 frame anchor에 미치는 차이도 원본 수치로 기록; 접촉/몸통 계약 면제 없음." });
            }
        }
        var swivelSamples = new List<object>();
        if (inspectSwivels)
        {
            foreach (var row in Newtonsoft.Json.Linq.JArray.FromObject(reports).Where(row => productArmSwivels || (int)row["frame"] == (inspectRearMargin ? 7 : 1)))
            foreach (var arm in row["armSkinContract"])
            {
                int side = (int)arm["side"];
                var hand = row["hands"].FirstOrDefault(h => (int)h["side"] == side);
                bool contactPass = hand != null && (bool)hand["reachableContact"] && (float)hand["error"] <= .01f
                    && (float)hand["rotationError"] <= 15f && (float)hand["palmAngle"] <= 20f;
                swivelSamples.Add(new { variant = (string)row["variant"], character = (string)row["character"], test = (string)row["test"], frame = (int)row["frame"], side,
                    bodyPass = (bool)arm["pass"], contactPass, sampledFeasible = (bool)arm["pass"] && contactPass,
                    negativeSkinCount = (int)arm["negativeSkinCount"], minSkinSigned = (float)arm["minSkinSigned"],
                    skinBodyEdgeCrossings = (int)arm["skinBodyEdgeCrossings"],
                    note = inspectLeftSwivels ? "Geometry2: left 15-degree full circle, right common measured-safe angle; simultaneous Native validation." : inspectGeometry ? "Geometry alternatives, 15-degree right-arm neighborhood. No exemption; no claim outside sampled angles." : "30-degree discrete Native samples; no interpolation or exemption. Combine each arm's feasible choices only after measured contact/body validation." });
            }
        }
        var bilateralSamples = new List<object>();
        if (inspectLeftSwivels)
        {
            foreach (var group in Newtonsoft.Json.Linq.JArray.FromObject(swivelSamples)
                .GroupBy(r => (string)r["variant"] + "/" + (string)r["character"] + "/" + (string)r["test"]))
            {
                bilateralSamples.Add(new { condition = group.Key, commonRightAngle,
                    bothArmsFeasible = group.Count() == 2 && group.All(r => (bool)r["sampledFeasible"]),
                    worstSkinSigned = group.Min(r => (float)r["minSkinSigned"]),
                    note = "Both arms measured in the same Native pose; passing sample angles do not certify intermediate angles." });
            }
        }
        var jointCandidates = inspectLeftSwivels || inspectBodyFrames ? Newtonsoft.Json.Linq.JArray.FromObject(conditionSummaries)
            .GroupBy(r => (string)r["variant"])
            .Where(g => g.Count() == (inspectBodyFrames ? (inspectAllDirections ? 32 : 8) : inspectRearMargin ? 4 : inspectHandDirections && !inspectIntermediateGrips ? 2 : 6) && g.All(r => (int)r["failureCount"] == 0 && (int)r["observationFailureCount"] == 0))
            .Select(g => g.Key).ToArray() : Array.Empty<string>();
        bool preserved = SceneManager.GetActiveScene() == active && SceneManager.sceneCount == original.Length
            && original.All(x => x.scene.IsValid() && x.scene.isDirty == x.dirty && x.roots.SequenceEqual(x.scene.GetRootGameObjects().Select(g => g.GetInstanceID()).OrderBy(i => i)));
        if (!preserved) { observations.Add("기존 scene 상태 변경"); }
        string reportPath = output + "/diagnostic.json";
        File.WriteAllText(reportPath, JsonConvert.SerializeObject(new { success = failures.Count == 0 && observations.Count == 0, inspectCandidates, inspectGrips, inspectShoulders, inspectSetup, inspectPose, inspectArms, inspectPlanes, inspectSwivels, inspectGeometry, inspectLeftSwivels, inspectHandDirections, inspectTransitions, inspectIntermediateGrips, inspectRearMargin, inspectMoving, inspectBodyFrames, inspectFinalBends, inspectAnchorFrames, inspectRightReach, inspectMovingBends, inspectClearanceBend, inspectAllDirections, commonRightAngle, geometryReferencePath = inspectLeftSwivels ? geometryReferencePath : null, bilateralSamples, jointCandidates, swivelSamples, leftReferenceAngles, swivelReferencePath = inspectGeometry && !inspectLeftSwivels ? swivelReferencePath : null, armReferencePath = inspectPlanes ? armReferencePath : null, goalPreservation, summaries, conditionSummaries, reports, failures, observationFailures = observations, scenesPreserved = preserved, assetsModified = false,
            networkScope = "시각 입력 Editor 주입. 실제 서버/프록시 NetworkId 복제와 bag RPC는 별도 멀티플레이 검증 필요.",
            visualAcceptancePending = true }, Formatting.Indented));
        if (failures.Count != 0 || observations.Count != 0) { throw new InvalidOperationException("소지 Native 검사 실패: " + reportPath); }
        return new { success = true, reportPath, assetsModified = false, scenesPreserved = preserved };
    }
    private static bool SegmentBoxInterior(Vector3 start, Vector3 end, Bounds box, Vector3 margin)
    {
        float enter = 0f, exit = 1f; var delta = end - start;
        for (int axis = 0; axis < 3; axis++)
        {
            float min = box.min[axis] + margin[axis], max = box.max[axis] - margin[axis];
            if (min >= max) { return false; }
            if (Mathf.Abs(delta[axis]) < 1e-10f)
            { if (start[axis] <= min || start[axis] >= max) { return false; } continue; }
            float a = (min - start[axis]) / delta[axis], b = (max - start[axis]) / delta[axis];
            enter = Mathf.Max(enter, Mathf.Min(a, b)); exit = Mathf.Min(exit, Mathf.Max(a, b));
            if (enter >= exit) { return false; }
        }
        return true;
    }
    // 양면 교차를 관측하며 공유 모서리의 중복도 원본 증거로 남깁니다. parity를 PASS 판정에 쓰지 않습니다.
    private static bool SegmentTriangle(Vector3 start, Vector3 end, Vector3 a, Vector3 b, Vector3 c, out float t, out float normalDot)
    {
        t = 0f; normalDot = 0f;
        var delta = end - start; var ab = b - a; var ac = c - a; var p = Vector3.Cross(delta, ac);
        float determinant = Vector3.Dot(ab, p);
        if (Mathf.Abs(determinant) < 1e-10f) { return false; }
        var offset = start - a; float u = Vector3.Dot(offset, p) / determinant;
        if (u < 0f || u > 1f) { return false; }
        var q = Vector3.Cross(offset, ab); float v = Vector3.Dot(delta, q) / determinant;
        if (v < 0f || u + v > 1f) { return false; }
        t = Vector3.Dot(ac, q) / determinant;
        normalDot = Vector3.Dot(delta.normalized, Vector3.Cross(ab, ac).normalized);
        return t > .000001f && t <= 1f;
    }
    private static float PointTriangleDistanceSquared(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        var normal = Vector3.Cross(b - a, c - a); float area = normal.sqrMagnitude;
        if (area > .000000000001f)
        {
            var projected = p - normal * (Vector3.Dot(p - a, normal) / area);
            if (Vector3.Dot(Vector3.Cross(b - a, projected - a), normal) >= 0f
                && Vector3.Dot(Vector3.Cross(c - b, projected - b), normal) >= 0f
                && Vector3.Dot(Vector3.Cross(a - c, projected - c), normal) >= 0f)
            { return (p - projected).sqrMagnitude; }
        }
        return Mathf.Min(Edge(a, b), Mathf.Min(Edge(b, c), Edge(c, a)));
        float Edge(Vector3 start, Vector3 end)
        { var delta = end - start; float t = delta.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(p - start, delta) / delta.sqrMagnitude) : 0f; return (p - start - delta * t).sqrMagnitude; }
    }
    private static float[] V(Vector3 value) => new[] { value.x, value.y, value.z };
    private static float[] Q(Quaternion value) => new[] { value.x, value.y, value.z, value.w };
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static void Invoke(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    private static void Capture(Camera camera, string path)
    {
        var previous = RenderTexture.active; var target = new RenderTexture(512, 512, 24); var texture = new Texture2D(512, 512, TextureFormat.RGB24, false);
        try { camera.targetTexture = target; camera.Render(); RenderTexture.active = target; texture.ReadPixels(new Rect(0, 0, 512, 512), 0, 0); texture.Apply(); File.WriteAllBytes(path, texture.EncodeToPNG()); }
        finally { camera.targetTexture = null; RenderTexture.active = previous; Object.DestroyImmediate(texture); Object.DestroyImmediate(target); }
    }
}
