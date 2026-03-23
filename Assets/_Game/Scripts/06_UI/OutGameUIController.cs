using UnityEngine;
using UnityEngine.UIElements;

public class MainMenuController : MonoBehaviour
{
    private UIDocument _uiDocument;

    public VisualTreeAsset mainTitleAsset;
    public VisualTreeAsset optionAsset;
    public VisualTreeAsset creditAsset;
    public VisualTreeAsset lobbyAsset;

    void OnEnable()
    {
        _uiDocument = GetComponent<UIDocument>();
        ShowMainTitle();
    }

    public void ShowMainTitle()
    {
        _uiDocument.visualTreeAsset = mainTitleAsset;
        var root = _uiDocument.rootVisualElement;

        root.Q<Button>("BtnStart").clicked += () => ShowLobby();
        root.Q<Button>("BtnOption").clicked += () => ShowOption();
        root.Q<Button>("BtnCredit").clicked += () => ShowCredit();
    }

    public void ShowOption()
    {
        _uiDocument.visualTreeAsset = optionAsset;
        _uiDocument.rootVisualElement.Q<Button>("BtnBack").clicked += ShowMainTitle;
    }

    public void ShowCredit()
    {
        _uiDocument.visualTreeAsset = creditAsset;
        _uiDocument.rootVisualElement.Q<Button>("BtnBack").clicked += ShowMainTitle;
    }

    public void ShowLobby()
    {
        _uiDocument.visualTreeAsset = lobbyAsset;
        _uiDocument.rootVisualElement.Q<Button>("BtnBack").clicked += ShowMainTitle;
    }
}