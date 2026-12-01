using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 인게임(Game 씬) 진행 관리: 획득 골드 집계, 사망 시 즉시 정산 → 결과창 → 로비 복귀.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }
    public static bool IsPlaying => Instance != null && Instance.playing;

    static int playCount;
    static float lastAdTime = -999f;                     // 마지막 전면 광고를 띄운 시각
    public float adCooldown = 30f;                       // 전면 광고 사이의 최소 간격 (초)


    [Header("참조")]
    public PlayerController player;
    public InGameUI ui;

    [Header("프리팹")]
    public Coin coinPrefab;
    public GameObject enemyDeathFx;   // 선택 (파티클 등)
    public GameObject playerHitFx;    // 선택

    [Header("광고")]
    [Tooltip("결과 화면의 '광고 보고 골드 2배' 버튼")]
    public GameObject doubleButton;

    [Header("씬")]
    public string lobbySceneName = "Lobby";

    [Header("게임오버 연출")]
    public float gameOverSlowMoScale = 0.3f;
    public float gameOverDelay = 1f;

    public int RunGold { get; private set; }
    public int Kills { get; private set; }
    public float RunTime { get; private set; }

    bool playing;
    int runStage;   // 이번 판에 출격한 단계 (사망 시 1단계로 초기화되기 전 값)

    void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;
        GameData.Load();
        runStage = GameData.Stage;

        // [기말] 서바이벌로 들어왔으면 진행 담당을 붙임 (씬에 이미 있으면 그걸 사용)
        if (GameMode.Survival && FindFirstObjectByType<SurvivalDirector>() == null)
            gameObject.AddComponent<SurvivalDirector>();
    }

    void Start()
    {
        playing = true;
        if (player != null) player.OnDied += HandlePlayerDied;
        if (ui != null) ui.Init(player);

        // 2배 버튼의 On Click 을 코드로 연결 (Inspector 의 On Click 은 비워 둘 것. 둘 다 있으면 두 번 불림)
        if (doubleButton != null)
        {
            var btn = doubleButton.GetComponent<UnityEngine.UI.Button>();
            if (btn != null) btn.onClick.AddListener(WatchAdForDouble);
            doubleButton.SetActive(false);
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (playing) RunTime += Time.deltaTime;
    }

    /// <param name="giveXp">서바이벌에서 경험치도 줄지 (보물 상자 보상은 false)</param>
    public void AddGold(int value, bool giveXp = true)
    {
        if (!playing) return;
        RunGold += value;
        if (ui != null) ui.SetGold(RunGold);
        if (giveXp && SurvivalDirector.Instance != null) SurvivalDirector.Instance.AddXp(value);   // [기말] 골드 = 경험치
    }

    public void OnEnemyKilled() => Kills++;

    public void SpawnCoin(Vector3 pos, int value)
    {
        if (coinPrefab == null) return;
        Instantiate(coinPrefab, pos, Quaternion.identity).Init(value);
    }

    public void SpawnFx(GameObject fxPrefab, Vector3 pos, float scale = 1f)
    {
        if (fxPrefab == null) return;
        var fx = Instantiate(fxPrefab, pos, Quaternion.identity);
        fx.transform.localScale *= scale;
        Destroy(fx, 2f);
    }

    void HandlePlayerDied()
    {
        if (!playing) return;
        playing = false;

        // 사망 즉시 정산 (탭을 닫아도 골드가 보존되도록 먼저 저장). 강화 단계는 여기서 1단계로 초기화됨
        // [기말] 서바이벌은 오래 버티는 모드라 강화 단계를 초기화하지 않고, 생존 시간 기록을 따로 남김
        bool newRecord = GameData.SubmitRun(RunGold, resetStage: !GameMode.Survival);
        if (GameMode.Survival) newRecord |= GameData.SubmitSurvival(RunTime);

        // [실습 7] 서버에 한 판 최고 골드 (+ 서바이벌 최고 생존 시간) 저장. 로그인 전이거나 씬에 GoldSaver 가 없으면 건너뜀.
        // 매 판 보내되, 서버 기록보다 좋을 때만 실제로 덮어씀 (GoldSaver 안에서 비교)
        if (GoldSaver.Instance != null) GoldSaver.Instance.Save(GameData.BestRunGold, GameData.BestSurvive);

        SfxPlayer.Play(SfxType.GameOver);
        StartCoroutine(GameOverRoutine(newRecord));
    }

    IEnumerator GameOverRoutine(bool newRecord)
    {
        Time.timeScale = gameOverSlowMoScale;
        yield return new WaitForSecondsRealtime(gameOverDelay);
        Time.timeScale = 0f;
        if (ui != null) ui.ShowResult(RunGold, Kills, RunTime, newRecord, GameData.Gold, runStage);

        // [실습 8] 광고가 준비됐을 때만 2배 버튼 표시. 0골드면 2배 해도 0이라 숨김
        if (doubleButton != null)
        {
            bool ready = RunGold > 0 && DummyAds.Instance != null && DummyAds.Instance.IsRewardedReady();
            doubleButton.SetActive(ready);
            // 버튼에 받을 금액을 직접 적어 무엇을 받는지 보이게 함 (2.4: 버튼 글자에 보상 내용)
            var label = doubleButton.GetComponentInChildren<TMPro.TMP_Text>();
            if (label != null) label.text = $"광고 보고 +{RunGold:N0} G 더 받기";
            Debug.Log($"[광고] 2배 버튼 {(ready ? "표시" : "숨김")} (획득 {RunGold} G, 광고 준비 {(DummyAds.Instance != null && DummyAds.Instance.IsRewardedReady())})");
        }
    }

    // [실습 6] 보상형 광고: 결과 화면의 '광고 보고 골드 2배' 버튼의 On Click
    public void WatchAdForDouble()
    {
        DummyAds.Instance.ShowRewarded(OnRewardClosed);
    }

    void OnRewardClosed(bool earned)                     // 광고가 닫히면 DummyAds 가 부름
    {
        if (!earned) { Debug.Log("[광고] 중간에 닫음 → 보상 없음"); return; }   // 중간에 닫았으면 보상 없음 (버튼은 그대로)
        if (AdStats.Instance != null) AdStats.Instance.Count("rewarded");   // [실습 14]

        int bonus = RunGold;                             // 사망 때 이미 한 번 적립했으니 같은 만큼 한 번 더
        RunGold *= 2;
        int before = GameData.Gold;
        bool newRecord = GameData.AddAdBonus(bonus, RunGold);   // 보유 골드 적립 + 최고 기록 다시 비교
        if (GoldSaver.Instance != null) GoldSaver.Instance.Save(GameData.BestRunGold, GameData.BestSurvive);   // 서버 저장도 다시
        Debug.Log($"[광고] 보상 지급: 이번 판 {bonus} → {RunGold} G, 보유 골드 {before} → {GameData.Gold} G");

        if (ui != null)
        {
            ui.SetGold(RunGold);
            ui.ShowResult(RunGold, Kills, RunTime, newRecord, GameData.Gold, runStage, bonus);   // 결과 화면 다시 표시 (2배 표시)
        }
        SfxPlayer.Play(SfxType.Coin);
        doubleButton.SetActive(false);                   // 한 판에 한 번만 (ShowResult 뒤에)
    }

    // 결과 화면의 '로비로' 버튼. 조건이 맞으면 전면 광고를 보여 준 뒤 로비(메인 메뉴)로 이동
    public void ReturnToLobby() => Restart();

    public void Restart()                                // 실습 4 의 빈도 제한 그대로. 닫히면 Reload (= 로비로)
    {
        playCount++;
        bool enoughPlays = playCount >= 2;                                       // 첫 판 뒤에는 띄우지 않음
        bool enoughTime = Time.realtimeSinceStartup - lastAdTime > adCooldown;   // 마지막 광고 뒤 일정 시간
        if (enoughPlays && enoughTime && DummyAds.Instance.IsInterstitialReady())
        {
            lastAdTime = Time.realtimeSinceStartup;
            if (AdStats.Instance != null) AdStats.Instance.Count("interstitial");   // [실습 14]
            DummyAds.Instance.ShowInterstitial(Reload);
        }
        else Reload();

    }

    void Reload()                                        // 광고가 닫히거나 광고가 없으면 불림
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(lobbySceneName);          // 같은 판 다시 시작이 아니라 로비(메인 메뉴)로
    }

}
