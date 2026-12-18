using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class StatManager : MonoBehaviour
{
    [Header("HeartImage")]
    public Sprite EmtyHeart;
    public Sprite fullHeart;
    public Sprite Heart1;
    public Sprite Heart2;
    public Sprite Heart3;
    public Sprite Heart4;

    [Header("HeartUI")]
    public Image[] hearts;
    public Animator healthAnim;

    [Header("HealthCounter")]
    public float result;

    public static StatManager Instance;
    public StatsUI statsUI;
    public TMP_Text healthText;

    [Header("Combat Stats")]
    public int damage = 2;
    public float weaponRange = 1.2f;
    public float knockbackForce = 20f;
    public float knockbackTime = 0.15f;
    public float stunTime = 1f;

    [Header("Movement Stats")]
    public float moveSpeed = 5f;

    [Header("Health Stats")]
    public int maxHealth = 10;
    public int currentHealth = 10;

    public PlayerHealth playerHealth;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        if (statsUI == null)
        {
            statsUI = FindObjectOfType<StatsUI>();
        }

        if (playerHealth == null)
        {
            playerHealth = FindObjectOfType<PlayerHealth>();
        }
    }

    private void Start()
    {
        UpdateMaxHealth(0);
    }

    public void UpdateMaxHealth(int amount)
    {
        maxHealth += amount;
        if (maxHealth <= 0) maxHealth = 1;
        if (amount > 0)
        {
            currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        }
        else if (currentHealth > maxHealth)
        {
            currentHealth = maxHealth;
        }

        result = (float)currentHealth / maxHealth;

        if (healthText != null)
        {
            healthText.text = currentHealth + "/" + maxHealth;
        }

        if (healthAnim != null)
        {
            healthAnim.Play("HealthUI");
        }

        if (currentHealth <= 0)
        {
            if (hearts != null && hearts.Length > 0 && hearts[0] != null)
            {
                hearts[0].sprite = EmtyHeart;
            }
            if (playerHealth != null)
            {
                playerHealth.Die();
            }
            else if (DeathScreenManager.Instance != null)
            {
                DeathScreenManager.Instance.TriggerDeathSequence();
            }
        }
        else if (hearts != null && hearts.Length > 0 && hearts[0] != null)
        {
            if (result <= 0.21f)
            {
                hearts[0].sprite = Heart1;
            }
            else if (result <= 0.41f && result > 0.2f)
            {
                hearts[0].sprite = Heart2;
            }
            else if (result <= 0.61f && result > 0.4f)
            {
                hearts[0].sprite = Heart3;
            }
            else if (result < 1f && result > 0.6f)
            {
                hearts[0].sprite = Heart4;
            }
            else if (result >= 1f)
            {
                hearts[0].sprite = fullHeart;
            }
        }
    }

    public void UpdateHealth(int amount)
    {
        currentHealth += amount;
        if (currentHealth >= maxHealth)
        {
            currentHealth = maxHealth;
        }

        UpdateMaxHealth(0);
    }

    public void UpdateMoveSpeed(float amount)
    {
        moveSpeed = Mathf.Round((moveSpeed + amount) * 100f) / 100f;
        if (statsUI != null)
        {
            statsUI.UpdateAllStats();
        }
    }

    public void UpdateDamage(int amount)
    {
        damage += amount;
        if (statsUI != null)
        {
            statsUI.UpdateAllStats();
        }
    }
}
