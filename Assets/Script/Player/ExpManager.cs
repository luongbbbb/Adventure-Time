using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using UnityEngine.SceneManagement;

public class ExpManager : MonoBehaviour
{
    public int level;
    public int currentExp;
    public int expToLevel = 10;
    public float expGrowthMultiplier = 1.22f;
    public Slider expSlider;
    public TMP_Text currentLevelText;

    public static event Action<int> OnLevelUp;

    public static int GetCurrentPlayerLevel()
    {
        ExpManager exp = FindObjectOfType<ExpManager>();
        return exp != null ? exp.level : 0;
    }

    public void Start()
    {
        // Đảm bảo hệ số tăng EXP chuẩn Souls-like 1.22
        expGrowthMultiplier = 1.22f;

        // Hỗ trợ khi mở test trực tiếp từ màn Rpg1 hoặc Tháp Băng trong Unity Editor
        string sceneName = SceneManager.GetActiveScene().name.ToLower();
        if (sceneName.Contains("rpg1") && level == 0)
        {
            level = 4;
            expToLevel = 22;
            currentExp = 0;
        }
        else if (sceneName.Contains("icetower") && level == 0)
        {
            level = 10;
            expToLevel = 73;
            currentExp = 0;
        }

        UpdateUI();
    }

    private void Update()
    {
        // Bấm Enter để nhận thêm 5 EXP (test)
        if (Input.GetKeyDown(KeyCode.Return))
        {
            GainExperience(5);
        }

        // Bấm L để tăng ngay 1 Cấp (Level Up)
        if (Input.GetKeyDown(KeyCode.L))
        {
            LevelUp();
            UpdateUI();
        }
    }

    private void OnEnable()
    {
        Enemy_Health.OnMonsterDefeated += GainExperience;
    }

    private void OnDisable()
    {
        Enemy_Health.OnMonsterDefeated -= GainExperience;
    }

    public void GainExperience(int amount)
    {
        currentExp += amount;
        while (currentExp >= expToLevel)
        {
            LevelUp();
        }
        UpdateUI();
    }

    private void LevelUp()
    {
        level++;
        currentExp -= expToLevel;
        if (currentExp < 0) currentExp = 0;
        expToLevel = Mathf.RoundToInt(expToLevel * expGrowthMultiplier);
        OnLevelUp?.Invoke(1);
    }

    public void UpdateUI()
    {
        if (expSlider != null)
        {
            expSlider.maxValue = expToLevel;
            expSlider.value = currentExp;
        }

        if (currentLevelText != null)
        {
            currentLevelText.text = "Level: " + level;
        }
    }
}
