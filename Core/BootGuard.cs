namespace TzIsland;

/// <summary>
/// Proteção de abertura: se o app morrer sem fechar (trava, exceção fora do dispatcher, encerramento à força),
/// a abertura seguinte poderia travar de novo pelos mesmos ajustes — e o usuário não teria como chegar às
/// Configurações para consertar. Duas mortes seguidas abrem em **modo seguro** (ajustes padrão, arquivo antigo
/// preservado ao lado) e avisam na ilha.
///
/// De propósito, não usa JSON: é a primeira coisa que roda, antes de qualquer leitura de configuração.
/// </summary>
public static class BootGuard
{
    /// <summary>Tentativas seguidas que disparam o modo seguro.</summary>
    public const int Limit = 2;

    public static string StatePath(string dir) => Path.Combine(dir, "boot.state");

    /// <summary>Quantas aberturas seguidas terminaram sem fechar normalmente (0 = a última foi saudável).</summary>
    public static int Fails(string dir)
    {
        try
        {
            var f = StatePath(dir);
            if (!File.Exists(f)) return 0;
            var first = File.ReadLines(f).FirstOrDefault();
            return int.TryParse(first, out var n) ? Math.Clamp(n, 0, 1000) : 0;
        }
        catch { return 0; }
    }

    /// <summary>Conta esta tentativa. Chamado só pela instância principal, antes de ler os ajustes.</summary>
    public static int RegisterAttempt(string dir, string version)
    {
        int fails = Math.Min(Fails(dir) + 1, 1000);
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(StatePath(dir), fails + Environment.NewLine + version);
        }
        catch (Exception e) { Log.Write("boot guard: " + e.Message); }
        return fails;
    }

    /// <summary>Abertura que chegou ao fim: a próxima começa limpa.</summary>
    public static void Healthy(string dir)
    {
        try { var f = StatePath(dir); if (File.Exists(f)) File.Delete(f); }
        catch (Exception e) { Log.Write("boot guard: " + e.Message); }
    }
}
