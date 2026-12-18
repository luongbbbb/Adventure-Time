using System.Collections;
using UnityEngine;

/// <summary>
/// Trạng thái chuyển Phase 2 của Dark Finn:
/// Gục xuống chống kiếm -> Nói "Ngươi khá lắm, ta sẽ tung hết sức!" -> Đứng bật dậy tụ lực & hồi đầy 100% cây máu!
/// </summary>
public class BossPhase2TransitionState : EnemyBaseState
{
    private Enemy_Boss boss;
    private Coroutine transitionCoroutine;

    public BossPhase2TransitionState(EnemyBase enemy, EnemyStateMachine stateMachine) : base(enemy, stateMachine)
    {
        boss = (Enemy_Boss)enemy;
    }

    public override void Enter()
    {
        boss.hasTriggeredPhase2 = true;
        boss.isInvulnerable = true;
        boss.hasSuperArmor = true;
        enemy.StopMoving();

        transitionCoroutine = boss.StartCoroutine(Phase2CutsceneRoutine());
    }

    private IEnumerator Phase2CutsceneRoutine()
    {
        Sprite[] kneelFrames = boss.GetPhase2Sprites("Kneel");
        Sprite[] roarFrames  = boss.GetPhase2Sprites("Roar");

        bool hadAnim = enemy.anim != null && enemy.anim.enabled;
        if (enemy.anim != null) enemy.anim.enabled = false;

        // 1. Gục xuống / Khuỵu gối chống kiếm
        if (kneelFrames != null && kneelFrames.Length > 0 && boss.SpriteRenderer != null)
        {
            boss.SpriteRenderer.color = new Color(0.85f, 0.78f, 0.92f, 1f);
            for (int i = 0; i < kneelFrames.Length; i++)
            {
                boss.SpriteRenderer.sprite = kneelFrames[i];
                yield return new WaitForSeconds(0.10f);
            }
        }

        // 2. Hiện thoại kinh điển của Dark Finn
        if (BossHealthBarUI.Instance != null)
        {
            BossHealthBarUI.Instance.ShowBossDialogue(
                "DARK FINN",
                "\"Ngươi khá lắm, ta sẽ tung hết sức!\"",
                2.2f);
        }

        // Giữ tư thế gục xuống run nhẹ trong lúc nói câu thoại
        Vector3 basePos = boss.transform.position;
        float talkTime = 2.4f;
        float t = 0f;
        while (t < talkTime)
        {
            t += Time.deltaTime;
            float shake = Mathf.Sin(t * 35f) * 0.04f;
            boss.transform.position = basePos + new Vector3(shake, 0f, 0f);
            yield return null;
        }
        boss.transform.position = basePos;

        // 3. Đứng bật dậy giơ 2 tay lên trời tụ sức mạnh + Hồi đầy lại 100% cây máu Phase 2 (70 HP)!
        boss.isEnraged = true;
        int targetMaxHp = 70;
        if (boss.Health != null) boss.Health.maxHealth = targetMaxHp;
        float roarTotal = (roarFrames != null && roarFrames.Length > 0) ? roarFrames.Length * 0.09f : 1.4f;
        float elapsed = 0f;

        if (boss.SpriteRenderer != null)
        {
            boss.SpriteRenderer.color = new Color(1f, 0.45f, 0.65f, 1f);
        }

        while (elapsed < roarTotal)
        {
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / roarTotal);

            if (roarFrames != null && roarFrames.Length > 0 && boss.SpriteRenderer != null)
            {
                int idx = Mathf.Clamp(Mathf.FloorToInt(p * roarFrames.Length), 0, roarFrames.Length - 1);
                boss.SpriteRenderer.sprite = roarFrames[idx];
            }

            // Hồi mượt cây máu từ 1 lên đầy 100%
            if (boss.Health != null)
            {
                boss.Health.currentHealth = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(1f, targetMaxHp, p)), 1, targetMaxHp);
            }

            float auraShake = Mathf.Sin(elapsed * 45f) * 0.06f * (1f - p * 0.5f);
            boss.transform.position = basePos + new Vector3(auraShake, 0f, 0f);
            yield return null;
        }

        boss.transform.position = basePos;
        if (boss.Health != null) boss.Health.currentHealth = targetMaxHp;

        // 4. Bật lại Animator & cường hóa toàn bộ chỉ số + mở khóa 2 chiêu Phase 2
        if (enemy.anim != null && hadAnim) enemy.anim.enabled = true;

        enemy.moveSpeed = Mathf.Max(enemy.moveSpeed * 1.35f, 3.2f);
        enemy.attackCooldown = 1.45f;
        boss.dashCooldown = 4.5f;
        boss.dashCooldownTimer = 1.8f;
        boss.shadowWaveCooldownTimer = 1.2f;
        boss.shadowBlinkCooldownTimer = 3.5f;

        boss.isInvulnerable = false;
        boss.hasSuperArmor = false;
        transitionCoroutine = null;

        stateMachine.ChangeState(boss.ChaseState);
    }

    public override void Exit()
    {
        if (transitionCoroutine != null)
        {
            boss.StopCoroutine(transitionCoroutine);
            transitionCoroutine = null;
        }
        if (enemy.anim != null) enemy.anim.enabled = true;
        boss.isInvulnerable = false;
        boss.hasSuperArmor = false;
    }
}
