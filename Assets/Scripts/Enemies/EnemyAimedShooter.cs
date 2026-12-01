using UnityEngine;

/// <summary>몬스터 2: 화면 중단에 정지 → 플레이어 조준탄 연사 → 퇴장.</summary>
public class EnemyAimedShooter : Enemy
{
    public EnemyBullet bulletPrefab;

    [Header("이동")]
    public float enterSpeed = 3.5f;
    public float exitSpeed = 2.5f;
    [Tooltip("정지할 높이 (화면 비율 0=아래, 1=위)")]
    public Vector2 stopViewportY = new Vector2(0.55f, 0.8f);

    [Header("공격")]
    public float aimDelay = 0.5f;
    public int burstCount = 3;
    public float burstInterval = 0.5f;
    public float bulletSpeed = 4.5f;

    enum State { Enter, Attack, Exit }
    State state;
    float stopY, timer;
    int shotsLeft;

    void Reset()
    {
        baseHp = 45f; goldMin = 12; goldMax = 25; coinCountMin = 2; coinCountMax = 3;
        contactHurtsPlayer = true; dieOnContact = false;
    }

    void Start()
    {
        stopY = ScreenBounds.ViewportY(Random.Range(stopViewportY.x, stopViewportY.y));
    }

    [Header("서바이벌: 플레이어와 거리를 두고 조준탄")]
    public float keepDistance = 4.5f;
    public float burstRest = 2.2f;
    float survivalTimer = 1.2f;

    void SurvivalMove(float dt)
    {
        if (Player == null || Player.IsDead) return;
        Vector2 to = Player.transform.position - transform.position;
        float dist = to.magnitude;
        // 너무 멀면 다가오고, 너무 가까우면 물러남
        float move = dist > keepDistance + 0.8f ? 1f : dist < keepDistance - 0.8f ? -1f : 0f;
        if (dist > 0.01f) transform.position += (Vector3)(to / dist * move * enterSpeed * 0.6f * dt);

        survivalTimer -= dt;
        if (survivalTimer > 0f) return;
        FireAimed();
        if (--shotsLeft > 0) survivalTimer = burstInterval;
        else { shotsLeft = burstCount + (difficulty >= 3f ? 1 : 0); survivalTimer = burstRest; }
    }

    protected override void Move(float dt)
    {
        if (GameMode.Survival)
        {
            if (shotsLeft <= 0) shotsLeft = burstCount;
            SurvivalMove(dt);
            return;
        }

        switch (state)
        {
            case State.Enter:
                transform.position += Vector3.down * enterSpeed * dt;
                if (transform.position.y <= stopY)
                {
                    state = State.Attack;
                    timer = aimDelay;
                    shotsLeft = burstCount + (difficulty >= 3f ? 1 : 0);
                }
                break;

            case State.Attack:
                timer -= dt;
                if (timer <= 0f)
                {
                    FireAimed();
                    timer = burstInterval;
                    if (--shotsLeft <= 0) state = State.Exit;
                }
                break;

            case State.Exit:
                transform.position += Vector3.down * exitSpeed * dt;
                break;
        }
    }

    void FireAimed()
    {
        if (bulletPrefab == null || Player == null || Player.IsDead) return;
        Vector2 dir = Player.transform.position - transform.position;
        var b = Instantiate(bulletPrefab, transform.position, Quaternion.identity);
        b.Init(dir, bulletSpeed * BulletSpeedMul);
    }
}
