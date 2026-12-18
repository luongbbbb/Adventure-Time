using UnityEngine;

/// <summary>
/// Đạn phép đa năng dùng cho các Boss Tháp Băng:
/// Nốt nhạc Marceline, Cầu năng lượng Dơi Quỷ, Sóng địa chấn Marauder và Gai/Cầu Băng Ice King Armor.
/// </summary>
public class BossMagicProjectile : MonoBehaviour
{
    private static Sprite defaultOrbSprite;

    private Vector2 direction;
    private float speed = 7.5f;
    private int damage = 1;
    private float lifetime = 3.0f;
    private float spinSpeed = 0f;

    public static BossMagicProjectile Spawn(
        Vector3 origin, Vector2 dir, float speed, int damage,
        Color tint, Sprite customSprite = null, float scale = 1f, float spinDegPerSec = 0f)
    {
        GameObject go = new GameObject("BossMagicProjectile");
        go.transform.position = origin;
        go.transform.localScale = Vector3.one * scale;

        if (spinDegPerSec == 0f)
        {
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = customSprite != null ? customSprite : GetDefaultOrbSprite();
        sr.color = tint;
        sr.sortingOrder = 8;

        CircleCollider2D col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.36f;

        Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;

        BossMagicProjectile proj = go.AddComponent<BossMagicProjectile>();
        proj.direction = dir.normalized;
        proj.speed = speed;
        proj.damage = damage;
        proj.spinSpeed = spinDegPerSec;
        return proj;
    }

    private void Update()
    {
        transform.position += (Vector3)(direction * speed * Time.deltaTime);
        if (spinSpeed != 0f)
        {
            transform.Rotate(0f, 0f, spinSpeed * Time.deltaTime);
        }

        lifetime -= Time.deltaTime;
        if (lifetime <= 0f) Destroy(gameObject);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            if (other.TryGetComponent<PlayerHealth>(out var hp))
                hp.ChangeHealth(-damage);

            if (other.TryGetComponent<PlayerMovement4>(out var pm))
                pm.Knockback(transform, 5.5f, 0.2f);

            Destroy(gameObject);
        }
        else if (!other.isTrigger && !other.CompareTag("Enemy") && other.gameObject.layer == 0)
        {
            Destroy(gameObject);
        }
    }

    private static Sprite GetDefaultOrbSprite()
    {
        if (defaultOrbSprite != null) return defaultOrbSprite;

        int s = 28;
        Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        Vector2 center = new Vector2(s * 0.5f, s * 0.5f);
        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), center) / (s * 0.48f);
                if (d <= 1f)
                {
                    float core = Mathf.Clamp01(1f - d);
                    Color c = Color.Lerp(new Color(0.5f, 0.85f, 1f, 0.9f), Color.white, core * core);
                    tex.SetPixel(x, y, c);
                }
                else
                {
                    tex.SetPixel(x, y, Color.clear);
                }
            }
        }
        tex.Apply();
        defaultOrbSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 28f);
        return defaultOrbSprite;
    }
}
