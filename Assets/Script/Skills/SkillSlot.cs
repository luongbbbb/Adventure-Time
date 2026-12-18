using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

public class SkillSlot : MonoBehaviour
{
    public List<SkillSlot> prerequisiteSkillSlots;
    public SkillSO skillSO;

    public int currentLevel;
    public bool isUnlocked;

    public Image skillIcon;
    public TMP_Text skillLevelText;
    public Button skillButton;

    public static event Action<SkillSlot> OnAbilityPointSpent;
    public static event Action<SkillSlot> OnSkillMaxed;

    private void Start()
    {
        // Kỹ năng Sword Slash luôn mở khóa sẵn để người chơi có thể nâng điểm mở kiếm ngay
        if (skillSO != null && skillSO.skillName == "Sword Slash")
        {
            isUnlocked = true;
        }

        UpdateUI();
    }

    private void OnValidate()
    {
        if (skillSO != null && skillLevelText != null)
        {
            UpdateUI();
        }
    }

    public void TryUpgradeSkill()
    {
        if (skillSO == null) return;

        // Nếu là Sword Slash thì tự động đảm bảo isUnlocked = true
        if (skillSO.skillName == "Sword Slash")
        {
            isUnlocked = true;
        }

        if (isUnlocked && currentLevel < skillSO.maxLevel)
        {
            OnAbilityPointSpent?.Invoke(this);
            currentLevel++;
            UpdateUI();
            if (currentLevel >= skillSO.maxLevel)
            {
                OnSkillMaxed?.Invoke(this);
            }
        }
    }

    public bool CanUnlockSkill()
    {
        // Sword Slash luôn có thể mở khóa
        if (skillSO != null && skillSO.skillName == "Sword Slash")
        {
            return true;
        }

        if (prerequisiteSkillSlots == null || prerequisiteSkillSlots.Count == 0)
        {
            return true;
        }

        foreach (SkillSlot slot in prerequisiteSkillSlots)
        {
            if (slot == null) continue;
            if (!slot.isUnlocked || slot.skillSO == null || slot.currentLevel < slot.skillSO.maxLevel)
            {
                return false;
            }
        }

        return true;
    }

    public void Unlock()
    {
        isUnlocked = true;
        UpdateUI();
    }

    public void UpdateUI()
    {
        if (skillSO == null) return;

        if (skillIcon != null && skillSO.skillIcon != null)
        {
            skillIcon.sprite = skillSO.skillIcon;
        }

        if (isUnlocked)
        {
            if (skillButton != null) skillButton.interactable = true;
            if (skillLevelText != null) skillLevelText.text = currentLevel.ToString() + "/" + skillSO.maxLevel.ToString();
            if (skillIcon != null) skillIcon.color = Color.white;
        }
        else
        {
            if (skillButton != null) skillButton.interactable = false;
            if (skillLevelText != null) skillLevelText.text = "Locked";
            if (skillIcon != null) skillIcon.color = Color.grey;
        }
    }
}
