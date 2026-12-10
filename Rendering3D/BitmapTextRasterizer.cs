using Coraline.OpenGLCore;
using OpenTK.Mathematics;

namespace Coraline.Rendering;

public static class BitmapTextRasterizer
{
    public const int PanelWidth = 560;
    public const int PanelHeight = 160;

    private static readonly Dictionary<char, string[]> Glyphs = new()
    {
        ['A'] = ["01110", "10001", "10001", "11111", "10001", "10001", "10001"],
        ['B'] = ["11110", "10001", "10001", "11110", "10001", "10001", "11110"],
        ['C'] = ["01111", "10000", "10000", "10000", "10000", "10000", "01111"],
        ['D'] = ["11110", "10001", "10001", "10001", "10001", "10001", "11110"],
        ['E'] = ["11111", "10000", "10000", "11110", "10000", "10000", "11111"],
        ['F'] = ["11111", "10000", "10000", "11110", "10000", "10000", "10000"],
        ['G'] = ["01111", "10000", "10000", "10111", "10001", "10001", "01110"],
        ['H'] = ["10001", "10001", "10001", "11111", "10001", "10001", "10001"],
        ['I'] = ["01110", "00100", "00100", "00100", "00100", "00100", "01110"],
        ['J'] = ["00111", "00010", "00010", "00010", "10010", "10010", "01100"],
        ['K'] = ["10001", "10010", "10100", "11000", "10100", "10010", "10001"],
        ['L'] = ["10000", "10000", "10000", "10000", "10000", "10000", "11111"],
        ['M'] = ["10001", "11011", "10101", "10101", "10001", "10001", "10001"],
        ['N'] = ["10001", "11001", "10101", "10011", "10001", "10001", "10001"],
        ['O'] = ["01110", "10001", "10001", "10001", "10001", "10001", "01110"],
        ['P'] = ["11110", "10001", "10001", "11110", "10000", "10000", "10000"],
        ['Q'] = ["01110", "10001", "10001", "10001", "10101", "10010", "01101"],
        ['R'] = ["11110", "10001", "10001", "11110", "10100", "10010", "10001"],
        ['S'] = ["01111", "10000", "10000", "01110", "00001", "00001", "11110"],
        ['T'] = ["11111", "00100", "00100", "00100", "00100", "00100", "00100"],
        ['U'] = ["10001", "10001", "10001", "10001", "10001", "10001", "01110"],
        ['V'] = ["10001", "10001", "10001", "10001", "10001", "01010", "00100"],
        ['W'] = ["10001", "10001", "10001", "10101", "10101", "11011", "10001"],
        ['X'] = ["10001", "10001", "01010", "00100", "01010", "10001", "10001"],
        ['Y'] = ["10001", "10001", "01010", "00100", "00100", "00100", "00100"],
        ['Z'] = ["11111", "00001", "00010", "00100", "01000", "10000", "11111"],
        ['0'] = ["01110", "10011", "10101", "10101", "11001", "10001", "01110"],
        ['1'] = ["00100", "01100", "00100", "00100", "00100", "00100", "01110"],
        ['2'] = ["01110", "10001", "00001", "00110", "01000", "10000", "11111"],
        ['3'] = ["11110", "00001", "00001", "01110", "00001", "00001", "11110"],
        ['4'] = ["10001", "10001", "10001", "11111", "00001", "00001", "00001"],
        ['5'] = ["11111", "10000", "10000", "11110", "00001", "00001", "11110"],
        ['6'] = ["01110", "10000", "10000", "11110", "10001", "10001", "01110"],
        ['7'] = ["11111", "00001", "00010", "00100", "01000", "01000", "01000"],
        ['8'] = ["01110", "10001", "10001", "01110", "10001", "10001", "01110"],
        ['9'] = ["01110", "10001", "10001", "01111", "00001", "00001", "01110"],
        ['.'] = ["00000", "00000", "00000", "00000", "00000", "01100", "01100"],
        [','] = ["00000", "00000", "00000", "00000", "00100", "00100", "01000"],
        ['!'] = ["00100", "00100", "00100", "00100", "00100", "00000", "00100"],
        ['?'] = ["01110", "10001", "00001", "00110", "00100", "00000", "00100"],
        [':'] = ["00000", "01100", "01100", "00000", "01100", "01100", "00000"],
        ['\''] = ["00100", "00100", "01000", "00000", "00000", "00000", "00000"],
        ['-'] = ["00000", "00000", "00000", "11111", "00000", "00000", "00000"],
        ['['] = ["01110", "01000", "01000", "01000", "01000", "01000", "01110"],
        [']'] = ["01110", "00010", "00010", "00010", "00010", "00010", "01110"],
        ['/'] = ["00001", "00010", "00100", "00100", "01000", "10000", "00000"],
        ['('] = ["00100", "01000", "10000", "10000", "10000", "01000", "00100"],
        [')'] = ["00100", "00010", "00001", "00001", "00001", "00010", "00100"],
        [' '] = ["00000", "00000", "00000", "00000", "00000", "00000", "00000"]
    };

    public static DecodedTextureData RenderDialoguePanelTexture(DialogueLayoutState layout)
    {
        var rgba = new byte[PanelWidth * PanelHeight * 4];
        DrawText(rgba, PanelWidth, PanelHeight, layout.Speaker, 14, 14, scale: 2, layout.AccentColor);

        var wrapped = WrapWords(layout.Line, maxChars: 42);
        for (var i = 0; i < Math.Min(3, wrapped.Count); i++)
        {
            DrawText(rgba, PanelWidth, PanelHeight, wrapped[i], 14, 42 + i * 20, scale: 2, new Vector4(0.95f, 0.94f, 0.91f, 1f));
        }

        if (layout.Choices.Count > 0)
        {
            var x = 14;
            for (var i = 0; i < Math.Min(2, layout.Choices.Count); i++)
            {
                var label = $"[{i + 1}] {layout.Choices[i]}";
                DrawText(rgba, PanelWidth, PanelHeight, label, x, 122, scale: 2, new Vector4(0.32f, 0.95f, 0.78f, 1f));
                x += Math.Min(label.Length * 12 + 24, 270);
            }
        }
        else
        {
            DrawText(rgba, PanelWidth, PanelHeight, layout.ContinueHint, 376, 128, scale: 2, new Vector4(0.96f, 0.82f, 0.34f, 1f));
        }

        return new DecodedTextureData(PanelWidth, PanelHeight, rgba);
    }

    public static void DrawText(byte[] rgba, int texW, int texH, string text, int startX, int startY, int scale, Vector4 color)
    {
        var (r, g, b, a) = ((byte)(color.X * 255f), (byte)(color.Y * 255f), (byte)(color.Z * 255f), (byte)(color.W * 255f));
        var cursorX = startX;
        foreach (var ch in text.ToUpperInvariant())
        {
            var rows = Glyphs.TryGetValue(ch, out var gRows) ? gRows : Glyphs[' '];
            for (var row = 0; row < 7; row++)
            {
                for (var col = 0; col < 5; col++)
                {
                    if (rows[row][col] != '1') continue;
                    FillBlock(rgba, texW, texH, cursorX + col * scale, startY + row * scale, scale, r, g, b, a);
                }
            }
            cursorX += 6 * scale;
            if (cursorX + 5 * scale >= texW) break;
        }
    }

    private static void FillBlock(byte[] rgba, int texW, int texH, int px, int py, int size, byte r, byte g, byte b, byte a)
    {
        for (var dy = 0; dy < size; dy++)
        {
            var rowY = texH - 1 - (py + dy); // OpenGL texture V=0 is bottom unless flipped
            if (rowY < 0 || rowY >= texH) continue;
            for (var dx = 0; dx < size; dx++)
            {
                var x = px + dx;
                if (x < 0 || x >= texW) continue;
                var idx = (rowY * texW + x) * 4;
                rgba[idx] = r; rgba[idx + 1] = g; rgba[idx + 2] = b; rgba[idx + 3] = a;
            }
        }
    }

    public static List<string> WrapWords(string text, int maxChars)
    {
        var lines = new List<string>();
        var current = string.Empty;
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = current.Length == 0 ? word : $"{current} {word}";
            if (candidate.Length <= maxChars) current = candidate;
            else
            {
                if (current.Length > 0) lines.Add(current);
                current = word;
            }
        }
        if (current.Length > 0) lines.Add(current);
        return lines;
    }
}
