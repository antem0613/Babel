using UnityEngine;

/// <summary>
/// このビルドを見分ける ID。違うビルド同士では一緒に遊べない（片方だけ古いと、つながってから原因の分からない不具合になる）。
/// ビルドのたびに Unity が決める <see cref="Application.buildGUID"/> を使うので、同じソースでもビルドし直すと別の ID になる。
/// エディターは "editor" で、開発中に相手の版を問わずつなげるよう、どの版とも一緒に遊べることにする。
/// </summary>
public static class BuildIdentity
{
    public const string EditorId = "editor";

    public static string Current
    {
        get
        {
            if (Application.isEditor) return EditorId;
            return string.IsNullOrEmpty(Application.buildGUID) ? Application.version : Application.buildGUID;
        }
    }

    /// <summary>相手のビルド ID と一緒に遊べるか。ID が無い（古い版の）相手とは遊べない。</summary>
    public static bool IsCompatible(string other)
    {
        if (Current == EditorId || other == EditorId) return true;
        return !string.IsNullOrEmpty(other) && other == Current;
    }

    /// <summary>画面に出す短い形（先頭 8 文字だけ）。</summary>
    public static string Short(string id) => string.IsNullOrEmpty(id) ? "不明" : id.Length > 8 ? id.Substring(0, 8) : id;

    public const string MismatchText = "バージョンが違います";

    /// <summary>入ろうとした人に見せる、断った理由（部屋とその人の版を添える）。</summary>
    public static string MismatchReason(string roomBuild, string joinerBuild) =>
        $"{MismatchText}。同じビルドを使ってください（部屋: {Short(roomBuild)} / あなた: {Short(joinerBuild)}）";
}
