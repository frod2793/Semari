#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Fusion;
using GW_Devpirot.Systems;
using GW_Devpirot.Player;
using GW_Devpirot.Network;

namespace GW_Devpirot.Editor
{
    /// <summary>
    /// [기능]: 현재 활성화된 씬을 테스트용 환경으로 자동 구성해주는 에디터 도구입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class TestSceneSetupEditor
    {
        [MenuItem("GW_Devpirot/Tools/Setup Test Scene")]
        public static void SetupTestScene()
        {
            Debug.Log("[TestSceneSetupEditor] 씬 테스트 환경 구성을 시작합니다...");

            // 1. DevelopmentBootstrap 확인 및 생성
            var bootstrap = Object.FindFirstObjectByType<DevelopmentBootstrap>(FindObjectsInactive.Include);
            if (bootstrap == null)
            {
                GameObject bootGO = new GameObject("DevelopmentBootstrap_Auto");
                bootstrap = bootGO.AddComponent<DevelopmentBootstrap>();
                
                // 직렬화 필드 설정을 위해 SerializedObject 사용 (리플렉션 대신 추천되는 방식)
                SerializedObject so = new SerializedObject(bootstrap);
                so.FindProperty("m_useScenePlayer").boolValue = true;
                so.ApplyModifiedProperties();
                
                Debug.Log("[TestSceneSetupEditor] DevelopmentBootstrap이 생성되었습니다 (Use Scene Player 활성화).");
            }
            else
            {
                SerializedObject so = new SerializedObject(bootstrap);
                so.FindProperty("m_useScenePlayer").boolValue = true;
                so.ApplyModifiedProperties();
                Debug.Log("[TestSceneSetupEditor] 기존 DevelopmentBootstrap의 Use Scene Player를 활성화했습니다.");
            }

            // 2. NetworkManager 확인
            var nm = Object.FindFirstObjectByType<NetworkManager>(FindObjectsInactive.Include);
            if (nm == null)
            {
                Debug.LogWarning("[TestSceneSetupEditor] 씬에 NetworkManager가 없습니다. 실행 시 DevelopmentBootstrap이 자동으로 생성할 예정입니다.");
            }

            // 3. Player 태그 오브젝트 확인
            GameObject playerObj = GameObject.FindWithTag("Player");
            if (playerObj == null)
            {
                // 태그가 없으면 NetworkCharacterBridge가 있는 오브젝트 탐색
                var bridge = Object.FindFirstObjectByType<NetworkCharacterBridge>(FindObjectsInactive.Include);
                if (bridge != null)
                {
                    if (!bridge.CompareTag("Player"))
                    {
                        Undo.RecordObject(bridge.gameObject, "Set Player Tag");
                        bridge.gameObject.tag = "Player";
                        Debug.Log($"[TestSceneSetupEditor] '{bridge.name}' 오브젝트의 태그를 'Player'로 자동 설정했습니다.");
                        playerObj = bridge.gameObject;
                    }
                }
            }

            if (playerObj != null)
            {
                var no = playerObj.GetComponent<NetworkObject>();
                if (no == null)
                {
                    Debug.LogError($"[TestSceneSetupEditor] '{playerObj.name}'에 NetworkObject 컴포넌트가 없습니다! Fusion 기능을 위해 반드시 필요합니다.");
                }
                
                var handler = playerObj.GetComponent<PlayerInputHandler>();
                if (handler == null)
                {
                    Debug.LogWarning($"[TestSceneSetupEditor] '{playerObj.name}'에 PlayerInputHandler가 없습니다. 조작을 위해 추가가 권장됩니다.");
                }
            }
            else
            {
                Debug.LogWarning("[TestSceneSetupEditor] 씬에서 'Player' 태그를 가진 오브젝트를 찾을 수 없습니다. 테스트 시 직접 스폰될 것입니다.");
            }

            Debug.Log("[TestSceneSetupEditor] 씬 환경 구성이 완료되었습니다. (Ctrl+P를 눌러 테스트를 시작하세요)");
            
            // 변경사항 저장 유도
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }
    }
}
#endif
