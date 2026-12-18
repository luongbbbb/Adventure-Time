using System.Collections;
using UnityEngine;

public enum StairDirection
{
    VerticalUp,        // Cầu thang đi thẳng lên trên (nhấn W/Lên để leo)
    HorizontalRightUp, // Cầu thang chéo lên phía bên phải (nhấn D/Phải thì tự chếch lên)
    HorizontalLeftUp   // Cầu thang chéo lên phía bên trái (nhấn A/Trái thì tự chếch lên)
}

/// <summary>
/// Tạo cảm giác chân thực khi nhân vật bước lên/xuống bậc thang trong game 2D Top-Down:
/// 1. Giảm nhẹ tốc độ bước chân khi leo dốc.
/// 2. Tự động tạo độ chếch lên/xuống nếu là cầu thang ngang (2 bên Ngai Vàng).
/// 3. Rải hạt bụi/tuyết nhỏ theo từng nhịp bước chân + nhún nhẹ khi bước qua từng bậc.
/// 4. Tự động điều chỉnh Sorting Order khi lên tầng cao hơn.
/// Cách dùng: Tạo GameObject đặt lên cầu thang -> thêm BoxCollider2D (bật Is Trigger) -> gắn script này!
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class StairEffectZone : MonoBehaviour
{
    [Header("Hướng của cầu thang")]
    public StairDirection stairDirection = StairDirection.VerticalUp;

    [Header("Cảm giác bước lên bậc thang")]
    [Range(0.45f, 0.95f)]
    public float climbSpeedMultiplier = 0.72f;   // Chậm lại còn 72% tốc độ khi đang trên bậc thang
    [Range(0f, 0.7f)]
    public float diagonalSlopeFactor = 0.35f;    // Độ chếch Y khi đi ngang trên cầu thang ngang
    public float stepInterval = 0.22f;           // Nhịp bước qua mỗi bậc thang (giây)

    [Header("Tùy chọn nâng cao")]
    public bool changeSortingOrder = false;
    public int elevatedSortingOrder = 4;
    public Color stepDustColor = new Color(0.85f, 0.94f, 1f, 0.75f);

    private static Sprite cachedDustSprite;
    private Rigidbody2D playerRb;
    private SpriteRenderer playerSr;
    private int originalSortingOrder;
    private float stepTimer = 0f;
    private bool playerOnStairs = false;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        playerOnStairs = true;
        playerRb = other.GetComponent<Rigidbody2D>();
        playerSr = other.GetComponent<SpriteRenderer>();
        stepTimer = 0f;

        if (changeSortingOrder && playerSr != null)
        {
            originalSortingOrder = playerSr.sortingOrder;
            playerSr.sortingOrder = elevatedSortingOrder;
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        playerOnStairs = false;
        if (changeSortingOrder && playerSr != null)
        {
            playerSr.sortingOrder = originalSortingOrder;
        }
        playerRb = null;
        playerSr = null;
    }

    private void FixedUpdate()
    {
        if (!playerOnStairs || playerRb == null) return;

        Vector2 vel = playerRb.velocity;
        if (vel.sqrMagnitude < 0.05f) return;

        // 1. Giảm nhẹ tốc độ để tạo cảm giác leo bậc thang
        vel *= climbSpeedMultiplier;

        // 2. Nếu là cầu thang ngang -> tự cộng thêm độ chếch Y để nhân vật đi chéo lên/xuống bậc tự nhiên
        if (stairDirection == StairDirection.HorizontalRightUp)
        {
            vel.y += vel.x * diagonalSlopeFactor;
        }
        else if (stairDirection == StairDirection.HorizontalLeftUp)
        {
            vel.y -= vel.x * diagonalSlopeFactor;
        }

        playerRb.velocity = vel;

        // 3. Nhịp bước chân lên từng bậc thang (nhún nhẹ + hạt bụi dưới chân)
        stepTimer += Time.fixedDeltaTime;
        if (stepTimer >= stepInterval)
        {
            stepTimer = 0f;
            SpawnStepDust(playerRb.transform.position);
        }
    }

    private void SpawnStepDust(Vector3 pos)
    {
        GameObject dust = new GameObject("StairStepDust");
        dust.transform.position = pos + new Vector3(Random.Range(-0.18f, 0.18f), -0.35f, 0f);
        dust.transform.localScale = Vector3.one * Random.Range(0.10f, 0.16f);

        SpriteRenderer dsr = dust.AddComponent<SpriteRenderer>();
        dsr.sprite = GetDustSprite();
        dsr.color = stepDustColor;
        dsr.sortingOrder = (playerSr != null ? playerSr.sortingOrder - 1 : 2);

        StartCoroutine(FadeDustRoutine(dust, dsr, 0.28f));
    }

    private IEnumerator FadeDustRoutine(GameObject obj, SpriteRenderer dsr, float dur)
    {
        float t = 0f;
        Color startC = dsr.color;
        Vector3 startScale = obj.transform.localScale;
        while (t < dur && obj != null)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / dur);
            obj.transform.position += new Vector3(0f, 0.35f * Time.deltaTime, 0f);
            obj.transform.localScale = startScale * (1f + p * 0.5f);
            dsr.color = new Color(startC.r, startC.g, startC.b, startC.a * (1f - p));
            yield return null;
        }
        if (obj != null) Destroy(obj);
    }

    private static Sprite GetDustSprite()
    {
        if (cachedDustSprite != null) return cachedDustSprite;
        Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
                tex.SetPixel(x, y, Color.white);
        tex.Apply();
        cachedDustSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        return cachedDustSprite;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.35f);
        BoxCollider2D box = GetComponent<BoxCollider2D>();
        if (box != null)
        {
            Gizmos.DrawCube(transform.position + (Vector3)box.offset, box.size);
        }
    }
}
