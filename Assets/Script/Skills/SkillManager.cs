using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SkillManager : MonoBehaviour
{
    public PLayer_Combat combat;

    private void Awake()
    {
        EnsureCombatReference();
    }

    private void Start()
    {
        EnsureCombatReference();
    }

    private void OnEnable()
    {
        SkillSlot.OnAbilityPointSpent += HandleAbilityPointSpent;
    }

    private void OnDisable()
    {
        SkillSlot.OnAbilityPointSpent -= HandleAbilityPointSpent;
    }

    public void EnsureCombatReference()
    {
        if (combat == null)
        {
            // 1. Tìm qua Tag Player (ngay cả khi script combat đang bị disabled)
            GameObject playerObj = GameObject.FindWithTag("Player");
            if (playerObj != null)
            {
                combat = playerObj.GetComponent<PLayer_Combat>();
            }

            // 2. Tìm qua PlayerMovement4 (luôn luôn active trên Player)
            if (combat == null)
            {
                PlayerMovement4 pm = FindObjectOfType<PlayerMovement4>();
                if (pm != null)
                {
                    combat = pm.GetComponent<PLayer_Combat>();
                }
            }

            // 3. Tìm toàn bộ object trong scene (kể cả inactive / disabled component)
            if (combat == null)
            {
                PLayer_Combat[] allCombats = Resources.FindObjectsOfTypeAll<PLayer_Combat>();
                foreach (var c in allCombats)
                {
                    if (c != null && c.gameObject != null && c.gameObject.scene.isLoaded)
                    {
                        combat = c;
                        break;
                    }
                }
            }
        }
    }

    private void HandleAbilityPointSpent(SkillSlot slot)
    {
        if (slot == null || slot.skillSO == null) return;

        EnsureCombatReference();
        string skillName = slot.skillSO.skillName;

        switch (skillName)
        {
            case "Max Health Boost":
                if (StatManager.Instance != null)
                {
                    StatManager.Instance.UpdateMaxHealth(4);
                    Debug.Log("[SkillManager] Đã tăng +4 Máu tối đa (Max HP)!");
                }
                break;

            case "Sword Slash":
                EnsureCombatReference();
                if (combat != null)
                {
                    combat.enabled = true;
                    Debug.Log("<color=green>[SkillManager] ĐÃ MỞ KHÓA SWORD SLASH THÀNH CÔNG! Bấm K, J, Space hoặc Chuột Trái để chém kiếm.</color>");
                }
                else
                {
                    Debug.LogError("[SkillManager] Không tìm thấy PLayer_Combat trên Player để mở khóa!");
                }
                break;

            case "Max Damage Boost":
                if (StatManager.Instance != null)
                {
                    StatManager.Instance.UpdateDamage(1);
                    Debug.Log("[SkillManager] Đã tăng 1 Sát thương (Damage)!");
                }
                break;

            case "Max Speed Boost":
                if (StatManager.Instance != null)
                {
                    StatManager.Instance.UpdateMoveSpeed(0.5f);
                    Debug.Log("[SkillManager] Đã tăng +0.5 Tốc độ chạy (Move Speed)!");
                }
                break;

            default:
                Debug.LogWarning("[SkillManager] Chưa định nghĩa hiệu ứng cho kỹ năng: " + skillName);
                break;
        }
    }
}
