using System.Collections;
using UnityEngine;

/// <summary>
/// Chiêu thức mới 1 của Dark Finn (Phase 2):
/// DỊCH CHUYỂN BÓNG TỐI (Shadow Blink) — Xoáy người tan xuống vũng bóng tối -> trồi lên phía sau lưng Finn -> chém bất ngờ!
/// </summary>
public class BossShadowBlinkState : EnemyBaseState
{
    private Enemy_Boss boss;
    private Coroutine blinkCoroutine;

    public BossShadowBlinkState(EnemyBase enemy, EnemyStateMachine stateMachine) : base(enemy, stateMachine)
    {
        boss = (Enemy_Boss)enemy;
    }

    public override void Enter()
    {
        boss.hasSuperArmor = true;
        boss.isInvulnerable = true;
        boss.shadowBlinkCooldownTimer = boss.shadowBlinkCooldown;
        enemy.StopMoving();

        blinkCoroutine = boss.StartCoroutine(ShadowBlinkRoutine());
    }

    private IEnumerator ShadowBlinkRoutine()
    {
        Sprite[] vanishFrames = boss.GetPhase2Sprites("Vanish");
        Sprite[] emergeFrames = boss.GetPhase2Sprites("Emerge");

        bool hadAnim = enemy.anim != null && enemy.anim.enabled;
        if (enemy.anim != null) enemy.anim.enabled = false;

        Collider2D[] cols = boss.GetComponentsInChildren<Collider2D>();

        // 1. Xoáy người tan biến thành vũng bóng tối
        if (vanishFrames != null && vanishFrames.Length > 0 && boss.SpriteRenderer != null)
        {
            for (int i = 0; i < vanishFrames.Length; i++)
            {
                boss.SpriteRenderer.sprite = vanishFrames[i];
                yield return new WaitForSeconds(0.045f);
            }
        }

        // Ẩn hình & tắt va chạm trong lúc dịch chuyển ngầm
        if (boss.SpriteRenderer != null) boss.SpriteRenderer.enabled = false;
        foreach (var c in cols) c.enabled = false;

        yield return new WaitForSeconds(0.32f);

        // 2. Chọn vị trí xuất hiện bất ngờ ngay cạnh/sau lưng người chơi (kiểm tra không vướng tường)
        if (enemy.player != null)
        {
            Vector2[] candidateOffsets =
            {
                new Vector2(-2.1f, 0f),
                new Vector2(2.1f, 0f),
                new Vector2(0f, 2.0f),
                new Vector2(0f, -2.0f)
            };

            Vector3 chosenPos = boss.transform.position;
            foreach (var off in candidateOffsets)
            {
                Vector2 testPos = (Vector2)enemy.player.position + off;
                Collider2D wall = Physics2D.OverlapCircle(testPos, 0.5f, enemy.obstacleLayer);
                if (wall == null || wall.isTrigger)
                {
                    chosenPos = new Vector3(testPos.x, testPos.y, boss.transform.position.z);
                    break;
                }
            }

            boss.transform.position = chosenPos;
            enemy.CheckFlip(enemy.player.position.x - boss.transform.position.x);
        }

        // 3. Trồi từ vũng bóng tối dưới đất lên
        if (boss.SpriteRenderer != null) boss.SpriteRenderer.enabled = true;
        foreach (var c in cols) c.enabled = true;

        if (emergeFrames != null && emergeFrames.Length > 0 && boss.SpriteRenderer != null)
        {
            for (int i = 0; i < emergeFrames.Length; i++)
            {
                boss.SpriteRenderer.sprite = emergeFrames[i];
                yield return new WaitForSeconds(0.05f);
            }
        }

        if (enemy.anim != null && hadAnim) enemy.anim.enabled = true;
        boss.isInvulnerable = false;
        boss.hasSuperArmor = false;
        blinkCoroutine = null;

        // Lập tức vung kiếm chém bất ngờ!
        stateMachine.ChangeState(boss.AttackState);
    }

    public override void Exit()
    {
        if (blinkCoroutine != null)
        {
            boss.StopCoroutine(blinkCoroutine);
            blinkCoroutine = null;
        }
        if (boss.SpriteRenderer != null) boss.SpriteRenderer.enabled = true;
        foreach (var c in boss.GetComponentsInChildren<Collider2D>()) c.enabled = true;
        if (enemy.anim != null) enemy.anim.enabled = true;
        boss.isInvulnerable = false;
        boss.hasSuperArmor = false;
    }
}
