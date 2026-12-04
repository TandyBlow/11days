// TownLifeTests.cs
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class TownLifeTests
{
    [UnityTest]
    public IEnumerator TownLife_Spawns_Extra_Walkers_As_Population_Grows()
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
        Assert.AreEqual(7, baseCount, "基础居民数量不对");

        gm.population = 35;
        yield return new WaitForSeconds(2.8f);
        int grown = Object.FindObjectsOfType<TownWalker>().Length;
        Assert.Greater(grown, baseCount, "人口增长后没有增加居民");
    }
}
