using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.SceneManagement;

public class SkillTreeManager : MonoBehaviour
{
    public SkillSlot[] skillSlots;
    public TMP_Text pointsText;
    public int availablePoints = 1;

    [Header("Cấu hình khi vào thẳng màn Boss (Test trực tiếp)")]
    [Tooltip("Số điểm kỹ năng cấp sẵn cho nhân vật nếu vào thẳng màn 2 (Lv.4) mà chưa qua màn 1")]
    public int defaultPointsForRpg1 = 5;
    [Tooltip("Số điểm kỹ năng cấp sẵn nếu test trực tiếp trong Tháp Băng (Lv.10)")]
    public int defaultPointsForTower = 11;

    [Tooltip("Phím tắt để thêm 1 điểm kỹ năng bất cứ lúc nào (dành cho test game)")]
    public KeyCode addSkillPointKey = KeyCode.P;

    private void OnEnable()
    {
        SkillSlot.OnAbilityPointSpent += HandleAbilityPointsSpent;
        SkillSlot.OnSkillMaxed += HandleSkillMaxed;
        ExpManager.OnLevelUp += UpdateAbilitiyPoints;
    }

    private void OnDisable()
    {
        SkillSlot.OnAbilityPointSpent -= HandleAbilityPointsSpent;
        SkillSlot.OnSkillMaxed -= HandleSkillMaxed;
        ExpManager.OnLevelUp -= UpdateAbilitiyPoints;
    }

    private void Start()
    {
        // Tự động kiểm tra: Nếu test trực tiếp ở màn Boss mà chưa nâng kỹ năng nào
        bool hasInvestedAnySkill = false;
        if (skillSlots != null)
        {
            foreach (var s in skillSlots)
            {
                if (s != null && s.currentLevel > 0) { hasInvestedAnySkill = true; break; }
            }
        }

        string sceneName = SceneManager.GetActiveScene().name.ToLower();
        if (!hasInvestedAnySkill && sceneName.Contains("rpg1") && availablePoints <= 1)
        {
            availablePoints = defaultPointsForRpg1;
            Debug.Log($"[SkillTreeManager] Phát hiện vào thẳng màn {sceneName}! Tự động cấp {defaultPointsForRpg1} điểm kỹ năng khởi đầu.");
        }
        else if (!hasInvestedAnySkill && sceneName.Contains("icetower") && availablePoints <= 1)
        {
            availablePoints = defaultPointsForTower;
            Debug.Log($"[SkillTreeManager] Phát hiện vào thẳng Tháp Băng ({sceneName})! Tự động cấp {defaultPointsForTower} điểm kỹ năng khởi đầu.");
        }

        foreach (SkillSlot slot in skillSlots)
        {
            if (slot != null && slot.skillButton != null)
            {
                // Đảm bảo nút Sword Slash luôn mở khóa (isUnlocked = true)
                if (slot.skillSO != null && slot.skillSO.skillName == "Sword Slash")
                {
                    slot.isUnlocked = true;
                    slot.Unlock();
                }

                slot.skillButton.onClick.AddListener(() => CheckAvailablePoints(slot));
            }
        }

        UpdateAbilitiyPoints(0);
    }

    private void Update()
    {
        // Bấm phím P để nhận thêm điểm kỹ năng nhanh (hữu ích khi test ở màn Boss)
        if (Input.GetKeyDown(addSkillPointKey))
        {
            UpdateAbilitiyPoints(1);
            Debug.Log($"[SkillTreeManager] Đã thêm 1 điểm kỹ năng! Tổng điểm hiện có: {availablePoints}");
        }
    }

    private void CheckAvailablePoints(SkillSlot slot)
    {
        if (slot == null) return;

        if (availablePoints > 0)
        {
            slot.TryUpgradeSkill();   
        }
    }

    private void HandleAbilityPointsSpent(SkillSlot skillSlot)
    {
        if (availablePoints > 0)
        {
            UpdateAbilitiyPoints(-1);
        }
    }

    private void HandleSkillMaxed(SkillSlot skillSlot)
    {
        foreach (SkillSlot slot in skillSlots)
        {
            if (slot != null && !slot.isUnlocked && slot.CanUnlockSkill())
            {
               slot.Unlock();
            }
        }
    }

    public void UpdateAbilitiyPoints(int amount)
    {
        availablePoints += amount;
        if (availablePoints < 0) availablePoints = 0;

        if (pointsText != null)
        {
            pointsText.text = "Skill Points: " + availablePoints;
        }
    }
}
