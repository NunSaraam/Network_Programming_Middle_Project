using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>인게임 HUD (하트 3칸 / 골드 / 시간 / 단계) + 결과창.</summary>
public class InGameUI : MonoBehaviour
{
    [Header("HUD")]
    public Image[] heartImages;
    [Tooltip("비워두면 잃은 하트는 숨김 처리")]
    public Sprite heartFull;
    public Sprite heartEmpty;
    public TMP_Text goldText;
    public TMP_Text timeText;
    public TMP_Text stageText;

    [Header("결과창")]
    public GameObject resultPanel;
    public TMP_Text resultGoldText;
    public TMP_Text resultKillText;
    public TMP_Text resultTimeText;
    public TMP_Text resultTotalGoldText;
    [Tooltip("(선택) \"Lv.7 → Lv.1 초기화\" 안내")]
    public TMP_Text resultStageText;
    public GameObject newRecordLabel;
    public Button lobbyButton;

    PlayerController player;

    public void Init(PlayerController p)
    {
        player = p;
        if (player != null) player.OnHeartsChanged += RefreshHearts;

        if (resultPanel != null) resultPanel.SetActive(false);
        if (lobbyButton != null) lobbyButton.onClick.AddListener(() => GameManager.Instance.ReturnToLobby()); // 전면 광고(조건부) → 로비

        var stage = FishEvolutionTable.Get(GameData.Stage);
        if (stageText != null) stageText.text = $"Lv.{stage.Stage} {stage.Name}";

        RefreshHearts();
        SetGold(0);
    }

    void Update()
    {
        var gm = GameManager.Instance;
        if (timeText != null && gm != null) timeText.text = FormatTime(gm.RunTime);
    }

    void RefreshHearts()
    {
        if (player == null || heartImages == null) return;

        for (int i = 0; i < heartImages.Length; i++)
        {
            bool alive = i < player.Hearts;
            if (heartFull != null && heartEmpty != null)
                heartImages[i].sprite = alive ? heartFull : heartEmpty;
            else
                heartImages[i].enabled = alive;
        }
    }

    float goldPunch;
    Vector3 goldBaseScale = Vector3.one;
    bool goldScaleCached;

    public void SetGold(int gold)
    {
        if (goldText == null) return;
        goldText.text = $"{gold:N0} G";

        if (!goldScaleCached) { goldBaseScale = goldText.rectTransform.localScale; goldScaleCached = true; }
        if (gold > 0) goldPunch = 1f; // 획득할 때마다 숫자가 툭 튀어 오름
    }

    void LateUpdate()
    {
        if (goldText == null || goldPunch <= 0f) return;
        goldPunch = Mathf.Max(0f, goldPunch - Time.unscaledDeltaTime * 6f);
        goldText.rectTransform.localScale = goldBaseScale * (1f + 0.3f * goldPunch);
    }

    /// <param name="adBonus">보상형 광고로 더 받은 골드 (0이면 광고 안 봄)</param>
    public void ShowResult(int runGold, int kills, float time, bool newRecord, int totalGold, int runStage, int adBonus = 0)
    {
        if (resultPanel == null) return;
        resultPanel.SetActive(true);

        if (resultStageText != null && GameMode.Survival)
        {
            // [기말] 서바이벌: 강화 단계는 유지되고, 생존 기록을 보여 줌
            var sd = SurvivalDirector.Instance;
            resultStageText.text = $"서바이벌 Lv.{(sd != null ? sd.Level : 1)}  ·  최고 생존 {FormatTime(GameData.BestSurvive)}";
        }
        else if (resultStageText != null)
        {
            int now = GameData.Stage; // 정산 후 단계 (초기화/체크포인트 반영)
            resultStageText.text = now < runStage
                ? $"물고기 Lv.{runStage} → Lv.{now}" + (now > 1 ? " (체크포인트)" : " 초기화")
                : $"물고기 Lv.{runStage}";
        }

        if (resultGoldText != null)
            resultGoldText.text = adBonus > 0
                ? $"획득 골드  +{runGold:N0} G  <color=#FFD34D>(광고 2배!)</color>"
                : $"획득 골드  +{runGold:N0} G";
        if (adBonus > 0 && resultGoldText != null)
            StartCoroutine(Punch(resultGoldText.rectTransform));   // 2배가 됐다는 걸 눈에 띄게
        if (resultKillText != null) resultKillText.text = $"처치  {kills:N0}";
        if (resultTimeText != null)
            resultTimeText.text = GameMode.Survival && time >= GameData.BestSurvive - 0.01f && time > 0f
                ? $"생존 시간  {FormatTime(time)}  <color=#FFD34D>최고 기록!</color>"
                : $"생존 시간  {FormatTime(time)}";
        if (resultTotalGoldText != null) resultTotalGoldText.text = $"보유 골드  {totalGold:N0} G";
        if (newRecordLabel != null) newRecordLabel.SetActive(newRecord);
    }

    // 결과창은 timeScale 0 이라 unscaled 시간으로 튀어 오르는 연출
    System.Collections.IEnumerator Punch(RectTransform rt)
    {
        Vector3 baseScale = rt.localScale;
        for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime)
        {
            rt.localScale = baseScale * (1f + 0.35f * Mathf.Sin(t / 0.4f * Mathf.PI));
            yield return null;
        }
        rt.localScale = baseScale;
    }

    static string FormatTime(float t)
    {
        int s = Mathf.FloorToInt(t);
        return $"{s / 60:00}:{s % 60:00}";
    }
}
