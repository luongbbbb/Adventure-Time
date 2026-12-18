using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Menu : MonoBehaviour
{
    public void LoadScene(string sceneName)
    {
        // Bắt đầu chơi mới -> đặt lại đồng hồ thời gian chơi về 00:00:00
        SaveLoadManager.ResetPlayTimeForNewGame();

        // Dùng màn hình chuyển cảnh Loading nếu có, ngược lại tải trực tiếp
        if (SceneTransitionManager.Instance != null)
            SceneTransitionManager.Instance.TransitionToScene(sceneName);
        else
            SceneManager.LoadScene(sceneName);
    }

    // Bạn cũng có thể tạo hàm tải theo Build Index
    public void LoadSceneByIndex(int sceneIndex)
    {
        SaveLoadManager.ResetPlayTimeForNewGame();
        SceneManager.LoadScene(sceneIndex);
    }

    public void LoadSavedGame()
    {
        if (SaveLoadManager.Instance != null)
        {
            SaveLoadManager.Instance.OpenLoadMenu(false);
        }
    }

    public void OpenLoadMenu()
    {
        LoadSavedGame();
    }
    public void QuitGame()
    {
      
        Application.Quit();

       
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}
