using UnityEngine;

/// <summary>
/// 몬스터 1: 돌진형.
///  - 스테이지: 등장 순간 플레이어 쪽으로 살짝 조준해서 직진.
///  - [기말] 서바이벌: 플레이어를 계속 쫓아가는 무리 (속도는 느리게, 방향을 조금씩 틂).
/// </summary>
public class EnemyRusher : Enemy
{
    public float speed = 5f;
    [Range(0f, 1f)] public float aimStrength = 0.35f;

    [Header("서바이벌")]
    [Tooltip("서바이벌 이동 속도 = Speed × 이 값")]
    public float survivalSpeedMul = 0.42f;
    [Tooltip("초당 방향을 트는 각도")]
    public float survivalTurnSpeed = 220f;

    Vector2 dir = Vector2.down;

    void Reset()
    {
        baseHp = 20f; goldMin = 5; goldMax = 12; coinCountMin = 1; coinCountMax = 2;
        contactHurtsPlayer = true; dieOnContact = true;
    }

    void Start()
    {
        if (Player != null)
        {
            Vector2 toPlayer = ((Vector2)(Player.transform.position - transform.position)).normalized;
            dir = GameMode.Survival ? toPlayer : Vector2.Lerp(Vector2.down, toPlayer, aimStrength).normalized;
        }
        FaceDir();
    }

    // 스프라이트가 아래를 보고 있다고 가정
    void FaceDir() => transform.rotation = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.down, dir));

    protected override void Move(float dt)
    {
        if (!GameMode.Survival)
        {
            transform.position += (Vector3)(dir * speed * dt);
            return;
        }

        // 서바이벌: 플레이어 쪽으로 조금씩 방향을 틀며 추격. 시간이 지날수록 조금 빨라짐 (최대 1.5배)
        if (Player != null && !Player.IsDead)
        {
            Vector2 to = Player.transform.position - transform.position;
            if (to.sqrMagnitude > 0.0001f)
            {
                float target = Vector2.SignedAngle(Vector2.up, to);
                float current = Vector2.SignedAngle(Vector2.up, dir);
                float next = Mathf.MoveTowardsAngle(current, target, survivalTurnSpeed * dt);
                dir = Quaternion.Euler(0f, 0f, next) * Vector2.up;
            }
        }
        float mul = Mathf.Min(1f + (difficulty - 1f) * 0.12f, 1.5f);
        transform.position += (Vector3)(dir * speed * survivalSpeedMul * mul * dt);
        FaceDir();
    }
}
