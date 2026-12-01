using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [기말] 서바이벌 모드 진행 담당. Game 씬에 따로 놓지 않아도 된다:
/// 로비에서 '서바이벌'로 들어오면 GameManager 가 자동으로 이 컴포넌트를 붙인다.
/// (밸런스를 Inspector 에서 조절하고 싶으면 Game 씬의 빈 오브젝트에 직접 붙여 두면 그걸 사용)
///
/// 하는 일
///  1. 기존 EnemySpawner(세로 스테이지)를 끄고, 그 스포너의 몬스터 프리팹을 빌려 사방에서 스폰
///  2. 카메라가 플레이어를 따라가는 넓은 바다 (경계선 + 물방울 장식으로 이동감)
///  3. 플레이어 공격을 가장 가까운 적에게 자동 조준
///  4. 골드 = 경험치. 레벨업하면 게임이 멈추고 강화 3개 중 하나를 고름
/// </summary>
public class SurvivalDirector : MonoBehaviour
{
    public static SurvivalDirector Instance { get; private set; }

    [Header("맵")]
    [Tooltip("켜면 끝이 없는 바다 (경계 없음). 끄면 아래 크기의 사각형 맵")]
    public bool infiniteMap = true;
    [Tooltip("사각형 맵일 때: 가운데 0,0 기준 절반 크기 (월드 단위)")]
    public Vector2 arenaHalfSize = new Vector2(9f, 14f);
    public Color borderColor = new Color(0.55f, 1f, 1f, 0.55f);
    public Color outsideColor = new Color(0f, 0.03f, 0.1f, 0.6f);
    public int decorCount = 170;
    [Tooltip("카메라가 따라가는 부드러움 (클수록 빠르게 붙음)")]
    public float cameraFollowSharpness = 8f;

    [Header("스폰 템포")]
    public float startInterval = 1.0f;
    public float minInterval = 0.22f;
    [Tooltip("이 시간(초)에 걸쳐 최소 간격까지 빨라짐")]
    public float rampDuration = 240f;
    [Tooltip("이 시간(초)마다 한 번에 나오는 수 +1")]
    public float batchGrowEvery = 45f;
    [Tooltip("동시에 살아 있는 적 최대 수 (웹 성능)")]
    public int maxAlive = 110;

    [Header("등장 시점(초)")]
    public float aimedShooterFrom = 40f;
    public float fanShooterFrom = 90f;
    public Vector2 seahorseInterval = new Vector2(35f, 50f);
    public float firstSeahorseTime = 25f;

    [Header("포위 무리 (사방에서 원형으로 몰려옴)")]
    public float swarmInterval = 50f;
    public float firstSwarmTime = 30f;
    public int swarmCount = 14;

    [Header("엘리트")]
    public float eliteFrom = 60f;
    public float eliteInterval = 60f;
    public float eliteHpMul = 6f;
    public float eliteGoldMul = 5f;
    public float eliteSize = 1.6f;
    public Color eliteTint = new Color(1f, 0.55f, 1f);

    [Header("난이도 성장 (분당)")]
    public float hpGrowthPerMinute = 0.8f;
    public float goldGrowthPerMinute = 0.3f;
    [Tooltip("모든 적 체력 배율 (서바이벌은 수가 많아서 낮게)")]
    public float enemyHpScale = 0.6f;
    public float goldBonus = 1f;

    [Header("레벨업 (필요 경험치 = Xp Base × Xp Growth^(레벨-1))")]
    public float xpBase = 20f;
    public float xpGrowth = 1.22f;

    // ===== 상태 =====
    public int Level { get; private set; } = 1;
    public int Xp { get; private set; }
    public int XpToNext { get; private set; }
    public float Elapsed { get; private set; }
    public float Difficulty => 1f + Elapsed / 60f * hpGrowthPerMinute;
    float GoldMul => (1f + Elapsed / 60f * goldGrowthPerMinute) * goldBonus;

    public PlayerController Player { get; private set; }
    public WeaponSystem Weapon { get; private set; }

    EnemySpawner source;          // 몬스터 프리팹을 빌려 오는 곳
    GameManager gm;
    Camera cam;
    Transform rig;
    SurvivalUI ui;
    Rect arena;

    float spawnTimer = 1f, seahorseTimer, swarmTimer, eliteTimer;
    int pendingLevelUps;
    bool choosing;
    readonly Dictionary<string, int> upgradeLevels = new Dictionary<string, int>();

    public int LevelOf(SurvivalUpgrade u) => upgradeLevels.TryGetValue(u.Id, out int n) ? n : 0;

    void Awake()
    {
        if (!GameMode.Survival) { enabled = false; return; }   // 씬에 직접 둔 경우: 스테이지 모드에서는 아무것도 안 함
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        Coin.MagnetMul = 1f;

        source = FindFirstObjectByType<EnemySpawner>();
        if (source != null) source.enabled = false;   // 세로 스테이지 스폰(장벽 포함) 끔

        arena = new Rect(-arenaHalfSize.x, -arenaHalfSize.y, arenaHalfSize.x * 2f, arenaHalfSize.y * 2f);
        if (infiniteMap) PlayerController.MoveBounds = new Rect(-1e6f, -1e6f, 2e6f, 2e6f);   // 사실상 제한 없음
        else PlayerController.MoveBounds = arena;
        XpToNext = Need(Level);
    }

    void Start()
    {
        gm = GameManager.Instance;
        Player = gm != null && gm.player != null ? gm.player : PlayerController.Instance;
        Weapon = Player != null ? Player.weapon : null;
        if (Weapon != null) Weapon.autoAim = true;

        // 맵 가운데에서 시작
        if (Player != null)
        {
            Player.transform.position = Vector3.zero;
            var rb = Player.GetComponent<Rigidbody2D>();
            if (rb != null) rb.position = Vector2.zero;
        }

        SetupCamera();
        BuildArena();

        ui = gameObject.AddComponent<SurvivalUI>();
        ui.Build(gm != null ? gm.ui : null);
        ui.SetXp(Level, Xp, XpToNext);

        seahorseTimer = firstSeahorseTime;
        swarmTimer = firstSwarmTime;
        eliteTimer = eliteFrom;
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        Instance = null;
        PlayerController.MoveBounds = null;
        Coin.MagnetMul = 1f;
    }

    int Need(int level) => Mathf.Max(1, Mathf.RoundToInt(xpBase * Mathf.Pow(xpGrowth, level - 1)));

    // ===== 카메라 =====

    void SetupCamera()
    {
        cam = Camera.main;
        if (cam == null) return;

        // 카메라를 '받침대(rig)' 아래에 넣고 받침대가 플레이어를 따라감.
        // CameraShake 는 카메라의 localPosition 만 흔드므로 따라가기와 흔들림이 충돌하지 않음
        rig = new GameObject("SurvivalCameraRig").transform;
        rig.position = Vector3.zero;
        cam.transform.SetParent(rig, true);

        // 배경도 받침대에 붙여서 항상 화면을 덮게 함 (움직이는 느낌은 아래 장식과 경계선이 줌)
        var bg = FindFirstObjectByType<BackgroundFitter>();
        if (bg != null) bg.transform.SetParent(rig, true);
    }

    void LateUpdate()
    {
        if (rig == null || cam == null || Player == null) return;

        float halfH = cam.orthographic ? cam.orthographicSize : ScreenBounds.Top - (ScreenBounds.Top + ScreenBounds.Bottom) * 0.5f;
        float halfW = halfH * cam.aspect;
        Vector3 target = Player.transform.position;
        float k = 1f - Mathf.Exp(-cameraFollowSharpness * Time.unscaledDeltaTime);

        if (infiniteMap)
        {
            target.z = 0f;
            rig.position = Vector3.Lerp(rig.position, target, k);
            WrapDecor();
            return;
        }

        // 맵 끝에서는 카메라가 바깥을 너무 많이 보여 주지 않도록 멈춤 (맵이 화면보다 작으면 가운데 고정)
        target.x = arena.width * 0.5f > halfW ? Mathf.Clamp(target.x, arena.xMin + halfW * 0.6f, arena.xMax - halfW * 0.6f) : 0f;
        target.y = arena.height * 0.5f > halfH ? Mathf.Clamp(target.y, arena.yMin + halfH * 0.6f, arena.yMax - halfH * 0.6f) : 0f;
        target.z = 0f;
        rig.position = Vector3.Lerp(rig.position, target, k);
    }

    // ===== 무한 맵: 바닥 장식 돌려 쓰기 =====
    // 장식은 카메라 둘레의 일정한 '타일' 안에만 있고, 카메라가 움직여서 타일 밖으로 벗어난 장식은
    // 반대편으로 옮겨진다. 장식 수는 그대로인데 어디로 가도 바닥이 이어져 보임.

    readonly List<Transform> decor = new List<Transform>();
    Vector2 tile;   // 장식이 깔리는 영역 크기 (화면보다 조금 크게)

    void WrapDecor()
    {
        if (decor.Count == 0) return;
        Vector2 c = rig.position;
        foreach (var d in decor)
        {
            Vector3 p = d.position;
            float dx = p.x - c.x, dy = p.y - c.y;
            if (dx > tile.x * 0.5f) p.x -= tile.x; else if (dx < -tile.x * 0.5f) p.x += tile.x;
            if (dy > tile.y * 0.5f) p.y -= tile.y; else if (dy < -tile.y * 0.5f) p.y += tile.y;
            d.position = p;
        }
    }

    // ===== 맵 장식 (이미지 파일 없이 코드로) =====

    static Sprite square, dot;

    static Sprite Square
    {
        get
        {
            if (square == null) square = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            return square;
        }
    }

    static Sprite Dot
    {
        get
        {
            if (dot != null) return dot;
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d) * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            dot = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            return dot;
        }
    }

    void BuildArena()
    {
        var root = new GameObject("SurvivalArena").transform;
        const int order = -9;   // 배경(-10) 바로 위, 물고기·몬스터(0) 아래

        if (infiniteMap)
        {
            // 경계선 없이, 화면보다 조금 큰 타일에 장식을 깔고 LateUpdate 에서 돌려 씀
            float halfH = cam != null && cam.orthographic ? cam.orthographicSize : (ScreenBounds.Top - ScreenBounds.Bottom) * 0.5f;
            float halfW = halfH * (cam != null ? cam.aspect : 0.56f);
            tile = new Vector2(halfW * 2f * 1.5f + 2f, halfH * 2f * 1.4f + 2f);
            int count = Mathf.Max(40, Mathf.RoundToInt(tile.x * tile.y * 0.34f));
            var r = new System.Random(7);
            for (int i = 0; i < count; i++)
            {
                Vector2 p = new Vector2(((float)r.NextDouble() - 0.5f) * tile.x, ((float)r.NextDouble() - 0.5f) * tile.y);
                decor.Add(Decor(root, p, r, order));
            }
            return;
        }

        float t = 0.12f, far = 60f;

        // 맵 바깥을 어둡게
        Rect(root, "OutTop",    new Vector2(0, arena.yMax + far * 0.5f), new Vector2(far * 2, far), outsideColor, order);
        Rect(root, "OutBottom", new Vector2(0, arena.yMin - far * 0.5f), new Vector2(far * 2, far), outsideColor, order);
        Rect(root, "OutLeft",   new Vector2(arena.xMin - far * 0.5f, 0), new Vector2(far, arena.height), outsideColor, order);
        Rect(root, "OutRight",  new Vector2(arena.xMax + far * 0.5f, 0), new Vector2(far, arena.height), outsideColor, order);

        // 경계선
        Rect(root, "BorderTop",    new Vector2(0, arena.yMax), new Vector2(arena.width + t, t), borderColor, order + 1);
        Rect(root, "BorderBottom", new Vector2(0, arena.yMin), new Vector2(arena.width + t, t), borderColor, order + 1);
        Rect(root, "BorderLeft",   new Vector2(arena.xMin, 0), new Vector2(t, arena.height + t), borderColor, order + 1);
        Rect(root, "BorderRight",  new Vector2(arena.xMax, 0), new Vector2(t, arena.height + t), borderColor, order + 1);

        // 바닥에 흩어진 물방울/플랑크톤: 카메라가 움직일 때 '이동하고 있다'는 느낌을 줌
        var rnd = new System.Random(7);
        for (int i = 0; i < decorCount; i++)
            Decor(root, new Vector2(Mathf.Lerp(arena.xMin, arena.xMax, (float)rnd.NextDouble()),
                                    Mathf.Lerp(arena.yMin, arena.yMax, (float)rnd.NextDouble())), rnd, order);
    }

    /// <summary>바닥의 물방울/플랑크톤 하나</summary>
    static Transform Decor(Transform root, Vector2 pos, System.Random rnd, int order)
    {
        var go = new GameObject("Decor");
        go.transform.SetParent(root, false);
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * Mathf.Lerp(0.12f, 0.6f, (float)(rnd.NextDouble() * rnd.NextDouble()));
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Dot;
        sr.color = new Color(0.8f, 0.97f, 1f, Mathf.Lerp(0.08f, 0.28f, (float)rnd.NextDouble()));
        sr.sortingOrder = order;
        return go.transform;
    }

    static void Rect(Transform parent, string name, Vector2 center, Vector2 size, Color color, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Square;
        sr.color = color;
        sr.sortingOrder = order;
    }

    // ===== 스폰 =====

    void Update()
    {
        if (!GameManager.IsPlaying || source == null) return;

        float dt = Time.deltaTime;
        Elapsed += dt;

        spawnTimer -= dt;
        if (spawnTimer <= 0f)
        {
            int batch = 1 + Mathf.FloorToInt(Elapsed / batchGrowEvery);
            for (int i = 0; i < batch; i++) SpawnOne();
            spawnTimer = Mathf.Lerp(startInterval, minInterval, Mathf.Clamp01(Elapsed / rampDuration)) * Random.Range(0.8f, 1.2f);
        }

        swarmTimer -= dt;
        if (swarmTimer <= 0f) { SpawnSwarm(); swarmTimer = swarmInterval; }

        seahorseTimer -= dt;
        if (seahorseTimer <= 0f) { SpawnSeahorse(); seahorseTimer = Random.Range(seahorseInterval.x, seahorseInterval.y); }

        eliteTimer -= dt;
        if (eliteTimer <= 0f) { SpawnElite(); eliteTimer = eliteInterval; }
    }

    void SpawnOne()
    {
        if (Enemy.All.Count >= maxAlive) return;

        float wRusher = source.rusherPrefab != null ? 1f : 0f;
        float wAimed = source.aimedShooterPrefab != null && Elapsed >= aimedShooterFrom ? 0.22f : 0f;
        float wFan = source.fanShooterPrefab != null && Elapsed >= fanShooterFrom ? 0.12f : 0f;
        float total = wRusher + wAimed + wFan;
        if (total <= 0f) return;

        float r = Random.value * total;
        Enemy prefab = r < wRusher ? source.rusherPrefab : r < wRusher + wAimed ? source.aimedShooterPrefab : source.fanShooterPrefab;
        Spawn(prefab, EdgePosition(Random.Range(0f, 360f)));
    }

    /// <summary>화면 바로 바깥(대각선 반지름 + 여유)의 한 점. 맵 밖이면 맵 안으로 당김</summary>
    Vector2 EdgePosition(float angle)
    {
        Vector2 center = cam != null ? (Vector2)cam.transform.position : Vector2.zero;
        float halfW = ScreenBounds.Width * 0.5f, halfH = (ScreenBounds.Top - ScreenBounds.Bottom) * 0.5f;
        float radius = Mathf.Sqrt(halfW * halfW + halfH * halfH) + 0.8f;
        Vector2 p = center + (Vector2)(Quaternion.Euler(0f, 0f, angle) * Vector2.up) * radius;
        if (infiniteMap) return p;
        p.x = Mathf.Clamp(p.x, arena.xMin + 0.4f, arena.xMax - 0.4f);
        p.y = Mathf.Clamp(p.y, arena.yMin + 0.4f, arena.yMax - 0.4f);
        return p;
    }

    void SpawnSwarm()
    {
        if (source.rusherPrefab == null) return;
        float start = Random.Range(0f, 360f);
        for (int i = 0; i < swarmCount && Enemy.All.Count < maxAlive + swarmCount; i++)
            Spawn(source.rusherPrefab, EdgePosition(start + 360f / swarmCount * i));
        if (Player != null)
            FloatingText.Spawn(Player.transform.position + Vector3.up * 1.2f, "포위당했다!", new Color(1f, 0.5f, 0.5f), 5f);
    }

    void SpawnSeahorse()
    {
        if (source.seahorsePrefab == null || cam == null) return;
        bool fromLeft = Random.value < 0.5f;
        float x = fromLeft ? ScreenBounds.Left - 1f : ScreenBounds.Right + 1f;
        float y = Mathf.Lerp(ScreenBounds.Bottom, ScreenBounds.Top, Random.Range(0.35f, 0.75f));
        Spawn(source.seahorsePrefab, new Vector2(x, y));
    }

    void SpawnElite()
    {
        Enemy prefab = source.fanShooterPrefab != null ? source.fanShooterPrefab
                     : source.aimedShooterPrefab != null ? source.aimedShooterPrefab
                     : source.rusherPrefab;
        var e = Spawn(prefab, EdgePosition(Random.Range(0f, 360f)));
        if (e != null) e.MakeElite(eliteHpMul, eliteGoldMul, eliteSize, eliteTint);
    }

    Enemy Spawn(Enemy prefab, Vector2 pos)
    {
        if (prefab == null) return null;
        var e = Instantiate(prefab, pos, Quaternion.identity);
        e.Init(Difficulty, GoldMul, enemyHpScale);
        return e;
    }

    // ===== 경험치 / 레벨업 =====

    /// <summary>GameManager.AddGold 가 부름. 주운 골드만큼 경험치</summary>
    public void AddXp(int amount)
    {
        Xp += amount;
        while (Xp >= XpToNext)
        {
            Xp -= XpToNext;
            Level++;
            XpToNext = Need(Level);
            pendingLevelUps++;
        }
        if (ui != null) ui.SetXp(Level, Xp, XpToNext);
        if (pendingLevelUps > 0 && !choosing) ShowLevelUp();
    }

    void ShowLevelUp()
    {
        if (ui == null || !GameManager.IsPlaying) { pendingLevelUps = 0; return; }
        choosing = true;
        Time.timeScale = 0f;   // 고르는 동안 멈춤
        SfxPlayer.Play(SfxType.Evolve);
        ui.ShowChoices(SurvivalUpgrades.Pick(3, this), this, OnPicked);
    }

    void OnPicked(SurvivalUpgrade u)
    {
        u.Apply(this);
        upgradeLevels[u.Id] = LevelOf(u) + 1;
        if (ui != null) ui.SetUpgradeLevel(u, upgradeLevels[u.Id]);   // HUD 아이콘 줄에 표시
        if (Player != null)
            FloatingText.Spawn(Player.transform.position + Vector3.up * 0.9f, u.Name + "!", new Color(1f, 0.85f, 0.3f), 4.5f);

        pendingLevelUps--;
        if (pendingLevelUps > 0) { ShowLevelUp(); return; }

        ui.HideChoices();
        choosing = false;
        if (GameManager.IsPlaying) Time.timeScale = 1f;
    }

    /// <summary>'보물 상자' 보상: 경험치 없이 골드만</summary>
    public void GiveBonusGold(int amount)
    {
        if (gm != null) gm.AddGold(amount, false);
    }
}
