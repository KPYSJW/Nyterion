namespace Nytherion.Core.Enums
{
    public enum ProgressionType
    {
        None,
        KillEnemy,          // 적 처치
        CollectGold,        // 골드 획득
        UseSkill,           // 스킬 사용
        ClearFloor,         // 층 클리어
        EarnToken,          // 토큰 획득
        TotalPlayTime,      // 누적 플레이 시간 (초)
        DealDamage,         // 가한 데미지 누적
        TakeDamage,         // 받은 데미지 누적
        TornPouchTrigger,   // 구멍 난 주머니 발동 횟수
        BuyShopItem,        // 상점 아이템 구매 횟수
        MaxGoldSnoutBuff,   // 황금 돼지코 버프 최대치 도달 횟수
        ComfyCornerClear,   // 구석 조약돌 가장자리 배치 상태로 스테이지 클리어
        CenterPebblePlace,  // 중앙의 자갈 정중앙 배치 횟수
        SocialDistancingTrigger, // 길쭉한 가지 주변 4슬롯 비우고 효과 발동
        TangledYarnRoomClear, // 꼬인 실타래 장착 및 시리즈별 추가 유물 합계 3개 이상 상태로 방 클리어
        SqueakyGearTrigger, // 삐걱이는 톱니 효과 발동
        GlassCapBossClear,  // 유리 병뚜껑 장착 상태로 보스 처치
        LuckyCloverResetInOneBattle, // 네잎클로버 대쉬 초기화 3회 이상 획득 (한 전투 내)
        DefeatBoss,                  // 특정 보스 처치
        CompleteStatueTrial,         // 석상 시련 마지막 단계까지 완수
        CompleteCrystalDefense,      // 수정 방어 성공
        UseSkillInRun,               // 한 판에 스킬 사용
        MaxEquippedSameSetRelics,    // 같은 세트 유물 최대 장착 수
        MaxEquippedRelics,           // 유물 최대 장착 수
        DefeatBossLowHealth,         // 체력 10% 이하로 보스 처치
        DefeatBossNoHit,             // 피격 없이 보스 처치
        DefeatKnightNoRelic,         // 유물 없이 기사 처치
        ClearWithOneWeapon           // 한 무기로 게임 마스터 처치
    }
}
