using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [기말] 서바이벌 화면 UI (경험치 바 + 레벨업 강화 선택 창).
/// 씬에 만들 필요 없이 SurvivalDirector 가 실행 중에 코드로 만든다.
/// 폰트는 HUD 골드 글자의 폰트(Paperlogy)를 그대로 쓴다.
/// </summary>
public class SurvivalUI : MonoBehaviour
{
    public Color xpColor = new Color(0.31f, 0.82f, 0.91f);       // 라이트 시안 #4FD0E8
    public Color panelColor = new Color(0.02f, 0.07f, 0.16f, 0.85f);
    public Color cardColor = new Color(0.04f, 0.23f, 0.44f, 0.97f); // 딥 오션 블루
    public Color cardEdge = new Color(1f, 0.83f, 0.3f);            // 포인트 골드 #FFD34D
    [Tooltip("창이 뜬 직후 이 시간(초) 동안은 눌리지 않음 (조작하다 실수로 고르는 것 방지)")]
    public float inputDelay = 0.35f;

    [Tooltip("경험치 바 높이 (화면 높이 비율)")]
    public float barHeight = 0.024f;
    [Tooltip("HUD 단계 글자와 경험치 바 사이 간격 (화면 높이 비율)")]
    public float barGap = 0.008f;
    [Tooltip("단계 글자를 못 찾았을 때 경험치 바 위쪽 위치 (화면 높이 비율)")]
    public float fallbackBarTop = 0.84f;

    TMP_FontAsset font;
    [Header("획득한 강화 아이콘 줄 (경험치 바 아래)")]
    [Tooltip("아이콘 줄 높이 (화면 높이 비율)")]
    public float iconRowHeight = 0.048f;
    public float iconSpacing = 6f;

    RectTransform xpFill;
    TMP_Text xpText;
    GameObject panel;
    readonly List<Button> cards = new List<Button>();
    readonly List<TMP_Text> cardTexts = new List<TMP_Text>();
    readonly List<Image> cardIcons = new List<Image>();

    RectTransform iconRow;
    class Slot { public RectTransform rt; public TMP_Text level; }
    readonly Dictionary<string, Slot> slots = new Dictionary<string, Slot>();
    readonly List<string> slotOrder = new List<string>();

    public void Build(InGameUI hud)
    {
        Canvas canvas = null;
        if (hud != null && hud.goldText != null)
        {
            font = hud.goldText.font;
            canvas = hud.goldText.canvas != null ? hud.goldText.canvas.rootCanvas : null;
        }
        if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null) { Debug.LogWarning("[서바이벌] Canvas 를 찾지 못해 UI 를 만들지 않음"); return; }
        var root = (RectTransform)canvas.transform;

        // --- 경험치 바 (HUD 아래)
        var bar = NewImage("SurvivalXpBar", root, new Color(0f, 0f, 0f, 0.55f));
        float barTop = BelowStageText(hud, canvas);   // HUD 의 "Lv.13 둔클레오스테우스" 글자 바로 아래
        Anchor(bar.rectTransform, new Vector2(0.04f, barTop - barHeight), new Vector2(0.96f, barTop));
        // 결과창보다 뒤에 그려지도록 결과창 바로 앞 순서에 넣음
        if (hud != null && hud.resultPanel != null && hud.resultPanel.transform.parent == root)
            bar.transform.SetSiblingIndex(hud.resultPanel.transform.GetSiblingIndex());

        var fill = NewImage("Fill", bar.rectTransform, xpColor);
        xpFill = fill.rectTransform;
        Anchor(xpFill, Vector2.zero, new Vector2(0f, 1f));
        xpText = NewText("Label", bar.rectTransform, "", 18, Color.white);
        Anchor(xpText.rectTransform, Vector2.zero, Vector2.one);

        // --- 획득한 강화 아이콘 줄 (경험치 바 바로 아래, 왼쪽부터 얻은 순서대로)
        var row = new GameObject("SurvivalUpgradeIcons", typeof(RectTransform));
        row.transform.SetParent(root, false);
        iconRow = (RectTransform)row.transform;
        float rowTop = barTop - barHeight - barGap;
        Anchor(iconRow, new Vector2(0.04f, rowTop - iconRowHeight), new Vector2(0.96f, rowTop));
        iconRow.SetSiblingIndex(bar.transform.GetSiblingIndex() + 1);

        // --- 레벨업 창 (맨 위)
        var p = NewImage("LevelUpPanel", root, panelColor);
        panel = p.gameObject;
        Anchor(p.rectTransform, Vector2.zero, Vector2.one);

        var title = NewText("Title", p.rectTransform, "레벨 업!\n<size=55%>강화를 하나 고르세요</size>", 46, cardEdge);
        Anchor(title.rectTransform, new Vector2(0.05f, 0.72f), new Vector2(0.95f, 0.86f));

        for (int i = 0; i < 3; i++)
        {
            float y0 = 0.53f - i * 0.16f;
            var card = NewImage("Card" + i, p.rectTransform, cardColor);
            Anchor(card.rectTransform, new Vector2(0.08f, y0), new Vector2(0.92f, y0 + 0.135f));
            var outline = card.gameObject.AddComponent<Outline>();
            outline.effectColor = cardEdge;
            outline.effectDistance = new Vector2(3f, -3f);

            var btn = card.gameObject.AddComponent<Button>();
            btn.targetGraphic = card;

            // 왼쪽 아이콘 (정사각형 크기는 창을 띄울 때 카드 높이에 맞춤)
            var icon = NewImage("Icon", card.rectTransform, Color.white);
            icon.raycastTarget = false;
            icon.preserveAspect = true;
            var irt = icon.rectTransform;
            irt.anchorMin = irt.anchorMax = new Vector2(0f, 0.5f);
            irt.pivot = new Vector2(0f, 0.5f);
            irt.anchoredPosition = new Vector2(14f, 0f);

            var label = NewText("Text", card.rectTransform, "", 30, Color.white);
            Anchor(label.rectTransform, new Vector2(0.27f, 0.08f), new Vector2(0.97f, 0.92f));
            label.alignment = TextAlignmentOptions.MidlineLeft;
            cards.Add(btn);
            cardTexts.Add(label);
            cardIcons.Add(icon);
        }

        panel.transform.SetAsLastSibling();
        panel.SetActive(false);
    }

    /// <summary>HUD 단계 글자(stageText)의 실제 글자 아래쪽 높이를 화면 비율(0=아래, 1=위)로. 못 찾으면 기본값</summary>
    float BelowStageText(InGameUI hud, Canvas canvas)
    {
        if (hud == null || hud.stageText == null) return fallbackBarTop;
        Canvas.ForceUpdateCanvases();
        hud.stageText.ForceMeshUpdate();
        var t = hud.stageText;
        // 글자 상자(rect)가 아니라 실제 글자가 그려진 범위의 아래쪽
        float localBottom = t.textBounds.size.y > 0f ? t.textBounds.min.y : t.rectTransform.rect.yMin;
        Vector3 world = t.rectTransform.TransformPoint(new Vector3(0f, localBottom, 0f));
        Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        float screenY = RectTransformUtility.WorldToScreenPoint(cam, world).y;
        float top = screenY / Mathf.Max(1, Screen.height) - barGap;
        return Mathf.Clamp(top, barHeight + 0.1f, 0.98f);
    }

    public void SetXp(int level, int xp, int need)
    {
        if (xpFill == null) return;
        xpFill.anchorMax = new Vector2(Mathf.Clamp01(need > 0 ? xp / (float)need : 0f), 1f);
        xpText.text = $"Lv.{level}   {xp} / {need}";
    }

    public void ShowChoices(IList<SurvivalUpgrade> picks, SurvivalDirector d, Action<SurvivalUpgrade> onPick)
    {
        if (panel == null) { if (picks.Count > 0) onPick(picks[0]); return; }   // UI 가 없으면 첫 번째 자동 선택

        panel.SetActive(true);
        panel.transform.SetAsLastSibling();
        Canvas.ForceUpdateCanvases();   // 카드 크기를 알아야 아이콘을 정사각형으로 맞출 수 있음
        for (int i = 0; i < cards.Count; i++)
        {
            bool has = i < picks.Count;
            cards[i].gameObject.SetActive(has);
            cards[i].onClick.RemoveAllListeners();
            cards[i].interactable = false;
            if (!has) continue;

            var u = picks[i];
            int lv = d.LevelOf(u);
            string level = u.MaxLevel >= 99 ? "" : lv == 0 ? "  <size=60%><color=#FFD34D>NEW</color></size>"
                                                         : $"  <size=60%>Lv.{lv} → {lv + 1}</size>";
            cardTexts[i].text = $"<b>{u.Name}</b>{level}\n<size=70%><color=#BFF4FF>{u.Desc}</color></size>";

            var icon = cardIcons[i];
            icon.sprite = SurvivalIcons.Get(u.Id);
            icon.enabled = icon.sprite != null;
            float h = ((RectTransform)cards[i].transform).rect.height * 0.78f;
            icon.rectTransform.sizeDelta = new Vector2(h, h);
            cards[i].onClick.AddListener(() => onPick(u));
        }
        StartCoroutine(EnableAfterDelay());
    }

    IEnumerator EnableAfterDelay()
    {
        yield return new WaitForSecondsRealtime(inputDelay);   // 게임이 멈춰 있으므로 실제 시간으로
        foreach (var c in cards) c.interactable = true;
    }

    public void HideChoices()
    {
        if (panel != null) panel.SetActive(false);
    }

    /// <summary>
    /// 강화를 얻을 때마다 부름: 아이콘 줄에 그 강화가 없으면 새로 추가, 있으면 레벨 숫자를 올리고 톡 튀게 함.
    /// 즉시 효과(하트 회복, 보물 상자)는 쌓이는 게 아니라서 표시하지 않음.
    /// </summary>
    public void SetUpgradeLevel(SurvivalUpgrade u, int level)
    {
        if (iconRow == null || u.MaxLevel >= 99) return;

        if (!slots.TryGetValue(u.Id, out Slot slot))
        {
            slot = NewSlot(u);
            slots[u.Id] = slot;
            slotOrder.Add(u.Id);
            LayoutSlots();
        }
        slot.level.text = level >= u.MaxLevel ? "<color=#FFD34D>MAX</color>" : level.ToString();
        StartCoroutine(Pop(slot.rt));
    }

    Slot NewSlot(SurvivalUpgrade u)
    {
        var img = NewImage("Icon_" + u.Id, iconRow, Color.white);
        img.sprite = SurvivalIcons.Get(u.Id);
        img.preserveAspect = true;
        img.raycastTarget = false;
        if (img.sprite == null) img.color = cardColor;   // 아이콘 파일이 없으면 색 상자로

        var rt = img.rectTransform;
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 0.5f);

        // 오른쪽 아래 레벨 숫자 (어두운 받침 위에)
        var badge = NewImage("Badge", rt, new Color(0.02f, 0.07f, 0.16f, 0.85f));
        badge.raycastTarget = false;
        Anchor(badge.rectTransform, new Vector2(0.42f, -0.08f), new Vector2(1.08f, 0.38f));
        var lv = NewText("Level", badge.rectTransform, "1", 18, Color.white);
        Anchor(lv.rectTransform, Vector2.zero, Vector2.one);
        lv.fontStyle = FontStyles.Bold;

        return new Slot { rt = rt, level = lv };
    }

    /// <summary>아이콘을 왼쪽부터 정사각형으로 나란히 배치 (줄 높이 = 아이콘 크기)</summary>
    void LayoutSlots()
    {
        Canvas.ForceUpdateCanvases();
        float size = iconRow.rect.height;
        for (int i = 0; i < slotOrder.Count; i++)
        {
            var rt = slots[slotOrder[i]].rt;
            rt.sizeDelta = new Vector2(size, 0f);
            rt.anchoredPosition = new Vector2(i * (size + iconSpacing), 0f);
        }
    }

    static IEnumerator Pop(RectTransform rt)
    {
        for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
        {
            rt.localScale = Vector3.one * (1f + 0.35f * Mathf.Sin(t / 0.35f * Mathf.PI));
            yield return null;
        }
        rt.localScale = Vector3.one;
    }

    // ===== 만들기 도우미 =====

    static Image NewImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = color;
        return img;
    }

    TMP_Text NewText(string name, Transform parent, string text, float size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.enableAutoSizing = true;
        t.fontSizeMin = 12f;
        t.fontSizeMax = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        return t;
    }

    static void Anchor(RectTransform rt, Vector2 min, Vector2 max)
    {
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
