using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>[기말] 서바이벌 레벨업 때 고르는 강화 하나.</summary>
public class SurvivalUpgrade
{
    public string Id, Name, Desc;
    public int MaxLevel;
    public Func<SurvivalDirector, bool> CanPick;   // null 이면 항상 가능
    public Action<SurvivalDirector> Apply;

    public SurvivalUpgrade(string id, string name, string desc, int maxLevel,
                           Action<SurvivalDirector> apply, Func<SurvivalDirector, bool> canPick = null)
    {
        Id = id; Name = name; Desc = desc; MaxLevel = maxLevel; Apply = apply; CanPick = canPick;
    }
}

/// <summary>
/// [기말] 서바이벌 강화 목록. 밸런스는 여기 숫자만 고치면 된다.
/// 물고기 고유 공격(진화 단계)은 그대로 두고, 그 공격을 강하게 만드는 방식.
/// </summary>
public static class SurvivalUpgrades
{
    public static readonly SurvivalUpgrade[] All =
    {
        new SurvivalUpgrade("damage", "날카로운 이빨", "공격력 +25%",          8, d => d.Weapon.damageMul += 0.25f),
        new SurvivalUpgrade("rate",   "빠른 지느러미", "공격 속도 +15%",        6, d => d.Weapon.fireRateMul += 0.15f),
        new SurvivalUpgrade("count",  "갈래 추가",     "한 번에 쏘는 수 +1",    3, d => d.Weapon.extraCount++),
        new SurvivalUpgrade("size",   "큰 탄환",       "공격 크기 +20%",        4, d => d.Weapon.scaleMul += 0.2f),
        new SurvivalUpgrade("speed",  "물살 가르기",   "이동 속도 +12%",        5, d => d.Player.moveSpeed *= 1.12f),
        new SurvivalUpgrade("magnet", "자석 비늘",     "골드 흡수 범위 +40%",   4, d => Coin.MagnetMul += 0.4f),
        new SurvivalUpgrade("dive",   "깊은 호흡",     "잠수 게이지 회복 +40%", 3, d => d.Player.diveRegenPerSec *= 1.4f),
        new SurvivalUpgrade("heal",   "회복 산호",     "하트 1칸 회복",        99, d => d.Player.Heal(1),
                            d => d.Player.Hearts < d.Player.maxHearts),
    };

    /// <summary>모든 강화가 최대일 때 대신 주는 보상</summary>
    public static readonly SurvivalUpgrade BonusGold =
        new SurvivalUpgrade("bonus", "보물 상자", "골드 +100", 999, d => d.GiveBonusGold(100));

    /// <summary>지금 고를 수 있는 강화 중에서 무작위로 count 개</summary>
    public static List<SurvivalUpgrade> Pick(int count, SurvivalDirector d)
    {
        var pool = new List<SurvivalUpgrade>();
        foreach (var u in All)
            if (d.LevelOf(u) < u.MaxLevel && (u.CanPick == null || u.CanPick(d))) pool.Add(u);

        for (int i = pool.Count - 1; i > 0; i--)   // 섞기
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }
        if (pool.Count > count) pool.RemoveRange(count, pool.Count - count);
        if (pool.Count == 0) pool.Add(BonusGold);
        return pool;
    }
}
