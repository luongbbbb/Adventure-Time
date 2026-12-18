using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum TowerBossType
{
    MarauderLeader, // Tầng 1 - Người khổng lồ râu vàng (Scale to gấp đôi Finn)
    Marceline,      // Tầng 2 - Công chúa Ma Cà Rồng (2 Phase -> Biến hình Dơi Quỷ)
    IceKingTower    // Tầng 3 - Ice King (Phase 1 Bay -> Phase 2 Mặc Giáp Băng Procedural Animation)
}

/// <summary>
/// Bộ điều khiển AI & Chiêu thức chuyên biệt cho 3 Boss Tháp Băng.
/// Tự động nạp Sprite từ Assets/Resources/TowerBosses/ và phối hợp chặt với Enemy_Boss, Enemy_Health và BossHealthBarUI.
/// </summary>
public class IceTowerBossController : MonoBehaviour
{
    public TowerBossType bossType = TowerBossType.MarauderLeader;
    public int phase2MaxHealth = 130;

    [Header("FSM States (Máy Trạng Thái Hữu Hạn)")]
    public string currentFsmStateName;
    public EnemyStateMachine StateMachine { get; private set; }
    public TowerBossIdleState IdleState { get; private set; }
    public TowerBossChaseState ChaseState { get; private set; }
    public TowerBossSkillState SkillState { get; private set; }
    public TowerBossPhase2State Phase2State { get; private set; }
    public float LastKnownDistance { get; set; }
    public bool IsActing => isActing;
    public bool IsActionReady => actionCooldown <= 0f;

    private Enemy_Boss bossRef;
    private Enemy_Health health;
    private Rigidbody2D rb;
    private SpriteRenderer sr;
    private Transform player;

    private bool isActing = false;
    private bool inPhase2 = false;
    private bool facingRight = true;
    private Vector3 baseScale;
    private float actionCooldown = 1.2f;
    private float animTimer = 0f;
    private int animFrame = 0;
    private float breathTimer = 0f;
    private int skillRotationIndex = 0;

    // Bộ đếm combo riêng cho Ice King (2x Fast Spell -> 1x Slow Spell, xoay vòng 3 Fast Spells + Frozen Ground)
    private int iceFastSpellCycle = 0;
    private int iceFastUsedSinceSlow = 0;
    private int iceComboCycle = 0;

    private static readonly string[] IceFastSpellPaths =
    {
        "TowerBosses/skill iceking/fast spell/ice_lance_96x96",
        "TowerBosses/skill iceking/fast spell/ice_wave_96x96",
        "TowerBosses/skill iceking/fast spell/frost_breath_96x96"
    };

    private static readonly Dictionary<string, Sprite[]> spriteCache = new Dictionary<string, Sprite[]>();

    private void Awake()
    {
        bossRef = GetComponent<Enemy_Boss>();
        health = GetComponent<Enemy_Health>();
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();

        if (bossRef != null)
        {
            bossRef.useCustomController = true;
            bossRef.isDarkFinn = false;
            bossRef.hasSuperArmor = false;
        }

        StateMachine = (bossRef != null && bossRef.StateMachine != null) ? bossRef.StateMachine : new EnemyStateMachine();
        IdleState = new TowerBossIdleState(bossRef, StateMachine, this);
        ChaseState = new TowerBossChaseState(bossRef, StateMachine, this);
        SkillState = new TowerBossSkillState(bossRef, StateMachine, this);
        Phase2State = new TowerBossPhase2State(bossRef, StateMachine, this);
    }

    private void Start()
    {
        baseScale = transform.localScale;
        if (baseScale.x < 0) baseScale.x = Mathf.Abs(baseScale.x);

        // Khởi tạo sprite đầu tiên
        Sprite[] idle = GetCurrentIdleFrames();
        if (sr != null && idle.Length > 0) sr.sprite = idle[0];

        if (StateMachine.CurrentState == null)
        {
            StateMachine.Initialize(IdleState);
        }
    }

    /// <summary>
    /// Được Enemy_Health gọi khi máu Phase 1 tụt <= 0 đối với Boss có 2 Phase (Marceline & Ice King Tower)
    /// </summary>
    public bool TryTriggerPhase2()
    {
        if (inPhase2) return false;
        if (bossType == TowerBossType.MarauderLeader) return false; // Tầng 1 chỉ có 1 Phase

        inPhase2 = true;
        StateMachine.ChangeState(Phase2State);
        return true;
    }

    private void Update()
    {
        if (health != null && health.currentHealth <= 0 && (inPhase2 || bossType == TowerBossType.MarauderLeader))
            return;

        if (player == null)
        {
            GameObject pObj = GameObject.FindWithTag("Player");
            if (pObj != null) player = pObj.transform;
        }

        if (StateMachine != null && StateMachine.CurrentState != null)
        {
            currentFsmStateName = StateMachine.CurrentState.GetType().Name;
            if (bossRef != null) bossRef.currentFsmState = currentFsmStateName;
            StateMachine.CurrentState.LogicUpdate();
        }
    }

    private void FixedUpdate()
    {
        if (StateMachine != null && StateMachine.CurrentState != null)
        {
            StateMachine.CurrentState.PhysicsUpdate();
        }
    }

    // --- Các phương thức điều phối cho 4 State của FSM ---
    public void TickCooldownAndProceduralMotion()
    {
        if (bossType == TowerBossType.IceKingTower && inPhase2)
        {
            ApplyIceArmorProceduralMotion(rb != null ? rb.velocity : Vector2.zero);
        }
        if (actionCooldown > 0f) actionCooldown -= Time.deltaTime;
    }

    public bool TryDetectPlayer(out float dist)
    {
        dist = 999f;
        if (player == null) return false;
        dist = Vector2.Distance(transform.position, player.position);
        float detectRange = bossRef != null ? bossRef.playerDetectRange : 15f;
        return dist <= detectRange;
    }

    public void StopVelocityAndPlayIdle()
    {
        PlayLoopAnim(GetCurrentIdleFrames(), 8f);
        if (rb != null) rb.velocity = Vector2.zero;
    }

    public void ChaseTowardsPlayer(float dist)
    {
        if (player == null) return;
        FaceTowards(player.position.x);

        float moveSpeed = bossRef != null ? bossRef.moveSpeed : 2.2f;
        Vector2 dir = ((Vector2)player.position - (Vector2)transform.position).normalized;
        if (dist > 1.8f && rb != null)
        {
            rb.velocity = dir * moveSpeed;
            PlayLoopAnim(GetCurrentWalkFrames(), 9f);
        }
        else
        {
            if (rb != null) rb.velocity = Vector2.zero;
            PlayLoopAnim(GetCurrentIdleFrames(), 8f);
        }
    }

    public void BeginNextSkillFromState(float dist)
    {
        ExecuteNextSkill(dist);
    }

    public void BeginPhase2TransformFromState()
    {
        StopAllCoroutines();
        StartCoroutine(Phase2TransformRoutine());
    }

    private void ExecuteNextSkill(float dist)
    {
        skillRotationIndex++;

        if (bossType == TowerBossType.MarauderLeader)
        {
            // Tầng 1: Xen kẽ Nhảy Dậm Địa Chấn và Húc Vai Khổng Lồ
            if (skillRotationIndex % 2 == 0)
                StartCoroutine(MarauderJumpSlamRoutine());
            else
                StartCoroutine(MarauderChargeRoutine());
        }
        else if (bossType == TowerBossType.Marceline)
        {
            if (!inPhase2)
            {
                // Phase 1: Rìu Đàn Trảm -> Khúc Nhạc Ma Quái (Nốt Nhạc) -> Lướt Bóng
                int mod = skillRotationIndex % 3;
                if (mod == 1) StartCoroutine(MarcelineGuitarSlashRoutine());
                else if (mod == 2) StartCoroutine(MarcelineMusicBarrageRoutine());
                else StartCoroutine(MarcelineDashRoutine());
            }
            else
            {
                // Phase 2 (Dơi Quỷ): Xoáy Lốc Cào -> Nhào Lộn Vồ Mồi -> Tiếng Thét Cầu Năng Lượng
                int mod = skillRotationIndex % 3;
                if (mod == 1) StartCoroutine(MarcelineBatSpinRoutine());
                else if (mod == 2) StartCoroutine(MarcelineBatSwoopRoutine());
                else StartCoroutine(MarcelineBatScreechRoutine());
            }
        }
        else if (bossType == TowerBossType.IceKingTower)
        {
            if (!inPhase2)
            {
                // Phase 1 Ice King:
                // Luôn dùng 2 lần Fast Spell (thay phiên 3 chiêu: Ice Lance -> Ice Wave -> Frost Breath)
                // rồi dùng Slow Spell (Frost Ring cảnh báo -> ngẫu nhiên Cold Flame / Frost Nova / Permafrost),
                // xen kẽ Frozen Ground (không cảnh báo, đoán qua cử động tụ lực của Ice King)!
                if (iceFastUsedSinceSlow >= 2)
                {
                    iceFastUsedSinceSlow = 0;
                    iceComboCycle++;
                    if (iceComboCycle % 3 == 0)
                        StartCoroutine(IceKingFrozenGroundRoutine());
                    else
                        StartCoroutine(IceKingSlowSpellRoutine());
                }
                else
                {
                    StartCoroutine(IceKingFastSpellRoutine());
                }
            }
            else
            {
                // Phase 2 GIÁP BĂNG KHỔNG LỒ:
                // Kết hợp Jump Spell (dư chấn cột băng mọc từ bé đến lớn hình tròn), Chém Đại Kiếm Băng,
                // Lướt Phá Băng, cùng vòng lặp 2x Fast Spell -> Slow Spell & Frozen Ground!
                if (iceFastUsedSinceSlow >= 2)
                {
                    iceFastUsedSinceSlow = 0;
                    iceComboCycle++;
                    if (iceComboCycle % 2 == 0)
                        StartCoroutine(IceKingFrozenGroundRoutine());
                    else
                        StartCoroutine(IceKingSlowSpellRoutine());
                }
                else if (dist <= 3.6f && skillRotationIndex % 2 == 1)
                {
                    StartCoroutine(IceArmorSwordSlashRoutine());
                }
                else
                {
                    int mod = skillRotationIndex % 4;
                    if (mod == 0) StartCoroutine(IceArmorJumpSlamRoutine());       // Jump Spell: Cột băng mọc từ bé -> lớn hình tròn!
                    else if (mod == 1) StartCoroutine(IceKingFastSpellRoutine());  // Fast Spell luân phiên 3 chiêu
                    else if (mod == 2) StartCoroutine(IceArmorSwordSlashRoutine()); // Chém Đại Kiếm Băng
                    else StartCoroutine(IceArmorGlacierChargeRoutine());           // Lướt Phá Băng dư ảnh
                }
            }
        }
    }

    // =========================================================================
    // TẦNG 1: MARAUDER LEADER (KHỔNG LỒ RÂU VÀNG)
    // =========================================================================
    private IEnumerator MarauderChargeRoutine()
    {
        isActing = true;
        if (bossRef != null) bossRef.hasSuperArmor = true;
        if (rb != null) rb.velocity = Vector2.zero;

        // Nạp lực nhấp nháy vàng
        if (sr != null) sr.color = new Color(1f, 0.9f, 0.55f, 1f);
        yield return new WaitForSeconds(0.32f);
        if (sr != null) sr.color = Color.white;

        Vector2 dir = player != null ? ((Vector2)player.position - (Vector2)transform.position).normalized : Vector2.right;
        FaceTowards(transform.position.x + dir.x);

        Sprite[] atkFrames = LoadSprites("TowerBosses/Marauder/Attack", 34f);
        float dur = 0.65f;
        float t = 0f;
        bool hitPlayer = false;

        while (t < dur)
        {
            t += Time.deltaTime;
            if (rb != null) rb.velocity = dir * 8.2f;
            if (atkFrames.Length > 0 && sr != null)
                sr.sprite = atkFrames[Mathf.FloorToInt(t * 14f) % atkFrames.Length];

            if (!hitPlayer && TryHitPlayerInRadius(transform.position, 2.2f, 4, 8f))
                hitPlayer = true;

            yield return null;
        }

        if (rb != null) rb.velocity = Vector2.zero;
        if (bossRef != null) bossRef.hasSuperArmor = false;
        actionCooldown = 1.6f;
        isActing = false;
    }

    private IEnumerator MarauderJumpSlamRoutine()
    {
        isActing = true;
        if (bossRef != null) bossRef.hasSuperArmor = true;
        if (rb != null) rb.velocity = Vector2.zero;

        Sprite[] jumpFrames = LoadSprites("TowerBosses/Marauder/JumpSlam", 34f);
        Vector3 startPos = transform.position;
        Vector3 targetPos = player != null ? player.position : startPos;
        // Giới hạn tầm nhảy tối đa 5.5 ô
        Vector3 delta = targetPos - startPos;
        if (delta.magnitude > 5.5f) targetPos = startPos + delta.normalized * 5.5f;

        float dur = 0.95f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / dur);
            float arc = Mathf.Sin(p * Mathf.PI) * 2.6f;
            transform.position = Vector3.Lerp(startPos, targetPos, p) + new Vector3(0f, arc, 0f);

            if (jumpFrames.Length > 0 && sr != null)
            {
                int idx = Mathf.Clamp(Mathf.FloorToInt(p * jumpFrames.Length), 0, jumpFrames.Length - 1);
                sr.sprite = jumpFrames[idx];
            }
            yield return null;
        }

        // Nện xuống đất: gây sát thương cận chiến (5 DMG) + phóng 6 sóng địa chấn vàng xung quanh (3 DMG)
        TryHitPlayerInRadius(transform.position, 2.7f, 5, 9f);
        for (int i = 0; i < 6; i++)
        {
            float rad = (i * 60f) * Mathf.Deg2Rad;
            Vector2 d = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            BossMagicProjectile.Spawn(transform.position, d, 6.2f, 3, new Color(1f, 0.85f, 0.25f, 1f), null, 1.15f);
        }

        yield return new WaitForSeconds(0.35f);
        if (bossRef != null) bossRef.hasSuperArmor = false;
        actionCooldown = 2.0f;
        isActing = false;
    }

    // =========================================================================
    // TẦNG 2: MARCELINE — PHASE 1 (CÔNG CHÚA MA CÀ RỒNG)
    // =========================================================================
    private IEnumerator MarcelineGuitarSlashRoutine()
    {
        isActing = true;
        if (rb != null) rb.velocity = Vector2.zero;
        Sprite[] frames = LoadSprites("TowerBosses/Marceline/P1_GuitarSlash", 28f);
        bool didHit = false;

        for (int i = 0; i < frames.Length; i++)
        {
            if (sr != null) sr.sprite = frames[i];
            if (!didHit && i >= frames.Length / 2)
            {
                didHit = true;
                TryHitPlayerInRadius(transform.position, 2.4f, 4, 6f);
            }
            yield return new WaitForSeconds(0.06f);
        }

        actionCooldown = 1.25f;
        isActing = false;
    }

    private IEnumerator MarcelineMusicBarrageRoutine()
    {
        isActing = true;
        if (rb != null) rb.velocity = Vector2.zero;
        Sprite[] playFrames = LoadSprites("TowerBosses/Marceline/P1_GuitarPlay", 28f);
        Sprite[] noteSprites = LoadSprites("TowerBosses/Marceline/MusicNote", 24f);

        bool fired = false;
        for (int i = 0; i < playFrames.Length; i++)
        {
            if (sr != null) sr.sprite = playFrames[i];
            if (!fired && i >= playFrames.Length / 2)
            {
                fired = true;
                Vector2 baseDir = player != null ? ((Vector2)player.position - (Vector2)transform.position).normalized : Vector2.right;
                float[] angles = { -32f, -16f, 0f, 16f, 32f };
                for (int k = 0; k < angles.Length; k++)
                {
                    Sprite noteSp = noteSprites.Length > 0 ? noteSprites[k % noteSprites.Length] : null;
                    BossMagicProjectile.Spawn(transform.position, Rotate(baseDir, angles[k]), 7.4f, 3, Color.white, noteSp, 1.3f, 180f);
                }
            }
            yield return new WaitForSeconds(0.075f);
        }

        actionCooldown = 1.55f;
        isActing = false;
    }

    private IEnumerator MarcelineDashRoutine()
    {
        isActing = true;
        Sprite[] dashFrames = LoadSprites("TowerBosses/Marceline/P1_Dash", 28f);
        Vector2 dir = player != null ? ((Vector2)player.position - (Vector2)transform.position).normalized : Vector2.right;
        FaceTowards(transform.position.x + dir.x);

        float t = 0f;
        bool hit = false;
        while (t < 0.45f)
        {
            t += Time.deltaTime;
            if (rb != null) rb.velocity = dir * 10f;
            if (dashFrames.Length > 0 && sr != null)
                sr.sprite = dashFrames[Mathf.FloorToInt(t * 14f) % dashFrames.Length];
            if (!hit && TryHitPlayerInRadius(transform.position, 1.8f, 3, 5f)) hit = true;
            yield return null;
        }

        if (rb != null) rb.velocity = Vector2.zero;
        actionCooldown = 1.2f;
        isActing = false;
    }

    // =========================================================================
    // TẦNG 2: MARCELINE — PHASE 2 (DƠI QUỶ KHỔNG LỒ)
    // =========================================================================
    private IEnumerator MarcelineBatSpinRoutine()
    {
        isActing = true;
        if (bossRef != null) bossRef.hasSuperArmor = true;
        Sprite[] frames = LoadSprites("TowerBosses/Marceline/P2_SpinSlash", 36f);
        Vector2 dir = player != null ? ((Vector2)player.position - (Vector2)transform.position).normalized : Vector2.right;
        bool hit = false;

        for (int i = 0; i < frames.Length; i++)
        {
            if (sr != null) sr.sprite = frames[i];
            if (rb != null) rb.velocity = (i >= 4 && i <= 8) ? dir * 7.5f : Vector2.zero;
            if (!hit && i >= 5 && i <= 8 && TryHitPlayerInRadius(transform.position, 2.7f, 5, 7.5f))
                hit = true;
            yield return new WaitForSeconds(0.06f);
        }

        if (rb != null) rb.velocity = Vector2.zero;
        if (bossRef != null) bossRef.hasSuperArmor = false;
        actionCooldown = 1.3f;
        isActing = false;
    }

    private IEnumerator MarcelineBatSwoopRoutine()
    {
        isActing = true;
        if (bossRef != null) bossRef.hasSuperArmor = true;
        Sprite[] frames = LoadSprites("TowerBosses/Marceline/P2_BatSwoop", 36f);
        Vector2 dir = player != null ? ((Vector2)player.position - (Vector2)transform.position).normalized : Vector2.right;
        FaceTowards(transform.position.x + dir.x);

        bool hit = false;
        for (int i = 0; i < frames.Length; i++)
        {
            if (sr != null) sr.sprite = frames[i];
            if (rb != null) rb.velocity = dir * 10.5f;
            if (!hit && TryHitPlayerInRadius(transform.position, 2.3f, 5, 7f)) hit = true;
            yield return new WaitForSeconds(0.065f);
        }

        if (rb != null) rb.velocity = Vector2.zero;
        if (bossRef != null) bossRef.hasSuperArmor = false;
        actionCooldown = 1.25f;
        isActing = false;
    }

    private IEnumerator MarcelineBatScreechRoutine()
    {
        isActing = true;
        if (bossRef != null) bossRef.hasSuperArmor = true;
        if (rb != null) rb.velocity = Vector2.zero;
        Sprite[] frames = LoadSprites("TowerBosses/Marceline/P2_BatScreech", 36f);
        Sprite[] orbSprites = LoadSprites("TowerBosses/Marceline/EnergyOrb", 28f);

        bool fired = false;
        for (int i = 0; i < frames.Length; i++)
        {
            if (sr != null) sr.sprite = frames[i];
            if (!fired && i >= 4)
            {
                fired = true;
                Vector2 baseDir = player != null ? ((Vector2)player.position - (Vector2)transform.position).normalized : Vector2.right;
                float[] angles = { -45f, -30f, -15f, 0f, 15f, 30f, 45f };
                for (int k = 0; k < angles.Length; k++)
                {
                    Sprite orb = orbSprites.Length > 0 ? orbSprites[k % orbSprites.Length] : null;
                    BossMagicProjectile.Spawn(transform.position, Rotate(baseDir, angles[k]), 8.0f, 3, Color.white, orb, 1.1f);
                }
            }
            yield return new WaitForSeconds(0.075f);
        }

        if (bossRef != null) bossRef.hasSuperArmor = false;
        actionCooldown = 1.6f;
        isActing = false;
    }

    // =========================================================================
    // TẦNG 3: ICE KING — BỘ KỸ NĂNG MỚI (FAST SPELL, SLOW SPELL, FROZEN GROUND)
    // =========================================================================
    private IEnumerator IceKingFastSpellRoutine()
    {
        isActing = true;
        if (rb != null) rb.velocity = Vector2.zero;
        if (player != null) FaceTowards(player.position.x);

        int spellIdx = iceFastSpellCycle % IceFastSpellPaths.Length;
        string sheetPath = IceFastSpellPaths[spellIdx];
        iceFastSpellCycle++;
        iceFastUsedSinceSlow++;

        Sprite[] castFrames = inPhase2
            ? LoadSprites("TowerBosses/IceKingArmor", 60f)
            : LoadSprites("GeneratedIceEnemies/IceKing/Attack", 36f);

        bool fired = false;
        int total = inPhase2 ? 6 : (castFrames.Length > 0 ? castFrames.Length : 8);

        for (int i = 0; i < total; i++)
        {
            if (castFrames.Length > 0 && sr != null)
                sr.sprite = castFrames[Mathf.Min(i, castFrames.Length - 1)];

            if (!fired && i >= total / 2)
            {
                fired = true;
                Vector2 baseDir = player != null
                    ? ((Vector2)player.position - (Vector2)transform.position).normalized
                    : (facingRight ? Vector2.right : Vector2.left);
                Vector3 origin = transform.position + new Vector3(0f, 0.7f, 0f);
                int fastDmg = inPhase2 ? 4 : 3;

                if (spellIdx == 0) // Ice Lance: 2 giáo băng tốc độ cao
                {
                    IceKingFastProjectile.Spawn(sheetPath, origin, baseDir, 10.5f, fastDmg, 1.2f, 1.5f);
                    yield return new WaitForSeconds(0.14f);
                    if (player != null) baseDir = ((Vector2)player.position - (Vector2)transform.position).normalized;
                    IceKingFastProjectile.Spawn(sheetPath, origin, baseDir, 10.8f, fastDmg, 1.2f, 1.5f);
                }
                else if (spellIdx == 1) // Ice Wave: Sóng băng 3 hướng hình quạt
                {
                    foreach (float ang in new[] { -20f, 0f, 20f })
                        IceKingFastProjectile.Spawn(sheetPath, origin, Rotate(baseDir, ang), 8.2f, fastDmg, 1.25f, 1.6f);
                }
                else // Frost Breath: Hơi thở băng giá tầm trung liên hoàn
                {
                    for (int k = 0; k < 3; k++)
                    {
                        float jitter = (k - 1) * 10f;
                        IceKingFastProjectile.Spawn(sheetPath, origin, Rotate(baseDir, jitter), 7.2f, fastDmg, 1.35f, 1.15f);
                        yield return new WaitForSeconds(0.08f);
                    }
                }
            }

            yield return new WaitForSeconds(0.055f);
        }

        actionCooldown = inPhase2 ? 1.15f : 1.3f;
        isActing = false;
    }

    private IEnumerator IceKingSlowSpellRoutine()
    {
        isActing = true;
        if (rb != null) rb.velocity = Vector2.zero;
        if (player != null) FaceTowards(player.position.x);

        // Ice King giơ tay tụ pháp lực gọi Frost Ring cảnh báo dưới chân người chơi
        Sprite[] castFrames = inPhase2
            ? LoadSprites("TowerBosses/IceKingArmor", 60f)
            : LoadSprites("GeneratedIceEnemies/IceKing/Attack", 36f);

        Vector3 targetPos = player != null ? player.position : transform.position;
        if (sr != null) sr.color = new Color(0.65f, 0.92f, 1f, 1f);

        // Hiện Frost Ring cảnh báo trước -> rồi ngẫu nhiên tung Cold Flame / Frost Nova / Permafrost (4 DMG)
        IceKingSlowSpellZone.SpawnAt(targetPos, damage: 4, warningDuration: 0.95f, blastRadius: 2.2f);

        if (inPhase2)
        {
            // Ở Phase 2 tạo thêm 1 vòng cảnh báo phụ lệch hướng để tăng áp lực né tránh
            Vector3 extraPos = targetPos + (Vector3)(UnityEngine.Random.insideUnitCircle.normalized * 3.2f);
            IceKingSlowSpellZone.SpawnAt(extraPos, damage: 4, warningDuration: 1.05f, blastRadius: 2.1f);
        }

        for (int i = 0; i < 6; i++)
        {
            if (castFrames.Length > 0 && sr != null)
                sr.sprite = castFrames[i % castFrames.Length];
            yield return new WaitForSeconds(0.08f);
        }

        if (sr != null) sr.color = Color.white;
        actionCooldown = inPhase2 ? 1.45f : 1.65f;
        isActing = false;
    }

    /// <summary>
    /// Frozen Ground: KHÔNG có vòng cảnh báo! Người chơi chỉ có thể đoán qua cử động tụ lực của Ice King
    /// (dừng lại, rung nhẹ & lóe xanh đậm 0.55s) -> trải băng làm chậm (KHÔNG gây mất máu).
    /// </summary>
    private IEnumerator IceKingFrozenGroundRoutine()
    {
        isActing = true;
        if (rb != null) rb.velocity = Vector2.zero;
        if (player != null) FaceTowards(player.position.x);

        // Cử động dự báo (telegraph bằng chính thân Ice King): hạ thấp + rung + lóe xanh đậm
        Vector3 basePos = transform.position;
        float tellDur = 0.55f;
        float t = 0f;
        while (t < tellDur)
        {
            t += Time.deltaTime;
            transform.position = basePos + new Vector3(Mathf.Sin(t * 50f) * 0.06f, -0.08f, 0f);
            if (sr != null) sr.color = Color.Lerp(Color.white, new Color(0.35f, 0.80f, 1f, 1f), Mathf.PingPong(t * 6f, 1f));
            yield return null;
        }
        transform.position = basePos;
        if (sr != null) sr.color = Color.white;

        // Trải vùng Frozen Ground ngay dưới chân Finn (không cảnh báo, chỉ làm chậm, không mất máu!)
        Vector3 groundPos = player != null ? player.position : transform.position;
        IceKingFrozenGroundZone.SpawnAt(groundPos, duration: 4.8f);

        yield return new WaitForSeconds(0.25f);
        actionCooldown = 1.2f;
        isActing = false;
    }

    // =========================================================================
    // TẦNG 3: ICE KING — PHASE 2 BỘ GIÁP BĂNG KHỔNG LỒ (PROCEDURAL ANIMATION!)
    // Không cần sprite sheet đánh rời: dùng Squash & Stretch + Jump Arc + Tilt + Afterimage Trail + Shockwave!
    // =========================================================================
    private void ApplyIceArmorProceduralMotion(Vector2 vel)
    {
        breathTimer += Time.deltaTime * (vel.magnitude > 0.3f ? 7.5f : 3.2f);
        float sx = 1f + Mathf.Sin(breathTimer) * 0.045f;
        float sy = 1f - Mathf.Sin(breathTimer) * 0.045f;
        float dirSign = facingRight ? 1f : -1f;
        transform.localScale = new Vector3(baseScale.x * sx * dirSign, baseScale.y * sy, baseScale.z);

        float tilt = Mathf.Clamp(-vel.x * 1.8f, -8f, 8f);
        transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.Euler(0f, 0f, tilt), Time.deltaTime * 10f);
    }

    private IEnumerator IceArmorSwordSlashRoutine()
    {
        isActing = true;
        if (bossRef != null) bossRef.hasSuperArmor = true;
        if (rb != null) rb.velocity = Vector2.zero;

        if (player != null) FaceTowards(player.position.x);
        float dirSign = facingRight ? 1f : -1f;
        transform.rotation = Quaternion.identity;
        transform.localScale = new Vector3(baseScale.x * dirSign, baseScale.y, baseScale.z);

        Sprite[] slashFrames = LoadSprites("TowerBosses/IceKingArmorSlash", 60f);
        bool didHit = false;

        for (int i = 0; i < slashFrames.Length; i++)
        {
            if (sr != null) sr.sprite = slashFrames[i];

            // Khung hình 5 là khoảnh khắc Đại Kiếm Băng bổ mạnh xuống kèm vệt sáng lưỡi liềm băng!
            if (!didHit && i == 5)
            {
                didHit = true;
                Vector3 slashCenter = transform.position + new Vector3(dirSign * 2.1f, 0.8f, 0f);
                TryHitPlayerInRadius(slashCenter, 2.8f, 6, 9.5f);

                // Phóng kèm 3 luồng kiếm khí băng về phía trước (4 DMG)
                Vector2 baseDir = player != null
                    ? ((Vector2)player.position - (Vector2)transform.position).normalized
                    : new Vector2(dirSign, 0f);
                foreach (float ang in new[] { -18f, 0f, 18f })
                {
                    BossMagicProjectile.Spawn(slashCenter, Rotate(baseDir, ang), 8.6f, 4, new Color(0.55f, 0.94f, 1f, 1f), null, 1.3f);
                }
            }

            yield return new WaitForSeconds(i < 4 ? 0.075f : 0.055f);
        }

        // Trả lại sprite đứng Giáp Băng chuẩn
        Sprite[] idleArmor = LoadSprites("TowerBosses/IceKingArmor", 60f);
        if (idleArmor.Length > 0 && sr != null) sr.sprite = idleArmor[0];

        if (bossRef != null) bossRef.hasSuperArmor = false;
        actionCooldown = 1.4f;
        isActing = false;
    }

    private IEnumerator IceArmorJumpSlamRoutine()
    {
        isActing = true;
        if (bossRef != null) bossRef.hasSuperArmor = true;
        if (rb != null) rb.velocity = Vector2.zero;

        // 1. Nén người tụ lực (Squash)
        float dirSign = facingRight ? 1f : -1f;
        transform.localScale = new Vector3(baseScale.x * 1.22f * dirSign, baseScale.y * 0.78f, baseScale.z);
        if (sr != null) sr.color = new Color(0.75f, 0.96f, 1f, 1f);
        yield return new WaitForSeconds(0.28f);

        // 2. Nhảy vọt lên cao (Stretch) và lao tới vị trí Finn
        Vector3 startPos = transform.position;
        Vector3 targetPos = player != null ? player.position : startPos;
        Vector3 delta = targetPos - startPos;
        if (delta.magnitude > 6.5f) targetPos = startPos + delta.normalized * 6.5f;

        float dur = 0.72f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / dur);
            float height = Mathf.Sin(p * Mathf.PI) * 3.2f;
            transform.position = Vector3.Lerp(startPos, targetPos, p) + new Vector3(0f, height, 0f);
            transform.localScale = new Vector3(baseScale.x * 0.88f * dirSign, baseScale.y * 1.18f, baseScale.z);
            yield return null;
        }

        // 3. Nện mạnh xuống đất -> Dư chấn mọc 3 vòng tròn cột băng (glacier_spike_96x96) TỪ BÉ ĐẾN LỚN quanh người Ice King!
        transform.position = targetPos;
        transform.localScale = new Vector3(baseScale.x * 1.30f * dirSign, baseScale.y * 0.72f, baseScale.z);
        if (sr != null) sr.color = Color.white;
        if (TryHitPlayerInRadius(transform.position, 2.8f, 6, 7f) && player != null)
            PlayerFrostEffect.RegisterIceKingHit(player.gameObject);

        // Khởi chạy sóng dư chấn 3 vòng cột băng từ bé (0.78x) -> vừa (1.18x) -> khổng lồ (1.65x)
        StartCoroutine(SpawnExpandingGlacierRingsRoutine(transform.position));

        yield return new WaitForSeconds(0.45f);
        transform.localScale = new Vector3(baseScale.x * dirSign, baseScale.y, baseScale.z);
        if (bossRef != null) bossRef.hasSuperArmor = false;
        actionCooldown = 1.8f;
        isActing = false;
    }

    private IEnumerator SpawnExpandingGlacierRingsRoutine(Vector3 center)
    {
        // 3 vòng đồng tâm: bán kính tăng dần, kích thước cột băng mọc từ bé đến lớn!
        float[] radii  = { 2.4f, 4.4f, 6.5f };
        float[] scales = { 0.78f, 1.18f, 1.65f };
        int[]   counts = { 6, 8, 10 };

        for (int ring = 0; ring < radii.Length; ring++)
        {
            float r = radii[ring];
            float sc = scales[ring];
            int cnt = counts[ring];
            float angleOffset = ring * 15f;

            for (int i = 0; i < cnt; i++)
            {
                float rad = (angleOffset + i * (360f / cnt)) * Mathf.Deg2Rad;
                Vector3 spikePos = center + new Vector3(Mathf.Cos(rad) * r, Mathf.Sin(rad) * r, 0f);
                IceKingGlacierSpike.Spawn(spikePos, sc, damage: 6);
            }

            yield return new WaitForSeconds(0.18f);
        }
    }

    private IEnumerator IceArmorGlacierChargeRoutine()
    {
        isActing = true;
        if (bossRef != null) bossRef.hasSuperArmor = true;
        if (rb != null) rb.velocity = Vector2.zero;

        Vector2 dir = player != null ? ((Vector2)player.position - (Vector2)transform.position).normalized : Vector2.right;
        FaceTowards(transform.position.x + dir.x);
        float dirSign = facingRight ? 1f : -1f;

        // Nghiêng thân & phát sáng xanh băng trước khi lao
        transform.rotation = Quaternion.Euler(0f, 0f, -14f * dirSign);
        if (sr != null) sr.color = new Color(0.55f, 0.95f, 1f, 1f);
        yield return new WaitForSeconds(0.32f);

        float dur = 0.55f;
        float t = 0f;
        float ghostTimer = 0f;
        bool hit = false;

        while (t < dur)
        {
            t += Time.deltaTime;
            ghostTimer += Time.deltaTime;
            if (rb != null) rb.velocity = dir * 13.5f;

            // Tạo dư ảnh bóng ma xanh băng (Afterimage Ghost Trail) cực ngầu
            if (ghostTimer >= 0.07f)
            {
                ghostTimer = 0f;
                SpawnAfterimageGhost();
            }

            if (!hit && TryHitPlayerInRadius(transform.position, 2.5f, 6, 10f)) hit = true;
            yield return null;
        }

        if (rb != null) rb.velocity = Vector2.zero;
        transform.rotation = Quaternion.identity;
        if (sr != null) sr.color = Color.white;
        if (bossRef != null) bossRef.hasSuperArmor = false;
        actionCooldown = 1.5f;
        isActing = false;
    }

    private IEnumerator IceArmorBlizzardBarrageRoutine()
    {
        isActing = true;
        if (bossRef != null) bossRef.hasSuperArmor = true;
        if (rb != null) rb.velocity = Vector2.zero;

        Vector3 basePos = transform.position;
        if (sr != null) sr.color = new Color(0.65f, 0.95f, 1f, 1f);

        // Bắn 3 đợt cầu băng xoáy liên tiếp kèm rung thân tụ lực
        for (int wave = 0; wave < 3; wave++)
        {
            float baseAngle = wave * 18f;
            for (int k = 0; k < 6; k++)
            {
                float rad = (baseAngle + k * 60f) * Mathf.Deg2Rad;
                Vector2 d = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                BossMagicProjectile.Spawn(transform.position, d, 6.8f, 4, new Color(0.55f, 0.92f, 1f, 1f), null, 1.25f);
            }

            float wait = 0.35f;
            while (wait > 0f)
            {
                wait -= Time.deltaTime;
                transform.position = basePos + new Vector3(Mathf.Sin(Time.time * 55f) * 0.08f, 0f, 0f);
                yield return null;
            }
        }

        transform.position = basePos;
        if (sr != null) sr.color = Color.white;
        if (bossRef != null) bossRef.hasSuperArmor = false;
        actionCooldown = 1.85f;
        isActing = false;
    }

    private void SpawnAfterimageGhost()
    {
        if (sr == null || sr.sprite == null) return;
        GameObject ghost = new GameObject("IceArmorGhost");
        ghost.transform.position = transform.position;
        ghost.transform.rotation = transform.rotation;
        ghost.transform.localScale = transform.localScale;

        SpriteRenderer gsr = ghost.AddComponent<SpriteRenderer>();
        gsr.sprite = sr.sprite;
        gsr.color = new Color(0.35f, 0.88f, 1f, 0.55f);
        gsr.sortingOrder = sr.sortingOrder - 1;

        StartCoroutine(FadeAndDestroyGhost(gsr, 0.28f));
    }

    private IEnumerator FadeAndDestroyGhost(SpriteRenderer gsr, float dur)
    {
        float t = 0f;
        Color startC = gsr.color;
        while (t < dur && gsr != null)
        {
            t += Time.deltaTime;
            gsr.color = new Color(startC.r, startC.g, startC.b, Mathf.Lerp(startC.a, 0f, t / dur));
            yield return null;
        }
        if (gsr != null) Destroy(gsr.gameObject);
    }

    // =========================================================================
    // CHUYỂN PHASE 2 (MARCELINE -> DƠI QUỶ | ICE KING -> GIÁP BĂNG KHỔNG LỒ)
    // =========================================================================
    private IEnumerator Phase2TransformRoutine()
    {
        isActing = true;
        if (bossRef != null)
        {
            bossRef.hasTriggeredPhase2 = true;
            bossRef.isInvulnerable = true;
            bossRef.hasSuperArmor = true;
        }
        if (rb != null) rb.velocity = Vector2.zero;

        Vector3 basePos = transform.position;

        if (bossType == TowerBossType.Marceline)
        {
            if (BossHealthBarUI.Instance != null)
            {
                BossHealthBarUI.Instance.ShowBossDialogue(
                    "MARCELINE • VAMPIRE QUEEN",
                    "\"Đủ rồi! Hãy chiêm ngưỡng hình dạng thật của ta!\"",
                    2.0f);
            }

            // Phát trọn bộ 16 frame biến hình thành Dơi Quỷ!
            Sprite[] tfFrames = LoadSprites("TowerBosses/Marceline/Transform", 36f);
            if (health != null) health.maxHealth = phase2MaxHealth;

            for (int i = 0; i < tfFrames.Length; i++)
            {
                if (sr != null) sr.sprite = tfFrames[i];
                if (health != null)
                {
                    float p = (float)(i + 1) / Mathf.Max(1, tfFrames.Length);
                    health.currentHealth = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(1f, phase2MaxHealth, p)), 1, phase2MaxHealth);
                }
                yield return new WaitForSeconds(0.11f);
            }

            // Phóng to kích thước Dơi Quỷ uy nghi
            baseScale = Vector3.one * 1.45f;
            transform.localScale = new Vector3(baseScale.x * (facingRight ? 1f : -1f), baseScale.y, baseScale.z);
        }
        else if (bossType == TowerBossType.IceKingTower)
        {
            if (BossHealthBarUI.Instance != null)
            {
                BossHealthBarUI.Instance.ShowBossDialogue(
                    "ICE KING • VUA BĂNG GIÁ",
                    "\"Ngươi ép ta rồi đấy! Hỡi BỘ GIÁP BĂNG VĨNH CỬU, HÃY THỨC TỈNH!\"",
                    2.2f);
            }

            // Rung mạnh + phát sáng xanh băng trước khi mặc Giáp Băng
            float t = 0f;
            while (t < 1.6f)
            {
                t += Time.deltaTime;
                transform.position = basePos + new Vector3(Mathf.Sin(t * 48f) * 0.09f, 0f, 0f);
                if (sr != null) sr.color = Color.Lerp(Color.white, new Color(0.45f, 0.92f, 1f, 1f), Mathf.PingPong(t * 5f, 1f));
                yield return null;
            }
            transform.position = basePos;

            // Mặc Bộ Giáp Băng khổng lồ!
            Sprite[] armorSprites = LoadSprites("TowerBosses/IceKingArmor", 60f);
            if (armorSprites.Length > 0 && sr != null)
            {
                sr.sprite = armorSprites[0];
                sr.color = Color.white;
            }

            // Phóng lớn khổng lồ uy lực + hồi đầy 100% máu Phase 2
            baseScale = Vector3.one * 1.35f;
            transform.localScale = new Vector3(baseScale.x * (facingRight ? 1f : -1f), baseScale.y, baseScale.z);
            if (TryGetComponent<BoxCollider2D>(out var col))
            {
                col.size = new Vector2(2.4f, 2.8f);
                col.offset = new Vector2(0f, 1.4f);
            }

            if (health != null)
            {
                health.maxHealth = phase2MaxHealth;
                float ht = 0f;
                while (ht < 1.0f)
                {
                    ht += Time.deltaTime;
                    health.currentHealth = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(1f, phase2MaxHealth, ht / 1.0f)), 1, phase2MaxHealth);
                    yield return null;
                }
                health.currentHealth = phase2MaxHealth;
            }
        }

        if (bossRef != null)
        {
            bossRef.isEnraged = true;
            bossRef.moveSpeed = Mathf.Max(bossRef.moveSpeed * 1.25f, 2.8f);
            bossRef.isInvulnerable = false;
            bossRef.hasSuperArmor = false;
        }

        actionCooldown = 0.8f;
        isActing = false;
    }

    // =========================================================================
    // HELPERS
    // =========================================================================
    private bool TryHitPlayerInRadius(Vector3 center, float radius, int dmg, float knockForce)
    {
        if (player == null) return false;
        if (Vector2.Distance(center, player.position) <= radius)
        {
            if (player.TryGetComponent<PlayerHealth>(out var hp)) hp.ChangeHealth(-dmg);
            if (player.TryGetComponent<PlayerMovement4>(out var pm)) pm.Knockback(transform, knockForce, 0.25f);
            if (bossType == TowerBossType.IceKingTower)
            {
                PlayerFrostEffect.RegisterIceKingHit(player.gameObject);
            }
            return true;
        }
        return false;
    }

    private void FaceTowards(float targetX)
    {
        if (Mathf.Abs(targetX - transform.position.x) < 0.1f) return;
        facingRight = targetX >= transform.position.x;
        float dirSign = facingRight ? 1f : -1f;
        transform.localScale = new Vector3(baseScale.x * dirSign, baseScale.y, baseScale.z);
    }

    private void PlayLoopAnim(Sprite[] frames, float fps)
    {
        if (frames == null || frames.Length == 0 || sr == null) return;
        animTimer += Time.deltaTime;
        if (animTimer >= 1f / fps)
        {
            animTimer = 0f;
            animFrame = (animFrame + 1) % frames.Length;
            sr.sprite = frames[animFrame];
        }
    }

    private Sprite[] GetCurrentIdleFrames()
    {
        if (bossType == TowerBossType.MarauderLeader) return LoadSprites("TowerBosses/Marauder/Idle", 34f);
        if (bossType == TowerBossType.Marceline)
            return inPhase2 ? LoadSprites("TowerBosses/Marceline/P2_BatIdle", 36f) : LoadSprites("TowerBosses/Marceline/P1_Idle", 28f);
        return inPhase2 ? LoadSprites("TowerBosses/IceKingArmor", 60f) : LoadSprites("GeneratedIceEnemies/IceKing/Idle", 36f);
    }

    private Sprite[] GetCurrentWalkFrames()
    {
        if (bossType == TowerBossType.MarauderLeader) return LoadSprites("TowerBosses/Marauder/Walk", 34f);
        if (bossType == TowerBossType.Marceline)
            return inPhase2 ? LoadSprites("TowerBosses/Marceline/P2_BatFly", 36f) : LoadSprites("TowerBosses/Marceline/P1_Walk", 28f);
        return inPhase2 ? LoadSprites("TowerBosses/IceKingArmor", 60f) : LoadSprites("GeneratedIceEnemies/IceKing/Walk", 36f);
    }

    private static Sprite[] LoadSprites(string resourceFolder, float ppu)
    {
        string key = resourceFolder + "_" + ppu;
        if (spriteCache.TryGetValue(key, out Sprite[] cached)) return cached;

        Texture2D[] textures = Resources.LoadAll<Texture2D>(resourceFolder);
        if (textures == null || textures.Length == 0)
        {
            spriteCache[key] = Array.Empty<Sprite>();
            return spriteCache[key];
        }

        Array.Sort(textures, (a, b) => string.Compare(a.name, b.name, StringComparison.Ordinal));
        Sprite[] sprites = new Sprite[textures.Length];
        for (int i = 0; i < textures.Length; i++)
        {
            textures[i].filterMode = FilterMode.Point;
            sprites[i] = Sprite.Create(
                textures[i],
                new Rect(0, 0, textures[i].width, textures[i].height),
                new Vector2(0.5f, 0.08f),
                ppu);
        }

        spriteCache[key] = sprites;
        return sprites;
    }

    private Vector2 Rotate(Vector2 v, float degrees)
    {
        float r = degrees * Mathf.Deg2Rad;
        float c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }
}

// =========================================================================
// CÁC LỚP STATE FSM (KẾ THỪA EnemyBaseState) CHO 3 BOSS THÁP BĂNG
// =========================================================================
public class TowerBossIdleState : EnemyBaseState
{
    private readonly IceTowerBossController ctrl;

    public TowerBossIdleState(EnemyBase enemy, EnemyStateMachine stateMachine, IceTowerBossController ctrl)
        : base(enemy, stateMachine)
    {
        this.ctrl = ctrl;
    }

    public override void Enter()
    {
        ctrl.StopVelocityAndPlayIdle();
    }

    public override void LogicUpdate()
    {
        ctrl.TickCooldownAndProceduralMotion();
        ctrl.StopVelocityAndPlayIdle();

        if (ctrl.TryDetectPlayer(out _))
        {
            stateMachine.ChangeState(ctrl.ChaseState);
        }
    }
}

public class TowerBossChaseState : EnemyBaseState
{
    private readonly IceTowerBossController ctrl;

    public TowerBossChaseState(EnemyBase enemy, EnemyStateMachine stateMachine, IceTowerBossController ctrl)
        : base(enemy, stateMachine)
    {
        this.ctrl = ctrl;
    }

    public override void LogicUpdate()
    {
        ctrl.TickCooldownAndProceduralMotion();

        if (!ctrl.TryDetectPlayer(out float dist))
        {
            stateMachine.ChangeState(ctrl.IdleState);
            return;
        }

        if (ctrl.IsActionReady)
        {
            ctrl.LastKnownDistance = dist;
            stateMachine.ChangeState(ctrl.SkillState);
            return;
        }

        ctrl.ChaseTowardsPlayer(dist);
    }
}

public class TowerBossSkillState : EnemyBaseState
{
    private readonly IceTowerBossController ctrl;

    public TowerBossSkillState(EnemyBase enemy, EnemyStateMachine stateMachine, IceTowerBossController ctrl)
        : base(enemy, stateMachine)
    {
        this.ctrl = ctrl;
    }

    public override void Enter()
    {
        ctrl.BeginNextSkillFromState(ctrl.LastKnownDistance);
    }

    public override void LogicUpdate()
    {
        if (!ctrl.IsActing)
        {
            stateMachine.ChangeState(ctrl.ChaseState);
        }
    }
}

public class TowerBossPhase2State : EnemyBaseState
{
    private readonly IceTowerBossController ctrl;

    public TowerBossPhase2State(EnemyBase enemy, EnemyStateMachine stateMachine, IceTowerBossController ctrl)
        : base(enemy, stateMachine)
    {
        this.ctrl = ctrl;
    }

    public override void Enter()
    {
        ctrl.BeginPhase2TransformFromState();
    }

    public override void LogicUpdate()
    {
        if (!ctrl.IsActing)
        {
            stateMachine.ChangeState(ctrl.ChaseState);
        }
    }
}
