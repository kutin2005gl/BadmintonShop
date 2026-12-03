namespace BadmintonShop.Desktop;

// TV1: bảng màu và kiểu của giao diện (màu, mật độ bảng, phông tiêu đề).
internal sealed record ThemeDef(
    string TitleFont, int RowHeight,
    Color Bg, Color Surface, Color SurfaceAlt, Color Field, Color Ink, Color Muted, Color Line,
    Color Accent, Color OnAccent, Color AccentHover, Color AccentDown, Color AccentSoft,
    Color Danger, Color DangerBg, Color Warn, Color WarnBg, Color Highlight,
    Color TopBg, Color TopInk, Color NavBg, Color NavInk, Color NavMuted, Color NavHover, Color NavActive, Color NavActiveInk,
    Color HeadBg, Color HeadInk);

internal static class ThemeCatalog
{
    // TV1: viết tắt tạo màu RGB cho bảng màu
    private static Color C(int r, int g, int b) => Color.FromArgb(r, g, b);

    // Giấy: nền giấy ấm, mực xanh navy, thoáng như sổ sách; thanh bên sáng.
    public static readonly ThemeDef Giay = new("Segoe UI", 46,
        Bg: C(245,241,233), Surface: C(255,253,248), SurfaceAlt: C(250,246,238), Field: C(255,253,248),
        Ink: C(28,34,51), Muted: C(94,92,102), Line: C(226,219,205),
        Accent: C(30,50,92), OnAccent: C(255,253,248), AccentHover: C(48,74,128), AccentDown: C(18,32,66), AccentSoft: C(226,231,242),
        Danger: C(176,40,40), DangerBg: C(251,232,228), Warn: C(133,77,4), WarnBg: C(252,238,205), Highlight: C(205,70,35),
        TopBg: C(245,241,233), TopInk: C(28,34,51),
        NavBg: C(236,230,217), NavInk: C(28,34,51), NavMuted: C(88,84,78), NavHover: C(227,220,204), NavActive: C(255,253,248), NavActiveInk: C(28,34,51),
        HeadBg: C(236,230,217), HeadInk: C(28,34,51));

    // Sạch: theo bản thiết kế Figma — nền xám lạnh, thẻ trắng, mực navy, điểm nhấn cam; thanh bên trắng.
    public static readonly ThemeDef Sach = new("Segoe UI", 48,
        Bg: C(245,247,251), Surface: C(255,255,255), SurfaceAlt: C(248,250,252), Field: C(255,255,255),
        Ink: C(15,23,42), Muted: C(100,116,139), Line: C(228,232,240),
        Accent: C(30,58,107), OnAccent: C(255,255,255), AccentHover: C(43,76,136), AccentDown: C(20,40,80), AccentSoft: C(234,240,250),
        Danger: C(220,38,38), DangerBg: C(254,238,238), Warn: C(194,65,12), WarnBg: C(255,244,232), Highlight: C(234,88,12),
        TopBg: C(245,247,251), TopInk: C(15,23,42),
        NavBg: C(255,255,255), NavInk: C(30,41,59), NavMuted: C(100,116,139), NavHover: C(243,246,250), NavActive: C(234,240,250), NavActiveInk: C(30,58,107),
        HeadBg: C(248,250,252), HeadInk: C(100,116,139));
}
