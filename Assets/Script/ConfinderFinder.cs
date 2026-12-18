using UnityEngine;
using Cinemachine;
using UnityEngine.SceneManagement;

public class Confinder : MonoBehaviour
{
    private void Start()
    {
        RefreshConfiner();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RefreshConfiner();
    }

    public void RefreshConfiner()
    {
        CinemachineConfiner2D confiner = GetComponent<CinemachineConfiner2D>();
        if (confiner == null) return;

        GameObject confObj = GameObject.FindWithTag("Confinder");
        if (confObj != null && confObj.TryGetComponent<PolygonCollider2D>(out var poly))
        {
            confiner.m_BoundingShape2D = poly;
            confiner.InvalidateCache(); // Bắt buộc xóa cache cũ của Cinemachine khi sang map mới
        }
        else
        {
            confiner.m_BoundingShape2D = null;
            confiner.InvalidateCache();
        }
    }
}
