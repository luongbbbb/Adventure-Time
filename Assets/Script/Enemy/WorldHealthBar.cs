using UnityEngine;

/// <summary>
/// Thanh máu gắn ngay trên đầu nhân vật (Finn) và tất cả Quái thường.
/// Tự động chống lật ngược khi nhân vật/quái xoay mặt trái-phải (localScale.x < 0).
/// </summary>
public class WorldHealthBar : MonoBehaviour
{
    private static Sprite cachedPixelSprite;

    private Transform target;
    private Transform fillPivot;
    private SpriteRenderer fillRenderer;
    private SpriteRenderer bgRenderer;
    private SpriteRenderer borderRenderer;

    private float barWidth = 1.05f;
    private float barHeight = 0.14f;
    private float yOffset = 1.25f;
    private bool isPlayerBar = false;
    private float currentRatio = 1f;
    private float displayedRatio = 1f;

    public static WorldHealthBar AttachTo(Transform owner, bool isPlayer, float width = 1.05f, float height = 0.14f)
    {
        if (owner == null) return null;

        // Tránh gắn trùng
        WorldHealthBar existing = owner.GetComponentInChildren<WorldHealthBar>();
        if (existing != null) return existing;

        GameObject barRoot = new GameObject(isPlayer ? "PlayerWorldHealthBar" : "EnemyWorldHealthBar");
        barRoot.transform.SetParent(owner, false);

        WorldHealthBar bar = barRoot.AddComponent<WorldHealthBar>();
        bar.Initialize(owner, isPlayer, width, height);
        return bar;
    }

    private void Initialize(Transform owner, bool isPlayer, float width, float height)
    {
        target = owner;
        isPlayerBar = isPlayer;
        barWidth = width;
        barHeight = height;

        // Tự động tính độ cao đỉnh đầu dựa trên SpriteRenderer hoặc Collider2D
        yOffset = ComputeHeadOffset(owner);

        Sprite px = GetPixelSprite();

        // Viền đen mảnh
        GameObject borderObj = new GameObject("Border");
        borderObj.transform.SetParent(transform, false);
        borderRenderer = borderObj.AddComponent<SpriteRenderer>();
        borderRenderer.sprite = px;
        borderRenderer.color = new Color(0.05f, 0.05f, 0.08f, 0.92f);
        borderRenderer.sortingOrder = 14;
        borderObj.transform.localScale = new Vector3(barWidth + 0.08f, barHeight + 0.07f, 1f);

        // Nền tối bên trong
        GameObject bgObj = new GameObject("Background");
        bgObj.transform.SetParent(transform, false);
        bgRenderer = bgObj.AddComponent<SpriteRenderer>();
        bgRenderer.sprite = px;
        bgRenderer.color = new Color(0.16f, 0.16f, 0.20f, 0.92f);
        bgRenderer.sortingOrder = 15;
        bgObj.transform.localScale = new Vector3(barWidth, barHeight, 1f);

        // Thanh máu co giãn từ mép trái
        GameObject pivotObj = new GameObject("FillPivot");
        pivotObj.transform.SetParent(transform, false);
        pivotObj.transform.localPosition = new Vector3(-barWidth * 0.5f, 0f, 0f);
        fillPivot = pivotObj.transform;

        GameObject fillObj = new GameObject("Fill");
        fillObj.transform.SetParent(fillPivot, false);
        fillObj.transform.localPosition = new Vector3(barWidth * 0.5f, 0f, 0f);
        fillObj.transform.localScale = new Vector3(barWidth, barHeight, 1f);
        fillRenderer = fillObj.AddComponent<SpriteRenderer>();
        fillRenderer.sprite = px;
        fillRenderer.sortingOrder = 16;

        SetHealth(1, 1);
        UpdateFillVisual(1f);
    }

    private float ComputeHeadOffset(Transform owner)
    {
        SpriteRenderer sr = owner.GetComponent<SpriteRenderer>();
        if (sr != null && sr.sprite != null)
        {
            float topLocal = (sr.bounds.max.y - owner.position.y) / Mathf.Max(0.1f, Mathf.Abs(owner.lossyScale.y));
            return Mathf.Clamp(topLocal + 0.22f, 0.75f, 2.8f);
        }
        return 1.25f;
    }

    public void SetHealth(int current, int max)
    {
        currentRatio = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
    }

    private void LateUpdate()
    {
        if (target == null) return;

        // Giữ vị trí cố định trên đầu và chống lật ngược khi nhân vật/quái đổi hướng localScale.x
        float parentScaleX = target.lossyScale.x;
        float parentScaleY = target.lossyScale.y;
        float invX = Mathf.Abs(parentScaleX) > 0.001f ? (1f / parentScaleX) : 1f;
        float invY = Mathf.Abs(parentScaleY) > 0.001f ? (1f / Mathf.Abs(parentScaleY)) : 1f;

        transform.localPosition = new Vector3(0f, yOffset, 0f);
        transform.localScale = new Vector3(invX, invY, 1f);

        // Trượt thanh máu mượt mà
        displayedRatio = Mathf.MoveTowards(displayedRatio, currentRatio, Time.deltaTime * 4.5f);
        UpdateFillVisual(displayedRatio);
    }

    private void UpdateFillVisual(float ratio)
    {
        if (fillPivot != null)
        {
            fillPivot.localScale = new Vector3(Mathf.Clamp01(ratio), 1f, 1f);
        }

        if (fillRenderer != null)
        {
            if (isPlayerBar)
            {
                // Xanh lá -> Vàng -> Đỏ theo mức máu của Finn
                if (ratio > 0.55f)
                    fillRenderer.color = new Color(0.22f, 0.88f, 0.35f, 1f);
                else if (ratio > 0.25f)
                    fillRenderer.color = new Color(0.98f, 0.78f, 0.16f, 1f);
                else
                    fillRenderer.color = new Color(0.95f, 0.20f, 0.20f, 1f);
            }
            else
            {
                // Đỏ rực cho quái thường
                fillRenderer.color = new Color(0.92f, 0.18f, 0.20f, 1f);
            }
        }
    }

    private static Sprite GetPixelSprite()
    {
        if (cachedPixelSprite != null) return cachedPixelSprite;
        Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        cachedPixelSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        return cachedPixelSprite;
    }
}
