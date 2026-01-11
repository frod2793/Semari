using Fusion;
using UnityEngine;

namespace GW_Devpirot.Network
{
    /// <summary>
    /// [기능]: 플레이어의 영구적인 데이터(닉네임 등)를 관리하는 네트워크 객체입니다.
    /// 캐릭터(Avatar)가 스폰되지 않은 로비/대기실에서도 존재해야 합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class NetworkPlayerInfo : NetworkBehaviour
    {
    [Networked] public NetworkString<_16> Nickname { get; set; }

    public override void Spawned()
    {
        // 로컬 플레이어라면 즉시 닉네임 설정
        if (Object.HasInputAuthority)
        {
            string myNick = NetworkManager.Instance.LocalNickname;
            RPC_SetNickname(myNick);
        }
        
        // 씬 전환 시 파괴되지 않도록 설정 (선택 사항: 게임 씬에서도 데이터 유지하려면)
        DontDestroyOnLoad(gameObject);
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    public void RPC_SetNickname(string name)
    {
        Nickname = name;
    }

    public static event System.Action<NetworkPlayerInfo> OnNicknameChanged;

    public override void Render()
    {
        // 닉네임 변경 감지 (간단한 폴링)
        // 실제로는 Networked Change Detector가 더 효율적이지만, 호환성 위해 Render 사용
        if (m_lastNickname != Nickname)
        {
            m_lastNickname = Nickname.ToString();
            OnNicknameChanged?.Invoke(this);
        }
    }
    private string m_lastNickname = "";
}
}
