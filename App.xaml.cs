namespace TzIsland;

public partial class App : Application
{
    Mutex? _mutex;
    System.Windows.Forms.NotifyIcon? _tray;
    internal bool RestartForUpdate;   // o app está saindo para o Velopack aplicar a atualização
    int _bench;                       // segundos de medição (--bench); 0 = execução normal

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

        Settings.Load();
        Settings.Changed += OnSettings;
        Svc.Start();
        var win = new IslandWindow();
        win.Show();
        Ipc.StartServer(m => Dispatcher.Invoke(() => Hub.HandleIpc(m)));
        SetupTray();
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
        Perf.Prime();
        if (expanded) IslandWindow.Instance?.OpenPage("home");
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(_bench) };
        t.Tick += (_, _) =>
        {
            t.Stop();
            Perf.Sample();
            string line = $"bench {_bench}s{(expanded ? " (expandido)" : " (recolhido)")} · {Perf.Line()} · p50 {MotionStats.Percentile(0.5):0.0} ms · quadros {MotionStats.Frames} (longos {MotionStats.LongFrames})";
            try { Console.WriteLine(line); } catch { }
            try { File.WriteAllText(Path.Combine(Settings.DataDir, "bench.txt"), line + Environment.NewLine); } catch (Exception ex) { Log.Write(ex); }
            Shutdown();
        };
        t.Start();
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
    /// </summary>
    async void RunDpiMatrix(Shot.Args shot)
    {
        var lines = new List<string>
        {
            $"matriz de DPI · estado {shot.State}{(shot.Page != null ? " · página " + shot.Page : "")} · tamanhos padrão 150x36 / 760x356"
        };
        try
        {
            foreach (var dpi in Shot.Args.Dpis)
                foreach (var style in new[] { IslandStyle.Floating, IslandStyle.Classic })
                {
                    Settings.Current.Style = style;
                    Settings.Current.CollapsedWidth = 150; Settings.Current.CollapsedHeight = 36;
                    Settings.Current.ExpandedWidth = 760; Settings.Current.ExpandedHeight = 356;
                    string mode = style == IslandStyle.Floating ? "flutuante" : "classico";
                    var win = new IslandWindow();
                    win.Show();
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);   // layout pronto antes de medir
                    if (shot.Page != null) win.ShotPage(shot.Page);
                    win.ApplyShotState(shot.State);
                    win.UpdateLayout();
                    string name = $"dpi{dpi}-{mode}-{shot.State}{(shot.Page != null ? "-" + shot.Page : "")}";
                    var path = Shot.Save((FrameworkElement)win.Content, win.Width, win.Height, shot.Dir, name, dpi / 100.0);
                    int pw = (int)Math.Ceiling(win.Width * dpi / 100), ph = (int)Math.Ceiling(win.Height * dpi / 100);
                    lines.Add($"{dpi,3}% · {mode,-9} · {win.Width:0}x{win.Height:0} dip · {pw}x{ph} px · {Path.GetFileName(path)}");
                    win.Close();
                }
        }
        catch (Exception e) { Log.Write(e); lines.Add("erro: " + e.Message); }

        try { File.WriteAllLines(Path.Combine(shot.Dir, "dpi-report.txt"), lines); } catch (Exception e) { Log.Write(e); }
        foreach (var l in lines) Log.Write("shot: " + l);
        Shutdown();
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
