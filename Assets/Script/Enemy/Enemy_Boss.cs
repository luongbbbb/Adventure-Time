using System;
using System.Collections.Generic;
using UnityEngine;

public class Enemy_Boss : EnemyBase
{
    public BossIdleState IdleState { get; private set; }
    public BossChaseState ChaseState { get; private set; }
    public BossAttackState AttackState { get; private set; }
    public BossDashState DashState { get; private set; }
    public BossEnrageState EnrageState { get; private set; }

    // Các trạng thái Phase 2 đặc trưng của Dark Finn (dựa trên darkfinn.png)
    public BossPhase2TransitionState Phase2TransitionState { get; private set; }
    public BossShadowBlinkState ShadowBlinkState { get; private set; }
    public BossShadowWaveState ShadowWaveState { get; private set; }

    [Header("Boss Special Mechanics")]
    public float dashCooldown = 8f;
    [HideInInspector] public float dashCooldownTimer = 0f;
    public float dashMinDistance = 3.5f;
    public float dashMaxDistance = 8f;
    public float dashSpeedMultiplier = 2.8f;

    [Header("Dark Finn Phase 2 Skills")]
    public bool useCustomController = false;
    public bool isDarkFinn = true;
    public float shadowBlinkCooldown = 7.0f;
    [HideInInspector] public float shadowBlinkCooldownTimer = 0f;
    public float shadowWaveCooldown = 5.5f;
    [HideInInspector] public float shadowWaveCooldownTimer = 0f;

    [Header("Phase 2 Enrage (Cuồng nộ)")]
    public float enrageHealthPercent = 0.5f; // Dùng cho Ice King; Dark Finn chuyển Phase 2 khi hết cây máu Phase 1
    public bool hasTriggeredPhase2 { get; set; } = false;
    public bool isEnraged { get; set; } = false;
    public bool hasSuperArmor { get; set; } = false;
    public bool isInvulnerable { get; set; } = false;

    public Enemy_Health Health { get; private set; }
    public Enemy_Combat Combat { get; private set; }
    public SpriteRenderer SpriteRenderer { get; private set; }

    private static readonly Dictionary<string, Sprite[]> phase2SpriteCache = new Dictionary<string, Sprite[]>();

    protected override void Awake()
    {
        base.Awake();

        // Tự động phân biệt Dark Finn vs các Boss khác (Marauder, Marceline, Ice King)
        string lowerName = gameObject.name.ToLower();
        isDarkFinn = !useCustomController
                     && GetComponent<IceTowerBossController>() == null
                     && !lowerName.Contains("ice")
                     && !lowerName.Contains("marauder")
                     && !lowerName.Contains("marceline");

        if (moveSpeed <= 0) moveSpeed = 2.0f;
        if (attackRange <= 0) attackRange = 2.6f;
        if (playerDetectRange <= 0) playerDetectRange = 15f;
        if (attackCooldown <= 0) attackCooldown = 3.0f;
        if (obstacleCheckDistance <= 0) obstacleCheckDistance = 1.2f;
        if (obstacleCheckRadius <= 0) obstacleCheckRadius = 0.45f;

        if (detectionPoint == null)
        {
            Transform t = transform.Find("detectionPoint");
            detectionPoint = t != null ? t : transform;
        }

        if (attackPoint == null)
        {
            Transform t = transform.Find("attackPoint");
            attackPoint = t != null ? t : transform;
        }

        if (playerLayer.value == 0)
        {
            playerLayer = LayerMask.GetMask("Player");
        }

        Health = GetComponent<Enemy_Health>();
        Combat = GetComponent<Enemy_Combat>();
        SpriteRenderer = GetComponent<SpriteRenderer>();

        IdleState = new BossIdleState(this, StateMachine);
        ChaseState = new BossChaseState(this, StateMachine);
        AttackState = new BossAttackState(this, StateMachine);
        DashState = new BossDashState(this, StateMachine);
        EnrageState = new BossEnrageState(this, StateMachine);

        Phase2TransitionState = new BossPhase2TransitionState(this, StateMachine);
        ShadowBlinkState = new BossShadowBlinkState(this, StateMachine);
        ShadowWaveState = new BossShadowWaveState(this, StateMachine);
    }

    private void Start()
    {
        if (useCustomController) return;
        dashCooldownTimer = 3f;
        shadowBlinkCooldownTimer = 4f;
        shadowWaveCooldownTimer = 2f;
        StateMachine.Initialize(IdleState);
    }

    protected override void Update()
    {
        if (useCustomController) return;
        base.Update();

        if (dashCooldownTimer > 0) dashCooldownTimer -= Time.deltaTime;
        if (shadowBlinkCooldownTimer > 0) shadowBlinkCooldownTimer -= Time.deltaTime;
        if (shadowWaveCooldownTimer > 0) shadowWaveCooldownTimer -= Time.deltaTime;

        // Ice King vẫn kích hoạt Enrage khi <= 50% máu;
        // Dark Finn giữ nguyên Phase 1 và chỉ kích hoạt Phase 2 (gục xuống + thoại + hồi đầy máu) khi hết cây máu Phase 1!
        if (!isDarkFinn && !isEnraged && Health != null && Health.currentHealth <= (Health.maxHealth * enrageHealthPercent) && Health.currentHealth > 0)
        {
            StateMachine.ChangeState(EnrageState);
        }
    }

    protected override void FixedUpdate()
    {
        if (useCustomController) return;
        base.FixedUpdate();
    }

    public void TriggerDarkFinnPhase2()
    {
        if (hasTriggeredPhase2) return;
        StateMachine.ChangeState(Phase2TransitionState);
    }

    /// <summary>
    /// Nạp & cache tự động các frame động tác Phase 2 của Dark Finn từ Assets/Resources/DarkFinnPhase2/
    /// </summary>
    public Sprite[] GetPhase2Sprites(string folderName)
    {
        if (phase2SpriteCache.TryGetValue(folderName, out Sprite[] cached))
            return cached;

        Texture2D[] textures = Resources.LoadAll<Texture2D>("DarkFinnPhase2/" + folderName);
        if (textures == null || textures.Length == 0)
            return Array.Empty<Sprite>();

        Array.Sort(textures, (a, b) => string.Compare(a.name, b.name, StringComparison.Ordinal));
        Sprite[] sprites = new Sprite[textures.Length];
        for (int i = 0; i < textures.Length; i++)
        {
            textures[i].filterMode = FilterMode.Point;
            sprites[i] = Sprite.Create(
                textures[i],
                new Rect(0, 0, textures[i].width, textures[i].height),
                new Vector2(0.5f, 0.25f),
                36f);
        }

        phase2SpriteCache[folderName] = sprites;
        return sprites;
    }

    public void FinishAttack()
    {
        if (CheckPlayerDetected())
            StateMachine.ChangeState(ChaseState);
        else
            StateMachine.ChangeState(IdleState);
    }

    public void ChangeState(int stateCode)
    {
        FinishAttack();
    }

    public void Attack()
    {
        if (Combat != null)
        {
            Combat.Attack();
        }
    }
}
