using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TzIsland;

/// <summary>
/// Desfoque de caixa em CPU pura (três passadas ≈ gaussiana): roda em qualquer thread, sem efeito do WPF, e o custo
/// não depende do raio (somas correntes, O(pixels) por passada).
/// </summary>
public static class GlassBlur
{
    /// <summary>
    /// Desfoca as primeiras <paramref name="rows"/> linhas de <paramref name="src"/> e devolve um bitmap congelado
    /// desse recorte. O raio é o do <c>BlurEffect</c> do WPF (tratado como 3σ).
    /// </summary>
    public static BitmapSource BoxBlur(BitmapSource src, double radius, int rows)
    {
        int w = src.PixelWidth, h = Math.Clamp(rows, 1, src.PixelHeight), stride = w * 4;
        BitmapSource bgr = src.Format == PixelFormats.Bgr32 || src.Format == PixelFormats.Bgra32
            ? src
            : new FormatConvertedBitmap(src, PixelFormats.Bgr32, null, 0);
        var px = new byte[stride * h];
        bgr.CopyPixels(new Int32Rect(0, 0, w, h), px, stride, 0);
        // Raio grande não deixa detalhe que justifique a resolução: reduz por média de blocos s×s e desfoca com raio/s.
        // O bitmap volta menor e o Image (Stretch=Fill) o estica de graça na composição.
        int s = radius >= 48 ? 4 : radius >= 16 ? 2 : 1;
        while (s > 1 && (w / s < 16 || h / s < 8)) s /= 2;
        if (s > 1) { px = Shrink(px, w, h, s); w /= s; h /= s; stride = w * 4; radius /= s; }
        if (radius >= 0.5) Blur(px, w, h, radius);
        var done = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, px, stride);
        done.Freeze();
        return done;
    }

    static byte[] Shrink(byte[] px, int w, int h, int s)
    {
        int sw = w / s, sh = h / s, stride = w * 4, n = s * s;
        var o = new byte[sw * sh * 4];
        var acc = new int[sw * 3];
        for (int y = 0; y < sh; y++)
        {
            Array.Clear(acc);
            for (int dy = 0; dy < s; dy++)
            {
                int row = (y * s + dy) * stride;
                for (int x = 0; x < sw; x++)
                {
                    int p = row + x * s * 4, a = x * 3;
                    for (int dx = 0; dx < s; dx++, p += 4) { acc[a] += px[p]; acc[a + 1] += px[p + 1]; acc[a + 2] += px[p + 2]; }
                }
            }
            int orow = y * sw * 4;
            for (int x = 0; x < sw; x++)
            {
                int q = orow + x * 4, a = x * 3;
                o[q] = (byte)(acc[a] / n); o[q + 1] = (byte)(acc[a + 1] / n); o[q + 2] = (byte)(acc[a + 2] / n); o[q + 3] = 255;
            }
        }
        return o;
    }

    static void Blur(byte[] px, int w, int h, double radius)
    {
        var tmp = new byte[px.Length];              // reaproveitado pelas três passadas
        foreach (int size in BoxesForGauss(radius / 3.0, 3))
        {
            int r = (size - 1) / 2;
            if (r < 1) continue;
            BoxH(px, tmp, w, h, r);
            BoxV(tmp, px, w, h, r);
        }
    }

    /// <summary>Tamanhos de caixa que aproximam uma gaussiana de sigma em n passadas (fórmula de Ivan Kutskir).</summary>
    static int[] BoxesForGauss(double sigma, int n)
    {
        double wIdeal = Math.Sqrt(12 * sigma * sigma / n + 1);
        int wl = (int)Math.Floor(wIdeal);
        if (wl % 2 == 0) wl--;
        int wu = wl + 2;
        double m = Math.Round((12 * sigma * sigma - n * wl * wl - 4 * n * wl - 3 * n) / (-4.0 * wl - 4));
        var sizes = new int[n];
        for (int i = 0; i < n; i++) sizes[i] = i < m ? wl : wu;
        return sizes;
    }

    // Divisão trocada por multiplicação em ponto fixo: (soma * inv + 32768) >> 16, com inv = 65536 / (2r + 1).
    static void BoxH(byte[] src, byte[] dst, int w, int h, int r)
    {
        int inv = 65536 / (2 * r + 1), last = w - 1;
        for (int y = 0; y < h; y++)
        {
            int row = y * w * 4;
            int sb = src[row] * (r + 1), sg = src[row + 1] * (r + 1), sr = src[row + 2] * (r + 1);   // borda replicada
            for (int i = 1; i <= r; i++)
            {
                int p = row + Math.Min(i, last) * 4;
                sb += src[p]; sg += src[p + 1]; sr += src[p + 2];
            }
            for (int x = 0; x < w; x++)
            {
                int o = row + x * 4;
                dst[o] = (byte)((sb * inv + 32768) >> 16); dst[o + 1] = (byte)((sg * inv + 32768) >> 16); dst[o + 2] = (byte)((sr * inv + 32768) >> 16); dst[o + 3] = 255;
                int a = row + Math.Min(x + r + 1, last) * 4, d = row + Math.Max(x - r, 0) * 4;
                sb += src[a] - src[d]; sg += src[a + 1] - src[d + 1]; sr += src[a + 2] - src[d + 2];
            }
        }
    }

    // Vertical por LINHAS com um acumulador por coluna: varrer coluna a coluna saltava uma linha inteira de memória a
    // cada pixel e era o grosso do custo.
    static void BoxV(byte[] src, byte[] dst, int w, int h, int r)
    {
        int inv = 65536 / (2 * r + 1), stride = w * 4, n = stride, last = h - 1;
        var acc = new int[n];
        for (int i = 0; i < n; i++) acc[i] = src[i] * (r + 1);
        for (int k = 1; k <= r; k++)
        {
            int row = Math.Min(k, last) * stride;
            for (int i = 0; i < n; i++) acc[i] += src[row + i];
        }
        for (int y = 0; y < h; y++)
        {
            int o = y * stride, a = Math.Min(y + r + 1, last) * stride, d = Math.Max(y - r, 0) * stride;
            for (int i = 0; i < n; i++)
            {
                dst[o + i] = (byte)((acc[i] * inv + 32768) >> 16);
                acc[i] += src[a + i] - src[d + i];
            }
            for (int i = 3; i < n; i += 4) dst[o + i] = 255;
        }
    }
}
