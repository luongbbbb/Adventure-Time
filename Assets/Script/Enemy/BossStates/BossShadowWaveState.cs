using System.Collections;
using UnityEngine;

/// <summary>
/// Chiêu thức mới 2 của Dark Finn (Phase 2):
/// KIẾM KHÍ HẮC ÁM (Dark Crescent Barrage) — Vung kiếm vòng cung lưỡi hái phóng ra 5 luồng kiếm khí tỏa hình quạt!
/// </summary>
public class BossShadowWaveState : EnemyBaseState
{
    private Enemy_Boss boss;
    private Coroutine waveCoroutine;

    public BossShadowWaveState(EnemyBase enemy, EnemyStateMachine stateMachine) : base(enemy, stateMachine)
    {
        boss = (Enemy_Boss)enemy;
    }

    public override void Enter()
    {
        boss.hasSuperArmor = true;
        boss.shadowWaveCooldownTimer = boss.shadowWaveCooldown;
        enemy.StopMoving();

        if (enemy.player != null)
        {
            enemy.CheckFlip(enemy.player.position.x - boss.transform.position.x);
        }

        waveCoroutine = boss.StartCoroutine(ShadowWaveRoutine());
    }

    private IEnumerator ShadowWaveRoutine()
    {
        Sprite[] slashFrames = boss.GetPhase2Sprites("CrescentSlash");
        bool hadAnim = enemy.anim != null && enemy.anim.enabled;
        if (enemy.anim != null) enemy.anim.enabled = false;

        bool fired = false;
        int totalFrames = (slashFrames != null && slashFrames.Length > 0) ? slashFrames.Length : 8;

        for (int i = 0; i < totalFrames; i++)
        {
            if (slashFrames != null && slashFrames.Length > 0 && boss.SpriteRenderer != null)
            {
                boss.SpriteRenderer.sprite = slashFrames[i];
            }

            // Phóng 5 luồng kiếm khí hắc ám ngay thời điểm vung lưỡi hái (khoảng 50% animation)
            if (!fired && i >= totalFrames / 2)
            {
                fired = true;
                FireFanProjectiles();
            }

            yield return new WaitForSeconds(0.065f);
        }

        if (enemy.anim != null && hadAnim) enemy.anim.enabled = true;
        boss.hasSuperArmor = false;
        waveCoroutine = null;

        stateMachine.ChangeState(boss.ChaseState);
    }

    private void FireFanProjectiles()
    {
        Vector2 baseDir = Vector2.right;
        if (enemy.player != null)
        {
            baseDir = ((Vector2)enemy.player.position - (Vector2)boss.transform.position).normalized;
        }

        Vector3 spawnOrigin = boss.attackPoint != null ? boss.attackPoint.position : boss.transform.position;
        float[] spreadAngles = { -34f, -17f, 0f, 17f, 34f };
        int dmg = 2; // Sát thương kiếm khí tầm xa chuẩn Souls-like (2 DMG/luồng)

        foreach (float angle in spreadAngles)
        {
            Vector2 dir = RotateVector(baseDir, angle);
            DarkSlashProjectile.Spawn(spawnOrigin, dir, 8.2f, dmg);
        }
    }

    private Vector2 RotateVector(Vector2 v, float degrees)
    {
        float rad = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);
        return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
    }

    public override void Exit()
    {
        if (waveCoroutine != null)
        {
            boss.StopCoroutine(waveCoroutine);
            waveCoroutine = null;
        }
        if (enemy.anim != null) enemy.anim.enabled = true;
        boss.hasSuperArmor = false;
    }
}
