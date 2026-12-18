using System.Collections;
using UnityEngine;

/// <summary>
/// Quản lý hiệu ứng Bị Băng Giá (Frostbite) và làm chậm trên Mặt Đất Đóng Băng (Frozen Ground) cho người chơi.
/// - Dính từ 2 chiêu trở lên của Ice King -> hiện hoạt ảnh effect.png quanh người,
///   người chơi xanh nhạt đi, bị làm chậm nhẹ và tự hết sau 7 giây.
/// - Đứng trên Frozen Ground -> chỉ làm chậm, không mất máu.
/// </summary>
public class PlayerFrostEffect : MonoBehaviour
{
    public float frostbiteDuration = 7.0f;
    public float frostbiteSpeedMultiplier = 0.72f;
    public float frozenGroundSpeedMultiplier = 0.58f;

    private int frostHitStacks = 0;
    private float stackDecayTimer = 0f;
    private float frostbiteTimer = 0f;
    private int frozenGroundOverlapCount = 0;

    private SpriteRenderer playerSr;
    private PlayerHealth playerHealth;

    private GameObject effectOverlayObj;
    private SpriteRenderer effectOverlaySr;
    private Sprite[] effectFrames;
    private float effectAnimTimer = 0f;
    private int effectFrameIdx = 0;

    public bool IsFrostbitten => frostbiteTimer > 0f;

    public static PlayerFrostEffect GetOrAttach(GameObject playerObj)
    {
        if (playerObj == null) return null;
        PlayerFrostEffect eff = playerObj.GetComponent<PlayerFrostEffect>();
        if (eff == null) eff = playerObj.AddComponent<PlayerFrostEffect>();
        return eff;
    }

    public static void RegisterIceKingHit(GameObject playerObj)
    {
        PlayerFrostEffect eff = GetOrAttach(playerObj);
        if (eff != null) eff.OnHitByIceKingSkill();
    }

    public static float GetSpeedMultiplier(GameObject playerObj)
    {
        if (playerObj == null) return 1f;
        PlayerFrostEffect eff = playerObj.GetComponent<PlayerFrostEffect>();
        return eff != null ? eff.ComputeSpeedMultiplier() : 1f;
    }

    private void Awake()
    {
        playerSr = GetComponent<SpriteRenderer>();
        if (playerSr == null) playerSr = GetComponentInChildren<SpriteRenderer>();
        playerHealth = GetComponent<PlayerHealth>();
    }

    public void OnHitByIceKingSkill()
    {
        frostHitStacks++;
        stackDecayTimer = 8.0f;

        // Dính từ 2 chiêu trở lên của Ice King -> kích hoạt hiệu ứng Bị Băng Giá trong 7 giây!
        if (frostHitStacks >= 2)
        {
            bool newlyApplied = !IsFrostbitten;
            frostbiteTimer = frostbiteDuration;
            EnsureEffectOverlay();
            if (effectOverlayObj != null) effectOverlayObj.SetActive(true);

            if (newlyApplied && SaveLoadManager.Instance != null)
            {
                SaveLoadManager.Instance.ShowToast("Bạn bị Băng Giá! Tốc độ di chuyển giảm trong 7 giây.", new Color(0.55f, 0.90f, 1f, 1f));
            }
        }
    }

    public void SetOnFrozenGround(bool onGround)
    {
        frozenGroundOverlapCount = Mathf.Max(0, frozenGroundOverlapCount + (onGround ? 1 : -1));
    }

    public float ComputeSpeedMultiplier()
    {
        float mult = 1f;
        if (IsFrostbitten) mult = Mathf.Min(mult, frostbiteSpeedMultiplier);
        if (frozenGroundOverlapCount > 0) mult = Mathf.Min(mult, frozenGroundSpeedMultiplier);
        return mult;
    }

    private void Update()
    {
        // Giảm dần stack nếu chưa đủ 2 đòn và lâu không bị trúng nữa
        if (!IsFrostbitten && frostHitStacks > 0)
        {
            stackDecayTimer -= Time.deltaTime;
            if (stackDecayTimer <= 0f) frostHitStacks = 0;
        }

        if (IsFrostbitten)
        {
            frostbiteTimer -= Time.deltaTime;

            // Chạy hoạt ảnh effect.png xoay quanh chân/người Finn
            if (effectOverlayObj != null && effectOverlaySr != null && effectFrames != null && effectFrames.Length > 0)
            {
                effectAnimTimer += Time.deltaTime;
                if (effectAnimTimer >= 1f / 14f)
                {
                    effectAnimTimer = 0f;
                    effectFrameIdx = (effectFrameIdx + 1) % effectFrames.Length;
                    effectOverlaySr.sprite = effectFrames[effectFrameIdx];
                }
            }

            if (frostbiteTimer <= 0f)
            {
                EndFrostbite();
            }
        }
    }

    private void LateUpdate()
    {
        // Nhuộm xanh nhạt người Finn khi bị Băng Giá (nhưng không đè lúc đang nhấp nháy đỏ / I-frames)
        if (playerSr == null) return;
        if (IsFrostbitten && (playerHealth == null || !playerHealth.IsInvincible))
        {
            playerSr.color = new Color(0.68f, 0.90f, 1f, 1f);
        }
    }

    private void EndFrostbite()
    {
        frostbiteTimer = 0f;
        frostHitStacks = 0;

        if (effectOverlayObj != null) effectOverlayObj.SetActive(false);
        if (playerSr != null && (playerHealth == null || !playerHealth.IsInvincible))
        {
            playerSr.color = Color.white;
        }
    }

    private void EnsureEffectOverlay()
    {
        if (effectOverlayObj != null) return;

        effectFrames = IceKingSkillVFX.LoadGrid96("TowerBosses/skill iceking/effect", 44f);

        effectOverlayObj = new GameObject("PlayerFrostEffectVFX");
        effectOverlayObj.transform.SetParent(transform, false);
        effectOverlayObj.transform.localPosition = new Vector3(0f, 0.15f, 0f);
        effectOverlayObj.transform.localScale = Vector3.one * 0.95f;

        effectOverlaySr = effectOverlayObj.AddComponent<SpriteRenderer>();
        effectOverlaySr.sortingOrder = (playerSr != null ? playerSr.sortingOrder + 2 : 6);
        effectOverlaySr.color = new Color(0.85f, 0.96f, 1f, 0.92f);
        if (effectFrames != null && effectFrames.Length > 0)
        {
            effectOverlaySr.sprite = effectFrames[0];
        }
    }
}
