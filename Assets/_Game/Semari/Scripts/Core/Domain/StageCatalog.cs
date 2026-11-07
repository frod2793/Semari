using System.Collections.Generic;

namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: UI 로비 상태와 관련된 동작을 제공한다.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct StageDefinition
    {
        public ushort Id { get; }
        public string Title { get; }
        public string Hint { get; }
        public string SceneName { get; }
        public bool IsPlayable { get; }
        /// <summary>
        /// [기능]: 스테이지 표시와 실행 정보를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public StageDefinition(ushort id, string title, string hint, string sceneName, bool isPlayable)
        {
            Id = id;
            Title = title;
            Hint = hint;
            SceneName = sceneName;
            IsPlayable = isPlayable;
        }
    }

    /// <summary>
    /// [기능]: UI 로비 상태와 관련된 동작을 제공한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class StageCatalog
    {
        private readonly System.Collections.ObjectModel.ReadOnlyCollection<StageDefinition> m_stages;
        public IReadOnlyList<StageDefinition> Stages => m_stages;
        /// <summary>
        /// [기능]: 스테이지 목록을 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public StageCatalog() : this(new[] { new StageDefinition(1, "햄스터와 상자", "상자 → 고양이 → 햄스터 → 열쇠 → 출구", "Semari_Level01", true),
            new StageDefinition(2, "트램폴린 놀이", "", "", false),
            new StageDefinition(3, "바람 조심", "", "", false),
            new StageDefinition(4, "발판과 시소", "", "", false),
            new StageDefinition(5, "준비 중 5", "", "", false),
            new StageDefinition(6, "준비 중 6", "", "", false),
            new StageDefinition(7, "준비 중 7", "", "", false) })
        {
        }
        /// <summary>
        /// [기능]: 스테이지 목록을 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public StageCatalog(IEnumerable<StageDefinition> stages)
        {
            m_stages = new List<StageDefinition>(stages).AsReadOnly();
        }
        /// <summary>
        /// [기능]: 식별자로 스테이지 정의를 조회한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryGet(ushort id, out StageDefinition stage)
        {
            foreach (var item in m_stages)
            {
                if (item.Id == id && id != 0)
                {
                    stage = item;
                    return true;
                }
            }
            stage = default;
            return false;
        }
    }
}
