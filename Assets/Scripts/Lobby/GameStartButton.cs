using TMPro;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// 待機画面の開始ボタン。PC 1 人と VR 1 人がそろい、自分がセッションオーナー（LAN ではホスト）のときだけ押せる。
/// 押せないときは理由をラベルに出す。
/// </summary>
public class GameStartButton : MonoBehaviour
{
    [SerializeField] string GemeScene;

    [SerializeField, Tooltip("表示/非表示を切り替える見た目。自分自身を非アクティブにすると OnDisable で購読が外れて二度と戻らないため、子や別オブジェクトを指定する。未指定なら Button の interactable を切り替える。")]
    GameObject m_Visual;

    [SerializeField, Tooltip("押せない理由を出すラベル。未指定ならボタン内のテキストを使う（押せるときは元の文字に戻す）。")]
    TMP_Text m_StatusLabel;

    [SerializeField, Tooltip("状態を確かめる間隔（秒）")]
    float m_PollInterval = 0.25f;

    UnityEngine.UI.Selectable m_Selectable;
    TMP_Text m_ButtonLabel;
    string m_OriginalLabel;
    float m_NextPoll;

    /// <summary>今の開始可否と理由（テストや他の UI からも使う）。</summary>
    public static (bool ready, string reason) Evaluate()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsListening) return (false, "未接続");

        int pc = 0, vr = 0;
        foreach (var p in FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None))
        {
            if (!p.IsSpawned) continue;
            if (p.playerRole == PlayerRole.VR) vr++; else pc++;
        }

        if (pc > 1) return (false, "PC のプレイヤーが 2 人います");
        if (vr > 1) return (false, "VR のプレイヤーが 2 人います");
        if (pc == 0) return (false, "PC プレイヤーを待っています");
        if (vr == 0) return (false, "VR プレイヤーを待っています");
        if (!NetworkGameManager.HasGameAuthority) return (false, "部屋を作った人が開始します");
        return (true, "");
    }

    void Awake()
    {
        m_Selectable = GetComponent<UnityEngine.UI.Selectable>();
        m_ButtonLabel = GetComponentInChildren<TMP_Text>(true);
        if (m_ButtonLabel != null)
        {
            m_OriginalLabel = m_ButtonLabel.text;
            // 待ち理由は元の「開始」より長いので、ボタンからはみ出さないよう縮めて収める
            if (m_StatusLabel == null && !m_ButtonLabel.enableAutoSizing)
            {
                m_ButtonLabel.fontSizeMax = m_ButtonLabel.fontSize;
                m_ButtonLabel.fontSizeMin = Mathf.Min(10f, m_ButtonLabel.fontSize);
                m_ButtonLabel.enableAutoSizing = true;
            }
        }
    }

    void OnEnable()
    {
        m_NextPoll = 0f;
        Refresh();
    }

    void Update()
    {
        if (Time.unscaledTime < m_NextPoll) return;
        m_NextPoll = Time.unscaledTime + m_PollInterval;
        Refresh();
    }

    void Refresh()
    {
        var (ready, reason) = Evaluate();
        SetButtonActive(ready);

        if (m_StatusLabel != null)
        {
            m_StatusLabel.text = reason;
        }
        else if (m_ButtonLabel != null)
        {
            m_ButtonLabel.text = ready || string.IsNullOrEmpty(reason) ? m_OriginalLabel : reason;
        }
    }

    void SetButtonActive(bool active)
    {
        if (m_Visual != null && m_Visual != gameObject)
        {
            if (m_Visual.activeSelf != active) m_Visual.SetActive(active);
        }
        else if (m_Selectable != null)
        {
            m_Selectable.interactable = active;
        }
    }

    public void StartGame()
    {
        var (ready, reason) = Evaluate();
        if (!ready)
        {
            UtilTools.Log($"GameStartButton: cannot start ({reason}).", 1);
            return;
        }
        if (string.IsNullOrEmpty(GemeScene))
        {
            UtilTools.LogError("GameStartButton: game scene name is not set.");
            return;
        }
        NetworkManager.Singleton.SceneManager.LoadScene(GemeScene, UnityEngine.SceneManagement.LoadSceneMode.Single);
    }
}
