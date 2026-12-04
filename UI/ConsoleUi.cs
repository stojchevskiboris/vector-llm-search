using System.Text;
using VectorLLM.Models;

namespace VectorLLM.UI;

public static class ConsoleUi
{
    public static readonly ConsoleColor[] ClusterColors =
    [
        ConsoleColor.Cyan,
        ConsoleColor.Yellow,
        ConsoleColor.Green,
        ConsoleColor.Magenta,
        ConsoleColor.Red,
        ConsoleColor.Blue,
        ConsoleColor.DarkCyan,
        ConsoleColor.DarkYellow,
        ConsoleColor.DarkGreen,
        ConsoleColor.DarkMagenta,
        ConsoleColor.White,
        ConsoleColor.Gray
    ];

    public static readonly char[] ClusterSymbols = ['●', '▲', '■', '◆', '★', '✦', '◉', '✚', '❖', '◈', '⬟', '◎'];

    public static void ConfigureConsole()
    {
        try
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.InputEncoding = Encoding.UTF8;
        }
        catch
        {
            // Ignore in non-interactive or restricted terminals
        }
    }

    public static int SafeWindowWidth()
    {
        try
        {
            return Math.Clamp(Console.WindowWidth, 72, 120);
        }
        catch
        {
            return 88;
        }
    }

    public static void SafeClear()
    {
        try
        {
            if (!Console.IsOutputRedirected)
                Console.Clear();
        }
        catch
        {
            // Ignore when stdout is redirected
        }
    }

    public static void WaitForKey(string prompt = "Press any key to continue...")
    {
        WriteColored($"\n{prompt}", ConsoleColor.DarkGray);
        try
        {
            if (!Console.IsInputRedirected)
            {
                Console.ReadKey(true);
                Console.WriteLine();
            }
            else
            {
                Console.ReadLine();
            }
        }
        catch
        {
            Console.ReadLine();
        }
    }

    public static void WriteColored(string text, ConsoleColor color, bool newline = true)
    {
        var prev = Console.ForegroundColor;
        Console.ForegroundColor = color;
        if (newline) Console.WriteLine(text);
        else Console.Write(text);
        Console.ForegroundColor = prev;
    }

    public static void PrintBanner(string subtitle)
    {
        int width = Math.Min(SafeWindowWidth() - 2, 76);
        string border = new('═', width);

        WriteColored($"╔{border}╗", ConsoleColor.Cyan);
        WriteColored($"║{CenterText("🎬  AI MOVIE DISCOVERY STUDIO  🎬", width)}║", ConsoleColor.Yellow);
        WriteColored($"║{CenterText(subtitle, width)}║", ConsoleColor.Cyan);
        WriteColored($"╚{border}╝", ConsoleColor.Cyan);
    }

    public static void PrintSectionHeader(string title, string? subtitle = null)
    {
        int width = Math.Min(SafeWindowWidth() - 2, 76);
        Console.WriteLine();
        WriteColored(new string('═', width), ConsoleColor.DarkCyan);
        WriteColored($"  {title}", ConsoleColor.Yellow);
        if (!string.IsNullOrWhiteSpace(subtitle))
            WriteColored($"  {subtitle}", ConsoleColor.Gray);
        WriteColored(new string('─', width), ConsoleColor.DarkCyan);
    }

    public static string RenderScoreBar(float score, int barWidth = 10)
    {
        float clamped = Math.Clamp(score, 0f, 1f);
        int filled = (int)MathF.Round(clamped * barWidth);
        return $"[{new string('█', filled)}{new string('░', barWidth - filled)}] {score:P1}";
    }

    public static ConsoleColor GetScoreColor(float score) => score switch
    {
        >= 0.72f => ConsoleColor.Green,
        >= 0.50f => ConsoleColor.Cyan,
        >= 0.30f => ConsoleColor.Yellow,
        _ => ConsoleColor.DarkGray
    };

    public static void WriteWrapped(string text, int indent = 2, ConsoleColor? color = null)
    {
        int maxWidth = Math.Max(40, Math.Min(SafeWindowWidth() - indent - 2, 90));
        string prefix = new(' ', indent);
        var prev = Console.ForegroundColor;
        if (color.HasValue) Console.ForegroundColor = color.Value;

        foreach (var paragraph in text.Replace("\r\n", "\n").Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(paragraph))
            {
                Console.WriteLine();
                continue;
            }

            var words = paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var line = new StringBuilder();
            foreach (var word in words)
            {
                if (line.Length + word.Length + (line.Length > 0 ? 1 : 0) > maxWidth)
                {
                    Console.WriteLine(prefix + line);
                    line.Clear();
                }
                if (line.Length > 0) line.Append(' ');
                line.Append(word);
            }
            if (line.Length > 0)
            {
                Console.WriteLine(prefix + line);
            }
        }

        Console.ForegroundColor = prev;
    }

    public static void PrintHorizontalChart(string title, IEnumerable<(string Label, int Count)> data, ConsoleColor barColor = ConsoleColor.Cyan)
    {
        var items = data.ToList();
        if (items.Count == 0) return;

        int maxCount = Math.Max(1, items.Max(x => x.Count));
        int total = Math.Max(1, items.Sum(x => x.Count));
        int maxLabel = Math.Min(22, items.Max(x => x.Label.Length));

        WriteColored($"\n  {title}", ConsoleColor.Yellow);
        foreach (var (label, count) in items)
        {
            string trimmed = label.Length > maxLabel ? label[..(maxLabel - 1)] + "…" : label.PadRight(maxLabel);
            int barLen = (int)Math.Round((double)count / maxCount * 26);
            double pct = (double)count / total;
            Console.Write($"  {trimmed} │ ");
            WriteColored(new string('█', Math.Max(1, barLen)).PadRight(26), barColor, newline: false);
            WriteColored($" {count,4} ({pct:P0})", ConsoleColor.Gray);
        }
    }

    /// <summary>
    /// Renders a 2D PCA Semantic Galaxy Map directly in the console with color-coded cluster markers.
    /// </summary>
    public static void RenderAsciiGalaxyMap(IReadOnlyList<GalaxyPoint> points, IReadOnlyList<MovieCluster> clusters)
    {
        if (points.Count == 0) return;

        const int width = 62;
        const int height = 16;
        var gridCluster = new int[height, width];
        var gridDensity = new int[height, width];

        for (int r = 0; r < height; r++)
            for (int c = 0; c < width; c++)
                gridCluster[r, c] = -1;

        foreach (var pt in points)
        {
            int col = Math.Clamp((int)MathF.Round((pt.X + 1f) * 0.5f * (width - 1)), 0, width - 1);
            int row = Math.Clamp((int)MathF.Round((1f - (pt.Y + 1f) * 0.5f) * (height - 1)), 0, height - 1);
            gridCluster[row, col] = pt.ClusterId;
            gridDensity[row, col]++;
        }

        WriteColored("\n  🌌 2D SEMANTIC GALAXY (PCA Projection of Embedding Space)", ConsoleColor.Magenta);
        WriteColored($"  ┌{new string('─', width)}┐", ConsoleColor.DarkGray);

        for (int r = 0; r < height; r++)
        {
            WriteColored("  │", ConsoleColor.DarkGray, newline: false);
            for (int c = 0; c < width; c++)
            {
                int cid = gridCluster[r, c];
                if (cid < 0)
                {
                    // Subtle center crosshair
                    if (r == height / 2 && c == width / 2)
                        WriteColored("+", ConsoleColor.DarkGray, newline: false);
                    else
                        Console.Write(' ');
                }
                else
                {
                    char sym = ClusterSymbols[cid % ClusterSymbols.Length];
                    ConsoleColor color = ClusterColors[cid % ClusterColors.Length];
                    WriteColored(sym.ToString(), color, newline: false);
                }
            }
            WriteColored("│", ConsoleColor.DarkGray);
        }

        WriteColored($"  └{new string('─', width)}┘", ConsoleColor.DarkGray);

        // Legend
        WriteColored("  Legend:", ConsoleColor.Gray);
        for (int i = 0; i < clusters.Count; i++)
        {
            var cl = clusters[i];
            char sym = ClusterSymbols[i % ClusterSymbols.Length];
            var color = ClusterColors[i % ClusterColors.Length];
            Console.Write("   ");
            WriteColored($"{sym} [{i + 1}]", color, newline: false);
            Console.WriteLine($" {cl.Label} ({cl.Members.Count} films · cohesion {cl.Cohesion:P0})");
        }
    }

    public static string Truncate(string? value, int maxLen)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        return value.Length <= maxLen ? value : value[..(maxLen - 1)] + "…";
    }

    private static string CenterText(string text, int width)
    {
        if (text.Length >= width) return text[..width];
        int padLeft = (width - text.Length) / 2;
        return text.PadLeft(padLeft + text.Length).PadRight(width);
    }
}
