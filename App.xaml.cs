namespace TzIsland;

public partial class App : Application
{
    Mutex? _mutex;
    System.Windows.Forms.NotifyIcon? _tray;
    internal bool RestartForUpdate;   // o app está saindo para o Velopack aplicar a atualização
    bool _primary;                    // esta é a instância dona da ilha (só ela mexe na marca de abertura)
    int _bench;                       // segundos de medição (--bench); 0 = execução normal
    (double w, double h)? _benchSize; // tamanho expandido usado só na medição (--size), nunca gravado

    protected override void OnStartup(StartupEventArgs e)
    {
        // Velopack: precisa ser a primeira coisa do app (trata --velopack-* de instalação/atualização e hooks)
        Velopack.VelopackApp.Build().SetAutoApplyOnStartup(true).Run();
        base.OnStartup(e);

        // Harness de verificação visual (dev): não passa pelo mutex/bandeja/serviços.
        if (Shot.Parse(e.Args) is Shot.Args shot) { RunShot(shot, e.Args); return; }

        // Medição de custo (dev): roda o app de verdade por N segundos e imprime CPU/RAM/p95.
        int bi = Array.IndexOf(e.Args, "--bench");
        if (bi >= 0 && bi + 1 < e.Args.Length && int.TryParse(e.Args[bi + 1], out var secs)) _bench = Math.Clamp(secs, 1, 600);

        var cli = Cli.Parse(e.Args);

        if (_bench == 0)
        {
            _mutex = new Mutex(true, "TzIsland.SingleInstance", out bool first);
            if (!first)
            {
                if (cli != null) Ipc.Send(cli);   // repassa --notify/--agent para a instância principal
                Shutdown();
                return;
            }
            if (cli is { Type: "agent" }) { Shutdown(); return; }   // hooks não devem iniciar o app sozinhos
        }

        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        DispatcherUnhandledException += (_, ex) => { Log.Write(ex.Exception); ex.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, ex) => Log.Write(ex.ExceptionObject);

        // Proteção de abertura: conta a tentativa antes de ler os ajustes. Duas mortes seguidas abrem em modo
        // seguro, para um valor ruim não trancar o app fora das Configurações para sempre.
        _primary = true;
        int bootFails = BootGuard.RegisterAttempt(Settings.DataDir, UpdateService.CurrentText);
        bool safeMode = e.Args.Contains("--safe-mode") || bootFails >= BootGuard.Limit;
        if (safeMode) Log.Write($"abertura em modo seguro ({bootFails} tentativas seguidas sem fechar)");
        Settings.Load(safeMode);
        ApplyBenchSize(e.Args);
        Settings.Changed += OnSettings;
        Svc.Start();
        var win = new IslandWindow();
        win.Show();
        // Auto-diagnóstico de "a ilha não aparece": um ajuste salvo que impede o desenho (tamanho zero, opacidade
        // zero, posição fora de todos os monitores) é corrigido na abertura, antes de virar um chamado de suporte.
        // Roda depois do primeiro layout: antes dele o retângulo e as molas ainda não refletem o que será desenhado,
        // e um veredito precoce poderia "consertar" uma ilha que estava a caminho da posição certa.
        // Escondida por tela cheia de propósito não entra: isso é estado do momento, não defeito.
        Dispatcher.InvokeAsync(() =>
        {
            var ilha = win.Health();
            Log.Write("abertura: " + win.Describe() + " · " + ilha.Text);
            if (ilha.Visible || !ilha.Fixable) return;
            if (win.Fix(ilha))
                Hub.Notify("TzIsland", "A ilha estava escondida", $"Ela estava {ilha.Text} — já corrigi.",
                    important: true, bypassDnd: true);
        }, System.Windows.Threading.DispatcherPriority.Loaded);
        Ipc.StartServer(m => Dispatcher.Invoke(() => Hub.HandleIpc(m)));
        SetupTray();
        // Erro repetido deixa de degradar em silêncio: avisa na ilha e aponta o caminho do relatório.
        // No máximo 3 avisos por sessão — uma tempestade de erros não pode virar uma tempestade de banners.
        int errorAlerts = 0;
        Diagnostics.Recurring += (sig, n) =>
        {
            if (errorAlerts++ >= 3) return;
            Hub.Notify("TzIsland", "Algo está falhando em segundo plano",
                $"{n}× {sig}. Configurações → Diagnóstico → Copiar relatório.", important: true, bypassDnd: true);
        };
        if (safeMode)
            Hub.Notify("TzIsland", "Aberto em modo seguro",
                "O app fechou sozinho duas vezes seguidas. Abri com ajustes padrão; os anteriores estão em settings.bad.json.",
                true, bypassDnd: true);
        // Depois de 15 s de vida a abertura conta como boa: o marcador deixa de acusar esta sessão.
        var bootT = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        bootT.Tick += (_, _) => { bootT.Stop(); BootGuard.Healthy(Settings.DataDir); };
        bootT.Start();
        if (Settings.Current.StartWithWindows != Autostart.IsOn()) Autostart.Set(Settings.Current.StartWithWindows);
        if (cli != null) Hub.HandleIpc(cli);
        // Proteção contra esquecimento: um zip por dia, sem bloquear a abertura.
        Task.Run(() => Backup.AutoBackupIfDue());
        if (_bench > 0) StartBench(e.Args.Contains("--expanded"));
    }

    /// <summary>
    /// Modo de medição: o app sobe completo (serviços, ilha, tique) e depois de N segundos imprime
    /// CPU médio do processo, RAM privada e p95 de quadro em stdout e em bench.txt. É a régua de
    /// qualquer decisão de desempenho — sem depender de alguém olhar a tela.
    /// </summary>
    void StartBench(bool expanded)
    {
        Perf.AttachConsole();
        if (expanded) IslandWindow.Instance?.OpenPage("home");
        // A abertura é descartada: o morph da forma (~620 ms) e a cascata dos cartões entregam ~100 quadros
        // de 30+ ms que mediriam o custo de abrir, não o de ficar aberto. As estatísticas de quadro e a base
        // de CPU só passam a contar depois disso: piso de 1,5 s e, na expandida, espera o laço parar (assentar
        // é exatamente o motor deixar de pedir quadros) — com teto para animação desligada ou sempre animando.
        var clock = Stopwatch.StartNew();
        double settleSec = 0, openP95 = 0; long openFrames = 0;
        var settle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        settle.Tick += (_, _) =>
        {
            // Espera o laço parar (assentar é exatamente o motor deixar de pedir quadros), com piso de 1,5 s:
            // em uma das medições a cascata ainda estava viva nesse momento. O recolhido deixou de animar em
            // repouso (LED ocioso imóvel), então os dois estados assentam.
            double elapsed = clock.Elapsed.TotalSeconds;
            if (elapsed < (MotionHost.Running ? BenchSettleMax : BenchSettle)) return;
            settle.Stop();
            settleSec = elapsed;
            if (expanded)
            {
                // A abertura não se perde: vira número próprio (custo de animar) em vez de contaminar o repouso.
                openP95 = MotionStats.Percentile(0.95);
                openFrames = MotionStats.Frames;
            }
            MotionStats.Reset();
            Perf.Prime();
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(_bench) };
            t.Tick += (_, _) =>
            {
                t.Stop();
                Perf.Sample();
                string state = expanded ? (_benchSize is { } b ? $"expandido {b.w:0}x{b.h:0}" : "expandido") : "recolhido";
                // Sem quadro o p95 é 0 por falta de amostra, não por desempenho: dizer "n/d" evita ler
                // "p95 0,0" como ótimo e evita usar como gate um número que não existe.
                string dwell;
                if (MotionStats.Frames == 0) dwell = "nenhum quadro (p95 n/d)";
                else
                {
                    string longs = MotionStats.LongFrames == 1 ? "1 longo" : $"{MotionStats.LongFrames} longos";
                    dwell = $"p50 {MotionStats.Percentile(0.5):0.0} · p95 {Perf.P95:0.0} ms · {MotionStats.Frames} quadros ({longs})";
                }
                // Trabalho por quadro ao lado do intervalo: o intervalo depende do monitor e do vsync; o trabalho
                // é o que uma mudança de código muda. Sem ele, "p95 12 ms" não distingue app pesado de tela de 144 Hz.
                string line = $"bench {_bench}s ({state} · após {settleSec:0.#} s) · CPU {Perf.CpuPercent:0.0}% · RAM {Perf.RamMb:0} MB · repouso: {dwell}";
                if (MotionStats.Frames > 0) line += $" · trabalho p95 {MotionStats.WorkPercentile(0.95):0.00} ms · {MotionHost.SinksCount} consumidor(es): {MotionHost.Active}";
                if (openFrames > 0) line += $" · abertura: p95 {openP95:0.0} ms em {openFrames} quadros";
                // 250 ms é o teto do clamp de dt no MotionHost: um p95 nesse valor não é lentidão do app, é o
                // vsync parando (tela dormindo, janela ocluída). No recolhido, zero quadro também acusa que
                // nada foi apresentado no intervalo. Nos dois casos a medição não vale — e é melhor dizer isso
                // do que entregar um número que parece ótimo.
                // No recolhido, zero quadro só acusa defeito se havia alguém pedindo quadro: sem consumidor o
                // repouso é o laço desligado (Etapa 36), não o vsync parado.
                if (Math.Max(Perf.P95, openP95) >= 250 || (!expanded && MotionStats.Frames == 0 && MotionHost.SinksCount > 0))
                    line += " · AVISO: vsync interrompido (tela dormindo/ocluída) — medição inválida, repita com a tela ligada";
                try { Console.WriteLine(line); } catch { }
                try { File.WriteAllText(Path.Combine(Settings.DataDir, "bench.txt"), line + Environment.NewLine); } catch (Exception ex) { Log.Write(ex); }
                Shutdown();
            };
            t.Start();
        };
        settle.Start();
    }

    /// <summary>Piso da espera antes de medir: cobre a animação de abrir em qualquer tamanho.</summary>
    const double BenchSettle = 1.5;
    /// <summary>Teto da espera: animação desligada, presa ou algo animando sem parar não podem travar a medição.</summary>
    const double BenchSettleMax = 3.0;

    /// <summary>
    /// Tamanho da medição: `--bench 10 --expanded --size max` (900×520), `--size min` (460×240) ou `--size 820x400`.
    /// Mexe só na cópia em memória dos ajustes — uma medição não pode sobrescrever o layout do usuário. Como roda
    /// depois do Settings.Load() e antes de a ilha ser criada, a janela já nasce nesse tamanho.
    /// </summary>
    void ApplyBenchSize(string[] args)
    {
        if (_bench == 0) return;
        int i = Array.IndexOf(args, "--size");
        if (i < 0 || i + 1 >= args.Length) return;
        string v = args[i + 1].Trim().ToLowerInvariant();
        (double w, double h) size = v switch
        {
            "max" => (Placement.ManualMaxWidth, Placement.ManualMaxHeight),
            "min" => (Placement.ManualMinWidth, Placement.ManualMinHeight),
            _ => ParseSize(v)
        };
        if (size.w <= 0 || size.h <= 0) return;
        // Os mesmos limites dos campos do modo livre; o Settings.Load() que aplica o piso de 86% já rodou.
        _benchSize = (Math.Clamp(size.w, Placement.ManualMinWidth, Placement.ManualMaxWidth),
                      Math.Clamp(size.h, Placement.ManualMinHeight, Placement.ManualMaxHeight));
        Settings.Current.ExpandedWidth = _benchSize.Value.w;
        Settings.Current.ExpandedHeight = _benchSize.Value.h;

        static (double, double) ParseSize(string s)
        {
            int x = s.IndexOf('x');
            if (x <= 0) return (0, 0);
            return double.TryParse(s[..x], out var w) && double.TryParse(s[(x + 1)..], out var h) ? (w, h) : (0, 0);
        }
    }

    /// <summary>Renderiza a ilha em PNG no estado pedido e encerra (ver Tools/Shot.cs).</summary>
    void RunShot(Shot.Args shot, string[] args)
    {
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Settings.Load();
        int si = Array.IndexOf(args, "--style");
        if (si >= 0 && si + 1 < args.Length)
            Settings.Current.Style = args[si + 1].Equals("floating", StringComparison.OrdinalIgnoreCase) ? IslandStyle.Floating : IslandStyle.Classic;

        // --settings: fotografa a janela de Configurações (útil para conferir abas novas).
        if (args.Contains("--settings"))
        {
            int ti = Array.IndexOf(args, "--tab");
            int tab = ti >= 0 && ti + 1 < args.Length && int.TryParse(args[ti + 1], out var t) ? t : 0;
            var sw = SettingsWindow.ShowSingle();
            Dispatcher.InvokeAsync(() =>
            {
                try
                {
                    sw.SelectTabForShot(tab);
                    sw.UpdateLayout();
                    Log.Write("shot: " + Shot.Save((FrameworkElement)sw.Content, sw.Width, sw.Height, shot.Dir, "settings-" + tab, shot.Scale));
                }
                catch (Exception ex) { Log.Write(ex); }
                Shutdown();
            }, DispatcherPriority.ApplicationIdle);
            return;
        }

        if (shot.Matrix) { RunDpiMatrix(shot); return; }

        var win = new IslandWindow();
        win.Show();
        Dispatcher.InvokeAsync(() =>
        {
            try
            {
                if (shot.Page != null) win.ShotPage(shot.Page);
                win.ApplyShotState(shot.State);
                win.UpdateLayout();
                string suffix = shot.Page != null ? "-" + shot.Page : "";
                string? tag = shot.Dpi > 0 ? $"dpi{shot.Dpi:0}" : null;
                Log.Write("shot: " + Shot.Save((FrameworkElement)win.Content, win.Width, win.Height, shot.Dir, shot.State + suffix, shot.EffectiveScale, tag));
            }
            catch (Exception ex) { Log.Write(ex); }
            Shutdown();
        }, DispatcherPriority.ApplicationIdle);
    }

    /// <summary>
    /// Matriz de DPI: um PNG por densidade × estilo, mais um relatório. Fecha o ponto cego que várias
    /// etapas terminaram com "150% e o Clássico não foram inspecionados": agora são 8 casos por comando.
    /// Roda offscreen (<see cref="IslandWindow.RenderOnly"/>): nada aparece no desktop e a tela não é
    /// capturada, então serve para CI e para rodar enquanto se trabalha. Cada caso é conferido pelo
    /// tamanho em pixels e pela fração de pixels desenhados; sai com código 1 se algum sair em branco.
    /// </summary>
    async void RunDpiMatrix(Shot.Args shot)
    {
        var lines = new List<string>
        {
            $"matriz de DPI · estado {shot.State}{(shot.Page != null ? " · página " + shot.Page : "")} · tamanhos 150x36 / 760x356 · offscreen"
        };
        int failures = 0;
        try
        {
            foreach (var dpi in Shot.Args.Dpis)
                foreach (var style in new[] { IslandStyle.Floating, IslandStyle.Classic })
                {
                    Settings.Current.Style = style;
                    Settings.Current.CollapsedWidth = 150; Settings.Current.CollapsedHeight = 36;
                    Settings.Current.ExpandedWidth = 760; Settings.Current.ExpandedHeight = 356;
                    string mode = style == IslandStyle.Floating ? "flutuante" : "classico";
                    // Fora da tela: a janela existe para o WPF medir e desenhar no RenderTargetBitmap, mas
                    // nenhum caso da matriz pisca no monitor de quem está usando o app.
                    var win = new IslandWindow { RenderOnly = true, WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000 };
                    win.Show();
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);   // layout pronto antes de medir
                    if (shot.Page != null) win.ShotPage(shot.Page);
                    win.ApplyShotState(shot.State);
                    win.UpdateLayout();
                    string name = $"dpi{dpi}-{mode}-{shot.State}{(shot.Page != null ? "-" + shot.Page : "")}";
                    var path = Shot.Save((FrameworkElement)win.Content, win.Width, win.Height, shot.Dir, name, dpi / 100.0);
                    int pw = (int)Math.Ceiling(win.Width * dpi / 100), ph = (int)Math.Ceiling(win.Height * dpi / 100);
                    var info = Shot.Inspect(path);
                    // Fundo transparente = a janela foi criada mas nada foi desenhado: o arquivo existir não prova nada.
                    bool ok = info.Width == pw && info.Height == ph && info.Ink >= 0.05;
                    if (!ok) failures++;
                    lines.Add($"{dpi,3}% · {mode,-9} · {win.Width:0}x{win.Height:0} dip · {pw}x{ph} px · tinta {info.Ink:P0} · {Path.GetFileName(path)}{(ok ? "" : "  FALHOU")}");
                    win.Close();
                }
        }
        catch (Exception e) { Log.Write(e); lines.Add("erro: " + e.Message); failures++; }

        try { File.WriteAllLines(Path.Combine(shot.Dir, "dpi-report.txt"), lines); } catch (Exception e) { Log.Write(e); failures++; }
        foreach (var l in lines) Log.Write("shot: " + l);
        if (failures > 0) Log.Write($"shot: matriz falhou em {failures} caso(s)");
        // Código de saída explícito: é o que o workflow lê. O Main gerado pelo WPF é void, então
        // Shutdown() sempre sairia com 0 e a matriz nunca falharia no CI.
        Environment.Exit(failures == 0 ? 0 : 1);
    }

    void OnSettings()
    {
        Autostart.Set(Settings.Current.StartWithWindows);
        if (_tray != null) _tray.Visible = Settings.Current.ShowTrayIcon;
        Eco.Evaluate();
    }

    void SetupTray()
    {
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("Expandir / recolher", null, (_, _) => Dispatcher.Invoke(() => IslandWindow.Instance?.OpenPage("home")));
        menu.Items.Add("Configurações…", null, (_, _) => Dispatcher.Invoke(() => SettingsWindow.ShowSingle().Activate()));
        menu.Items.Add("Centralizar a ilha no topo", null, (_, _) => Dispatcher.Invoke(() => IslandWindow.Instance?.Recenter()));
        menu.Items.Add("-");
        menu.Items.Add("Sair", null, (_, _) => Dispatcher.Invoke(Shutdown));
        _tray = new System.Windows.Forms.NotifyIcon
        {
            Icon = AppIcon.Tray(),
            Text = "TzIsland",
            ContextMenuStrip = menu,
            Visible = Settings.Current.ShowTrayIcon
        };
        _tray.DoubleClick += (_, _) => Dispatcher.Invoke(() => SettingsWindow.ShowSingle().Activate());
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_primary) BootGuard.Healthy(Settings.DataDir);   // fechou normalmente: a próxima abertura começa limpa
        try { _tray?.Dispose(); _mutex?.ReleaseMutex(); } catch { }   // mutex é do thread da UI: soltar aqui, nunca dentro do Task.Run
        // A atualização é aplicada AQUI, de forma síncrona, antes de qualquer espera. Com OnExit
        // async void o processo podia encerrar no primeiro await e o Velopack nunca recebia o apply
        // ("Atualizar agora" fechava o app e continuava na versão antiga).
        if (RestartForUpdate) Svc.Updates.ApplyAndRestart();   // encerrou de vez → o Velopack aplica e reabre
        // Serviços: melhor esforço com prazo e fora do dispatcher (que já está encerrando). Segurar a
        // saída do app seria pior do que não liberar a câmera a tempo — o SO libera no fim do processo.
        try { Task.Run(Svc.StopAsync).Wait(TimeSpan.FromSeconds(2)); } catch { }
        base.OnExit(e);
    }
}
