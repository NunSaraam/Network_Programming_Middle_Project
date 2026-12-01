using UnityEngine;

/// <summary>
/// 드롭 골드 코인. 값에 따라 크기/색이 달라진다 (동/은/금).
/// 튀어 오른 뒤 천천히 가라앉고, 플레이어가 가까이 오면 자석처럼 빨려온다.
/// 물리 충돌 대신 거리 계산으로 획득 → 콜라이더 불필요.
/// </summary>
public class Coin : MonoBehaviour
{
    public SpriteRenderer sr;

    [Header("움직임")]
    public float magnetRadius = 2.2f;
    public float magnetAccel = 30f;
    public float maxMagnetSpeed = 14f;
    public float collectRadius = 0.45f;
    public float gravity = 6f;
    public float maxFallSpeed = 1.8f;
    public float lifeTime = 10f;

    [Header("크기별 등급")]
    public int silverThreshold = 20;
    public int goldThreshold = 80;
    public Color bronzeColor = new Color(0.85f, 0.55f, 0.25f);
    public Color silverColor = new Color(0.85f, 0.9f, 1f);
    public Color goldColor = new Color(1f, 0.85f, 0.2f);

    /// <summary>[기말] 서바이벌 '자석 비늘' 강화 배율. SurvivalDirector 가 씬 시작 때 1로 초기화</summary>
    public static float MagnetMul = 1f;
    [Tooltip("서바이벌: 바닥에 머무는 시간(초). 경험치 보석처럼 떠 있음")]
    public float survivalLifeTime = 45f;

    int value;
    Vector2 velocity;
    bool magnet;
    float life;

    void Awake()
    {
        if (sr == null) sr = GetComponentInChildren<SpriteRenderer>();
    }

    public void Init(int value)
    {
        this.value = value;

        float scale; Color color;
        if (value >= goldThreshold)        { scale = 0.55f; color = goldColor; }
        else if (value >= silverThreshold) { scale = 0.4f;  color = silverColor; }
        else                               { scale = 0.28f; color = bronzeColor; }

        transform.localScale = Vector3.one * scale;
        if (sr != null) sr.color = color;

        velocity = new Vector2(Random.Range(-1.8f, 1.8f), Random.Range(2f, 4.5f));
        if (GameMode.Survival) velocity = Random.insideUnitCircle * 2.5f;   // 위아래 개념이 없으니 사방으로 살짝 튐
        life = GameMode.Survival ? survivalLifeTime : lifeTime;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        var player = PlayerController.Instance;

        if (player != null && !player.IsDead)
        {
            Vector2 to = player.transform.position - transform.position;
            float dist = to.magnitude;
            if (dist <= collectRadius) { Collect(); return; }
            if (dist <= magnetRadius * MagnetMul) magnet = true;

            if (magnet)
            {
                float speed = Mathf.Min(velocity.magnitude + magnetAccel * dt, maxMagnetSpeed);
                velocity = to.normalized * speed;
            }
        }
        else
        {
            magnet = false;
        }

        if (!magnet)
        {
            if (GameMode.Survival)
                velocity = Vector2.MoveTowards(velocity, Vector2.zero, 6f * dt);   // 가라앉지 않고 그 자리에 멈춤
            else
            {
                velocity.y = Mathf.Max(velocity.y - gravity * dt, -maxFallSpeed);
                velocity.x = Mathf.MoveTowards(velocity.x, 0f, 2f * dt);
            }
            life -= dt;
        }

        transform.position += (Vector3)(velocity * dt);

        bool lost = GameMode.Survival
            ? player != null && (player.transform.position - transform.position).sqrMagnitude > Enemy.SurvivalDespawnDistance * Enemy.SurvivalDespawnDistance
            : transform.position.y < ScreenBounds.Bottom - 1f;
        if (life <= 0f || lost)
            Destroy(gameObject);
    }

    void Collect()
    {
        var gm = GameManager.Instance;
        if (gm != null) gm.AddGold(value);
        SfxPlayer.Play(SfxType.Coin, 0.5f);

        // 획득 피드백: "+12 G" (큰 코인일수록 글자도 크게)
        float size = value >= goldThreshold ? 5f : value >= silverThreshold ? 4.2f : 3.5f;
        Color textColor = Color.Lerp(sr != null ? sr.color : goldColor, Color.white, 0.25f);
        FloatingText.Spawn(transform.position + Vector3.up * 0.3f, $"+{value} G", textColor, size);

        Destroy(gameObject);
    }
}
