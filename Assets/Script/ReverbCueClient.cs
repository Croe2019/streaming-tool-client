using System;
using System.Text;
using TMPro;
using UnityEngine;
using NativeWebSocket;
using System.Text.RegularExpressions;

public class ReverbCueClient : MonoBehaviour
{
    [Header("Reverb Connection")]
    [SerializeField] private string host = "127.0.0.1";
    [SerializeField] private int port = 8080;
    [SerializeField] private string appKey = "ny3ymod22kgkbhcafyaq";
    [SerializeField] private string channel = "show.1";

    [Header("Cue Targets")]
    [SerializeField] private TMP_Text subtitleText;
    [SerializeField] private AudioSource seAudioSource;

    private WebSocket ws;

    [Serializable]
    private class PusherEnvelope
    {
        public string @event;
        public string data;      // 注意: ここは JSON文字列で来ることが多い
        public string channel;
    }

    [Serializable]
    private class ConnectionEstablishedData
    {
        public string socket_id;
        public int activity_timeout;
    }

    [Serializable]
    private class CueData
    {
        public string type;
        public CuePayload payload;
        public int showId;
    }

    [Serializable]
    private class CuePayload
    {
        public string text;       // subtitle
        public int durationMs;    // subtitle（ms）
        public float duration;    // subtitle（秒）※将来互換用
        public string name;       // se
        public float volume;      // se
    }


    private async void Start()
    {
        Debug.Log("[UI TEST] Start called");

        if (subtitleText == null)
        {
            Debug.LogError("[UI TEST] subtitleText is NULL");
            return;
        }

        subtitleText.gameObject.SetActive(true);
        subtitleText.text = "UI TEST";
        subtitleText.color = Color.red;

        Debug.Log("[UI TEST] Set text OK: " + subtitleText.gameObject.name);
        // ws URL（Pusher互換）
        var url = $"ws://{host}:{port}/app/{appKey}?protocol=7&client=unity&version=1.0&flash=false";
        ws = new WebSocket(url);

        ws.OnOpen += () =>
        {
            Debug.Log("[WS] Connected");
        };

        ws.OnError += (e) =>
        {
            Debug.LogError($"[WS] Error: {e}");
        };

        ws.OnClose += (e) =>
        {
            Debug.Log($"[WS] Closed: {e}");
        };

        ws.OnMessage += (bytes) =>
        {
            var msg = Encoding.UTF8.GetString(bytes);
            Debug.Log("[WS RAW] " + msg);
            HandleMessage(msg);
        };


        await ws.Connect();
    }

    private void Update()
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        ws?.DispatchMessageQueue();
#endif
    }


    private async void OnApplicationQuit()
    {
        if (ws != null)
        {
            await ws.Close();
        }
    }

    private void HandleMessage(string raw)
    {
        // まず外側の envelope を読む
        PusherEnvelope env;
        try
        {
            env = JsonUtility.FromJson<PusherEnvelope>(raw);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[WS] Unparseable message: {raw}\n{ex}");
            return;
        }

        if (env == null || string.IsNullOrEmpty(env.@event))
        {
            Debug.LogWarning($"[WS] Empty envelope: {raw}");
            return;
        }

        // 接続確立 → subscribe
        if (env.@event == "pusher:connection_established")
        {
            // data は JSON文字列として入っていることが多い
            var dataJson = env.data;
            // JsonUtility は "..." で囲まれた JSON文字列に弱いので、必要なら軽く整形
            dataJson = UnwrapIfQuotedJson(dataJson);

            var established = JsonUtility.FromJson<ConnectionEstablishedData>(dataJson);
            Debug.Log($"[WS] Established socket_id={established.socket_id}");

            SendSubscribe(channel);
            return;
        }

        // ping/pong
        if (env.@event == "pusher:ping")
        {
            SendPong();
            return;
        }

        // 実イベント
        if (env.@event == "cue.fired" || env.@event == ".cue.fired")
        {
            // ★ここが必須：data は文字列JSONなので剥がす
            var dataJson = UnwrapIfQuotedJson(env.data);
            Debug.Log("[CUE DATA JSON] " + dataJson);

            var cue = JsonUtility.FromJson<CueData>(dataJson);
            ApplyCue(cue);
            return;
        }


        // デバッグ用
        // Debug.Log($"[WS] {env.@event} raw={raw}");
    }

    private async void SendSubscribe(string channelName)
    {
        // public channel なので auth 不要
        var payload = new
        {
            @event = "pusher:subscribe",
            data = new
            {
                channel = channelName
            }
        };

        var json = JsonSerialize(payload);
        Debug.Log($"[WS] Subscribe => {channelName}");
        await ws.SendText(json);
    }

    private async void SendPong()
    {
        var payload = new { @event = "pusher:pong", data = "{}" };
        await ws.SendText(JsonSerialize(payload));
    }

    private void ApplyCue(CueData cue)
    {
        if (cue == null) return;

        switch (cue.type)
        {
            case "subtitle":
                ApplySubtitle(cue.payload);
                break;

            case "se":
                ApplySe(cue.payload);
                break;

            default:
                Debug.LogWarning($"[CUE] Unknown type: {cue.type}");
                break;
        }
    }

    private void ApplySubtitle(CuePayload p)
    {
        Debug.Log("[SUBTITLE RAW] " + p.text);

        if (subtitleText == null) { Debug.LogError("[SUBTITLE] subtitleText is NULL"); return; }

        subtitleText.text = p?.text ?? "";
        Debug.Log($"[SUBTITLE] text='{subtitleText.text}' durationMs={p?.durationMs} duration={p?.duration}");

        float durSec = 3f;
        if (p != null)
        {
            if (p.durationMs > 0) durSec = p.durationMs / 1000f;
            else if (p.duration > 0f) durSec = p.duration;
        }

        CancelInvoke(nameof(ClearSubtitle));
        Invoke(nameof(ClearSubtitle), durSec);
    }


    private void ClearSubtitle()
    {
        if (subtitleText != null) subtitleText.text = "";
    }

    private void ApplySe(CuePayload p)
    {
        if (seAudioSource == null) return;

        // 最小：Resources/SE/ に wav/ogg を置いて name で引く
        if (string.IsNullOrEmpty(p.name))
        {
            Debug.LogWarning("[SE] payload.name is empty");
            return;
        }

        var clip = Resources.Load<AudioClip>($"SE/{p.name}");
        if (clip == null)
        {
            Debug.LogWarning($"[SE] clip not found: Resources/SE/{p.name}");
            return;
        }

        var vol = (p.volume <= 0f) ? 1f : p.volume;
        seAudioSource.PlayOneShot(clip, vol);
    }

    /// <summary>
    /// JsonUtility は汎用 JSON に弱いので、最小限の JSON 生成を自前に逃がす
    /// </summary>
    private static string JsonSerialize(object obj)
    {
        // Unity の JsonUtility は匿名型を直接扱えないので、最低限 string を組み立てる
        // ここは実運用では Newtonsoft.Json 等に差し替え推奨
        // 最小プロトタイプなので subscribe/pong だけ手組みする
        if (obj is null) return "{}";
        var t = obj.GetType();
        var eventProp = t.GetProperty("event") ?? t.GetProperty("@event");
        var dataProp = t.GetProperty("data");

        var ev = eventProp?.GetValue(obj)?.ToString() ?? "";
        var data = dataProp?.GetValue(obj);

        if (ev == "pusher:subscribe")
        {
            // data.channel を引く
            var ch = data.GetType().GetProperty("channel")?.GetValue(data)?.ToString() ?? "";
            return $"{{\"event\":\"pusher:subscribe\",\"data\":{{\"channel\":\"{Escape(ch)}\"}}}}";
        }
        if (ev == "pusher:pong")
        {
            return "{\"event\":\"pusher:pong\",\"data\":{}}";
        }

        return "{}";
    }

    private static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");

    /// <summary>
    /// env.data が "\"{...}\"" のように二重にエスケープされた JSON 文字列で来る場合があるので剥がす
    /// </summary>
    private static string UnwrapIfQuotedJson(string data)
    {
        if (string.IsNullOrEmpty(data)) return data;

        // 例: "{\"socket_id\":\"123.456\"}" のように quotes が付くケース
        if (data.Length >= 2 && data[0] == '\"' && data[^1] == '\"')
        {
            // 前後の " を落として、\" を " に戻す
            var inner = data.Substring(1, data.Length - 2);
            inner = inner.Replace("\\\"", "\"").Replace("\\\\", "\\");
            return inner;
        }

        return data;
    }
}
