using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Unity.Cinemachine;

public class GameManager : MonoBehaviour
{
    public enum ShotState
    {
        Ready,
        ChargingPower,  //パワー溜め
        TargetTiming,   //重ね合わせ
        SwingTiming,    //スイング
        Result          //ボール飛行・スコア表示
    }

    [Header("State")]
    public ShotState currentState = ShotState.Ready;

    [Header("UI - Step 1 (Power)")]
    public Slider powerSlider;//スライダー
    public float powerGaugeSpeed = 1.5f;
    private int powerDirection = 1;

    [Header("UI - Step 2 (Target)")]
    public GameObject targetUIGroup;
    public RectTransform reticle;//縮む奴
    public float targetShrinkSpeed = 2.0f;
    private float minReticleScale = 0.5f;
    private float maxReticleScale = 3.0f;
    private int targetDirection = -1;

    [Header("UI - Step 3 (Swing / Megaton)")]
    public GameObject swingUIGroup;
    public RectTransform swingIndicator;//線
    public RectTransform hitZone;//目印
    public float swingSpeed = 2.5f;
    private int swingDirection = 1; 

    [Header("UI - Score & Result Display")]
    public GameObject resultUIGroup;
    public Text currentScoreText;       // 飛距離用
    public Text bestScoreText;          // 最高記録用
    public Text evaluationText;         // 評価用

    [Header("3D Object References")]
    public Rigidbody ballRigidbody;      // ボールのRigidbody
    public Transform characterTransform; // 打ち出す向き

    [Header("Cinemachine Cameras")]
    public CinemachineCamera swingCamera;      // スイングカメラ
    public CinemachineCamera ballFollowCamera; // ボール追従カメラ

    [Header("Shot & Physics Settings")]
    public float maxDistanceYards = 300f; // 基本最大飛距離
    public float forceMultiplier = 0.5f;   

    // 計算用
    private float powerScore = 0f;      
    private float targetScore = 0f;     
    private float swingMultiplier = 1f; 

    private float currentGaugeValue = 0f;
    private float currentReticleScale = 3.0f;
    private float swingProgress = 0f;    
    private Vector3 initialBallPosition; // リセット用のボール初期位置

    private float bestDistance = 0f;     // ハイスコア保持用

    void Start()
    {
        if (ballRigidbody != null)
        {
            initialBallPosition = ballRigidbody.transform.position;
        }

        UpdateBestScoreUI();
        ResetGame();
    }

    void Update()
    {
        switch (currentState)
        {
            case ShotState.Ready:
                if (GetInputDown()) StartPowerCharge();
                break;

            case ShotState.ChargingPower:
                UpdatePowerGauge();
                break;

            case ShotState.TargetTiming:
                UpdateTargetTiming();
                break;

            case ShotState.SwingTiming:
                UpdateSwingTiming();
                break;

            case ShotState.Result:
                //リセット
                if (GetInputDown() || Input.GetKeyDown(KeyCode.R))
                {
                    ResetGame();
                }
                break;
        }
    }
    private bool GetInputDown()
    {
        return Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0);
    }

    //パワー溜め
    void StartPowerCharge()
    {
        currentGaugeValue = 0f;
        powerDirection = 1;
        currentState = ShotState.ChargingPower;
    }

    void UpdatePowerGauge()
    {
        currentGaugeValue += Time.deltaTime * powerGaugeSpeed * powerDirection;

        if (currentGaugeValue >= 1.0f)
        {
            currentGaugeValue = 1.0f;
            powerDirection = -1;
        }
        else if (currentGaugeValue <= 0.0f)
        {
            currentGaugeValue = 0.0f;
            powerDirection = 1;
        }

        powerSlider.value = currentGaugeValue;

        if (GetInputDown())
        {
            powerScore = Mathf.Clamp01(currentGaugeValue);
            powerSlider.gameObject.SetActive(false);

            StartTargetTiming();
        }
    }

    //重ね合わせ
    void StartTargetTiming()
    {
        currentState = ShotState.TargetTiming;
        if (targetUIGroup) targetUIGroup.SetActive(true);
        currentReticleScale = maxReticleScale;
        targetDirection = -1; 
    }

    void UpdateTargetTiming()
    {
        currentReticleScale += Time.deltaTime * targetShrinkSpeed * targetDirection;

        if (currentReticleScale <= minReticleScale)
        {
            currentReticleScale = minReticleScale;
            targetDirection = 1;
        }
        else if (currentReticleScale >= maxReticleScale)
        {
            currentReticleScale = maxReticleScale;
            targetDirection = -1;
        }

        if (reticle)
        {
            reticle.localScale = new Vector3(currentReticleScale, currentReticleScale, 1f);
        }

        if (reticle != null)
        {
            reticle.localScale = new Vector3(currentReticleScale, currentReticleScale, 1f);
        }

        if (GetInputDown())
        {
            float diff = Mathf.Abs(currentReticleScale - 1.0f);
            targetScore = Mathf.Clamp01(1.0f - (diff / 1.0f));

            if (targetUIGroup) targetUIGroup.SetActive(false);
            StartSwingTiming();
        }
    }

    // スイング
    void StartSwingTiming()
    {
        currentState = ShotState.SwingTiming;
        if (swingUIGroup) swingUIGroup.SetActive(true);
        swingProgress = 0f;
        swingDirection = 1; 
    }

    void UpdateSwingTiming()
    {
        swingProgress += Time.deltaTime * swingSpeed * swingDirection;

        if (swingProgress >= 1.0f)
        {
            swingProgress = 1.0f;
            swingDirection = -1; 
        }
        else if (swingProgress <= 0.0f)
        {
            swingProgress = 0.0f;
            swingDirection = 1;
        }

        if (swingIndicator)
        {
            float yPos = Mathf.Lerp(150f, -150f, swingProgress);
            swingIndicator.anchoredPosition = new Vector2(0, yPos);
        }

        if (GetInputDown())
        {
            float targetProgress = 0.8f; 
            float diff = Mathf.Abs(swingProgress - targetProgress);

            if (diff < 0.08f) 
            {
                swingMultiplier = 2.0f;
            }
            else if (diff < 0.2f)
            {
                swingMultiplier = 1.2f;
            }
            else
            {
                swingMultiplier = 0.8f;
            }

            ExecuteShot();
        }
    }

    // ショット実行・物理挙動・スコア更新 
    void ExecuteShot()
    {
        currentState = ShotState.Result;
        HideAllUI();

        // 飛距離計算
        float finalDistance = maxDistanceYards * powerScore * targetScore * swingMultiplier;

        //評価文とハイスコアの更新
        string evalText = "";
        if (finalDistance < 10f)
        {
            finalDistance = 0f;
            evalText = "<color=gray>MISS...</color>";
        }
        else if (swingMultiplier >= 2.0f)
        {
            evalText = "<color=red>★ PERFECT ★</color>";
        }
        else if (swingMultiplier >= 1.2f)
        {
            evalText = "<color=orange>GREAT!</color>";
        }
        else
        {
            evalText = "<color=yellow>GOOD</color>";
        }

        if (finalDistance > bestDistance)
        {
            bestDistance = finalDistance;
            UpdateBestScoreUI();
        }

        //  UIに結果を表示
        if (resultUIGroup) resultUIGroup.SetActive(true);
        if (currentScoreText) currentScoreText.text = $"{finalDistance:F1} m";
        if (evaluationText) evaluationText.text = evalText;

        // ボールに力を加える
        if (ballRigidbody != null && finalDistance > 0f)
        {
            Vector3 forwardDir = characterTransform ? characterTransform.forward : transform.forward;
            Vector3 shotDirection = (forwardDir + Vector3.up).normalized;

            float impulseForce = finalDistance * forceMultiplier * 0.5f;

            ballRigidbody.AddForce(shotDirection * impulseForce, ForceMode.Impulse);
        }
        //カメラ切り替え
        if (swingCamera != null && ballFollowCamera != null)
        {
            swingCamera.Priority = 0;
            ballFollowCamera.Priority = 10;
        }

        // ヒットストップ
        if (swingMultiplier >= 2.0f)
        {
            StartCoroutine(MegatonImpactRoutine());
        }
    }

    // ヒットストップ
    private IEnumerator MegatonImpactRoutine()
    {
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(0.2f);
        Time.timeScale = 1.0f;
    }

    private void UpdateBestScoreUI()
    {
        if (bestScoreText) bestScoreText.text = $"BEST: {bestDistance:F1} m";
    }

    private void HideAllUI()
    {
        if (powerSlider != null && powerSlider.gameObject != null)
            powerSlider.gameObject.SetActive(false);

        if (targetUIGroup != null)
            targetUIGroup.SetActive(false);

        if (swingUIGroup != null)
            swingUIGroup.SetActive(false);

        if (resultUIGroup != null)
            resultUIGroup.SetActive(false);
    }

    //リセット
    public void ResetGame()
    {
        HideAllUI();
        if (powerSlider) powerSlider.gameObject.SetActive(true);
        powerSlider.value = 0f;
        currentGaugeValue = 0f;
        powerDirection = 1;

        // ボールを初期位置・速度0に戻す
        if (ballRigidbody != null)
        {
            ballRigidbody.linearVelocity = Vector3.zero;
            ballRigidbody.angularVelocity = Vector3.zero;
            ballRigidbody.transform.position = initialBallPosition;
        }

        //スイングカメラに戻す
        if (swingCamera != null && ballFollowCamera != null)
        {
            swingCamera.Priority = 10;
            ballFollowCamera.Priority = 0;
        }

        currentState = ShotState.Ready;
    }
}