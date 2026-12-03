// VoiceTests.cs
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// 全量配音资源与语音通道的运行时验收。
public class VoiceTests
{
    private IEnumerator LoadGameScene()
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
    }

    [UnityTest]
    public IEnumerator VoiceManifest_Covers_Opening_Reversal_And_Endings()
    {
        yield return LoadGameScene();
        string[] probes =
        {
            "你醒了。今天，我们从这里开始。",
            "第一波。都是从你家里走出来的。",
            "你防着我……",
            "第十天，什么都不会发生。",
            "这次，你活下来了。",
            "先在路边盖个商店吧，农田里的东西能卖成钱。",
        };
        foreach (string line in probes)
        {
            Assert.IsNotNull(KiraVoice.GetClip(line), "缺少配音：" + line);
        }
    }

    [UnityTest]
    public IEnumerator VoicePlayback_Uses_Voice_Channel()
    {
        yield return LoadGameScene();
        KiraVoice.PlayFor("看，岛已经开始像样了。");
        yield return null;
        Assert.IsTrue(AudioManager.IsVoicePlaying, "语音没有开始播放");
        yield return new WaitForSecondsRealtime(0.4f);
        KiraVoice.Stop();
        yield return null;
        Assert.IsFalse(AudioManager.IsVoicePlaying, "语音没有停止");
    }
}
