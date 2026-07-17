using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 타이틀 메뉴 버튼의 공통 호버 효과 연결 계약을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class TitleButtonHoverEffectTests
    {
        #region 내부 상수 (Private Constants)
        private const string k_HoverEffectPath =
            "Assets/_Game/Scripts/06_UI/Common/ButtonHoverEffect.cs";

        private const string k_TitleScenePath =
            "Assets/_Game/Scenes/TitleScene.unity";

        private const int k_TitleMenuButtonCount = 3;
        #endregion

        #region 테스트 메서드 (Test Methods)
        /// <summary>
        /// [기능]: PLAY, OPTION, EXIT 버튼에 같은 호버 효과 컴포넌트가 연결되어 있는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-17
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 타이틀 버튼 호버 효과 직렬화 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void TitleScene_ConnectsHoverEffectToEveryMenuButton()
        {
            MonoScript hoverEffectScript = AssetDatabase.LoadAssetAtPath<MonoScript>(k_HoverEffectPath);
            Assert.IsNotNull(hoverEffectScript, "공통 ButtonHoverEffect 스크립트가 필요합니다.");

            string scriptGuid = AssetDatabase.AssetPathToGUID(k_HoverEffectPath);
            string sceneYaml = File.ReadAllText(k_TitleScenePath);
            int connectedComponentCount = CountOccurrences(sceneYaml, $"guid: {scriptGuid}");

            Assert.AreEqual(
                k_TitleMenuButtonCount,
                connectedComponentCount,
                "PLAY, OPTION, EXIT 버튼 모두에 ButtonHoverEffect가 연결되어야 합니다.");
        }
        #endregion

        #region 내부 메서드 (Private Methods)
        /// <summary>
        /// [기능]: 원문 안에서 지정 문자열이 등장한 횟수를 계산합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static int CountOccurrences(string source, string value)
        {
            int count = 0;
            int searchIndex = 0;

            while ((searchIndex = source.IndexOf(value, searchIndex, System.StringComparison.Ordinal)) >= 0)
            {
                count++;
                searchIndex += value.Length;
            }

            return count;
        }
        #endregion
    }
}
