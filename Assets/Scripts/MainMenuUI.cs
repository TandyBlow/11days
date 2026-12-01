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
            continueButtonText.text = $"第 {savedDay} 日";
        }

        if (director != null) director.SetContinueAvailable(hasSave);
        else if (continueButton != null) continueButton.interactable = hasSave;

        // 绑定按钮点击事件
        if (continueButton != null) continueButton.onClick.AddListener(OnContinueClick);
        if (newGameButton != null) newGameButton.onClick.AddListener(OnNewGameClick);
    }

    private void OnContinueClick()
    {
        // 设置加载标记，然后加载游戏场景
        GameManager.ShouldLoadGame = true;
        GameManager.IsNewGamePlusPending = false; 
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
