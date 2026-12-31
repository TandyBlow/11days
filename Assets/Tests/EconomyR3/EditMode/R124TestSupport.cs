using EconomyR3;

// R12.4: 旧测试只验证经营规则，不验证解锁；用兼容授权一次放开全部目录。
public static class R124TestSupport
{
    public static void UnlockAll(ER3Engine e)
    {
        if (e == null || e.config == null || e.config.prog == null) return;
        foreach (var d in e.config.buildings) if (!d.gift) e.legacy_unlocked.Add(d.id);
        foreach (var d in e.config.decorations) if (!d.gift) e.legacy_unlocked.Add(d.id);
    }
}
