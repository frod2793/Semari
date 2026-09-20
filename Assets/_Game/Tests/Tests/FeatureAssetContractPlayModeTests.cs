using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Fusion;
using GW_Devpirot.Data;
using GW_Devpirot.Items;
using GW_Devpirot.Player;
using GW_Devpirot.Projectiles;
using GW_Devpirot.Props;
using GW_Devpirot.Systems;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using Assert = NUnit.Framework.Assert;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 플레이어, 이모지 카드, 상호작용 사물 및 빌드 씬의 필수 에셋 계약을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class FeatureAssetContractPlayModeTests
    {
        #region 내부 상수 (Private Constants)
        private const BindingFlags k_InstanceFields = BindingFlags.Instance | BindingFlags.NonPublic;
        #endregion

        #region 테스트 메서드 (Test Methods)
        /// <summary>
        /// [기능]: 타이틀과 게임 씬이 빌드 설정에 포함되어 자동 테스트와 실제 빌드가 같은 진입점을 사용하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 핵심 씬 빌드 계약 검증을 추가했습니다.
        /// </summary>
        [Test]
        public void BuildSettings_ContainsEnabledTitleAndGameScenes()
        {
#if UNITY_EDITOR
            bool hasTitleScene = false;
            bool hasGameScene = false;
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            for (int index = 0; index < scenes.Length; index++)
            {
                if (!scenes[index].enabled)
                {
                    continue;
                }

                hasTitleScene |= scenes[index].path == "Assets/_Game/Scenes/TitleScene.unity";
                hasGameScene |= scenes[index].path == "Assets/_Game/Scenes/GameScene.unity";
            }

            Assert.IsTrue(hasTitleScene, "TitleScene이 활성 빌드 씬에 포함되어야 합니다.");
            Assert.IsTrue(hasGameScene, "GameScene이 활성 빌드 씬에 포함되어야 합니다.");
#endif
        }

        /// <summary>
        /// [기능]: 타이틀 씬이 로비, 방 생성·목록·대기·암호 입력, 로딩 및 설정 UI 스크립트를 직렬화 참조하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 로비 기능 전체의 씬 의존성 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void TitleScene_ReferencesCompleteLobbyAndSettingsFlow()
        {
            AssertSceneDependencies(
                "Assets/_Game/Scenes/TitleScene.unity",
                "Assets/_Game/Scripts/00_Systems/LobbyLifetimeScope.cs",
                "Assets/_Game/Scripts/06_UI/Lobby/LobbyUIView.cs",
                "Assets/_Game/Scripts/06_UI/Lobby/TitlePanelView.cs",
                "Assets/_Game/Scripts/06_UI/Lobby/MainPanelView.cs",
                "Assets/_Game/Scripts/06_UI/Lobby/RoomListPanelView.cs",
                "Assets/_Game/Scripts/06_UI/Lobby/CreateRoomPanelView.cs",
                "Assets/_Game/Scripts/06_UI/Lobby/RoomWaitingPanelView.cs",
                "Assets/_Game/Scripts/06_UI/Lobby/RoomPasswordPanelView.cs",
                "Assets/_Game/Scripts/06_UI/Lobby/LoadingPanelView.cs",
                "Assets/_Game/Scripts/06_UI/SettingsUI/SettingsView.cs");
        }

        /// <summary>
        /// [기능]: 게임 씬이 게임 FSM, 미션, 스테이지, 물리, 스폰 및 인게임 UI 전체를 직렬화 참조하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 인게임 핵심 기능 전체의 씬 의존성 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void GameScene_ReferencesCoreManagersMissionPhysicsAndUI()
        {
            AssertSceneDependencies(
                "Assets/_Game/Scenes/GameScene.unity",
                "Assets/_Game/Scripts/00_Systems/GameLifetimeScope.cs",
                "Assets/_Game/Scripts/01_Managers/GameManager.cs",
                "Assets/_Game/Scripts/00_Systems/MissionManager.cs",
                "Assets/_Game/Scripts/00_Systems/StageManager.cs",
                "Assets/_Game/Scripts/00_Systems/GlobalPhysicsManager.cs",
                "Assets/_Game/Scripts/02_Network/PlayerSpawner.cs",
                "Assets/_Game/Scripts/06_UI/InGame/InGameUIView.cs",
                "Assets/_Game/Scripts/06_UI/InGame/InGameHUDView.cs",
                "Assets/_Game/Scripts/06_UI/InGame/InventoryUI.cs",
                "Assets/_Game/Scripts/06_UI/InGame/InteractionUI.cs",
                "Assets/_Game/Scripts/06_UI/InGame/PauseMenuView.cs",
                "Assets/_Game/Scripts/06_UI/MissionUIView.cs",
                "Assets/_Game/Scripts/06_UI/SettingsUI/SettingsView.cs");
        }

        /// <summary>
        /// [기능]: 플레이어 프리팹에 이동, 입력, 상호작용, 인벤토리, 장비 및 미션 컴포넌트가 함께 구성되어 있는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 플레이어 기능 전체의 프리팹 배선 검증을 추가했습니다.
        /// </summary>
        [Test]
        public void PlayerPrefab_ContainsCompleteGameplayFeatureSet()
        {
            GameObject prefab = LoadPrefab("Assets/_Game/Prefabs/Player.prefab");

            Assert.IsNotNull(prefab.GetComponent<NetworkObject>(), "플레이어 루트에 NetworkObject가 필요합니다.");
            Assert.IsNotNull(prefab.GetComponentInChildren<SimpleNetworkPlayerController>(true), "이동·점프·웅크리기 컨트롤러가 필요합니다.");
            Assert.IsNotNull(prefab.GetComponentInChildren<PlayerInputHandler>(true), "네트워크 입력 수집기가 필요합니다.");
            Assert.IsNotNull(prefab.GetComponentInChildren<PlayerInteractionController>(true), "픽업·투척·회수 상호작용 컨트롤러가 필요합니다.");
            Assert.IsNotNull(prefab.GetComponentInChildren<PlayerInventory>(true), "인벤토리 컴포넌트가 필요합니다.");
            Assert.IsNotNull(prefab.GetComponentInChildren<PlayerEquipment>(true), "장착 시각화 컴포넌트가 필요합니다.");
            Assert.IsNotNull(prefab.GetComponentInChildren<PlayerMissionHandler>(true), "개인 미션 수신 컴포넌트가 필요합니다.");
            Assert.That(prefab.GetComponentsInChildren<PlayerRoundClueHandler>(true), Has.Length.EqualTo(1), "개인 라운드 단서 수신 컴포넌트가 정확히 하나 필요합니다.");
            Assert.IsNotNull(prefab.GetComponentInChildren<NetworkCharacterBridge>(true), "네트워크 캐릭터 브리지가 필요합니다.");
        }

        /// <summary>
        /// [기능]: 미션 분배의 Inspector 콜백과 내부 준비 장벽 메서드 시그니처를 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 기존 void 콜백 호환성과 bool 내부 분배 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void MissionManager_PreservesPublicCallbackAndPrivateDistributionContract()
        {
            MethodInfo publicCallback = typeof(MissionManager).GetMethod(
                "func_GenerateAndDistributeMissions",
                BindingFlags.Instance | BindingFlags.Public);
            MethodInfo privateDistribution = typeof(MissionManager).GetMethod(
                "TryGenerateAndDistributeMissions",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.IsNotNull(publicCallback, "기존 Inspector 미션 생성 콜백을 유지해야 합니다.");
            Assert.AreEqual(typeof(void), publicCallback.ReturnType, "Inspector 콜백은 void 반환 계약을 유지해야 합니다.");
            Assert.IsNotNull(privateDistribution, "준비 상태를 재검증하는 내부 분배 메서드가 필요합니다.");
            Assert.AreEqual(typeof(bool), privateDistribution.ReturnType, "내부 분배 메서드는 성공 여부를 bool로 반환해야 합니다.");
        }

        /// <summary>
        /// [기능]: 핫바 장착 모델과 직접 집은 월드 오브젝트가 동일한 손 장착 지점을 사용하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 핫바 인덱스를 바꿔도 장착 모델이 머리 본에 생성되어 보이지 않는 회귀를 방지합니다.
        /// </summary>
        [Test]
        public void PlayerPrefab_EquipmentUsesInteractionHandPoint()
        {
            GameObject prefab = LoadPrefab("Assets/_Game/Prefabs/Player.prefab");
            PlayerEquipment equipment = prefab.GetComponentInChildren<PlayerEquipment>(true);
            PlayerInteractionController interaction = prefab.GetComponentInChildren<PlayerInteractionController>(true);

            Assert.IsNotNull(equipment);
            Assert.IsNotNull(interaction);

            Transform equipmentHand = GetPrivateReference<Transform>(equipment, "m_handTransform");
            Transform interactionHand = GetPrivateReference<Transform>(interaction, "m_holdPoint");

            Assert.AreSame(interactionHand, equipmentHand,
                "핫바 장착 모델은 월드 오브젝트와 동일한 Hand_r_equipment 지점에 생성되어야 합니다.");
        }

        /// <summary>
        /// [기능]: 이모지 투사체 프리팹의 비행, 부착, 회수 및 네트워크 물리 구성 요소를 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 카드 전체 생명주기 에셋 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void EmojiProjectilePrefab_SupportsThrowAttachAndRecovery()
        {
            GameObject prefab = LoadPrefab("Assets/_Game/Prefabs/Throw_Card.prefab");
            EmojiProjectile projectile = prefab.GetComponent<EmojiProjectile>();

            Assert.IsNotNull(prefab.GetComponent<NetworkObject>(), "이모지 투사체에 NetworkObject가 필요합니다.");
            Assert.IsNotNull(prefab.GetComponent<Rigidbody>(), "이모지 투사체에 Rigidbody가 필요합니다.");
            AssertComponentExists(prefab, "Fusion.Addons.Physics.NetworkRigidbody3D");
            Assert.IsNotNull(projectile, "EmojiProjectile 컴포넌트가 필요합니다.");
            Assert.IsNotNull(prefab.GetComponentInChildren<ItemPickup>(true), "부착된 카드를 회수할 ItemPickup이 필요합니다.");
            AssertPrivateReferenceAssigned(projectile, "m_flyingGraphic");
            AssertPrivateReferenceAssigned(projectile, "m_decalGraphic");
            AssertPrivateReferenceAssigned(projectile, "m_flyingCollider");

            SerializedObject serializedProjectile = new SerializedObject(projectile);
            Assert.IsNotNull(serializedProjectile.FindProperty("m_explosionDuration"));
            Assert.IsNotNull(serializedProjectile.FindProperty("m_explosionEffect"));
            Assert.IsNotNull(serializedProjectile.FindProperty("m_explosionAudioSource"));
            Assert.IsNotNull(serializedProjectile.FindProperty("m_explosionAudioClip"));
        }

        /// <summary>
        /// [기능]: 월드 카드 프리팹이 픽업, 시각화 및 네트워크 중력 동기화 기능을 모두 포함하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 월드 카드 획득 기능의 필수 컴포넌트 검증을 추가했습니다.
        /// </summary>
        [Test]
        public void EmojiWorldPrefab_SupportsPickupVisualsAndNetworkPhysics()
        {
            GameObject prefab = LoadPrefab("Assets/_Game/Prefabs/world_card.prefab");

            Assert.IsNotNull(prefab.GetComponent<NetworkObject>());
            Assert.IsNotNull(prefab.GetComponent<ItemPickup>());
            Assert.IsNotNull(prefab.GetComponent<EmojiCardWorldVisuals>());
            AssertComponentExists(prefab, "Fusion.Addons.Physics.NetworkRigidbody3D");
            Assert.IsNotNull(prefab.GetComponent<GW_Devpirot.Systems.NetworkObjectGravity>());
        }

        /// <summary>
        /// [기능]: 모든 네트워크 Props 프리팹이 집기, 놓기, 충돌, 데미지 및 네트워크 물리를 지원하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 상호작용 사물 공통 계약 검증을 추가했습니다.
        /// </summary>
        [TestCase("Assets/_Game/Prefabs/Props/NetworkCrate.prefab")]
        [TestCase("Assets/_Game/Prefabs/Props/NetworkBarrel.prefab")]
        public void PropPrefab_ContainsInteractionDamageAndPhysics(string assetPath)
        {
            GameObject prefab = LoadPrefab(assetPath);
            InteractableProp prop = prefab.GetComponent<InteractableProp>();

            Assert.IsNotNull(prefab.GetComponent<NetworkObject>());
            Assert.IsNotNull(prefab.GetComponent<Rigidbody>());
            AssertComponentExists(prefab, "Fusion.Addons.Physics.NetworkRigidbody3D");
            Assert.IsNotNull(prefab.GetComponentInChildren<Collider>(true));
            Assert.IsNotNull(prop);
            Assert.IsInstanceOf<IPickable>(prop);
            Assert.IsInstanceOf<IDestructible>(prop);
            Assert.IsInstanceOf<IInteractable>(prop);
        }

        /// <summary>
        /// [기능]: 아이템 데이터베이스의 ID 중복과 이모지 카드의 투척·월드·데칼 참조 누락을 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 카드 데이터 무결성과 회수 한도 설정 검증을 추가했습니다.
        /// </summary>
        [Test]
        public void ItemDatabase_EmojiCardsHaveCompleteUniqueDefinitions()
        {
#if UNITY_EDITOR
            ItemDatabase database = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Game/Data/Items/ItemDatabase.asset");
            Assert.IsNotNull(database, "ItemDatabase 에셋이 필요합니다.");

            FieldInfo itemsField = typeof(ItemDatabase).GetField("m_allItemData", k_InstanceFields);
            List<ItemData> items = itemsField.GetValue(database) as List<ItemData>;
            Assert.IsNotNull(items);

            HashSet<int> ids = new HashSet<int>();
            int emojiCount = 0;
            for (int index = 0; index < items.Count; index++)
            {
                ItemData item = items[index];
                Assert.IsNotNull(item, $"ItemDatabase {index}번 항목이 비어 있습니다.");
                Assert.IsTrue(ids.Add(item.ID), $"아이템 ID {item.ID}가 중복되었습니다.");

                EmojiCardData emojiCard = item as EmojiCardData;
                if (emojiCard == null)
                {
                    continue;
                }

                emojiCount++;
                Assert.IsFalse(emojiCard.CanStoreInBag, $"{emojiCard.name} 이모지 카드는 가방 저장 불가여야 합니다.");
                Assert.IsNotNull(emojiCard.ProjectilePrefab, $"{emojiCard.name}의 투사체 프리팹이 필요합니다.");
                Assert.IsNotNull(emojiCard.WorldItemPrefab, $"{emojiCard.name}의 월드 프리팹이 필요합니다.");
                Assert.IsNotNull(emojiCard.Icon, $"{emojiCard.name}의 아이콘이 필요합니다.");
                Assert.IsNotNull(emojiCard.DecalSprite, $"{emojiCard.name}의 데칼 스프라이트가 필요합니다.");
                Assert.GreaterOrEqual(emojiCard.MaxRecoveryCount, 1, "최대 표면 부착 횟수는 1 이상이어야 합니다.");
            }

            Assert.Greater(emojiCount, 0, "ItemDatabase에 이모지 카드가 하나 이상 필요합니다.");
#endif
        }

        /// <summary>
        /// [기능]: GameScene 미니맵 이미지와 정의 에셋이 같은 좌표 투영 계약을 만족하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 베이크된 미니맵 출력 에셋 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void GameSceneMinimapBake_HasValidImageAndDefinitionAssets()
        {
#if UNITY_EDITOR
            const string imagePath = "Assets/_Game/Art_2D/Minimap/GameSceneMinimap.png";
            const string definitionPath = "Assets/_Game/Data/Minimap/GameSceneMinimapDefinition.asset";

            Assert.IsTrue(File.Exists(imagePath), $"미니맵 이미지가 필요합니다: {imagePath}");
            Assert.IsTrue(File.Exists(definitionPath), $"미니맵 정의 에셋이 필요합니다: {definitionPath}");
            Assert.Greater(new FileInfo(imagePath).Length, 0, "미니맵 PNG가 비어 있으면 안 됩니다.");

            MinimapMapDefinition definition = AssetDatabase.LoadAssetAtPath<MinimapMapDefinition>(definitionPath);
            Assert.IsNotNull(definition, "GameScene 미니맵 정의를 로드할 수 있어야 합니다.");
            Assert.IsNotNull(definition.MapSprite, "미니맵 정의에 베이크된 스프라이트가 필요합니다.");
            Assert.AreEqual(1024, definition.MapSprite.texture.width, "미니맵 텍스처 너비는 1024여야 합니다.");
            Assert.AreEqual(1024, definition.MapSprite.texture.height, "미니맵 텍스처 높이는 1024여야 합니다.");
            Assert.IsTrue(IsPositiveFinite(definition.WorldSize.x), "미니맵 월드 X 크기는 양의 유한값이어야 합니다.");
            Assert.IsTrue(IsPositiveFinite(definition.WorldSize.y), "미니맵 월드 Z 크기는 양의 유한값이어야 합니다.");
            Assert.That(definition.WorldSize.x, Is.EqualTo(definition.WorldSize.y).Within(0.001f),
                "정사각 캡처와 정의의 월드 크기가 일치해야 합니다.");
            Assert.IsTrue(IsFinite(definition.WorldCenter.x) && IsFinite(definition.WorldCenter.y),
                "미니맵 월드 중심은 유한값이어야 합니다.");
            Assert.That(definition.NorthRotation, Is.EqualTo(0.0f).Within(0.001f));
            Assert.That(definition.DefaultZoom, Is.EqualTo(3.0f).Within(0.001f));
            Assert.AreEqual(imagePath, AssetDatabase.GetAssetPath(definition.MapSprite),
                "미니맵 정의의 스프라이트가 베이크된 PNG를 참조해야 합니다.");

            TextureImporter importer = AssetImporter.GetAtPath(imagePath) as TextureImporter;
            Assert.IsNotNull(importer, "미니맵 PNG importer가 필요합니다.");
            Assert.AreEqual(TextureImporterType.Sprite, importer.textureType);
            Assert.AreEqual(SpriteImportMode.Single, importer.spriteImportMode);
            Assert.AreEqual(TextureWrapMode.Clamp, importer.wrapMode);
            Assert.AreEqual(TextureImporterAlphaSource.FromInput, importer.alphaSource);
            Assert.IsTrue(importer.alphaIsTransparency);
            Assert.IsFalse(importer.mipmapEnabled);
            Assert.AreEqual(TextureImporterCompression.Uncompressed, importer.textureCompression);
            Assert.IsFalse(importer.isReadable);
            Assert.IsFalse(importer.GetPlatformTextureSettings("Standalone").overridden,
                "Standalone 플랫폼은 기본 importer 계약을 사용해야 합니다.");

#else
            Assert.Fail("미니맵 에셋 계약 테스트는 Unity Editor에서 실행해야 합니다.");
#endif
        }

        /// <summary>
        /// [기능]: GameScene의 모든 획득 가능 ItemPickup이 데이터, 아이콘, DB 등록 계약을 만족하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 환경 Props를 제외한 실제 씬 획득 아이템 전수 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void GameScene_AllItemPickupsHaveIconAndDatabaseEntry()
        {
#if UNITY_EDITOR
            const string scenePath = "Assets/_Game/Scenes/GameScene.unity";
            Scene scene = SceneManager.GetSceneByPath(scenePath);
            bool didOpenScene = !scene.isLoaded;
            if (didOpenScene)
            {
                SceneManager.LoadScene(scenePath, LoadSceneMode.Additive);
                scene = SceneManager.GetSceneByPath(scenePath);
            }

            try
            {
                ItemDatabase database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(
                    "Assets/_Game/Data/Items/ItemDatabase.asset");
                List<ItemData> databaseItems = ReadDatabaseItems(database);
                GameObject[] roots = scene.GetRootGameObjects();
                for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
                {
                    ItemPickup[] pickups = roots[rootIndex].GetComponentsInChildren<ItemPickup>(true);
                    for (int pickupIndex = 0; pickupIndex < pickups.Length; pickupIndex++)
                    {
                        ItemPickup pickup = pickups[pickupIndex];
                        ItemData data = ReadPickupData(pickup);
                        Assert.IsNotNull(data, $"{pickup.name} ItemData 누락");
                        Assert.IsNotNull(data.Icon, $"{data.name} Icon 누락");
                        Assert.AreEqual(1, databaseItems.Count(item => item == data),
                            $"{data.name} DB 등록 수가 정확히 1이어야 합니다.");
                    }
                }
            }
            finally
            {
                if (didOpenScene)
                {
                    SceneManager.UnloadSceneAsync(scene);
                }
            }
#endif
        }

        /// <summary>
        /// [기능]: GameScene의 회전 미니맵이 지도, 마스크, 로컬 및 원격 마커를 올바른 계층에 연결하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void GameSceneMinimap_HasPlayerCenteredRotatingWiring()
        {
#if UNITY_EDITOR
            const string gameScenePath = "Assets/_Game/Scenes/GameScene.unity";
            string sceneYaml = File.ReadAllText(gameScenePath).Replace("\r\n", "\n");

            StringAssert.Contains("m_minimapDefinition: {fileID: 11400000, guid: 586de018c35134429b880121da7170a4, type: 2}", sceneYaml);
            StringAssert.Contains("m_minimapMapImage: {fileID: 2040000022}", sceneYaml);
            StringAssert.Contains("m_minimapViewport: {fileID: 594475458}", sceneYaml);
            StringAssert.Contains("m_minimapContent: {fileID: 2040000011}", sceneYaml);
            StringAssert.Contains("m_localPlayerMarker: {fileID: 2040000031}", sceneYaml);
            StringAssert.Contains(
                "m_Sprite: {fileID: 21300000, guid: 911e2d59cb40942b3837cdea238fd106, type: 3}",
                sceneYaml,
                "로컬 플레이어 마커는 전용 방향 스프라이트를 사용해야 합니다.");
            StringAssert.Contains("m_EditorClassIdentifier: UnityEngine.UI::UnityEngine.UI.RectMask2D", sceneYaml);
            StringAssert.Contains("m_Children:\n  - {fileID: 2040000011}", sceneYaml,
                "MinimapContent는 viewport의 자식이어야 합니다.");
            StringAssert.Contains("m_Children:\n  - {fileID: 2040000021}\n  m_Father: {fileID: 594475458}", sceneYaml,
                "지도 Image는 MinimapContent의 자식이어야 합니다.");
            StringAssert.Contains("m_Father: {fileID: 594475458}\n  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}\n  m_AnchorMin: {x: 0.5, y: 0.5}", sceneYaml,
                "로컬, 원격 및 이모지 마커는 회전 콘텐츠 밖 viewport 좌표계에 있어야 합니다.");
            Assert.AreEqual(16, CountOccurrences(sceneYaml, "  - {fileID: 791708509}")
                + CountOccurrences(sceneYaml, "  - {fileID: 1795126658}")
                + CountOccurrences(sceneYaml, "  - {fileID: 861507343}")
                + CountOccurrences(sceneYaml, "  - {fileID: 1757187527}")
                + CountOccurrences(sceneYaml, "  - {fileID: 1850046948}")
                + CountOccurrences(sceneYaml, "  - {fileID: 1554033656}")
                + CountOccurrences(sceneYaml, "  - {fileID: 1362182639}")
                + CountOccurrences(sceneYaml, "  - {fileID: 1141399276}"),
                "8개 플레이어 마커가 HUD 필드와 viewport 계층에 각각 한 번씩 연결되어야 합니다.");
            Assert.AreEqual(
                8,
                CountOccurrences(
                    sceneYaml,
                    "m_Sprite: {fileID: 21300000, guid: 2e23e6b030f534eea9d498c524a97e45, type: 3}"),
                "8개 원격 플레이어 마커가 모두 전용 원형 스프라이트를 사용해야 합니다.");
#endif
        }

        /// <summary>
        /// [기능]: 게임 씬에 탈출 구역이 하나만 존재하고 미니맵 월드 상태 원본이 컨테이너에 등록되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 미니맵 탈출 지점의 씬 계약과 월드 상태 원본 DI 등록 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void GameSceneMinimap_HasSingleEscapeZoneAndWorldStateSourceRegistration()
        {
#if UNITY_EDITOR
            const string gameScenePath = "Assets/_Game/Scenes/GameScene.unity";
            const string escapeZoneScriptGuid = "guid: 3dd54d1c7a694cc98726d2e684619dd7";
            string lifetimeScopeSource = File.ReadAllText(
                "Assets/_Game/Scripts/00_Systems/GameLifetimeScope.cs");
            StringAssert.Contains(
                "builder.RegisterComponentInHierarchy<EscapeZone>().AsSelf();",
                lifetimeScopeSource);
            StringAssert.Contains(
                "builder.Register<FusionMinimapWorldStateSource>(Lifetime.Scoped).As<IMinimapWorldStateSource>();",
                lifetimeScopeSource);

            string sceneYaml = File.ReadAllText(gameScenePath);
            Assert.AreEqual(
                1,
                CountOccurrences(sceneYaml, escapeZoneScriptGuid),
                "GameScene에는 EscapeZone 스크립트가 정확히 하나 직렬화되어야 합니다.");
            Assert.AreEqual(
                1,
                CountOccurrences(
                    sceneYaml,
                    "m_Sprite: {fileID: 21300000, guid: 3f418ed7c7f6b404d8d9b326b469cb8e, type: 3}"),
                "남은 탈출 지점 마커는 전용 출구 스프라이트를 사용해야 합니다.");
#endif
        }

        /// <summary>
        /// [기능]: Cube 아이템의 임시 상자 썸네일과 중앙 DB 단일 등록을 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 상자 획득 시 핫바 썸네일 누락 회귀 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void CubeItem_UsesTemporaryCrateThumbnailAndSingleDatabaseEntry()
        {
#if UNITY_EDITOR
            ItemData cube = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/_Game/Data/Misc/Cube.asset");
            Assert.IsNotNull(cube, "Cube ItemData 에셋이 필요합니다.");
            Assert.IsNotNull(cube.Icon, "Cube 아이템에 임시 상자 썸네일이 필요합니다.");
            Assert.AreEqual(
                "Assets/_Game/Art_2D/ItemIcons/wooden-crate-temp.png",
                AssetDatabase.GetAssetPath(cube.Icon));

            ItemDatabase database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(
                "Assets/_Game/Data/Items/ItemDatabase.asset");
            Assert.AreEqual(1, ReadDatabaseItems(database).Count(item => item == cube),
                "Cube 아이템은 중앙 DB에 정확히 한 번 등록되어야 합니다.");
#endif
        }
        #endregion

        #region 내부 메서드 (Private Methods)
        /// <summary>
        /// [기능]: 지정 경로의 프리팹을 로드하고 존재를 보장합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 에셋 계약 테스트 공통 로더를 추가했습니다.
        /// </summary>
        private static GameObject LoadPrefab(string assetPath)
        {
#if UNITY_EDITOR
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            Assert.IsNotNull(prefab, $"프리팹을 찾을 수 없습니다: {assetPath}");
            return prefab;
#else
            Assert.Fail("에셋 계약 테스트는 Unity Editor에서 실행해야 합니다.");
            return null;
#endif
        }

        /// <summary>
        /// [기능]: 대상의 비공개 Unity Object 참조를 읽고 할당 상태를 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 플레이어 장착 지점 계약 검증용 참조 조회를 문서화했습니다.
        /// </summary>
        private static T GetPrivateReference<T>(object target, string fieldName) where T : Object
        {
            FieldInfo field = target.GetType().GetField(fieldName, k_InstanceFields);
            Assert.IsNotNull(field, $"{target.GetType().Name}.{fieldName} 필드를 찾을 수 없습니다.");
            T value = field.GetValue(target) as T;
            Assert.IsNotNull(value, $"{target.GetType().Name}.{fieldName} 참조가 비어 있습니다.");
            return value;
        }

        /// <summary>
        /// [기능]: ItemDatabase의 직렬화된 아이템 목록을 읽습니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 씬 및 썸네일 에셋 계약 검증용 목록 조회를 추가했습니다.
        /// </summary>
        private static List<ItemData> ReadDatabaseItems(ItemDatabase database)
        {
            Assert.IsNotNull(database, "ItemDatabase 에셋이 필요합니다.");
            FieldInfo field = typeof(ItemDatabase).GetField("m_allItemData", k_InstanceFields);
            Assert.IsNotNull(field);
            List<ItemData> items = field.GetValue(database) as List<ItemData>;
            Assert.IsNotNull(items);
            return items;
        }

        /// <summary>
        /// [기능]: ItemPickup의 직렬화된 ItemData 참조를 읽습니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 실제 씬 픽업 데이터 계약 검증용 참조 조회를 추가했습니다.
        /// </summary>
        private static ItemData ReadPickupData(ItemPickup pickup)
        {
            FieldInfo field = typeof(ItemPickup).GetField("m_itemData", k_InstanceFields);
            Assert.IsNotNull(field);
            return field.GetValue(pickup) as ItemData;
        }

        /// <summary>
        /// [기능]: 비공개 직렬화 필드가 실제 Unity 오브젝트를 참조하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 시각 요소 참조 검사 공통 로직을 추가했습니다.
        /// </summary>
        private static void AssertPrivateReferenceAssigned(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, k_InstanceFields);
            Assert.IsNotNull(field, $"{target.GetType().Name}.{fieldName} 필드가 없습니다.");
            Assert.IsNotNull(field.GetValue(target), $"{target.GetType().Name}.{fieldName} 참조가 비어 있습니다.");
        }

        private static int CountOccurrences(string source, string value)
        {
            int count = 0;
            int startIndex = 0;
            while ((startIndex = source.IndexOf(value, startIndex, System.StringComparison.Ordinal)) >= 0)
            {
                count++;
                startIndex += value.Length;
            }

            return count;
        }

        /// <summary>
        /// [기능]: 테스트 어셈블리의 직접 참조 없이 프리팹 계층에서 지정된 컴포넌트 형식을 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 서드파티 네트워크 물리 컴포넌트 검사 로직을 추가했습니다.
        /// </summary>
        private static void AssertComponentExists(GameObject prefab, string fullTypeName)
        {
            Component[] components = prefab.GetComponentsInChildren<Component>(true);
            for (int index = 0; index < components.Length; index++)
            {
                Component component = components[index];
                if (component != null && component.GetType().FullName == fullTypeName)
                {
                    return;
                }
            }

            Assert.Fail($"{prefab.name} 계층에 {fullTypeName} 컴포넌트가 필요합니다.");
        }

        /// <summary>
        /// [기능]: 씬 에셋의 직렬화 의존성에 지정된 런타임 스크립트가 모두 포함되어 있는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 씬을 실행하지 않고 안전하게 기능 배선을 검사하는 공통 로직을 추가했습니다.
        /// </summary>
        private static void AssertSceneDependencies(string scenePath, params string[] requiredScriptPaths)
        {
#if UNITY_EDITOR
            string[] dependencies = AssetDatabase.GetDependencies(scenePath, true);
            HashSet<string> dependencySet = new HashSet<string>(dependencies);
            for (int index = 0; index < requiredScriptPaths.Length; index++)
            {
                Assert.IsTrue(dependencySet.Contains(requiredScriptPaths[index]),
                    $"{scenePath}에 필수 스크립트 참조가 없습니다: {requiredScriptPaths[index]}");
            }
#endif
        }

        /// <summary>
        /// [기능]: 값이 0보다 크고 NaN 또는 무한대가 아닌지 확인합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 미니맵 월드 크기 계약 검사를 추가했습니다.
        /// </summary>
        private static bool IsPositiveFinite(float value)
        {
            return value > 0.0f && IsFinite(value);
        }

        /// <summary>
        /// [기능]: 값이 NaN 또는 무한대가 아닌지 확인합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 미니맵 중심과 회전값의 유한값 계약 검사를 추가했습니다.
        /// </summary>
        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        #endregion
    }
}
