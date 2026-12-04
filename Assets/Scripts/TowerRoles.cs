using UnityEngine;

/// <summary>第十日转化后的防御角色；数值集中在这里，场景与 HUD 共用。</summary>
public enum TowerRole
{
    Single,   // 单体：树
    Aoe,      // 范围：瞭望塔
    Slow,     // 减速：喷泉
    Protect,  // 保护：真住宅
    Support,  // 支援：真商铺
}

public static class TowerRoles
{
    public const float SingleRange = 3.2f;
    public const float AoeRange = 3.8f;
    public const float SlowRange = 2.6f;
    public const float ProtectRange = 1.8f;
    public const float SupportRange = 1.8f;

    public const float AoeDamageScale = 0.4f;
    public const float AoeSplashRadius = 1.6f;
    public const int AoeMaxTargets = 3;
    public const float SlowMultiplier = 0.55f;
    public const float SlowRefreshSeconds = 0.3f;
    public const float ProtectionDamageScale = 0.7f;
    public const float SupportDamageScale = 1.3f;
    public const float SingleIntervalScale = 2f;

    public static float Range(TowerRole role)
    {
        switch (role)
        {
            case TowerRole.Aoe: return AoeRange;
            case TowerRole.Slow: return SlowRange;
            case TowerRole.Protect: return ProtectRange;
            case TowerRole.Support: return SupportRange;
            default: return SingleRange;
        }
    }

    public static float IntervalScale(TowerRole role)
    {
        return role == TowerRole.Single ? SingleIntervalScale : 1f;
    }

    public static float Health(TowerRole role, float baseHealth)
    {
        switch (role)
        {
            case TowerRole.Aoe: return baseHealth * 1.4f;
            case TowerRole.Slow: return baseHealth * 2f;
            case TowerRole.Protect: return baseHealth * 2.2f;
            case TowerRole.Support: return baseHealth * 1.6f;
            default: return baseHealth;
        }
    }

    public static string ShortName(TowerRole role)
    {
        switch (role)
        {
            case TowerRole.Aoe: return "范围";
            case TowerRole.Slow: return "减速";
            case TowerRole.Protect: return "护盾";
            case TowerRole.Support: return "强化";
            default: return "单体";
        }
    }

    public static string Describe(TowerRole role)
    {
        switch (role)
        {
            case TowerRole.Aoe: return "范围炮塔";
            case TowerRole.Slow: return "减速光环";
            case TowerRole.Protect: return "护盾光环";
            case TowerRole.Support: return "强化光环";
            default: return "单体炮塔";
        }
    }
}
