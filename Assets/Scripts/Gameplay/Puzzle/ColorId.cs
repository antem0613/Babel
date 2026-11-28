using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>VR コントローラーの 4 色ボタン。値はビットマスクの位置。</summary>
    public enum ColorId : byte
    {
        Red = 0,
        Blue = 1,
        Yellow = 2,
        Green = 3,
    }

    public static class ColorIdExtensions
    {
        public const int Count = 4;

        public static Color ToColor(this ColorId id) => id switch
        {
            ColorId.Red => new Color(0.92f, 0.22f, 0.2f),
            ColorId.Blue => new Color(0.2f, 0.45f, 0.95f),
            ColorId.Yellow => new Color(0.98f, 0.82f, 0.15f),
            ColorId.Green => new Color(0.25f, 0.78f, 0.35f),
            _ => Color.white,
        };

        public static string ToJapanese(this ColorId id) => id switch
        {
            ColorId.Red => "赤",
            ColorId.Blue => "青",
            ColorId.Yellow => "黄",
            ColorId.Green => "緑",
            _ => "?",
        };

        public static byte Bit(this ColorId id) => (byte)(1 << (int)id);
    }
}
