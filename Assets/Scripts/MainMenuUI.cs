// MainMenuUI.cs
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class MainMenuUI : MonoBehaviour
{
    [SerializeField] private Button continueButton;
    [SerializeField] private TextMeshProUGUI continueButtonText;
    [SerializeField] private Button newGameButton;
    [SerializeField] private MainMenuDirector director;
    [SerializeField] private string gameSceneName = "SampleScene"; // 真正的游戏场景（旧值 GameScene 已不在 Build Settings 里）

    private void Start()
    {
        if (director == null) director = FindObjectOfType<MainMenuDirector>();

        // 读一下存档的进度，让“继续”按钮告诉玩家具体从第几日接上
        bool hasSave = SaveManager.HasSaveData();
        int savedDay = 0;
        if (hasSave)
        {
            SaveData data = SaveManager.LoadGame();
            if (data != null) savedDay = data.day;
        }

        if (continueButtonText == null && continueButton != null)
        {
            continueButtonText = continueButton.GetComponentInChildren<TextMeshProUGUI>(true);
        }
        if (continueButtonText != null && savedDay > 0)
        {
            continueButtonText.text = $"继续 · 第 {savedDay} 日";
        }

        // 有通关标记时，“新的一日”其实是二周目；不说明会让玩家以为存档损坏
        if (newGameButton != null && SaveManager.HasCompletionFlag())
        {
            var label = newGameButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null) label.text = "新的循环";
        }

        if (director != null) director.SetContinueAvailable(hasSave);
        else if (continueButton != null) continueButton.interactable = hasSave;

        // 绑定按钮点击事件
        if (continueButton != null) continueButton.onClick.AddListener(OnContinueClick);
        if (newGameButton != null) newGameButton.onClick.AddListener(OnNewGameClick);
    }

    private void OnContinueClick()
    {
        // 设置加载标记，然后加载游戏场景。二周目标记从存档读取，
        // 否则中途继续会把真建筑/海洋之心悄悄降级成一周目规则。
        SaveData save = SaveManager.LoadGame();
        GameManager.ShouldLoadGame = true;
        GameManager.IsNewGamePlusPending = save != null && save.isNewGamePlus;
        LoadGameScene();
    }

    private void OnNewGameClick()
    {
        // Check for the completion flag to decide if this new game is an NG+
        if (SaveManager.HasCompletionFlag())
        {
            GameManager.IsNewGamePlusPending = true;
            Debug.Log("Completion flag found. Starting New Game+.");
        }
        else
        {
            GameManager.IsNewGamePlusPending = false;
            Debug.Log("No completion flag. Starting a fresh game.");
        }
        // --- End of modification ---
        SaveManager.DeleteSaveData();
        GameManager.ShouldLoadGame = false;
        LoadGameScene();
    }

    /// 先播淡出再切场景，避免直接硬切
    private void LoadGameScene()
    {
        if (director != null) director.PlayExit(() => SceneManager.LoadScene(gameSceneName));
        else SceneManager.LoadScene(gameSceneName);
    }
}
