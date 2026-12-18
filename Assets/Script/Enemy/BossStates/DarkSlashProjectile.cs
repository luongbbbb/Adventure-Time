using UnityEngine;

/// <summary>
/// Luồng kiếm khí hắc ám hình trăng lưỡi liềm do Dark Finn phóng ra ở Phase 2.
/// </summary>
public class DarkSlashProjectile : MonoBehaviour
{
    private static Sprite cachedCrescentSprite;

    private Vector2 direction;
    private float speed = 8.5f;
    private int damage = 1;
    private float lifetime = 2.6f;

    public static DarkSlashProjectile Spawn(Vector3 origin, Vector2 dir, float speed, int damage)
    {
        GameObject go = new GameObject("DarkSlashWave");
        go.transform.position = origin;

        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        go.transform.rotation = Quaternion.Euler(0f, 0f, angle);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetCrescentSprite();
        sr.sortingOrder = 6;
        sr.color = new Color(0.88f, 0.18f, 0.65f, 0.96f);

        CircleCollider2D col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.42f;

        Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;

        DarkSlashProjectile proj = go.AddComponent<DarkSlashProjectile>();
        proj.direction = dir.normalized;
        proj.speed = speed;
        proj.damage = damage;
        return proj;
    }

    private void Update()
    {
        transform.position += (Vector3)(direction * speed * Time.deltaTime);
        lifetime -= Time.deltaTime;
        if (lifetime <= 0f)
        {
            Destroy(gameObject);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            if (other.TryGetComponent<PlayerHealth>(out var hp))
                hp.ChangeHealth(-damage);

            if (other.TryGetComponent<PlayerMovement4>(out var pm))
                pm.Knockback(transform, 6.5f, 0.22f);

            Destroy(gameObject);
        }
        else if (!other.isTrigger && !other.CompareTag("Enemy") && other.gameObject.layer == 0)
        {
            // Chạm tường / vật cản tĩnh
            Destroy(gameObject);
        }
    }

    private static Sprite GetCrescentSprite()
    {
        if (cachedCrescentSprite != null) return cachedCrescentSprite;

        int size = 40;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;

        Vector2 cOuter = new Vector2(18f, 20f);
        Vector2 cInner = new Vector2(11f, 20f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dOut = Vector2.Distance(new Vector2(x, y), cOuter);
                float dIn = Vector2.Distance(new Vector2(x, y), cInner);

                if (dOut <= 17f && dIn >= 12.5f && x >= 15)
                {
                    float core = Mathf.Clamp01(1f - Mathf.Abs(dOut - 15f) / 3.5f);
                    Color c = Color.Lerp(new Color(0.55f, 0.08f, 0.45f, 0.92f), new Color(1f, 0.82f, 0.95f, 1f), core);
                    tex.SetPixel(x, y, c);
                }
                else
                {
                    tex.SetPixel(x, y, Color.clear);
                }
            }
        }

        tex.Apply();
        cachedCrescentSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 28f);
        return cachedCrescentSprite;
    }
}
