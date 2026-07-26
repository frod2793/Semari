#if UNITY_EDITOR
using GW_Devpirot.Data;
using GW_Devpirot.Items;
using GW_Devpirot.Managers;
using GW_Devpirot.Props;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GW_Devpirot.Editor
{
    /// <summary>
    /// [기능]: 씬 내 금고(Vault) 오브젝트 구조 및 9종 연구소 열쇠 필드 배치를 자동 구축/검증하는 에디터 헬퍼입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class VaultScenePlacementHelper
    {
        [MenuItem("Tools/GW Devpirot/Setup Vault in Scene")]
        public static void SetupOrValidateVaultInScene()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || string.IsNullOrEmpty(activeScene.path))
            {
                Debug.LogError("[VaultScenePlacementHelper] 활성화된 씬이 유효하지 않습니다.");
                return;
            }

            VaultController vaultController = Object.FindFirstObjectByType<VaultController>();
            if (vaultController == null)
            {
                GameObject objectivesRoot = GameObject.Find("RoundObjectives");
                if (objectivesRoot == null)
                {
                    objectivesRoot = new GameObject("RoundObjectives");
                    Undo.RegisterCreatedObjectUndo(objectivesRoot, "Create RoundObjectives Root");
                }

                GameObject vaultObj = new GameObject("Vault");
                Undo.RegisterCreatedObjectUndo(vaultObj, "Create Vault GameObject");
                vaultObj.transform.SetParent(objectivesRoot.transform, false);
                vaultObj.transform.localPosition = new Vector3(-29.8f, 0f, -5.3f);

                BoxCollider triggerCollider = vaultObj.AddComponent<BoxCollider>();
                triggerCollider.isTrigger = true;
                triggerCollider.center = new Vector3(0f, 1f, 0f);
                triggerCollider.size = new Vector3(3f, 2f, 3f);

                GameObject doorObj = new GameObject("Door");
                Undo.RegisterCreatedObjectUndo(doorObj, "Create Vault Door GameObject");
                doorObj.transform.SetParent(vaultObj.transform, false);
                doorObj.transform.localPosition = new Vector3(0f, 1.25f, 1.6f);
                doorObj.transform.localScale = new Vector3(3f, 2.5f, 0.25f);

                BoxCollider doorCollider = doorObj.AddComponent<BoxCollider>();
                doorCollider.isTrigger = false;

                vaultController = vaultObj.AddComponent<VaultController>();
                SerializedObject serializedVault = new SerializedObject(vaultController);
                serializedVault.FindProperty("m_doorCollider").objectReferenceValue = doorCollider;

                GameManager gm = Object.FindFirstObjectByType<GameManager>();
                if (gm != null)
                {
                    serializedVault.FindProperty("m_gameManager").objectReferenceValue = gm;
                }
                serializedVault.ApplyModifiedProperties();

                EditorSceneManager.MarkSceneDirty(activeScene);
                Debug.Log("[VaultScenePlacementHelper] 금고 오브젝트 구조가 씬에 성공적으로 구축되었습니다.");
            }
            else
            {
                Debug.Log($"[VaultScenePlacementHelper] 기존 금고 오브젝트가 씬({activeScene.name})에 이미 정상적으로 배치되어 있습니다: {vaultController.gameObject.name}");
            }
        }
    }
}
#endif
