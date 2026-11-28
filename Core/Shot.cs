using System.Globalization;
using System.Windows.Media.Imaging;

namespace TzIsland;

/// <summary>
/// Harness de verificação visual (uso de desenvolvimento). Renderiza a ilha em PNG no estado pedido,
/// sem depender de alguém olhando a tela a cada mudança:
///   TzIsland.exe --shot pasta\ [--state collapsed|banner|expanded] [--page media] [--scale 1.5] [--style floating]
///   TzIsland.exe --shot pasta\ --dpi 150                       (um caso, em 150% de DPI)
///   TzIsland.exe --shot pasta\ --matrix [--state expanded]     (4 DPIs × Clássico/Flutuante)
/// A janela é criada fora do fluxo normal (sem mutex, sem bandeja, sem serviços) e fecha ao terminar.
public static class Shot
{
    public readonly record struct Args(string Dir, string State, string? Page, double Scale, double Dpi, bool Matrix)
    {
        /// <summary>Densidades que o Windows entrega de verdade (100%, 125%, 150% e 200%).</summary>
        public static readonly int[] Dpis = { 100, 125, 150, 200 };
        /// <summary>Pixels por DIP: --dpi tem prioridade sobre --scale.</summary>
        public double EffectiveScale => Dpi > 0 ? Dpi / 100 : Scale;
    }

    public static Args? Parse(string[] a)
    {
        int i = Array.IndexOf(a, "--shot");
        if (i < 0 || i + 1 >= a.Length) return null;
        string? Val(string k) { int j = Array.IndexOf(a, k); return j >= 0 && j + 1 < a.Length ? a[j + 1] : null; }
        double scale = double.TryParse(Val("--scale"), NumberStyles.Float, CultureInfo.InvariantCulture, out var sc) && sc > 0 ? sc : 1;
        double dpi = double.TryParse(Val("--dpi"), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? Math.Clamp(d, 50, 400) : 0;
        return new Args(a[i + 1], (Val("--state") ?? "collapsed").ToLowerInvariant(), Val("--page"),
            Math.Clamp(scale, 0.5, 3), dpi, a.Contains("--matrix"));
    }

    /// <summary>
    /// Renderiza sem composição de tela (RenderTargetBitmap). Com scale &gt; 1 o mesmo layout é desenhado
    /// com mais pixels — é o que um monitor de 150% faz com a ilha de verdade.
    /// Com <paramref name="tag"/> o nome vira "nome-tag.png" (é o que a matriz de DPI usa).
    /// </summary>
    public static string Save(FrameworkElement root, double width, double height, string dir, string name, double scale, string? tag = null)
    {
        Directory.CreateDirectory(dir);
        int pw = Math.Max(1, (int)Math.Ceiling(width * scale)), ph = Math.Max(1, (int)Math.Ceiling(height * scale));
        var rtb = new RenderTargetBitmap(pw, ph, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        rtb.Render(root);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        string path = Path.Combine(dir, tag != null ? $"{name}-{tag}.png" : $"{name}@{scale:0.##}x.png");
        using (var fs = File.Create(path)) enc.Save(fs);
        return path;
    }
}
