using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Hoạt ảnh 2 cánh cửa Tháp Băng tự động mở vào bên trong khi Finn tiến lại gần
/// và khép nhẹ lại khi Finn đi ra xa (dùng 5 frame từ loi vao thap.png).
/// </summary>
public class TowerDoorAnimator : MonoBehaviour
{
    public float openDistance = 4.6f;
    public float closeDistance = 5.6f;
    public float frameInterval = 0.085f;

    private static Sprite[] doorFrames;
    private SpriteRenderer sr;
    private Light2D doorLight;
    private Transform player;

    private int currentFrame = 0;
    private float frameTimer = 0f;
    private bool shouldOpen = false;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        doorLight = GetComponent<Light2D>();
        EnsureFramesLoaded();

        if (sr != null && doorFrames != null && doorFrames.Length > 0)
        {
            sr.sprite = doorFrames[0]; // Bắt đầu ở trạng thái đóng kín
        }
    }

    private void Update()
    {
        if (doorFrames == null || doorFrames.Length == 0 || sr == null) return;

        if (player == null)
        {
            GameObject pObj = GameObject.FindWithTag("Player");
            if (pObj != null) player = pObj.transform;
            else return;
        }

        float dist = Vector2.Distance(transform.position, player.position);
        bool meetsLevelReq = ExpManager.GetCurrentPlayerLevel() >= 10;

        if (!meetsLevelReq)
            shouldOpen = false;
        else if (!shouldOpen && dist <= openDistance)
            shouldOpen = true;
        else if (shouldOpen && dist >= closeDistance)
            shouldOpen = false;

        int targetFrame = shouldOpen ? (doorFrames.Length - 1) : 0;
        if (currentFrame != targetFrame)
        {
            frameTimer += Time.deltaTime;
            if (frameTimer >= frameInterval)
            {
                frameTimer = 0f;
                currentFrame += (targetFrame > currentFrame) ? 1 : -1;
                sr.sprite = doorFrames[currentFrame];
            }
        }

        // Tăng nhẹ độ sáng xanh huyền ảo khi cánh cửa mở toang
        if (doorLight != null)
        {
            float openRatio = (float)currentFrame / Mathf.Max(1, doorFrames.Length - 1);
            doorLight.intensity = Mathf.Lerp(1.1f, 2.4f, openRatio);
        }
    }

    private static void EnsureFramesLoaded()
    {
        if (doorFrames != null && doorFrames.Length > 0) return;

        Texture2D[] textures = Resources.LoadAll<Texture2D>("TowerProps/DoorFrames");
        if (textures == null || textures.Length == 0) return;

        Array.Sort(textures, (a, b) => string.Compare(a.name, b.name, StringComparison.Ordinal));
        doorFrames = new Sprite[textures.Length];
        for (int i = 0; i < textures.Length; i++)
        {
            textures[i].filterMode = FilterMode.Point;
            doorFrames[i] = Sprite.Create(
                textures[i],
                new Rect(0, 0, textures[i].width, textures[i].height),
                new Vector2(0.5f, 0.5f),
                32f);
        }
    }
}
