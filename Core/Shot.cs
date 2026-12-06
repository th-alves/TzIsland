using System.Globalization;
using System.Windows.Media.Imaging;

namespace TzIsland;

/// <summary>
/// Harness de verificação visual (uso de desenvolvimento). Renderiza a ilha em PNG no estado pedido,
/// sem depender de alguém olhando a tela a cada mudança:
///   TzIsland.exe --shot pasta\ [--state collapsed|banner|expanded] [--page media] [--scale 1.5] [--style floating]
///   TzIsland.exe --shot pasta\ --look liquid|dark|solid                (confere um tema sem mexer nas preferências)
///   TzIsland.exe --shot pasta\ --dpi 150                       (um caso, em 150% de DPI)
///   TzIsland.exe --shot pasta\ --matrix [--state expanded]     (4 DPIs × Clássico/Flutuante)
/// A janela é criada fora do fluxo normal (sem mutex, sem bandeja, sem serviços) e fecha ao terminar.
/// A matriz roda com <see cref="IslandWindow.RenderOnly"/>: nenhuma janela aparece no desktop e a tela não é
/// capturada, então é seguro rodar em CI (e o código de saída vira 1 se algum caso sair em branco).
public static class Shot
{
    public readonly record struct Args(string Dir, string State, string? Page, double Scale, double Dpi, bool Matrix, string? Look, bool Fixture)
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
            Math.Clamp(scale, 0.5, 3), dpi, a.Contains("--matrix"), Val("--look")?.ToLowerInvariant(), a.Contains("--fixture"));
    }

    /// <summary>Tamanho real do PNG e fração de pixels com alfa (o quanto foi de fato desenhado).</summary>
    public readonly record struct Info(int Width, int Height, double Ink);

    /// <summary>
    /// Relê um PNG do harness para provar que ele não saiu em branco. Sem isto a matriz "passava" mesmo
    /// quando a janela era criada e nada era desenhado — o arquivo existia, só com o fundo transparente.
    /// </summary>
    public static Info Inspect(string path)
    {
        using var fs = File.OpenRead(path);
        var frame = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
        var bgra = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
        int w = bgra.PixelWidth, h = bgra.PixelHeight, stride = w * 4;
        var px = new byte[stride * h];
        bgra.CopyPixels(px, stride, 0);
        int ink = 0, total = 0;
        for (int y = 0; y < h; y += 3)                 // amostragem: o suficiente para detectar tela vazia
            for (int x = 0; x < w; x += 3)
            {
                total++;
                if (px[y * stride + x * 4 + 3] > 8) ink++;
            }
        return new Info(w, h, total == 0 ? 0 : (double)ink / total);
    }

    /// <summary>
    /// Capa sintética para o harness de fixtures: um degradê reconhecível, sem depender de Spotify/YouTube.
    /// Devolve exatamente a proporção pedida (é ela que a tela de Mídia usa para dimensionar a caixa).
    /// </summary>
    public static BitmapImage SyntheticCover(int width, int height)
    {
        var bmp = Pixels(width, height);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var ms = new MemoryStream();
        enc.Save(ms);
        ms.Position = 0;
        var img = new BitmapImage();
        img.BeginInit();
        img.CacheOption = BitmapCacheOption.OnLoad;
        img.StreamSource = ms;
        img.EndInit();
        img.Freeze();
        return img;
    }

    /// <summary>Quadro falso de câmera (4:3, 16:9...) para o espelho ser verificável sem webcam.</summary>
    public static WriteableBitmap SyntheticFrame(int width, int height) => Pixels(width, height);

    static WriteableBitmap Pixels(int width, int height)
    {
        int w = Math.Max(1, width), h = Math.Max(1, height), stride = w * 4;
        var px = new byte[stride * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * stride + x * 4;
                px[i] = (byte)(40 + 190 * x / w);          // B
                px[i + 1] = (byte)(30 + 170 * y / h);      // G
                px[i + 2] = (byte)(210 - 150 * y / h);     // R
                px[i + 3] = 255;
            }
        var bmp = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgra32, null);
        bmp.WritePixels(new Int32Rect(0, 0, w, h), px, stride, 0);
        bmp.Freeze();
        return bmp;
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
