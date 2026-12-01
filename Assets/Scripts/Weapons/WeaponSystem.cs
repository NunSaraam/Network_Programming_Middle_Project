using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 플레이어 자동 공격. 진화 단계의 AttackPattern에 따라 탄막을 생성한다.
/// </summary>
public class WeaponSystem : MonoBehaviour
{
    [Header("프리팹")]
    public Projectile projectilePrefab;
    public BeamAttack beamPrefab;
    public BlackHole blackHolePrefab;

    [Header("발사 위치 (비우면 자기 위치)")]
    public Transform firePoint;

    [Header("레이저 / 촉수")]
    public float laserLength = 14f;
    public float laserDuration = 0.8f;
    public float tentacleLength = 5f;
    public float tentacleDuration = 0.6f;

    [Header("특수탄")]
    public int shardSplitCount = 8;
    public float sawSpinSpeed = 900f;

    [Header("[기말] 서바이벌 강화 (레벨업으로 오름. 기본값이면 중간 프로젝트와 동일)")]
    [Tooltip("켜면 가장 가까운 적 쪽으로 조준 (서바이벌)")]
    public bool autoAim;
    public float autoAimRange = 14f;
    public float damageMul = 1f;
    public float fireRateMul = 1f;
    public float scaleMul = 1f;
    public int extraCount;

    FishStage data;
    PlayerController owner;
    float cooldown;
    float lastAim;              // 적이 없을 때는 마지막 조준 방향 유지
    float curDamage, curScale;  // 이번 발사의 데미지 / 크기 (강화 배율 반영)

    public void Setup(FishStage stage, PlayerController player)
    {
        data = stage;
        owner = player;
        cooldown = 0.3f;
        if (firePoint == null) firePoint = transform;
    }

    void Update()
    {
        if (data == null || owner == null || !owner.CanShoot) return;

        cooldown -= Time.deltaTime;
        if (cooldown > 0f) return;

        cooldown = data.FireInterval / Mathf.Max(0.1f, fireRateMul);
        Fire();
    }

    /// <summary>가장 가까운 적 방향의 각도 (0도 = 위쪽). 범위 안에 적이 없으면 마지막 방향</summary>
    float AimAngle(Vector2 origin)
    {
        Enemy best = null;
        float bestSqr = autoAimRange * autoAimRange;
        foreach (var e in Enemy.All)
        {
            if (e == null || e.IsDead) continue;
            float d = ((Vector2)e.transform.position - origin).sqrMagnitude;
            if (d < bestSqr) { bestSqr = d; best = e; }
        }
        if (best != null) lastAim = Vector2.SignedAngle(Vector2.up, (Vector2)best.transform.position - origin);
        return lastAim;
    }

    void Fire()
    {
        Vector2 origin = firePoint.position;
        SfxPlayer.Play(SfxType.Shoot, 0.25f);

        float aim = autoAim ? AimAngle(origin) : 0f;   // 스테이지 모드는 항상 위(0도)
        int count = data.Count + extraCount;
        curDamage = data.Damage * damageMul;
        curScale = data.Scale * scaleMul;

        switch (data.Pattern)
        {
            case AttackPattern.Single:
                // 갈래 강화를 받으면 좁은 부채꼴로 퍼짐
                foreach (float a in FanAngles(count, 10f * (count - 1))) Shoot(origin, aim + a);
                break;

            case AttackPattern.Parallel:
                Vector2 side = Dir(aim - 90f);              // 조준 방향의 오른쪽
                for (int i = 0; i < count; i++)
                {
                    float offset = (i - (count - 1) * 0.5f) * data.Spread;
                    Shoot(origin + side * offset, aim);
                }
                break;

            case AttackPattern.Fan:
                foreach (float a in FanAngles(count, data.Spread)) Shoot(origin, aim + a);
                break;

            case AttackPattern.Radial:
                for (int i = 0; i < count; i++) Shoot(origin, aim + 360f / count * i);
                break;

            case AttackPattern.SpinPierce:
                foreach (float a in FanAngles(count, data.Spread))
                    Shoot(origin, aim + a, pierce: 999, spin: sawSpinSpeed);
                break;

            case AttackPattern.Shard:
                foreach (float a in FanAngles(count, data.Spread))
                    Shoot(origin, aim + a, split: shardSplitCount);
                break;

            case AttackPattern.Laser:
                foreach (float a in FanAngles(count, data.Spread))
                    SpawnBeam(aim + a, 0f, laserLength, laserDuration);
                break;

            case AttackPattern.Tentacle:
                for (int i = 0; i < count; i++)
                {
                    float sign = (i % 2 == 0) ? 1f : -1f;           // 좌→우, 우→좌 번갈아 휘두름
                    float length = tentacleLength * (1f + 0.3f * (i / 2));
                    SpawnBeam(aim + sign * data.Spread * 0.5f, -sign * data.Spread, length, tentacleDuration);
                }
                break;

            case AttackPattern.BlackHole:
                if (blackHolePrefab == null) break;
                foreach (float a in FanAngles(count, data.Spread))
                {
                    var bh = Instantiate(blackHolePrefab, origin, Quaternion.identity);
                    bh.Init(curDamage, Dir(aim + a), data.Speed, curScale, data.Tint);
                }
                break;
        }
    }

    void Shoot(Vector2 origin, float angle, int pierce = 0, float spin = 0f, int split = 0)
    {
        if (projectilePrefab == null) return;
        var p = Instantiate(projectilePrefab, origin, Quaternion.Euler(0f, 0f, angle));
        p.Init(curDamage, Dir(angle), data.Speed, curScale, pierce, spin, split, data.Tint);
    }

    void SpawnBeam(float startAngle, float sweep, float length, float duration)
    {
        if (beamPrefab == null) return;
        var beam = Instantiate(beamPrefab, firePoint.position, Quaternion.identity);
        beam.Init(firePoint, curDamage, startAngle, sweep, length, curScale, duration, data.Tint);
    }

    /// <summary>0도 = 위쪽, +각도 = 왼쪽(반시계)</summary>
    static Vector2 Dir(float angle) => Quaternion.Euler(0f, 0f, angle) * Vector2.up;

    static IEnumerable<float> FanAngles(int count, float spread)
    {
        if (count <= 1) { yield return 0f; yield break; }
        for (int i = 0; i < count; i++)
            yield return -spread * 0.5f + spread * i / (count - 1);
    }
}
