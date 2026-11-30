using UnityEngine;
using UnityEngine.Networking;
using System.Collections;

/// <summary>
/// [11강 실습 12] 광고를 몇 번 보여 줬는지 세어 Realtime Database 의 adstats/{uid}/{종류} 에 숫자로 올림.
/// 기기(PlayerPrefs)에 누적하고, 로그인 상태면 서버에도 덮어씀.
/// </summary>
public class AdStats : MonoBehaviour
{
    public string dbUrl;                                   // Realtime Database 주소. 끝에 / 없이 (GoldSaver 와 같은 주소)
    public static AdStats Instance;

    void Awake() { Instance = this; }

    public void Count(string kind)                         // "interstitial" 또는 "rewarded"
    {
        int n = PlayerPrefs.GetInt("ad_" + kind, 0) + 1;   // 기기에 누적
        PlayerPrefs.SetInt("ad_" + kind, n); PlayerPrefs.Save();
        if (AuthManager.Uid != "") StartCoroutine(Put(kind, n));
    }

    IEnumerator Put(string kind, int n)
    {
        string url = dbUrl + "/adstats/" + AuthManager.Uid + "/" + kind + ".json?auth=" + AuthManager.IdToken;
        UnityWebRequest req = UnityWebRequest.Put(url, n.ToString());         // 본문은 숫자 하나
        req.SetRequestHeader("Content-Type", "application/json");
        yield return req.SendWebRequest();
        Debug.Log(req.result == UnityWebRequest.Result.Success ? "adstats " + kind + " = " + n : "adstats failed " + req.error);
    }
}
