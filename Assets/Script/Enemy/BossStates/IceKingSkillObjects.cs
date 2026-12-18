using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bộ nạp & cắt lưới chuẩn 96x96 (5x5) cho toàn bộ bộ kỹ năng mới của Ice King
/// tại Assets/Resources/TowerBosses/skill iceking/
/// </summary>
public static class IceKingSkillVFX
{
    private static readonly Dictionary<string, Sprite[]> sheetCache = new Dictionary<string, Sprite[]>();

    public static Sprite[] LoadGrid96(string resourcePath, float ppu = 36f)
    {
        string key = resourcePath + "_" + ppu;
        if (sheetCache.TryGetValue(key, out Sprite[] cached))
            return cached;

        Texture2D tex = Resources.Load<Texture2D>(resourcePath);
        if (tex == null)
        {
            Debug.LogWarning($"[IceKingSkillVFX] Không tìm thấy sheet tại Resources/{resourcePath}");
            sheetCache[key] = new Sprite[0];
            return sheetCache[key];
        }

        tex.filterMode = FilterMode.Point;
        int cell = 96;
        int cols = tex.width / cell;
        int rows = tex.height / cell;

        List<Sprite> frames = new List<Sprite>();
        // Quét từ hàng trên cùng xuống hàng dưới cùng, trái sang phải
        for (int r = 0; r < rows; r++)
        {
            int py = tex.height - (r + 1) * cell;
            for (int c = 0; c < cols; c++)
            {
                int px = c * cell;
                // Chỉ lấy tối đa 22 frame đầu (tất cả sheet đều có 22-24 frame hình thật)
                if (r == rows - 1 && c >= 2) continue;

                Sprite sp = Sprite.Create(tex, new Rect(px, py, cell, cell), new Vector2(0.5f, 0.5f), ppu);
                frames.Add(sp);
            }
        }

        Sprite[] result = frames.ToArray();
        sheetCache[key] = result;
        return result;
    }
}

/// <summary>
/// 1. FAST SPELL: 3 chiêu nhanh luân phiên (Ice Lance, Ice Wave, Frost Breath)
/// </summary>
public class IceKingFastProjectile : MonoBehaviour
{
    private Sprite[] frames;
    private SpriteRenderer sr;
    private Vector2 dir;
    private float speed;
    private int damage;
    private float fps;
    private float lifetime;
    private float animTimer;
    private int frameIdx;
    private bool hitPlayer;

    public static void Spawn(string sheetPath, Vector3 origin, Vector2 direction, float speed, int damage, float scale = 1.15f, float lifetime = 1.6f)
    {
        GameObject go = new GameObject("IceKing_FastSpell");
        go.transform.position = origin;
        go.transform.localScale = Vector3.one * scale;

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        go.transform.rotation = Quaternion.Euler(0f, 0f, angle);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 8;

        CircleCollider2D col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.65f;

        Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;

        IceKingFastProjectile p = go.AddComponent<IceKingFastProjectile>();
        p.sr = sr;
        p.frames = IceKingSkillVFX.LoadGrid96(sheetPath, 38f);
        p.dir = direction.normalized;
        p.speed = speed;
        p.damage = damage;
        p.lifetime = lifetime;
        p.fps = 22f;

        if (p.frames.Length > 0) sr.sprite = p.frames[0];
    }

    private void Update()
    {
        transform.position += (Vector3)(dir * speed * Time.deltaTime);

        if (frames != null && frames.Length > 0 && sr != null)
        {
            animTimer += Time.deltaTime;
            if (animTimer >= 1f / fps)
            {
                animTimer = 0f;
                frameIdx = (frameIdx + 1) % frames.Length;
                sr.sprite = frames[frameIdx];
            }
        }

        lifetime -= Time.deltaTime;
        if (lifetime <= 0f) Destroy(gameObject);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!hitPlayer && other.CompareTag("Player"))
        {
            hitPlayer = true;
            if (other.TryGetComponent<PlayerHealth>(out var hp))
                hp.ChangeHealth(-damage);
            if (other.TryGetComponent<PlayerMovement4>(out var pm))
                pm.Knockback(transform, 5.5f, 0.2f);
            PlayerFrostEffect.RegisterIceKingHit(other.gameObject);
            Destroy(gameObject);
        }
        else if (!other.isTrigger && !other.CompareTag("Enemy") && other.gameObject.layer == 0)
        {
            Destroy(gameObject);
        }
    }
}

/// <summary>
/// 2. SLOW SPELL: Hiện Frost Ring cảnh báo dưới mặt đất trước -> rồi ngẫu nhiên tung Cold Flame / Frost Nova / Permafrost!
/// </summary>
public class IceKingSlowSpellZone : MonoBehaviour
{
    private static readonly string[] SlowSpellPaths =
    {
        "TowerBosses/skill iceking/slow spell/cold_flame_96x96",
        "TowerBosses/skill iceking/slow spell/frost_nova_96x96",
        "TowerBosses/skill iceking/slow spell/permafrost_96x96"
    };

    public static void SpawnAt(Vector3 targetPos, int damage = 2, float warningDuration = 0.95f, float blastRadius = 2.15f)
    {
        GameObject go = new GameObject("IceKing_SlowSpellZone");
        go.transform.position = targetPos;
        IceKingSlowSpellZone zone = go.AddComponent<IceKingSlowSpellZone>();
        zone.StartCoroutine(zone.RunSlowSpellRoutine(damage, warningDuration, blastRadius));
    }

    private IEnumerator RunSlowSpellRoutine(int damage, float warningDuration, float blastRadius)
    {
        SpriteRenderer sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 2;
        transform.localScale = Vector3.one * 1.45f;

        // GIAI ĐOẠN 1: Hiện Frost Ring cảnh báo dưới mặt đất!
        Sprite[] ringFrames = IceKingSkillVFX.LoadGrid96("TowerBosses/skill iceking/slow spell/frost_ring_96x96", 34f);
        float elapsed = 0f;
        while (elapsed < warningDuration)
        {
            elapsed += Time.deltaTime;
            if (ringFrames.Length > 0)
            {
                int idx = Mathf.Clamp(Mathf.FloorToInt((elapsed / warningDuration) * ringFrames.Length), 0, ringFrames.Length - 1);
                sr.sprite = ringFrames[idx];
            }
            yield return null;
        }

        // GIAI ĐOẠN 2: Ngẫu nhiên chọn 1 trong 3 đại chiêu: Cold Flame / Frost Nova / Permafrost
        string chosenPath = SlowSpellPaths[Random.Range(0, SlowSpellPaths.Length)];
        Sprite[] blastFrames = IceKingSkillVFX.LoadGrid96(chosenPath, 32f);
        sr.sortingOrder = 7;
        transform.localScale = Vector3.one * 1.65f;

        bool dealtDamage = false;
        int total = blastFrames.Length > 0 ? blastFrames.Length : 16;
        for (int i = 0; i < total; i++)
        {
            if (blastFrames.Length > 0) sr.sprite = blastFrames[i];

            // Gây sát thương ở khoảnh khắc bùng nổ (frame 4..10)
            if (!dealtDamage && i >= 4 && i <= 10)
            {
                GameObject pObj = GameObject.FindWithTag("Player");
                if (pObj != null && Vector2.Distance(transform.position, pObj.transform.position) <= blastRadius)
                {
                    dealtDamage = true;
                    if (pObj.TryGetComponent<PlayerHealth>(out var hp)) hp.ChangeHealth(-damage);
                    if (pObj.TryGetComponent<PlayerMovement4>(out var pm)) pm.Knockback(transform, 6.0f, 0.22f);
                    PlayerFrostEffect.RegisterIceKingHit(pObj);
                }
            }

            yield return new WaitForSeconds(0.048f);
        }

        Destroy(gameObject);
    }
}

/// <summary>
/// 3. FROZEN GROUND: KHÔNG có cảnh báo trước (người chơi đoán qua cử động tụ lực của Ice King).
/// CHỈ làm chậm tốc độ di chuyển của người chơi, KHÔNG gây mất máu!
/// </summary>
public class IceKingFrozenGroundZone : MonoBehaviour
{
    private Sprite[] frames;
    private SpriteRenderer sr;
    private float duration = 4.6f;
    private float animTimer = 0f;
    private int frameIdx = 0;
    private PlayerFrostEffect slowedPlayer;

    public static void SpawnAt(Vector3 targetPos, float duration = 4.6f)
    {
        GameObject go = new GameObject("IceKing_FrozenGround");
        go.transform.position = targetPos;
        go.transform.localScale = Vector3.one * 1.85f;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = -1; // Nằm sát mặt đất dưới chân nhân vật
        sr.color = new Color(0.85f, 0.96f, 1f, 0.92f);

        CircleCollider2D col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 1.25f;

        IceKingFrozenGroundZone fg = go.AddComponent<IceKingFrozenGroundZone>();
        fg.sr = sr;
        fg.duration = duration;
        fg.frames = IceKingSkillVFX.LoadGrid96("TowerBosses/skill iceking/slow spell/frozen_ground_96x96", 34f);
        if (fg.frames.Length > 0) sr.sprite = fg.frames[0];
    }

    private void Update()
    {
        if (frames != null && frames.Length > 0 && sr != null)
        {
            animTimer += Time.deltaTime;
            if (animTimer >= 1f / 12f)
            {
                animTimer = 0f;
                frameIdx = (frameIdx + 1) % frames.Length;
                sr.sprite = frames[frameIdx];
            }
        }

        duration -= Time.deltaTime;
        if (duration <= 0.6f && sr != null)
        {
            Color c = sr.color;
            c.a = Mathf.Clamp01(duration / 0.6f) * 0.92f;
            sr.color = c;
        }

        if (duration <= 0f)
        {
            ReleasePlayer();
            Destroy(gameObject);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        slowedPlayer = PlayerFrostEffect.GetOrAttach(other.gameObject);
        if (slowedPlayer != null) slowedPlayer.SetOnFrozenGround(true);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        ReleasePlayer();
    }

    private void OnDestroy()
    {
        ReleasePlayer();
    }

    private void ReleasePlayer()
    {
        if (slowedPlayer != null)
        {
            slowedPlayer.SetOnFrozenGround(false);
            slowedPlayer = null;
        }
    }
}

/// <summary>
/// 4. JUMP SPELL: Cột băng Glacier Spike mọc lên từ bé đến lớn theo hình tròn dư chấn quanh Ice King Armor!
/// </summary>
public class IceKingGlacierSpike : MonoBehaviour
{
    public static void Spawn(Vector3 pos, float scale, int damage = 2)
    {
        GameObject go = new GameObject("IceKing_GlacierSpike");
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * scale;

        IceKingGlacierSpike spike = go.AddComponent<IceKingGlacierSpike>();
        spike.StartCoroutine(spike.GrowAndShatterRoutine(scale, damage));
    }

    private IEnumerator GrowAndShatterRoutine(float scale, int damage)
    {
        SpriteRenderer sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 6;
        Sprite[] frames = IceKingSkillVFX.LoadGrid96("TowerBosses/skill iceking/Jump spell/glacier_spike_96x96", 36f);

        float hitRadius = 0.85f * scale;
        bool hitPlayer = false;
        int total = frames.Length > 0 ? frames.Length : 18;

        for (int i = 0; i < total; i++)
        {
            if (frames.Length > 0) sr.sprite = frames[i];

            if (!hitPlayer && i >= 3 && i <= 14)
            {
                GameObject pObj = GameObject.FindWithTag("Player");
                if (pObj != null && Vector2.Distance(transform.position, pObj.transform.position) <= hitRadius)
                {
                    hitPlayer = true;
                    if (pObj.TryGetComponent<PlayerHealth>(out var hp)) hp.ChangeHealth(-damage);
                    if (pObj.TryGetComponent<PlayerMovement4>(out var pm)) pm.Knockback(transform, 6.2f, 0.2f);
                    PlayerFrostEffect.RegisterIceKingHit(pObj);
                }
            }

            yield return new WaitForSeconds(0.045f);
        }

        Destroy(gameObject);
    }
}
