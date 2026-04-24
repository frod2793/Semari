#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// [기능]: 플레이어 애니메이션 시스템의 루핑 설정 및 컨트롤러 연결을 일괄 복구하는 도구입니다.
/// </summary>
[InitializeOnLoad]
public class PlayerAnimatorSystemFixer
{
    static PlayerAnimatorSystemFixer()
    {
        Debug.Log("--- [Fixer] PlayerAnimatorSystemFixer Loaded! Check 'Tools/Fix Player Animator' menu. ---");
    }

    private const string FBX_PATH = "Assets/_Game/Art/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx";
    private const string CONTROLLER_PATH = "Assets/_Game/Art/Animations/Player/Controllers/PlayerAnimator.controller";

    [MenuItem("Tools/Fix Player Animator/1. Enable FBX Looping")]
    public static void EnableLooping()
    {
        ModelImporter importer = AssetImporter.GetAtPath(FBX_PATH) as ModelImporter;
        if (importer == null)
        {
            Debug.LogError($"[Fixer] FBX를 찾을 수 없습니다: {FBX_PATH}");
            return;
        }

        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
        bool modified = false;

        foreach (var clip in clips)
        {
            string name = clip.name.ToLower();
            // 주요 이동 및 대기 애니메이션 루핑 활성화
            if (name.Contains("idle") || name.Contains("walk") || name.Contains("crouch") || name.Contains("run") || name.Contains("jump_loop"))
            {
                if (!clip.loopTime)
                {
                    clip.loopTime = true;
                    modified = true;
                    Debug.Log($"[Fixer] 루핑 활성화: {clip.name}");
                }
            }
        }

        if (modified)
        {
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
            Debug.Log("[Fixer] FBX 메타데이터 저장 및 재임포트 완료.");
        }
        else
        {
            Debug.Log("[Fixer] 이미 모든 대상 클립에 루핑이 설정되어 있습니다.");
        }
    }

    [MenuItem("Tools/Fix Player Animator/2. Fix Animator Controller References")]
    public static void FixController()
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(CONTROLLER_PATH);
        if (controller == null)
        {
            Debug.LogError($"[Fixer] 컨트롤러를 찾을 수 없습니다: {CONTROLLER_PATH}");
            return;
        }

        Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(FBX_PATH);
        var fbxClips = allAssets.OfType<AnimationClip>().ToDictionary(c => c.name, c => c);

        if (fbxClips.Count == 0)
        {
            Debug.LogError("[Fixer] FBX에서 애니메이션 클립을 로드하지 못했습니다.");
            return;
        }

        int fixCount = 0;
        foreach (var layer in controller.layers)
        {
            FixStateMachine(layer.stateMachine, fbxClips, ref fixCount);
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Fixer] 총 {fixCount}개의 모션 참조를 복구했습니다.");
    }

    private static void FixStateMachine(AnimatorStateMachine machine, Dictionary<string, AnimationClip> clips, ref int count)
    {
        foreach (var state in machine.states)
        {
            FixMotion(state.state.motion, clips, ref count, m => state.state.motion = m);
        }

        foreach (var subMachine in machine.stateMachines)
        {
            FixStateMachine(subMachine.stateMachine, clips, ref count);
        }
    }

    private static void FixMotion(Motion motion, Dictionary<string, AnimationClip> clips, ref int count, System.Action<Motion> assignAction)
    {
        if (motion == null) return;

        if (motion is AnimationClip clip)
        {
            // 이름 기반으로 FBX 내의 실제 클립으로 교체
            if (clips.TryGetValue(clip.name, out var targetClip))
            {
                if (clip != targetClip)
                {
                    assignAction(targetClip);
                    count++;
                }
            }
        }
        else if (motion is BlendTree tree)
        {
            ChildMotion[] children = tree.children;
            for (int i = 0; i < children.Length; i++)
            {
                var child = children[i];
                if (child.motion is AnimationClip childClip)
                {
                    if (clips.TryGetValue(childClip.name, out var targetClip))
                    {
                        if (childClip != targetClip)
                        {
                            child.motion = targetClip;
                            children[i] = child;
                            count++;
                        }
                    }
                }
                else if (child.motion is BlendTree subTree)
                {
                    // 재귀적으로 처리할 수도 있으나 현재는 1단계만 지원 (단순화된 블렌드 트리)
                }
            }
            tree.children = children;
        }
    }
}
#endif
