namespace TzIsland;

/// <summary>
/// Foco: Pomodoro, Timer, Cronômetro e Água num painel só. Os três relógios são independentes e continuam
/// rodando com a ilha recolhida — a pílula mostra o que foi iniciado por último.
/// </summary>
public sealed class FocusPage : PageBase, IFrameSink
{
    static FocusService F => Svc.Focus;
    static WaterTracker W => Svc.Water;

    // Pequeno "pulo" elástico aplicado aos números quando o estado muda
    sealed class Pop
    {
        public readonly Spring S = new(1);
        public readonly ScaleTransform T = new(1, 1);
        public Pop(FrameworkElement el) { el.RenderTransformOrigin = new Point(0.5, 0.5); el.RenderTransform = T; }
        public void Hit(double amp = 1.14) { S.Snap(amp); S.To(1, 0, 240, 9); }
        public void Step(double dt)
        {
            if (S.Settled) { if (T.ScaleX != 1) T.ScaleX = T.ScaleY = 1; return; }
            S.Step(dt); T.ScaleX = T.ScaleY = S.Value;
        }
    }

    // ---- Pomodoro
    readonly RingProgress _ring = new() { Width = 124, Height = 124, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    public override FrameworkElement? Hero => _ring;   // recebe o portador que vem do tempo recolhido
    readonly TextBlock _pTime = K.Num("25:00", 24), _pPhase = K.T("Foco", 11.5, K.Label), _pDone = K.T("0 concluídos", 10.5, K.Faint), _pFoot = K.T("", 10.5, K.Faint);
    readonly Button _pPlay;

    // ---- Timer
    readonly TextBlock _tTime = K.Num("10:00", 42);
    readonly TextBlock _tHint = K.T("Role o mouse nos minutos ou segundos", 9.5, K.Muted);
    readonly Waveform _wave = new() { Height = 30, Margin = new Thickness(0, 2, 0, 0) };
    readonly ChipRow _chips = new(new[] { "5m", "10m", "25m" });
    readonly Button _tStart, _tReset;

    // ---- Cronômetro
    readonly TextBlock _sTime = K.Num("0:00.00", 25);
    readonly StackPanel _lapList = new();
    readonly Button _sPlay, _sFlag, _sReset;
    readonly ColumnDefinition _cancelCol = new() { Width = new GridLength(0) };

    // ---- Água
    readonly SwitchToggle _sw = new SwitchToggle().Named("Lembretes de beber água");
    readonly TextBlock _wCount = K.Num("0 de 8", 12.5), _wLabel = K.T("copos hoje", 12, K.Label), _wHint = K.T("", 10.5, K.Muted);
    readonly System.Windows.Controls.Primitives.UniformGrid _dropsHost = new() { Rows = 1, Margin = new Thickness(0, 4, 0, 0) };
    readonly List<DropGlyph> _drops = new();

    // ---- Animação
    readonly Spring _ringS = new(0), _glowS = new(0), _waveS = new(0), _resetS = new(0);
    readonly Pop _popP, _popT, _popS, _popW;
    readonly Border[] _cards;
    bool _shown, _hooked, _waterDirty;
    double _clock, _textAcc;
    bool? _lastP, _lastT, _lastS;
    bool _lastTTouched;
    int _lastChip = -2, _lastGlasses, _lastLaps = -1;
    FocusPhase? _lastPhase;

    static Button Circle(string glyph, string tip, Action click, double size, bool primary, double gs = 12)
        => FK.RoundButton(glyph, tip, click, size, primary ? K.White : K.Track, primary ? K.Ink : K.Fg, gs);

    public FocusPage()
    {
        Root.RowDefinitions.Add(new RowDefinition());
        var cols = K.Cols("1*", "1.04*", "1.16*");
        Root.Children.Add(cols);

        // ======== POMODORO ========
        _pPlay = Circle("\uE769", "Iniciar / pausar", () => F.PomoToggle(), 34, false, 12);
        var pTop = K.Cols("*", "auto");
        pTop.Children.Add(FK.Header(Ico.Make("timer", 12, K.Label, 1.9), "Pomodoro"));
        pTop.Children.Add(_pDone.At(col: 1).Vc());

        var ringHost = new Grid { Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = "Clique para iniciar / pausar" };
        ringHost.Children.Add(_ring);
        var center = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        _pTime.HorizontalAlignment = HorizontalAlignment.Center; _pPhase.HorizontalAlignment = HorizontalAlignment.Center;
        center.Children.Add(_pTime); center.Children.Add(_pPhase.M(0, 1, 0, 0));
        ringHost.Children.Add(center);
        ringHost.MouseLeftButtonDown += (_, _) => F.PomoToggle();
        _popP = new Pop(_pTime);

        var pCtl = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        pCtl.Children.Add(_pPlay);
        pCtl.Children.Add(Circle("\uE72C", "Reiniciar", () => F.PomoReset(), 34, false, 12).M(8, 0, 0, 0));
        pCtl.Children.Add(Circle("\uE893", "Pular fase", () => F.PomoSkip(), 34, false, 12).M(8, 0, 0, 0));
        var pFootRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 9, 0, 0) };
        pFootRow.Children.Add(Ico.Make("clock", 11, K.Muted, 1.9).M(0, 0, 6, 0));
        pFootRow.Children.Add(_pFoot);
        var pGrid = K.Rows("auto", "*", "auto", "auto");
        pGrid.Children.Add(pTop);
        pGrid.Children.Add(ringHost.At(row: 1));
        pGrid.Children.Add(pCtl.At(row: 2));
        pGrid.Children.Add(pFootRow.At(row: 3));
        var cPomo = FK.Card(pGrid, 20); cPomo.Margin = new Thickness(0, 0, 5, 0);

        // ======== TIMER ========
        var tGrid = K.Rows("auto", "*", "auto", "auto", "auto");
        tGrid.Children.Add(FK.Header(Ico.Make("hourglass", 12, K.Label, 1.9), "Temporizador"));
        _tTime.HorizontalAlignment = HorizontalAlignment.Center;
        var tDigits = new Border { Background = Brushes.Transparent, Cursor = Cursors.SizeNS, ToolTip = "Role o mouse para ajustar (Shift = de 5 em 5)", Child = _tTime, VerticalAlignment = VerticalAlignment.Center };
        tDigits.PreviewMouseWheel += (_, e) =>
        {
            if (F.Timer.Running || F.Timer.Touched) return;
            int step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 5 : 1;
            F.TimerAdjust(e.Delta > 0 ? step : -step, 0);
            _popT!.Hit(1.06); e.Handled = true;
        };
        _popT = new Pop(_tTime);
        // Segundos: um alvo invisível do mesmo tamanho do texto, por cima da parte dos segundos, com a roda do mouse
        // (não usa o MouseWheel do ScrollViewer, que às vezes engole o evento).
        var tSecWheel = new Border { Background = Brushes.Transparent, Cursor = Cursors.SizeNS, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, ToolTip = "Role o mouse aqui para ajustar os segundos" };
        tSecWheel.PreviewMouseWheel += (_, e) =>
        {
            if (F.Timer.Running || F.Timer.Touched) return;
            int step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 5 : 1;
            F.TimerAdjust(0, e.Delta > 0 ? step : -step);
            _popT!.Hit(1.06); e.Handled = true;
        };
        void PlaceSecWheel()
        {
            double w = Math.Max(8, _tTime.ActualWidth), h = Math.Max(8, _tTime.ActualHeight);
            tSecWheel.Width = w * 0.36; tSecWheel.Height = h;
            tSecWheel.Margin = new Thickness(w * 0.62, 0, 0, 0);
        }
        _tTime.SizeChanged += (_, _) => PlaceSecWheel();
        PlaceSecWheel();
        var tTimeHost = new Grid { Background = Brushes.Transparent };
        tTimeHost.Children.Add(tDigits);
        tTimeHost.Children.Add(tSecWheel);
        // números e dica empilhados (a dica fica abaixo dos números, nunca por trás)
        _tHint.HorizontalAlignment = HorizontalAlignment.Center; _tHint.TextAlignment = TextAlignment.Center;
        _tHint.TextWrapping = TextWrapping.Wrap; _tHint.Margin = new Thickness(0, 4, 0, 0);
        var tTimeStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        tTimeStack.Children.Add(tTimeHost);
        tTimeStack.Children.Add(_tHint);
        tGrid.Children.Add(tTimeStack.At(row: 1));
        tGrid.Children.Add(_wave.At(row: 2));
        _chips.Margin = new Thickness(0, 12, 0, 0);
        _chips.Picked += i => F.TimerSet(i switch { 0 => 5, 1 => 10, _ => 25 });
        tGrid.Children.Add(_chips.At(row: 3));
        var tBtns = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        tBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        tBtns.ColumnDefinitions.Add(_cancelCol);
        _tStart = FK.PillButton("Iniciar", "\uE768", () => F.TimerToggle(), 36, 18);
        _tStart.HorizontalAlignment = HorizontalAlignment.Stretch;
        _tStart.Padding = new Thickness(10, 0, 10, 0);
        // Cartão estreito: "Pausar" e "Cancelar" lado a lado espremiam o texto. O cancelar virou um alvo redondo
        // de 32 px (mesma linguagem dos controles do cronômetro), deixando a largura toda para o botão principal.
        _tReset = FK.RoundButton(FK.Cross(11, 1.7, K.Fg), "Cancelar", () => F.TimerReset(), 32, K.Track);
        _tReset.VerticalAlignment = VerticalAlignment.Center;
        _tReset.Opacity = 0; _tReset.IsHitTestVisible = false;
        tBtns.Children.Add(_tStart);
        tBtns.Children.Add(_tReset.At(col: 1));
        tGrid.Children.Add(tBtns.At(row: 4));
        var cTimer = FK.Card(tGrid, 20); cTimer.Margin = new Thickness(5, 0, 5, 0);

        // ======== CRONÔMETRO ========
        var sGrid = K.Rows("auto", "auto", "*");
        sGrid.Children.Add(FK.Header(Ico.Make("clock", 12, K.Label, 1.9), "Cronômetro"));
        var sBody = K.Cols("*", "auto");
        sBody.Margin = new Thickness(0, 6, 0, 0);
        _sTime.VerticalAlignment = VerticalAlignment.Center;
        _popS = new Pop(_sTime);
        _sTime.HorizontalAlignment = HorizontalAlignment.Left;
        sBody.Children.Add(_sTime);
        var sCtl = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        _sFlag = Circle("\uE7C1", "Registrar volta", () => F.WatchLap(), 30, false, 12);
        _sReset = Circle("\uE72C", "Zerar", () => F.WatchReset(), 30, false, 12);
        _sPlay = Circle("\uE768", "Iniciar / pausar", () => F.WatchToggle(), 32, true, 13);
        sCtl.Children.Add(_sFlag); sCtl.Children.Add(_sReset.M(6, 0, 0, 0)); sCtl.Children.Add(_sPlay.M(6, 0, 0, 0));
        sBody.Children.Add(sCtl.At(col: 1));
        sGrid.Children.Add(sBody.At(row: 1));
        var lapScroll = K.Scroll(_lapList); lapScroll.Margin = new Thickness(0, 5, 0, 0);
        sGrid.Children.Add(lapScroll.At(row: 2));
        var cWatch = FK.Card(sGrid, 20); cWatch.Margin = new Thickness(0, 0, 0, 5);

        // ======== ÁGUA ========
        var wGrid = K.Rows("auto", "auto", "*", "auto");
        var wTop = K.Cols("*", "auto");
        wTop.Children.Add(FK.Header(new DropGlyph { Width = 10, Height = 14, IsHitTestVisible = false, Cursor = Cursors.Arrow }, "Beber água"));
        wTop.Children.Add(_sw.At(col: 1));
        _sw.RenderTransformOrigin = new Point(1, 0.5); _sw.RenderTransform = new ScaleTransform(0.82, 0.82);
        wGrid.Children.Add(wTop);
        var wBody = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
        _popW = new Pop(_wCount);
        wBody.Children.Add(_wCount.Vc());
        wBody.Children.Add(_wLabel.M(5, 0, 0, 0).Vc());
        wGrid.Children.Add(wBody.At(row: 1));
        wGrid.Children.Add(_dropsHost.At(row: 2));
        _wHint.TextWrapping = TextWrapping.Wrap; _wHint.TextTrimming = TextTrimming.None;
        wGrid.Children.Add(_wHint.At(row: 3));
        _sw.Toggled += on => W.SetReminders(on);
        var cWater = FK.Card(wGrid, 20); cWater.Margin = new Thickness(0, 5, 0, 0);

        var right = K.Rows("1.08*", "1*");
        right.Margin = new Thickness(5, 0, 0, 0);
        right.Children.Add(cWatch);
        right.Children.Add(cWater.At(row: 1));

        cols.Children.Add(cPomo);
        cols.Children.Add(cTimer.At(col: 1));
        cols.Children.Add(right.At(col: 2));
        _cards = new[] { cPomo, cTimer, cWatch, cWater };
    }

    public override void Shown()
    {
        _shown = true;
        W.Changed += OnWater;
        BuildDrops();
        _lastGlasses = W.Glasses;
        _ringS.Snap(F.Pomo.Progress);
        _glowS.Snap(F.Pomo.Running ? 1 : 0);
        _waveS.Snap(F.Timer.Running ? 1 : 0);
        _resetS.Snap(F.Timer.Touched ? 1 : 0);
        _lastP = _lastT = _lastS = null; _lastChip = -2; _lastLaps = -1; _lastPhase = null;
        SyncWater(true);
        F.Tick += OnTick;
        Frame(0);
        Hook();
    }

    public override void Hidden()
    {
        _shown = false;
        W.Changed -= OnWater;
        F.Tick -= OnTick;
        if (_hooked) { MotionHost.Detach(this); _hooked = false; }
    }

    void Hook()
    {
        if (_hooked) return;
        _hooked = true;
        MotionHost.Attach(this);
    }

    /// <summary>
    /// Passo por quadro. Só continua registrado enquanto algo se move ou um relógio está correndo:
    /// com a página parada o laço se desliga e a CPU volta a zero (antes eram 60 quadros por segundo sempre).
    /// </summary>
    public bool Step(double dt)
    {
        if (!_shown) { _hooked = false; return false; }
        Frame(dt);
        if (Busy) return true;
        _hooked = false;   // o MotionHost remove o sink ao receber false: sem isto Hook() nunca reanexava
        return false;
    }

    bool Busy =>
        !(_ringS.Settled && _glowS.Settled && _waveS.Settled && _resetS.Settled
          && _popP.S.Settled && _popT.S.Settled && _popS.S.Settled && _popW.S.Settled)
        || F.Pomo.Running || F.Timer.Running || F.Watch.Running
        || _wave.Activity > 0.002;

    void OnTick()
    {
        if (!_shown) return;
        Frame(0);          // atualiza o texto uma vez; se nada se move, o laço se desliga sozinho
        Hook();
    }

    void OnWater()
    {
        _waterDirty = true;
        void Apply()
        {
            if (!_shown || !_waterDirty) return;
            SyncWater(false);   // aplica a gota na hora, sem depender de outro evento para gerar quadro
            Hook();             // reativa o laço para o "pulo" do contador
        }
        var d = Root.Dispatcher;
        if (d.CheckAccess()) Apply(); else d.BeginInvoke(Apply);
    }

    // ---------------- helpers ----------------
    static TimeSpan Ceil(TimeSpan t) => TimeSpan.FromSeconds(Math.Ceiling(Math.Max(0, t.TotalSeconds)));
    static void Set(TextBlock t, string s) { if (t.Text != s) t.Text = s; }
    static string Fmt2(TimeSpan t) => $"{(int)t.TotalMinutes}:{t.Seconds:00}.{t.Milliseconds / 10:00}";

    void SetPlay(Button b, bool running, Brush fg, double size)
    {
        b.Content = K.Glyph(running ? "\uE769" : "\uE768", size, fg);
    }

    void BuildDrops()
    {
        int goal = W.Goal;
        if (_drops.Count == goal && _dropsHost.Children.Count == goal) return;
        _drops.Clear(); _dropsHost.Children.Clear();
        for (int i = 0; i < goal; i++)
        {
            int n = i + 1;
            var d = new DropGlyph { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, Width = double.NaN, Height = double.NaN, VisualScale = 1.25 };
            d.Clicked = () => W.Set(W.Glasses == n ? n - 1 : n);
            _drops.Add(d); _dropsHost.Children.Add(d);
        }
        _dropsHost.Columns = goal;
    }

    void SyncWater(bool snap)
    {
        _waterDirty = false;
        BuildDrops();
        int g = W.Glasses, goal = W.Goal;
        Set(_wCount, $"{g} de {goal}");
        Set(_wHint, W.Reminders ? $"Toque numa gota a cada copo. Lembrete a cada {W.ReminderMinutes} min." : "Toque numa gota a cada copo.");
        for (int i = 0; i < _drops.Count; i++)
        {
            bool filled = i < g;
            double delay = filled ? Math.Max(0, i - _lastGlasses) * 0.05 : Math.Max(0, _lastGlasses - 1 - i) * 0.03;
            _drops[i].SetFilled(filled, !snap, delay);
        }
        if (!snap && g != _lastGlasses) _popW.Hit(1.16);
        _lastGlasses = g;
        if (snap) _sw.SnapTo(W.Reminders); else _sw.IsOn = W.Reminders;
        Set(_wHint, W.Reminders ? $"Toque numa gota a cada copo. Lembrete a cada {W.ReminderMinutes} min." : "Toque numa gota a cada copo.");
    }

    void RebuildLaps(StopwatchClock sw)
    {
        _lapList.Children.Clear();
        if (sw.Laps.Count == 0)
        {
            _lapList.Children.Add(K.T("As voltas aparecem aqui", 10.5, K.Muted).M(0, 4, 0, 0));
            return;
        }
        for (int i = sw.Laps.Count - 1; i >= 0; i--)
        {
            var prev = i > 0 ? sw.Laps[i - 1] : TimeSpan.Zero;
            var row = K.Cols("*", "auto");
            row.Margin = new Thickness(0, 0, 0, 3);
            row.Children.Add(K.T($"Volta {i + 1}", 10.5, K.Label));
            row.Children.Add(FK.Mono(Fmt2(sw.Laps[i] - prev), 10.5, i == sw.Laps.Count - 1 ? K.Fg : K.Label, false).At(col: 1));
            _lapList.Children.Add(row);
        }
        if (_lastLaps != -1) K.FadeIn(_lapList.Children[0], 0, 6);
    }

    // ---------------- frame ----------------
    void Frame(double dt)
    {
        _clock += dt;
        // Texto não precisa ser reformatado a cada quadro: 16 Hz é mais que suficiente e evita alocação.
        _textAcc += dt;
        bool text = dt <= 0 || _textAcc >= 0.06;
        if (text) _textAcc = 0;

        var f = F;
        if (_waterDirty) SyncWater(false);

        // Pomodoro
        var pm = f.Pomo;
        bool pRun = pm.Running;
        if (text)
        {
            Set(_pTime, K.Fmt(Ceil(pm.Remaining)));
            Set(_pPhase, pm.PhaseLabel);
            Set(_pDone, pm.Completed == 1 ? "1 concluído" : $"{pm.Completed} concluídos");
            var cfg = Settings.Current;
            Set(_pFoot, pm.Phase == FocusPhase.Focus ? $"{cfg.FocusMinutes}m foco / {cfg.ShortBreakMinutes}m pausa" : pm.Phase == FocusPhase.ShortBreak ? "Respire fundo" : "Pausa longa merecida");
        }
        if (pRun != _lastP) { SetPlay(_pPlay, pRun, K.Fg, 12); if (_lastP != null) _popP.Hit(); _lastP = pRun; }
        // Comparação de enum em vez de ToString(): isto roda a cada quadro e a string só servia para detectar mudança.
        if (pm.Phase != _lastPhase) { if (_lastPhase != null) _popP.Hit(1.2); _lastPhase = pm.Phase; }
        _ringS.To(pm.Progress, 0, 90, 17);
        _ringS.Step(dt);
        _ring.Progress = _ringS.Value;
        _glowS.To(pRun ? 1 : 0, 0, 120, 14); _glowS.Step(dt);
        _ring.Glow = _glowS.Value;

        // Timer
        var tm = f.Timer;
        bool tRun = tm.Running;
        if (text) Set(_tTime, K.Fmt(Ceil(tm.Remaining)));
        _waveS.To(tRun ? 1 : 0, 0, 70, 12); _waveS.Step(dt);
        _wave.Activity = Math.Clamp(_waveS.Value, 0, 1.1);
        _wave.Phase = _clock;
        if (_waveS.Value > 0.002 || !_waveS.Settled || tRun) _wave.Redraw();
        int chip = tm.Minutes == 5 && tm.Seconds == 0 ? 0 : tm.Minutes == 10 && tm.Seconds == 0 ? 1 : tm.Minutes == 25 && tm.Seconds == 0 ? 2 : -1;
        if (chip != _lastChip) { _chips.Select(chip, _lastChip != -2); _lastChip = chip; }
        bool touched = tm.Touched;
        if (tRun != _lastT || touched != _lastTTouched)
        {
            string label = tRun ? "Pausar" : touched ? "Continuar" : "Iniciar";
            FK.SetPillContent(_tStart, label, tRun ? "\uE769" : "\uE768");
            if (_lastT != null && tRun != _lastT) _popT.Hit(1.12);
            _lastT = tRun; _lastTTouched = touched;
        }
        _resetS.To(touched ? 1 : 0, 0, 380, 17); _resetS.Step(dt);
        double rr = Math.Clamp(_resetS.Value, 0, 1.12);
        // A coluna reserva o botão MAIS o recuo esquerdo: com só 32 px o alvo de 32 px era espremido pelo Grid.
        _cancelCol.Width = new GridLength((32 + 6) * Math.Min(1, Math.Max(0, rr)));
        _tReset.Margin = new Thickness(6 * Math.Clamp(rr, 0, 1), 0, 0, 0);
        _tReset.Opacity = Math.Clamp(rr, 0, 1);
        _tReset.IsHitTestVisible = rr > 0.6;

        // Cronômetro
        var sw = f.Watch;
        bool sRun = sw.Running;
        if (text)
        {
            if (sRun || sw.Touched || _lastS == null) Set(_sTime, Fmt2(sw.Elapsed));
            else Set(_sTime, "0:00.00");
        }
        if (sRun != _lastS) { SetPlay(_sPlay, sRun, K.Ink, 13); if (_lastS != null) _popS.Hit(1.1); _lastS = sRun; }
        _sFlag.Opacity = sRun ? 1 : 0.35;
        int laps = sw.Laps.Count;
        if (laps != _lastLaps)
        {
            RebuildLaps(sw);
            _lastLaps = laps;
        }

        // Pops
        _popP.Step(dt); _popT.Step(dt); _popS.Step(dt); _popW.Step(dt);
    }
}
