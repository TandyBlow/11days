// TownLifeTests.cs
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class TownLifeTests
{
    [UnityTest]
    public IEnumerator TownLife_DoesNot_Spawn_Walkers_As_Population_Grows()
    {
        SceneManager.LoadScene("SampleScene");
        yield return null;
        float timeout = 10f;
        while (GameManager.Instance == null && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.IsNotNull(GameManager.Instance, "游戏场景未加载");

        GameManager gm = GameManager.Instance;
        gm.day = 2;
        gm.population = 10;
        yield return new WaitForSeconds(0.6f);
        int baseCount = Object.FindObjectsOfType<TownWalker>().Length;
        Assert.AreEqual(0, baseCount, "TownLife 不应再自动生成居民复制体");

        gm.population = 35;
        yield return new WaitForSeconds(2.8f);
        int grown = Object.FindObjectsOfType<TownWalker>().Length;
        Assert.AreEqual(0, grown, "人口增长后也不应生成居民复制体");
    }
}
