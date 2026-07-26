using System.Collections.Generic;
using GW_Devpirot.Items.Lab;

namespace GW_Devpirot.Editor.Items.Lab
{
    /// <summary>
    /// [기능]: 승인된 연구소 가치 아이템 21종의 단일 결정론적 생성 명세입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class LabItemAssetManifest
    {
        public const string RobotHeadChildPath = "mesh1357075594";
        public const string GraphicsCardNormalizedFbxSha256 =
            "4e2aeee797ad816a1b623a9a388aedca128767047505639078358dd6b280017a";
        public static IReadOnlyList<string> GraphicsCardMaterialSlots { get; } = new[]
        {
            "Material", "Material.001", "Material.002", "Material.003", "Material.004",
            "Material.005", "Material.006", "Material.007", "Material.008",
        };

        public readonly struct GraphicsCardSlotMapping
        {
            public string RendererPath { get; }
            public int RendererSlot { get; }
            public int MaterialGroup { get; }

            public GraphicsCardSlotMapping(string rendererPath, int rendererSlot, int materialGroup)
            {
                RendererPath = rendererPath;
                RendererSlot = rendererSlot;
                MaterialGroup = materialGroup;
            }
        }

        // 승인 FBX의 Unity import 순서와 hierarchy를 고정한 85개 renderer/slot 명세입니다.
        public static IReadOnlyList<GraphicsCardSlotMapping> GraphicsCardSlotMappings { get; } = new[]
        {
            M("Circle", 0, 0),
            M("Circle.001", 0, 1),
            M("Circle.002", 0, 2),
            M("Circle.003", 0, 3),
            M("Circle.004", 0, 4),
            M("Plane", 0, 5),
            M("Plane.001", 0, 6),
            M("Plane.002", 0, 7),
            M("Plane.003", 0, 8),
            M("Plane.004", 0, 0),
            M("Plane.005", 0, 1),
            M("Plane.006", 0, 2),
            M("Plane.007", 0, 3),
            M("Plane.008", 0, 4),
            M("Plane.009", 0, 5),
            M("Plane.010", 0, 6),
            M("Plane.011", 0, 7),
            M("Plane.012", 0, 8),
            M("Plane.013", 0, 0),
            M("Plane.014", 0, 1),
            M("Plane.015", 0, 2),
            M("Plane.016", 0, 3),
            M("Plane.017", 0, 4),
            M("Plane.018", 0, 5),
            M("Plane.019", 0, 6),
            M("Plane.020", 0, 7),
            M("Plane.021", 0, 8),
            M("Plane.022", 0, 0),
            M("Plane.023", 0, 1),
            M("Plane.024", 0, 2),
            M("Plane.025", 0, 3),
            M("Plane.026", 0, 4),
            M("Plane.027", 0, 5),
            M("Plane.028", 0, 6),
            M("Plane.029", 0, 7),
            M("Plane.030", 0, 8),
            M("Plane.031", 0, 0),
            M("Plane.032", 0, 1),
            M("Plane.033", 0, 2),
            M("Plane.034", 0, 3),
            M("Plane.035", 0, 4),
            M("Plane.036", 0, 5),
            M("Plane.037", 0, 6),
            M("Plane.038", 0, 7),
            M("Plane.039", 0, 8),
            M("Plane.040", 0, 0),
            M("Plane.041", 0, 1),
            M("Plane.042", 0, 2),
            M("Plane.043", 0, 3),
            M("Plane.044", 0, 4),
            M("Plane.045", 0, 5),
            M("Plane.046", 0, 6),
            M("Plane.047", 0, 7),
            M("Plane.048", 0, 8),
            M("Plane.049", 0, 0),
            M("Plane.050", 0, 1),
            M("Plane.051", 0, 2),
            M("Plane.052", 0, 3),
            M("Plane.053", 0, 4),
            M("Plane.054", 0, 5),
            M("Plane.055", 0, 6),
            M("Plane.056", 0, 7),
            M("Plane.057", 0, 8),
            M("Plane.058", 0, 0),
            M("Plane.059", 0, 1),
            M("Plane.060", 0, 2),
            M("Plane.061", 0, 3),
            M("Plane.062", 0, 4),
            M("Plane.063", 0, 5),
            M("Plane.064", 0, 6),
            M("Plane.065", 0, 7),
            M("Plane.066", 0, 8),
            M("Plane.067", 0, 0),
            M("Plane.068", 0, 1),
            M("Plane.069", 0, 2),
            M("Plane.070", 0, 3),
            M("Plane.071", 0, 4),
            M("Plane.072", 0, 5),
            M("Plane.073", 0, 6),
            M("Plane.074", 0, 7),
            M("Plane.075", 0, 8),
            M("Plane.076", 0, 0),
            M("Plane.077", 0, 1),
            M("Plane.078", 0, 2),
            M("Plane.079", 0, 3),
        };

        private static GraphicsCardSlotMapping M(string path, int slot, int group)
            => new GraphicsCardSlotMapping(path, slot, group);

        public sealed class Entry
        {
            public int Id { get; }
            public string AssetName { get; }
            public string DisplayName { get; }
            public string SourceAssetPath { get; }
            public int SellPrice { get; }
            public int BagCapacityCost { get; }
            public bool CanStoreInBag { get; }
            public float GravityScale { get; }
            public bool UsesCollision { get; }
            public bool IsPickable { get; }
            public bool IsDestructible { get; }
            public int MaxHealth { get; }
            public int DropCount { get; }
            public LabKeyIdentity LabKeyIdentity { get; }
            public LabItemAvailability Availability { get; }
            public string DataPath => $"{LabItemAssetBuilder.BuildPaths.Project.DataRoot}/{AssetName}.asset";
            public string PrefabPath => $"{LabItemAssetBuilder.BuildPaths.Project.PrefabRoot}/{AssetName}.prefab";
            public string IconPath => $"{LabItemAssetBuilder.BuildPaths.Project.IconRoot}/{AssetName}.png";

            public Entry(
                int id,
                string assetName,
                string displayName,
                string sourceAssetPath,
                int sellPrice,
                int bagCapacityCost,
                bool canStoreInBag,
                float gravityScale,
                bool usesCollision,
                bool isPickable,
                bool isDestructible,
                int maxHealth = 0,
                int dropCount = 0,
                LabKeyIdentity labKeyIdentity = LabKeyIdentity.None,
                LabItemAvailability availability = LabItemAvailability.Default)
            {
                Id = id;
                AssetName = assetName;
                DisplayName = displayName;
                SourceAssetPath = sourceAssetPath;
                SellPrice = sellPrice;
                BagCapacityCost = bagCapacityCost;
                CanStoreInBag = canStoreInBag;
                GravityScale = gravityScale;
                UsesCollision = usesCollision;
                IsPickable = isPickable;
                IsDestructible = isDestructible;
                MaxHealth = maxHealth;
                DropCount = dropCount;
                LabKeyIdentity = labKeyIdentity;
                Availability = availability;
            }
        }

        private const string Toon = "Assets/Akduman/ToonTastic - Electronic Devices/Prefabs";
        private const string Horror = "Assets/HorrorPuzzleItems";
        private const string Stuff = "Assets/_Game/_DesignSource/stuff";

        public static IReadOnlyList<Entry> Entries { get; } = new[]
        {
            E(1101, "LabLaptopBlack", "검은색 노트북", $"{Toon}/Prop_Notebook_00.prefab", 2000, 100, true, 1f, true, true, true),
            E(1102, "LabLaptopBlue", "파란색 노트북", $"{Toon}/Prop_Notebook_02.prefab", 2000, 100, true, 1f, true, true, true),
            K(1111, "LabCardKeyRed", "빨간색 카드 키", $"{Horror}/Card/Prefabs/Card_GateRed.prefab", LabKeyIdentity.CardRed),
            K(1112, "LabCardKeyBlue", "파란색 카드 키", $"{Horror}/Card/Prefabs/Card_GateBlue.prefab", LabKeyIdentity.CardBlue),
            K(1113, "LabCardKeyYellow", "노란색 카드 키", $"{Horror}/Card/Prefabs/Card_GateYellow.prefab", LabKeyIdentity.CardYellow),
            K(1121, "LabFloppyRed", "빨간색 플로피 디스크", $"{Horror}/Floppy/Prefabs/Floppy_Red.prefab", LabKeyIdentity.FloppyRed),
            K(1122, "LabFloppyBlue", "파란색 플로피 디스크", $"{Horror}/Floppy/Prefabs/Floppy_Blue.prefab", LabKeyIdentity.FloppyBlue),
            K(1123, "LabFloppyYellow", "노란색 플로피 디스크", $"{Horror}/Floppy/Prefabs/Floppy_Yellow.prefab", LabKeyIdentity.FloppyYellow),
            K(1131, "LabSmallKeyRed", "빨간색 작은 키", $"{Horror}/SmallKey/Prefabs/SmallKey_Rusty.prefab", LabKeyIdentity.SmallKeyRed),
            K(1132, "LabSmallKeyBlue", "파란색 작은 키", $"{Horror}/SmallKey/Prefabs/SmallKey_Rusty.prefab", LabKeyIdentity.SmallKeyBlue),
            K(1133, "LabSmallKeyYellow", "노란색 작은 키", $"{Horror}/SmallKey/Prefabs/SmallKey_Rusty.prefab", LabKeyIdentity.SmallKeyYellow),
            E(1141, "LabSuspiciousCrate", "수상한 상자", $"{Stuff}/box_A.fbx", 0, 1, false, 1f, true, true, true, 100, 4),
            E(1142, "LabCrate", "상자", $"{Stuff}/Pickup_Crate.fbx", 0, 1, false, 0.7f, true, true, true, 100, 2),
            E(1151, "LabRadio", "라디오", $"{Stuff}/Radio.fbx", 40, 40, true, 1f, true, true, true),
            E(1152, "LabPistol", "권총", $"{Stuff}/Pistol_3.fbx", 500, 10, true, 1f, false, true, false),
            E(1153, "LabRobotHead", "로봇 머리", $"{Stuff}/Robot Kit v.1 by Jarlan Perez - 9L2Lt-sxzdp/model.obj", 3000, 200, true, 1.3f, true, true, true),
            E(1154, "LabFryingPan", "후라이팬", $"{Stuff}/Pan.fbx", 10, 20, true, 1f, true, true, false),
            E(1155, "LabDeskLight", "전등", $"{Stuff}/Light_Desk.fbx", 20, 10, true, 1f, true, true, true),
            E(1156, "LabRadar", "레이더", $"{Stuff}/Roof_Radar.fbx", 3000, 600, true, 1f, true, true, false),
            E(1157, "LabGraphicsCard", "그래픽 카드", $"{Stuff}/43--winrar-3.rar", 3000, 100, true, 1f, true, true, true, availability: LabItemAvailability.AfterVaultOpened),
            E(1158, "LabDDR5Ram", "DDR5 RAM", $"{Stuff}/RAM by iPoly3D - obBMPOGYvy/RAM.fbx", 2000, 20, true, 1f, true, true, true, availability: LabItemAvailability.AfterVaultOpened),
        };

        private static Entry K(int id, string assetName, string displayName, string source, LabKeyIdentity identity)
            => E(id, assetName, displayName, source, 0, 1, false, 1f, false, true, false, labKeyIdentity: identity);

        private static Entry E(
            int id,
            string assetName,
            string displayName,
            string source,
            int price,
            int weight,
            bool storable,
            float gravity,
            bool collision,
            bool pickable,
            bool destructible,
            int health = 100,
            int dropCount = 0,
            LabKeyIdentity labKeyIdentity = LabKeyIdentity.None,
            LabItemAvailability availability = LabItemAvailability.Default)
            => new Entry(
                id,
                assetName,
                displayName,
                source,
                price,
                weight,
                storable,
                gravity,
                collision,
                pickable,
                destructible,
                destructible ? health : 0,
                dropCount,
                labKeyIdentity,
                availability);
    }
}
