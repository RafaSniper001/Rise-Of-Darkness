using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuController : MonoBehaviour
{
    public string gameScene = "Scene 1";

    // painel de créditos (montado pela ferramenta Tools > Etapa 3)
    public GameObject creditsPanel;

    public void ShowCredits()
    {
        if (creditsPanel != null)
            creditsPanel.SetActive(true);
    }

    public void HideCredits()
    {
        if (creditsPanel != null)
            creditsPanel.SetActive(false);
    }

    public void StartGame()
    {
        GameSaveManager.ClearSave();
        GameSaveManager.ShouldLoadSavedGame = false;

        if (GameManager.instance != null)
        {
            GameManager.instance.ClearPlayerState();
        }

        PlayerHealth.ResetLives();

        SceneManager.LoadScene(gameScene);
    }

    public void ContinueGame()
    {
        if (!GameSaveManager.HasSave())
        {
            Debug.Log("Nenhum save encontrado.");
            return;
        }

        GameSaveManager.ShouldLoadSavedGame = true;

        if (GameManager.instance != null)
        {
            GameManager.instance.ClearPlayerState();
        }

        string savedScene =
            GameSaveManager.GetSceneName(gameScene);

        SceneManager.LoadScene(savedScene);
    }

    public void Quit()
    {
        Application.Quit();
        Debug.Log("Saiu do jogo");
    }
}