using System;

#region 데이터 모델 (DTO)
/// <summary>
/// [설명]: 적기나 아군 기체의 기초 능력치를 담는 데이터 전송 객체입니다.
/// </summary>
[Serializable]
public class ShipStatsDTO
{
    public float MoveSpeed = 5f;
    public int MaxHp = 10;
    public int CurrentHp = 10;
}
#endregion
