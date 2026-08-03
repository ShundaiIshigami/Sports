using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Unity.Cinemachine; // Cinemachine 3.x 用 (2.xの場合は using Cinemachine;)

public class GameManager : MonoBehaviour
{
    public enum ShotState
    {
        Ready,
        ChargingPower,  // Step 1: パワー溜め（往復）
        TargetTiming,   // Step 2: ターゲット重ね合わせ（往復）
        SwingTiming,    // Step 3: スイング（往復）
        Result          // 結果・演出・ボール飛行・スコア表示
    }

    [Header("State")]
    public ShotState currentState = ShotState.Ready;

    [Header("UI - Step 1 (Power)")]
    public Slider powerSlider;
    public float powerGaugeSpeed = 1.5f;
    private int powerDirection = 1; // 1: 上昇, -1: 下降

    [Header("UI - Step 2 (Target)")]
    public GameObject targetUIGroup;
    public RectTransform reticle;
    public float targetShrinkSpeed = 2.0f;
    private float minReticleScale = 0.5f; // 最小サイズ
    private float maxReticleScale = 3.0f; // 最大サイズ
    private int targetDirection = -1;     // -1: 縮小, 1: 拡大

    [Header("UI - Step 3 (Swing / Megaton)")]
    public GameObject swingUIGroup;
    public RectTransform swingIndicator;
    public RectTransform hitZone;
    public float swingSpeed = 2.5f;
    private int swingDirection = 1; // 1: 下降, -1: 上昇

    [Header("UI - Score & Result Display")]
    public GameObject resultUIGroup;    // リザルトパネル
    public Text currentScoreText;       // 「180.5 Yards」用
    public Text bestScoreText;          // 「BEST: 320.0 Yards」用
    public Text evaluationText;         // 「MEGATON HIT!」用

    [Header("3D Object References")]
    public Rigidbody ballRigidbody;      // 3DボールのRigidbody
    public Transform characterTransform; // 打ち出す向き

    [Header("Cinemachine Cameras")]
    public CinemachineCamera swingCamera;      // スイングカメラ (2.x: CinemachineVirtualCamera)
    public CinemachineCamera ballFollowCamera; // ボール追従カメラ (2.x: CinemachineVirtualCamera)

    [Header("Shot & Physics Settings")]
    public float maxDistanceYards = 300f; // 基本最大飛距離
    public float forceMultiplier = 0.5f;   // Yardsを力に変換する係数

    // 内部計算用スコア
    private float powerScore = 0f;      // 0.0 ~ 1.0
    private float targetScore = 0f;     // 0.0 ~ 1.0
    private float swingMultiplier = 1f; // 0.8 ~ 2.0 (クリティカル倍率)

    private float currentGaugeValue = 0f;
    private float currentReticleScale = 3.0f;
    private float swingProgress = 0f;    // 0.0 ~ 1.0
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
                // ショット後にボタンまたはRキーで次のショットへ
                if (GetInputDown() || Input.GetKeyDown(KeyCode.R))
                {
                    ResetGame();
                }
                break;
        }
    }

    // --- 入力判定 (旧 Input System) ---
    private bool GetInputDown()
    {
        return Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0);
    }

    // --- Step 1: パワー溜め（往復） ---
    void StartPowerCharge()
    {
        currentGaugeValue = 0f;
        powerDirection = 1; // 増加からスタート
        currentState = ShotState.ChargingPower;
    }

    void UpdatePowerGauge()
    {
        // 0 -> 1 -> 0 で往復
        currentGaugeValue += Time.deltaTime * powerGaugeSpeed * powerDirection;

        if (currentGaugeValue >= 1.0f)
        {
            currentGaugeValue = 1.0f;
            powerDirection = -1; // 振り切ったら下がる
        }
        else if (currentGaugeValue <= 0.0f)
        {
            currentGaugeValue = 0.0f;
            powerDirection = 1;  // 下まで来たら上がる
        }

        powerSlider.value = currentGaugeValue;

        if (GetInputDown())
        {
            powerScore = Mathf.Clamp01(currentGaugeValue);
            powerSlider.gameObject.SetActive(false);

            StartTargetTiming();
        }
    }

    // --- Step 2: ターゲット重ね合わせ（往復） ---
    void StartTargetTiming()
    {
        currentState = ShotState.TargetTiming;
        if (targetUIGroup) targetUIGroup.SetActive(true);
        currentReticleScale = maxReticleScale;
        targetDirection = -1; // 縮小からスタート
    }

    void UpdateTargetTiming()
    {
        // 3.0 -> 0.5 -> 3.0 で往復（1.0がジャスト）
        currentReticleScale += Time.deltaTime * targetShrinkSpeed * targetDirection;

        if (currentReticleScale <= minReticleScale)
        {
            currentReticleScale = minReticleScale;
            targetDirection = 1; // 最小まで縮んだら大きくなる
        }
        else if (currentReticleScale >= maxReticleScale)
        {
            currentReticleScale = maxReticleScale;
            targetDirection = -1; // 最大まで広がったら縮む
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
            // 1.0（ぴったり）との誤差を計算
            float diff = Mathf.Abs(currentReticleScale - 1.0f);
            targetScore = Mathf.Clamp01(1.0f - (diff / 1.0f));

            if (targetUIGroup) targetUIGroup.SetActive(false);
            StartSwingTiming();
        }
    }

    // --- Step 3: スイング・メガトンインパクト（往復） ---
    void StartSwingTiming()
    {
        currentState = ShotState.SwingTiming;
        if (swingUIGroup) swingUIGroup.SetActive(true);
        swingProgress = 0f;
        swingDirection = 1; // 下降からスタート
    }

    void UpdateSwingTiming()
    {
        // 0.0 -> 1.0 -> 0.0 で往復（0.8がジャスト）
        swingProgress += Time.deltaTime * swingSpeed * swingDirection;

        if (swingProgress >= 1.0f)
        {
            swingProgress = 1.0f;
            swingDirection = -1; // 下まで行ったら上がる
        }
        else if (swingProgress <= 0.0f)
        {
            swingProgress = 0.0f;
            swingDirection = 1;  // 上まで行ったら下がる
        }

        if (swingIndicator)
        {
            // UI上のY位置（150 から -150 へ移動）
            float yPos = Mathf.Lerp(150f, -150f, swingProgress);
            swingIndicator.anchoredPosition = new Vector2(0, yPos);
        }

        if (GetInputDown())
        {
            float targetProgress = 0.8f; // HitZoneの位置
            float diff = Mathf.Abs(swingProgress - targetProgress);

            if (diff < 0.08f) // ジャスト（メガトンヒット）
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

    // --- ショット実行・物理挙動・スコア更新 ---
    void ExecuteShot()
    {
        currentState = ShotState.Result;
        HideAllUI();

        // 1. 飛距離計算
        float finalDistance = maxDistanceYards * powerScore * targetScore * swingMultiplier;

        // 2. 評価文とハイスコアの更新
        string evalText = "";
        if (finalDistance < 10f)
        {
            finalDistance = 0f;
            evalText = "<color=gray>MISS...</color>";
        }
        else if (swingMultiplier >= 2.0f)
        {
            evalText = "<color=red>★ MEGATON HIT ★</color>";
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

        // 3. UIに結果を表示
        if (resultUIGroup) resultUIGroup.SetActive(true);
        if (currentScoreText) currentScoreText.text = $"{finalDistance:F1} Yards";
        if (evaluationText) evaluationText.text = evalText;

        // 4. ボールに物理力を加える
        if (ballRigidbody != null && finalDistance > 0f)
        {
            Vector3 forwardDir = characterTransform ? characterTransform.forward : transform.forward;
            Vector3 shotDirection = (forwardDir + Vector3.up).normalized;

            float impulseForce = finalDistance * forceMultiplier;
            ballRigidbody.AddForce(shotDirection * impulseForce, ForceMode.Impulse);
        }

        // 5. カメラ切り替え
        if (swingCamera != null && ballFollowCamera != null)
        {
            swingCamera.Priority = 0;
            ballFollowCamera.Priority = 10;
        }

        // 6. メガトンヒット演出（ヒットストップ）
        if (swingMultiplier >= 2.0f)
        {
            StartCoroutine(MegatonImpactRoutine());
        }
    }

    // ヒットストップ演出
    private IEnumerator MegatonImpactRoutine()
    {
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(0.2f);
        Time.timeScale = 1.0f;
    }

    private void UpdateBestScoreUI()
    {
        if (bestScoreText) bestScoreText.text = $"BEST: {bestDistance:F1} Yards";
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

    // 次のショットの準備（リセット処理）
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

        // カメラをスイングカメラに戻す
        if (swingCamera != null && ballFollowCamera != null)
        {
            swingCamera.Priority = 10;
            ballFollowCamera.Priority = 0;
        }

        currentState = ShotState.Ready;
    }
}