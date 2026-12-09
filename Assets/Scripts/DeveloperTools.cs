// DeveloperTools.cs
// 开发/调试快捷操作。正式的发行包（非 Editor 且非 Development Build）不会编译进来。
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

/// <summary>
/// 按 F9 跳过当前这一天，按 F8 直接跳到最终战；F10 由 ArtReviewPanel 打开美术评审。
/// 一局正常要 45 分钟，没有这些键，任何一条“第 7 天的表现是否正确”都要等半小时才能验证。
/// </summary>
public class DeveloperTools : MonoBehaviour
{
    private const float SearchInterval = 0.5f;

    private static DeveloperTools _instance;
    private GameManager gameManager;
    private float searchTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;

        GameObject go = new GameObject("[DeveloperTools]");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<DeveloperTools>();
    }

    private void Update()
    {
        // 主菜单场景里没有 GameManager，不能直接读 GameManager.Instance，否则每帧刷错误日志
        if (gameManager == null)
        {
            searchTimer -= Time.unscaledDeltaTime;
            if (searchTimer > 0f) return;
            searchTimer = SearchInterval;
            gameManager = FindObjectOfType<GameManager>();
            return;
        }

        // F9：跳过当前天，走正常的换日流程（含闪回与存档）
        if (Input.GetKeyDown(KeyCode.F9))
        {
            gameManager.SkipCurrentDay();
            Debug.Log("<color=yellow>[DeveloperTools] F9：跳过当前天</color>");
        }

        // F8：直接跳到第 9 天并结束它，用来看最终战与结局（F10 已改作美术评审）
        if (Input.GetKeyDown(KeyCode.F8))
        {
            gameManager.JumpToFinale();
            Debug.Log("<color=yellow>[DeveloperTools] F8：直接进入最终战</color>");
        }
    }
}
#endif
