using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [기말] 강화 아이콘 불러오기: Assets/Resources/SurvivalIcons/{강화 Id}.png
/// (damage, rate, count, size, speed, magnet, dive, heal, bonus)
/// 텍스처로 읽어서 코드로 스프라이트를 만들기 때문에 PNG 의 Texture Type 설정과 상관없이 동작한다.
/// </summary>
public static class SurvivalIcons
{
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    public static Sprite Get(string id)
    {
        if (cache.TryGetValue(id, out Sprite s)) return s;
        var tex = Resources.Load<Texture2D>("SurvivalIcons/" + id);
        s = tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f) : null;
        if (s == null) Debug.LogWarning("[서바이벌] 아이콘 없음: Resources/SurvivalIcons/" + id);
        cache[id] = s;
        return s;
    }
}
