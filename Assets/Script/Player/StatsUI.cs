using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class StatsUI : MonoBehaviour
{
    public GameObject[] statsSlot;
    public CanvasGroup statsCanvas;

    private bool statsOpen = false;

    private void Start()
    {
        UpdateAllStats();
    }

    private void Update()
    {
        if (Input.GetButtonDown("ToggleStats"))
        {
            if (statsOpen)
            {
                Time.timeScale = 1;
                UpdateAllStats();
                if (statsCanvas != null)
                {
                    statsCanvas.alpha = 0;
                    statsCanvas.blocksRaycasts = false;
                }
                statsOpen = false;
            }
            else
            {
                Time.timeScale = 0;
                UpdateAllStats();
                if (statsCanvas != null)
                {
                    statsCanvas.alpha = 1;
                    statsCanvas.blocksRaycasts = true;
                }
                statsOpen = true;
            }
        }
    }

    public void UpdateDamage()
    {
        if (statsSlot != null && statsSlot.Length > 0 && statsSlot[0] != null && StatManager.Instance != null)
        {
            TMP_Text t = statsSlot[0].GetComponentInChildren<TMP_Text>();
            if (t != null)
            {
                t.text = "Damage: " + StatManager.Instance.damage;
            }
        }
    }

    public void UpdateMoveSpeed()
    {
        if (statsSlot != null && statsSlot.Length > 1 && statsSlot[1] != null && StatManager.Instance != null)
        {
            TMP_Text t = statsSlot[1].GetComponentInChildren<TMP_Text>();
            if (t != null)
            {
                t.text = "Speed: " + StatManager.Instance.moveSpeed;
            }
        }
    }

    public void UpdateAllStats()
    {
        UpdateDamage();
        UpdateMoveSpeed();
    }
}
