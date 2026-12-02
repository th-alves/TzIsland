using System.Windows.Interop;
using Shapes = System.Windows.Shapes;

namespace TzIsland;

/// <summary>
/// Central de Configurações no mesmo estilo da ilha: barra lateral, cartões índigo, switches e sliders coral.
/// </summary>
public sealed class SettingsWindow : Window
{
    static SettingsWindow? _inst;
    public static SettingsWindow ShowSingle()
    {
        if (_inst == null) { _inst = new SettingsWindow(); _inst.Closed += (_, _) => _inst = null; }
        _inst.Show();
        if (_inst.WindowState == WindowState.Minimized) _inst.WindowState = WindowState.Normal;
        return _inst;
    }

    static AppSettings S => Settings.Current;

    readonly Grid _pageHost = new();
    readonly List<(Button btn, TextBlock glyph, TextBlock label, Func<StackPanel> build)> _nav = new();
    int _tab = -1;

    public SettingsWindow()
    {
        Title = "TzIsland — Configurações";
        Icon = AppIcon.Window();
        Width = 900; Height = 680; MinWidth = 740; MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = K.Bg;
        Foreground = K.Fg;
        FontFamily = K.Font;
        UseLayoutRounding = true;
        // Mesma nitidez de texto da ilha: a janela é opaca, então o Windows usa ClearType de verdade.
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
        TextOptions.SetTextHintingMode(this, TextHintingMode.Fixed);
        SourceInitialized += (_, _) =>
        {
            try { int on = 1; Native.DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref on, 4); } catch { }   // barra de título escura
        };

        var root = K.Cols("224", "*");

        // ---- Barra lateral
        var side = new Border { Background = K.Hex("#FF0A0A0B"), BorderBrush = K.Stroke, BorderThickness = new Thickness(0, 0, 1, 0) };
        var sp = new StackPanel { Margin = new Thickness(14, 22, 14, 14) };
        var brand = new StackPanel { Margin = new Thickness(8, 0, 0, 18) };
        brand.Children.Add(K.T("TzIsland", 15, K.Fg, true));
        brand.Children.Add(K.T("Configurações", 11.5, K.Muted).M(0, 1, 0, 0));
        sp.Children.Add(brand);

        AddTab(sp, "\uE706", "Aparência", Appearance);
        AddTab(sp, "\uE713", "Comportamento", Behavior);
        AddTab(sp, "\uE7C9", "Gestos", Gestures);
        AddTab(sp, "\uE772", "Módulos", ModulesTab);
        AddTab(sp, "\uE715", "Notificações", Notifs);
        AddTab(sp, "\uE71B", "Integrações", Integrations);
        AddTab(sp, "\uE765", "Atalhos", Hotkeys);
        AddTab(sp, "\uE72E", "Privacidade", Privacy);
        AddTab(sp, "\uE9D9", "Diagnóstico", DiagnosticsTab);
        // Rodapé fixo da barra lateral: redefinir tudo, sempre à vista (antes só no fim de abas específicas).
        var rg = K.Glyph("\uE777", 14, K.Red); rg.Width = 22; rg.HorizontalAlignment = HorizontalAlignment.Left;
        var rrow = new StackPanel { Orientation = Orientation.Horizontal };
        rrow.Children.Add(rg); rrow.Children.Add(K.T("Redefinir configurações", 12.5, K.Red, true).Vc());
        var resetBtn = new Button { Style = K.Ghost, Content = rrow, Height = 40, Margin = new Thickness(14, 0, 14, 14), Tag = new CornerRadius(12), Padding = new Thickness(12, 0, 8, 0), HorizontalAlignment = HorizontalAlignment.Stretch, ToolTip = "Volta todas as opções ao padrão de fábrica" };
        resetBtn.Click += (_, _) => ResetAll();
        var sideGrid = new Grid();
        sideGrid.RowDefinitions.Add(new RowDefinition());
        sideGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        sideGrid.Children.Add(sp);
        sideGrid.Children.Add(resetBtn.At(row: 1));
        side.Child = sideGrid;
        root.Children.Add(side);

        _pageHost.Margin = new Thickness(26, 8, 8, 8);
        root.Children.Add(_pageHost.At(col: 1));
        Content = root;
        SelectTab(0);
    }

    void ResetAll()
    {
        if (MessageBox.Show("Deseja redefinir todas as configurações para o padrão de fábrica?", "TzIsland", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        Settings.Reset();
        Close(); ShowSingle();
    }

    void AddTab(StackPanel host, string glyph, string title, Func<StackPanel> build)
    {
        int idx = _nav.Count;
        var g = K.Glyph(glyph, 14, K.Label);
        g.Width = 22; g.HorizontalAlignment = HorizontalAlignment.Left;
        var t = K.T(title, 13, K.Label, true);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Width = 168 };
        row.Children.Add(g); row.Children.Add(t.Vc());
        var b = new Button { Style = K.Ghost, Content = row, Height = 40, Margin = new Thickness(0, 0, 0, 4), Tag = new CornerRadius(12), Padding = new Thickness(12, 0, 8, 0), HorizontalAlignment = HorizontalAlignment.Stretch };
        b.Click += (_, _) => SelectTab(idx);
        host.Children.Add(b);
        _nav.Add((b, g, t, build));
    }

    bool _noFade;

    /// <summary>Seleciona uma aba fora do fluxo de clique (modo --shot), sem fade de entrada.</summary>
    public void SelectTabForShot(int i)
    {
        _noFade = true;
        if (i >= 0 && i < _nav.Count) SelectTab(i);
    }

    /// <summary>Rola a aba atual até uma seção fora do fluxo de clique (modo --shot).</summary>
    public void ScrollForShot(double offset)
    {
        if (_pageHost.Children.Count > 0 && _pageHost.Children[0] is ScrollViewer sv) sv.ScrollToVerticalOffset(offset);
    }

    void SelectTab(int i)
    {
        if (i == _tab) return;
        _tab = i;
        for (int k = 0; k < _nav.Count; k++)
        {
            bool on = k == i;
            _nav[k].btn.Background = on ? K.Raised : K.Clear;
            _nav[k].glyph.Foreground = on ? K.Accent : K.Label;
            _nav[k].label.Foreground = on ? K.Fg : K.Label;
        }
        var body = _nav[i].build();
        body.Margin = new Thickness(0, 6, 18, 28);
        var sv = K.Scroll(body);
        _pageHost.Children.Clear();
        _pageHost.Children.Add(sv);
        if (_noFade) sv.Opacity = 1;   // render offscreen (--shot) não tem quadros para o fade
        else K.FadeIn(sv, 0, 14);
    }

    // ---------------- Componentes ----------------
    static readonly Dictionary<StackPanel, StackPanel> Cards = new();
    static StackPanel Panel() => new();
    static StackPanel Host(StackPanel p) => Cards.TryGetValue(p, out var c) ? c : p;

    /// <summary>Vidro em uma linha: deixa claro o que a opacidade faz e o que o desfoque faz.</summary>
    static string LookSummary()
    {
        var s = Settings.Current;
        string look = s.Look switch
        {
            IslandLook.LiquidGlass => "Liquid Glass (vidro claro)",
            IslandLook.DarkGlass => "Dark Glass (vidro fumê)",
            _ => "Solid Black (opaco)"
        };
        string blur = s.BlurAmount <= 0 ? "desfoque desligado (vidro transparente)" : $"desfoque {s.BlurAmount:0} px";
        return $"Agora: {look} · {Math.Round(s.Opacity * 100)}% de opacidade · {blur}. A opacidade cobre o fundo; o desfoque borra o fundo — um não mexe no outro.";
    }

    /// <summary>Tamanho atual em px, para o número ao lado do campo não ser a única referência.</summary>
    static string SizeSummary()
    {
        var s = Settings.Current;
        return $"Expandida: {s.ExpandedWidth:0}×{s.ExpandedHeight:0} px · recolhida: {s.CollapsedWidth:0}×{s.CollapsedHeight:0} px";
    }

    static void SetExpandSize(double pct)
    {
        Settings.Current.ExpandedWidth = Math.Clamp(760 * pct / 100, Placement.ManualMinWidth, Placement.ManualMaxWidth);
        Settings.Current.ExpandedHeight = Math.Clamp(356 * pct / 100, Placement.ManualMinHeight, Placement.ManualMaxHeight);
    }

    static void SetCollapsedSize(double pct)
    {
        Settings.Current.CollapsedWidth = Math.Clamp(150 * pct / 100, Placement.ManualMinCollapsedWidth, Placement.ManualMaxCollapsedWidth);
        Settings.Current.CollapsedHeight = Math.Clamp(36 * pct / 100, Placement.ManualMinCollapsedHeight, Placement.ManualMaxCollapsedHeight);
    }

    const string ProportionalSizeHint = "Largura e altura mudam juntas, na proporção padrão, para o conteúdo continuar encaixado. O mínimo é 86%: abaixo disso os cartões maiores não cabem.";
    const string ManualSizeHint = "Largura e altura livres, em pixels. Abaixo de ~85% da largura padrão a maioria das páginas não cabe inteira e o conteúdo é cortado pelas bordas.";

    /// <summary>
    /// Linha compacta "largura × altura" em px. Grava só ao sair do campo ou no Enter: redimensionar a ilha a cada
    /// tecla faria a janela tremer enquanto o número está pela metade. Devolve o refresh dos campos — quando o
    /// tamanho muda por fora (troca de monitor), o número na tela precisa acompanhar.
    /// </summary>
    static Action SizePair(StackPanel host, string label, Func<double> w, Func<double> h, Action<double, double> set,
        double wMin, double wMax, double hMin, double hMax, Action changed)
    {
        var g = K.Cols("78", "auto", "auto", "auto", "*");
        g.Margin = new Thickness(0, 5, 0, 5); g.MinHeight = 32;
        var l = K.T(label, 12.5, K.Dim); l.VerticalAlignment = VerticalAlignment.Center;
        var fw = K.NumBox(); var fh = K.NumBox();
        fw.Width = 58; fh.Width = 58; fw.Height = 28; fh.Height = 28; fw.FontSize = 12; fh.FontSize = 12;
        var x = K.T("×", 11.5, K.Muted); x.Margin = new Thickness(7, 0, 7, 0); x.VerticalAlignment = VerticalAlignment.Center;
        var unit = K.T("px", 11, K.Faint); unit.Margin = new Thickness(9, 0, 0, 0); unit.VerticalAlignment = VerticalAlignment.Center;
        void Show()
        {
            fw.Text = w().ToString("0", CultureInfo.InvariantCulture);
            fh.Text = h().ToString("0", CultureInfo.InvariantCulture);
        }
        void Commit()
        {
            var tw = fw.Text.Replace(',', '.').Trim(); var th = fh.Text.Replace(',', '.').Trim();
            if (double.TryParse(tw, NumberStyles.Float, CultureInfo.InvariantCulture, out var vw)
                && double.TryParse(th, NumberStyles.Float, CultureInfo.InvariantCulture, out var vh))
            {
                set(Math.Round(Math.Clamp(vw, wMin, wMax)), Math.Round(Math.Clamp(vh, hMin, hMax)));
                changed();
                Settings.Apply(SettingsChange.Layout);
            }
            Show();
        }
        foreach (var f in new[] { fw, fh })
        {
            f.LostFocus += (_, _) => Commit();
            f.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Commit(); e.Handled = true; } };
            f.GotKeyboardFocus += (_, _) => f.SelectAll();
        }
        Show();
        g.Children.Add(l);
        g.Children.Add(fw.At(col: 1).Vc());
        g.Children.Add(x.At(col: 2));
        g.Children.Add(fh.At(col: 3).Vc());
        g.Children.Add(unit.At(col: 4));
        host.Children.Add(g);
        return Show;
    }

    /// <summary>Monitor cujo tamanho vale para os avisos: o escolhido no combo, ou o da posição livre.</summary>
    static System.Windows.Forms.Screen ActiveScreen()
    {
        var s = Settings.Current;
        var screens = System.Windows.Forms.Screen.AllScreens;
        if (s.Anchor == IslandAnchor.Custom)
            return System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)s.CustomX, (int)s.CustomY));
        return screens[Math.Clamp(s.Monitor, 0, screens.Length - 1)];
    }

    /// <summary>
    /// Aviso do modo livre: a largura/altura digitada não cabe na área de trabalho do monitor ativo. Vazio
    /// quando cabe ou no modo proporcional (que tem piso próprio e não é afetado por este controle).
    /// O limite sai em DIPs, como os campos, e já conta o DPI do monitor.
    /// </summary>
    static string FitWarning()
    {
        var s = Settings.Current;
        if (!s.ManualSize) return "";
        var sc = ActiveScreen();
        double dpi = Native.ScaleFor(sc.Bounds) ?? 1;
        var area = new System.Windows.Int32Rect(sc.Bounds.X, sc.Bounds.Y, sc.Bounds.Width, sc.Bounds.Height);
        var parts = new List<string>();
        void Check(string label, double w, double h, double minW, double minH)
        {
            var (fw, fh) = Placement.FitSize(w, h, area, dpi, minW, minH);
            if (fw >= w && fh >= h) return;
            var fits = new List<string>();
            if (fw < w) fits.Add($"{fw:0} de largura");
            if (fh < h) fits.Add($"{fh:0} de altura");
            parts.Add($"{label} cabe até {string.Join(" e ", fits)}");
        }
        Check("expandida", s.ExpandedWidth, s.ExpandedHeight, Placement.ManualMinWidth, Placement.ManualMinHeight);
        Check("recolhida", s.CollapsedWidth, s.CollapsedHeight, Placement.ManualMinCollapsedWidth, Placement.ManualMinCollapsedHeight);
        if (parts.Count == 0) return "";
        string zoom = Math.Abs(dpi - 1) < 0.01 ? "" : $" a {Math.Round(dpi * 100)}%";
        return $"Não cabe na tela de {sc.Bounds.Width}×{sc.Bounds.Height}{zoom}: {string.Join("; ", parts)}.";
    }

    static void AddRow(StackPanel p, UIElement row)
    {
        var h = Host(p);
        if (!ReferenceEquals(h, p) && h.Children.Count > 0)
            h.Children.Add(new Border { Height = 1, Background = K.Stroke, Margin = new Thickness(0, 0, 0, 0) });
        h.Children.Add(row);
    }

    static void Section(StackPanel p, string t)
    {
        // Sem bolinha e sem caixa alta: só o rótulo da seção, como nos Ajustes do macOS.
        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 20, 0, 8) };
        head.Children.Add(K.T(t, 12, K.Label, true).Vc());
        p.Children.Add(head);
        var inner = new StackPanel();
        p.Children.Add(K.CardBox(inner, 14, new Thickness(16, 2, 16, 2)));
        Cards[p] = inner;
    }

    static TextBlock Note(StackPanel p, string t)
    {
        var n = K.T(t, 11.5, K.Faint);
        n.TextWrapping = TextWrapping.Wrap; n.TextTrimming = TextTrimming.None; n.Margin = new Thickness(0, 8, 0, 6);
        Host(p).Children.Add(n);
        return n;
    }

    static void Check(StackPanel p, string label, Func<bool> get, Action<bool> set)
    {
        var g = K.Cols("*", "auto");
        g.Margin = new Thickness(0, 2, 0, 2); g.MinHeight = 44;
        var l = K.T(label, 13, K.Fg); l.TextWrapping = TextWrapping.Wrap; l.TextTrimming = TextTrimming.None; l.Margin = new Thickness(0, 0, 16, 0);
        g.Children.Add(l.Vc());
        var sw = new SwitchToggle(); sw.SnapTo(get());
        sw.Toggled += on => { set(on); Settings.Apply(); };
        g.Children.Add(sw.At(col: 1));
        AddRow(p, g);
    }

    /// <summary>Devolve a barra e o campo para quem precisa reexibir o valor atual (ex.: voltar do modo de tamanho livre).</summary>
    static (PillSlider s, TextBox v) Slide(StackPanel p, string label, double min, double max, Func<double> get, Action<double> set, string fmt = "0", SettingsChange kind = SettingsChange.Layout)
    {
        var box = new StackPanel { Margin = new Thickness(0, 10, 0, 10) };
        var top = K.Cols("*", "auto");
        var l = K.T(label, 13, K.Fg); l.TextTrimming = TextTrimming.None; l.TextWrapping = TextWrapping.Wrap; l.Margin = new Thickness(0, 0, 12, 0);
        // Campo numérico: permite digitar o valor exato em vez de arrastar a barra milimetricamente.
        var v = K.NumBox(get().ToString(fmt, CultureInfo.InvariantCulture));
        v.Foreground = K.Fg; v.MaxLength = 8;
        top.Children.Add(l.Vc()); top.Children.Add(v.At(col: 1).Vc());
        box.Children.Add(top);
        var s = new PillSlider { Value = max > min ? (get() - min) / (max - min) : 0, Margin = new Thickness(0, 6, 0, 0) };
        var apply = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(70) };
        // Kind tipado: arrastar o slider não reconstrói a barra nem assenta as animações da ilha.
        apply.Tick += (_, _) => { apply.Stop(); Settings.Apply(kind); };
        s.Changed += x =>
        {
            double val = min + x * (max - min);
            if (fmt == "0") val = Math.Round(val);
            set(val);
            v.Text = val.ToString(fmt, CultureInfo.InvariantCulture);
            apply.Stop(); apply.Start();
        };
        void Commit()
        {
            var txt = v.Text.Replace(',', '.').Replace("%", "").Trim();
            if (!double.TryParse(txt, NumberStyles.Float, CultureInfo.InvariantCulture, out var val))
            { v.Text = get().ToString(fmt, CultureInfo.InvariantCulture); return; }
            val = Math.Clamp(val, min, max);
            if (fmt == "0") val = Math.Round(val);
            set(val);
            s.Value = max > min ? (val - min) / (max - min) : 0;
            v.Text = val.ToString(fmt, CultureInfo.InvariantCulture);
            apply.Stop(); apply.Start();
        }
        v.LostFocus += (_, _) => Commit();
        v.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Commit(); e.Handled = true; } };
        v.GotKeyboardFocus += (_, _) => v.SelectAll();
        box.Children.Add(s);
        AddRow(p, box);
        return (s, v);
    }

    static void Combo<T>(StackPanel p, string label, (string, T)[] items, Func<T> get, Action<T> set) where T : notnull
    {
        var box = new StackPanel { Margin = new Thickness(0, 12, 0, 6) };
        var l = K.T(label, 13, K.Fg); l.TextTrimming = TextTrimming.None;
        box.Children.Add(l);
        var wrap = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        var opts = new List<(Button b, TextBlock t, T v)>();
        void Paint()
        {
            foreach (var o in opts)
            {
                bool on = EqualityComparer<T>.Default.Equals(o.v, get());
                o.b.Background = on ? K.Knob : K.CardStrong;
                o.t.Foreground = on ? K.Fg : K.Label;
            }
        }
        foreach (var (text, value) in items)
        {
            var tb = K.T(text, 12, K.Label, true); tb.TextTrimming = TextTrimming.None;
            var b = new Button { Style = K.Ghost, Content = tb, Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 8), Tag = new CornerRadius(10) };
            var val = value;
            b.Click += (_, _) => { set(val); Paint(); Settings.Apply(); };
            opts.Add((b, tb, value)); wrap.Children.Add(b);
        }
        Paint();
        box.Children.Add(wrap);
        AddRow(p, box);
    }

    static TextBox Text(StackPanel p, string label, Func<string> get, Action<string> set, bool multiline = false)
    {
        var box = new StackPanel { Margin = new Thickness(0, 12, 0, 12) };
        var l = K.T(label, 12.5, K.Dim); l.TextTrimming = TextTrimming.None; l.TextWrapping = TextWrapping.Wrap;
        box.Children.Add(l);
        var t = K.Box("", multiline);
        t.Text = get(); t.Margin = new Thickness(0, 7, 0, 0); t.Padding = new Thickness(12, 9, 12, 9); t.FontSize = 13;
        if (multiline) t.MinHeight = 76;
        t.LostFocus += (_, _) => { set(t.Text); Settings.Apply(); };
        box.Children.Add(t);
        AddRow(p, box);
        return t;
    }

    static Button Btn(StackPanel p, string text, Action click, bool danger = false)
    {
        var b = BtnLook(text, click, danger);
        b.Margin = new Thickness(0, 10, 8, 8);
        Host(p).Children.Add(b);
        return b;
    }

    /// <summary>Mesmo visual do <see cref="Btn"}, mas a ação entra numa linha de botões em vez de uma pilha.</summary>
    static Button BtnIn(Panel row, string text, Action click, bool danger = false)
    {
        var b = BtnLook(text, click, danger);
        b.Margin = new Thickness(0, 0, 8, 8);
        row.Children.Add(b);
        return b;
    }

    static Button BtnLook(string text, Action click, bool danger)
    {
        var b = K.TextBtn(text, click, false, 12.5);
        b.Padding = new Thickness(16, 9, 16, 9);
        b.HorizontalAlignment = HorizontalAlignment.Left;
        b.Background = danger ? K.Hex("#33FF453A") : K.Raised;
        if (danger) b.Content = K.T(text, 12.5, K.Red, true);
        return b;
    }

    /// <summary>
    /// Linha de leitura ("rótulo → valor") com o separador de 1 px das linhas de opção: é o que faz uma seção de
    /// diagnóstico parecer parte das Configurações em vez de um relatório colado dentro delas.
    /// </summary>
    static void InfoRow(StackPanel p, string label, string value, System.Windows.Media.Brush tone)
    {
        var g = K.Cols("auto", "*");
        g.Margin = new Thickness(0, 9, 0, 9);
        var l = K.T(label, 12.5, K.Label);
        l.VerticalAlignment = VerticalAlignment.Center; l.Margin = new Thickness(0, 0, 18, 0);
        g.Children.Add(l);
        var v = K.T(value, 12, tone);
        v.VerticalAlignment = VerticalAlignment.Center; v.TextTrimming = TextTrimming.CharacterEllipsis;
        g.Children.Add(v.At(col: 1));
        AddRow(p, g);
    }

    /// <summary>Linha de ações de uma seção: lado a lado, quebrando quando não cabe.</summary>
    static WrapPanel BtnRow(StackPanel p)
    {
        var w = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        Host(p).Children.Add(w);
        return w;
    }

    /// <summary>
    /// Mensagem curta da própria seção. É criada antes dos botões (para os cliques escreverem nela) e adicionada
    /// ao cartão depois deles: antes uma única linha no fim respondia por três seções e a mensagem aparecia longe
    /// do botão que a gerou.
    /// </summary>
    static TextBlock StatusText()
    {
        var t = K.T("", 11.5, K.Muted);
        t.TextWrapping = TextWrapping.Wrap;
        t.Margin = new Thickness(0, 2, 0, 4);
        return t;
    }

    // ---- Tabs ----
    StackPanel Appearance()
    {
        var p = Panel();
        Section(p, "Estilo da Ilha");
        Combo(p, "Formato da ilha", new[] { ("Clássico", IslandStyle.Classic), ("Flutuante", IslandStyle.Floating) }, () => S.Style, v => S.Style = v);
        // Cada tema é um material próprio (ver IslandWindow.ApplyLook): em 100% eles NÃO convergem para o mesmo visual.
        TextBlock? lookNote = null;
        Combo(p, "Tema da ilha", new[] { ("Liquid Glass", IslandLook.LiquidGlass), ("Dark Glass", IslandLook.DarkGlass), ("Solid Black", IslandLook.SolidBlack) }, () => S.Look, v =>
        {
            S.Look = v;
            if (lookNote != null) lookNote.Text = LookSummary();
        });
        Note(p, "Liquid Glass: vidro claro, com reflexo no topo e desfoque amplo. Dark Glass: vidro fumê, mais denso e mate, com desfoque curto. Solid Black: preto opaco, sem captura nem desfoque. A opacidade ajusta cada tema dentro do próprio material.");
        // Opacidade e desfoque são independentes: a opacidade muda só o quanto o vidro cobre o fundo; o desfoque
        // muda só o borrão (e o quanto do fundo aparece). Ao arrastar, a ilha abre para o efeito ficar visível.
        void UpdateLook() { if (lookNote != null) lookNote.Text = LookSummary(); Settings.RequestPreview(); }
        Slide(p, "Opacidade do vidro (%)", 1, 100, () => Math.Round(S.Opacity * 100), v => { S.Opacity = v / 100; UpdateLook(); }, "0", SettingsChange.Look);
        Slide(p, "Intensidade do desfoque", 0, 60, () => S.BlurAmount, v => { S.BlurAmount = v; UpdateLook(); }, "0", SettingsChange.Look);
        lookNote = Note(p, LookSummary());

        Section(p, "Dimensões");
        // Um controle por estado: a ilha cresce em largura e altura na mesma proporção, então o conteúdo nunca
        // fica esticado. A porcentagem é sobre o tamanho padrão (760x356 expandida, 150x36 recolhida).
        TextBlock? sizeNote = null;
        TextBlock? fitNote = null;
        void UpdateSize()
        {
            if (sizeNote != null) sizeNote.Text = SizeSummary();
            if (fitNote == null) return;
            string warn = FitWarning();
            fitNote.Text = warn;
            fitNote.Foreground = warn.Length > 0 ? K.Orange : K.Faint;
        }

        // Dois modos, um visível por vez: proporcional (padrão, dois sliders) ou livre (dois campos por estado).
        // O livre é uma linha por estado, sem mais quatro sliders ocupando a aba.
        var pct = new StackPanel();
        var free = new StackPanel { Visibility = Visibility.Collapsed };
        Host(p).Children.Add(pct);
        Host(p).Children.Add(free);
        var exSize = Slide(pct, "Tamanho ao expandir (%)", 86, 118, () => Math.Clamp(S.ExpandedWidth / 760 * 100, 86, 118), v => { SetExpandSize(v); UpdateSize(); });
        var coSize = Slide(pct, "Tamanho recolhida (%)", 95, 240, () => Math.Clamp(S.CollapsedWidth / 150 * 100, 95, 240), v => { SetCollapsedSize(v); UpdateSize(); });
        sizeNote = Note(pct, SizeSummary());

        var modeRow = K.Cols("*", "auto");
        modeRow.Margin = new Thickness(0, 8, 0, 2); modeRow.MinHeight = 38;
        var modeLabel = K.T("Ajustar largura e altura separadamente", 13, K.Fg);
        modeLabel.TextWrapping = TextWrapping.Wrap; modeLabel.TextTrimming = TextTrimming.None; modeLabel.Margin = new Thickness(0, 0, 16, 0);
        modeRow.Children.Add(modeLabel.Vc());
        var modeSw = new SwitchToggle(); modeSw.SnapTo(S.ManualSize);
        modeRow.Children.Add(modeSw.At(col: 1));
        Host(p).Children.Add(modeRow);

        var refreshExpanded = SizePair(free, "Expandida", () => S.ExpandedWidth, () => S.ExpandedHeight,
            (w, h) => { S.ExpandedWidth = w; S.ExpandedHeight = h; }, Placement.ManualMinWidth, Placement.ManualMaxWidth, Placement.ManualMinHeight, Placement.ManualMaxHeight, UpdateSize);
        var refreshCollapsed = SizePair(free, "Recolhida", () => S.CollapsedWidth, () => S.CollapsedHeight,
            (w, h) => { S.CollapsedWidth = w; S.CollapsedHeight = h; }, Placement.ManualMinCollapsedWidth, Placement.ManualMaxCollapsedWidth, Placement.ManualMinCollapsedHeight, Placement.ManualMaxCollapsedHeight, UpdateSize);
        fitNote = Note(free, "");

        var sizeHint = Note(p, "");
        void SyncMode()
        {
            pct.Visibility = S.ManualSize ? Visibility.Collapsed : Visibility.Visible;
            free.Visibility = S.ManualSize ? Visibility.Visible : Visibility.Collapsed;
            sizeHint.Text = S.ManualSize ? ManualSizeHint : ProportionalSizeHint;
            UpdateSize();
            if (S.ManualSize)
            {
                // O tamanho pode ter mudado por fora (troca de monitor): o campo e o aviso acompanham.
                refreshExpanded(); refreshCollapsed();
                return;
            }
            // Voltou ao proporcional: a barra e o campo refletem o tamanho gravado agora. Sem isto ficavam na
            // posição de quando a aba abriu, enquanto a nota embaixo já mostrava os pixels do modo livre.
            double ep = Math.Clamp(S.ExpandedWidth / 760 * 100, 86, 118), cp = Math.Clamp(S.CollapsedWidth / 150 * 100, 95, 240);
            exSize.s.Value = (ep - 86) / 32; exSize.v.Text = Math.Round(ep).ToString("0", CultureInfo.InvariantCulture);
            coSize.s.Value = (cp - 95) / 145; coSize.v.Text = Math.Round(cp).ToString("0", CultureInfo.InvariantCulture);
        }
        modeSw.Toggled += on => { S.ManualSize = on; SyncMode(); Settings.Apply(SettingsChange.Layout); };
        SyncMode();
        Note(p, "O desfoque captura a área atrás da ilha no momento da expansão.");

        Section(p, "Posicionamento");
        Combo(p, "Alinhamento na tela", new[] { ("Centro", IslandAnchor.TopCenter), ("Esquerda", IslandAnchor.TopLeft), ("Direita", IslandAnchor.TopRight), ("Livre (arrastar)", IslandAnchor.Custom) }, () => S.Anchor, v => S.Anchor = v);
        var screens = System.Windows.Forms.Screen.AllScreens.Select((s, i) => ($"Monitor {i + 1}{(s.Primary ? " (principal)" : "")}", i)).ToArray();
        int primaryIdx = Math.Max(0, Array.FindIndex(System.Windows.Forms.Screen.AllScreens, s => s.Primary));
        Combo(p, "Monitor ativo", screens, () => S.Monitor < 0 ? primaryIdx : Math.Min(S.Monitor, screens.Length - 1), v =>
        {
            S.Monitor = v;
            // Posição livre: escolher o monitor move a ilha para o topo centrado nele. Antes a coordenada salva
            // continuava mandando e a escolha do monitor não fazia nada (a ilha podia até ficar em outra tela).
            if (S.Anchor == IslandAnchor.Custom && v >= 0 && v < System.Windows.Forms.Screen.AllScreens.Length)
            {
                var b = System.Windows.Forms.Screen.AllScreens[v].Bounds;
                S.CustomX = b.Left + b.Width / 2.0;
                S.CustomY = b.Top;
            }
            // Modo livre: o tamanho vale para todos os monitores, então ao escolher um menor a ilha reduz ao que
            // cabe em vez de abrir com metade fora da tela. O aviso abaixo dos campos mostra o limite.
            if (v >= 0 && v < System.Windows.Forms.Screen.AllScreens.Length)
            {
                var b = System.Windows.Forms.Screen.AllScreens[v].Bounds;
                double dpi = Native.ScaleFor(b) ?? 1;
                Placement.FitManualSizes(S, new System.Windows.Int32Rect(b.X, b.Y, b.Width, b.Height), dpi);
                SyncMode();
            }
        });
        Check(p, "Permitir arrastar para reposicionar", () => S.AllowDrag, v => S.AllowDrag = v);

        Section(p, "Efeitos e Fluidez");
        Check(p, "Animações físicas baseadas em molas", () => S.Animations, v => S.Animations = v);
        Combo(p, "Estilo da animação ao abrir e fechar", AnimProfiles.All, () => S.IslandAnim, v => S.IslandAnim = v);
        Combo(p, "Intensidade do movimento", AnimProfiles.AllIntensity, () => S.MotionIntensity, v => { S.MotionIntensity = v; Settings.Apply(SettingsChange.Motion); });
        Note(p, "Fluida: padrão, em morph.  Elástica: passa do ponto e volta, estilo Alcove.  Cristal: lenta e sem quicar.  Precisa: rápida e seca.  Bolha: cresce do centro, cartão por cartão. Ao trocar, a ilha faz uma prévia sozinha.");
        Btn(p, "Pré-visualizar animação", () => Settings.RequestPreview());
        Check(p, "Sombra externa (halo em volta da ilha)", () => S.WindowShadow, v => S.WindowShadow = v);
        Check(p, "Desfoque de fundo com a arte do álbum", () => S.MediaBlurBackground, v => S.MediaBlurBackground = v);
        Check(p, "Cor dinâmica da capa (espectro e barra de progresso)", () => S.DynamicCoverColor, v => S.DynamicCoverColor = v);

        Section(p, "Sons");
        Check(p, "Sons sutis ao abrir e fechar a ilha", () => S.SoundsEnabled, v => S.SoundsEnabled = v);
        Slide(p, "Volume dos sons (%)", 5, 100, () => Math.Round(S.SoundVolume * 100), v => S.SoundVolume = v / 100);
        Btn(p, "Testar som", () => { SoundFx.Open(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) }; t.Tick += (_, _) => { t.Stop(); SoundFx.Close(); }; t.Start(); });
        Note(p, "Os sons são gerados pelo próprio app (sem arquivos). Só tocam se a opção acima estiver ligada.");
        Btn(p, "Restaurar layout padrão", () => { var d = new AppSettings(); S.Style = d.Style; S.Look = d.Look; S.Opacity = d.Opacity; S.BlurAmount = d.BlurAmount; S.ExpandedWidth = d.ExpandedWidth; S.ExpandedHeight = d.ExpandedHeight; S.CollapsedWidth = d.CollapsedWidth; S.CollapsedHeight = d.CollapsedHeight; S.ManualSize = d.ManualSize; S.Anchor = IslandAnchor.TopCenter; Settings.Apply(SettingsChange.Layout | SettingsChange.Look); Close(); ShowSingle(); });
        return p;
    }


    // ---------------- Diagnóstico e dados ----------------

    /// <summary>
    /// Saúde do app: erros agrupados por assinatura (antes iam só para o log.txt que ninguém abre),
    /// relatório que abre uma issue já preenchida (ou vai pela área de transferência) e backup dos dados locais.
    /// </summary>
    StackPanel DiagnosticsTab()
    {
        var p = Panel();

        Section(p, "Saúde do app");
        var box = new StackPanel { Margin = new Thickness(0, 2, 0, 4) };
        void Refresh()
        {
            box.Children.Clear();
            // Rótulo à esquerda, valor à direita, separador de 1 px: o mesmo desenho das linhas de opção. Antes
            // era uma sequência de frases soltas — nada alinhado com o resto das Configurações.
            void Row(string label, string value, System.Windows.Media.Brush tone)
            {
                if (box.Children.Count > 0) box.Children.Add(new Border { Height = 1, Background = K.Stroke });
                var g = K.Cols("*", "auto");
                g.Margin = new Thickness(0, 9, 0, 9);
                var l = K.T(label, 12.5, K.Label);
                l.VerticalAlignment = VerticalAlignment.Center; l.TextTrimming = TextTrimming.CharacterEllipsis;
                l.Margin = new Thickness(0, 0, 18, 0);
                g.Children.Add(l);
                var v = K.T(value, 12, tone);
                v.VerticalAlignment = VerticalAlignment.Center; v.TextAlignment = TextAlignment.Right;
                v.TextTrimming = TextTrimming.CharacterEllipsis; v.MaxWidth = 360;
                g.Children.Add(v.At(col: 1));
                box.Children.Add(g);
            }

            Row("Sessão", $"{Diagnostics.Uptime:h\\:mm\\:ss} · {Diagnostics.Errors} erro(s) · {MotionStats.LongFrames}/{MotionStats.Frames} quadros longos", K.Fg);
            Row("Desempenho", Perf.Line() + (Eco.Active ? $" · economia: {Eco.Reason}" : ""), K.Fg);
            // Serviços: um serviço pode parar sem lançar exceção — aqui aparece o último sinal de vida.
            foreach (var w in Health.All)
            {
                var summary = w.Summary(DateTime.Now);
                var detail = summary.StartsWith(w.Title) ? summary[w.Title.Length..].TrimStart(' ', '·') : summary;
                Row(w.Title, detail, w.Broken ? K.Red : K.Dim);
            }
            var top = Diagnostics.Top(6);
            if (top.Count == 0) Row("Erros", "nenhum nesta sessão", K.Dim);
            foreach (var (sig, n) in top) Row(sig, $"{n}×", K.Dim);
            var last = Diagnostics.Recent(1).FirstOrDefault();
            if (last != null) Row("Último erro", last.At.ToString("HH:mm:ss"), K.Muted);
        }
        Refresh();
        Host(p).Children.Add(box);
        // Ações lado a lado, como no resto das Configurações: cinco botões empilhados faziam esta aba parecer
        // outra tela. O status vem depois da linha, mas é criado antes para os cliques escreverem nele.
        var health = StatusText();
        var healthActs = BtnRow(p);
        BtnIn(healthActs, "Atualizar", Refresh);
        BtnIn(healthActs, "Copiar relatório", () =>
        {
            try { Clipboard.SetText(Diagnostics.Report()); health.Text = "Relatório copiado — cole numa issue ou mande para quem te atende."; }
            catch (Exception e) { Log.Write(e); health.Text = "Não foi possível copiar o relatório."; }
        });
        BtnIn(healthActs, "Abrir issue com o relatório", () =>
        {
            try
            {
                // Nada é enviado sozinho: o navegador abre a issue já escrita e o usuário decide enviar.
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Diagnostics.OpenIssueUrl(Diagnostics.Report()))
                { UseShellExecute = true });
                health.Text = "Relatório montado sem caminhos do seu computador — confira e envie na aba que abriu.";
            }
            catch (Exception e) { Log.Write(e); health.Text = "Não foi possível abrir o navegador."; }
        });
        BtnIn(healthActs, "Abrir pasta de dados", OpenDataFolder);
        BtnIn(healthActs, "Limpar registro", () => { Diagnostics.Clear(); Refresh(); health.Text = "Registro limpo."; });
        Host(p).Children.Add(health);

        Section(p, "A ilha não aparece?");
        var island = IslandWindow.Instance;
        var iv = island?.Health();
        if (island == null) Note(p, "A ilha não está rodando nesta sessão.");
        else
        {
            InfoRow(p, "Estado", iv is { Visible: false } bad ? bad.Text : "visível — nada a corrigir",
                iv is { Visible: false } ? K.Red : K.Fg);
            InfoRow(p, "Posição", island.Describe(), K.Dim);
            var islStatus = StatusText();
            var islActs = BtnRow(p);
            BtnIn(islActs, "Trazer a ilha para cá", () =>
            {
                // Defeito detectado: conserta só o que está errado. Visível mas o usuário não acha: Recenter,
                // que é o mesmo resgate da bandeja e do Ctrl+Alt+Home.
                var now = island.Health();
                if (now.Visible) island.Recenter(); else island.Fix(now);
                islStatus.Text = "Ilha trazida ao topo do monitor principal.";
            });
            Host(p).Children.Add(islStatus);
        }

        Section(p, "Dados");
        Note(p, "O backup leva ajustes, notas, tarefas, água e itens fixados da área de transferência. O log de diagnóstico fica de fora. Cada backup tem um manifest com a versão do esquema: um backup mais novo que este app é recusado em vez de importado pela metade. Depois de importar, feche e abra o TzIsland.");
        Check(p, "Backup automático diário (mantém os 7 últimos)", () => S.AutoBackup, v => S.AutoBackup = v);
        var dataStatus = StatusText();
        var dataActs = BtnRow(p);
        BtnIn(dataActs, "Exportar dados…", () =>
        {
            string f = Backup.Export();
            dataStatus.Text = f.Length > 0 ? $"Backup salvo ({Path.GetFileName(f)})." : "";
        });
        BtnIn(dataActs, "Importar dados…", () =>
        {
            int n = Backup.Import();
            dataStatus.Text = n > 0 ? $"{n} arquivo(s) importado(s) — reinicie o TzIsland para aplicar. {Backup.LastMessage}" : (Backup.LastMessage ?? "");
        });
        Host(p).Children.Add(dataStatus);
        return p;
    }

    static void OpenDataFolder()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{Settings.DataDir}\"") { UseShellExecute = true });
        }
        catch (Exception e) { Log.Write(e); }
    }

    // ---------------- Gestos da ilha recolhida ----------------
    StackPanel Gestures()
    {
        var p = Panel();
        Section(p, "Gestos na ilha recolhida");
        Check(p, "Ativar gestos", () => S.CollapsedGestures, v => S.CollapsedGestures = v);
        Note(p, "Funcionam com a ilha fechada, sem precisar abrir. Os gestos de mídia só valem enquanto algo estiver tocando.");
        AddRow(p, GestureRow("volume", "Rolar o mouse sobre a ilha", "Muda o volume do sistema, com um indicador na própria ilha."));
        AddRow(p, GestureRow("play", "Clique do meio", "Dá play ou pausa na mídia que estiver tocando."));
        AddRow(p, GestureRow("skip-forward", "Arrastar para a esquerda", "Pula para a próxima faixa."));
        AddRow(p, GestureRow("skip-back", "Arrastar para a direita", "Volta para a faixa anterior."));
        AddRow(p, GestureRow("move", "Ctrl + arrastar", "Move a ilha de lugar (com mídia tocando, o arrastar simples troca de faixa)."));

        Section(p, "O que a ilha mostra recolhida");
        Check(p, "Download em andamento (tamanho, velocidade e barra)", () => S.ShowDownloadProgress, v => S.ShowDownloadProgress = v);
        Slide(p, "Avisar compromisso da Agenda com antecedência (min, 0 = desligado)", 0, 60, () => S.AgendaAlertMinutes, v => S.AgendaAlertMinutes = (int)v);
        AddRow(p, GestureRow("download", "Downloads", "Uma linha animada aparece embaixo enquanto o arquivo baixa, e fica verde ao terminar."));
        AddRow(p, GestureRow("calendar", "Próximo compromisso", "Mostra o título e a contagem regressiva; nos últimos 5 minutos ela fica laranja."));
        AddRow(p, GestureRow("music", "Mídia e Timer", "Ícone e espectro da música, ou o tempo restante do foco, ficam sempre à vista."));
        return p;
    }

    /// <summary>Linha de "gesto → o que faz". Reutilizável (ex.: tela de boas-vindas).</summary>
    public static UIElement GestureRow(string icon, string title, string desc)
    {
        var g = K.Cols("auto", "*");
        g.Margin = new Thickness(0, 10, 0, 10);
        var ic = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = K.Raised, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center, Child = Ico.Make(icon, 16, K.Fg, 1.8) };
        ((FrameworkElement)ic.Child).HorizontalAlignment = HorizontalAlignment.Center; ((FrameworkElement)ic.Child).VerticalAlignment = VerticalAlignment.Center;
        g.Children.Add(ic);
        var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        t.Children.Add(K.T(title, 13, K.Fg, true));
        var d = K.T(desc, 11.5, K.Muted); d.TextWrapping = TextWrapping.Wrap; d.TextTrimming = TextTrimming.None; d.Margin = new Thickness(0, 2, 0, 0);
        t.Children.Add(d);
        g.Children.Add(t.At(col: 1));
        return g;
    }

    StackPanel Behavior()
    {
        var p = Panel();
        Section(p, "Interatividade");
        Combo(p, "Abrir a ilha ao", new[] { ("Clicar", 0), ("Passar o mouse", 1), ("Os dois", 2) },
            () => S.ExpandOnHover && S.ExpandOnClick ? 2 : S.ExpandOnHover ? 1 : 0,
            v => { S.ExpandOnHover = v != 0; S.ExpandOnClick = v != 1; });
        Slide(p, "Tempo de espera do hover (ms) — só vale em \"Passar o mouse\" e \"Os dois\"", 0, 600, () => S.HoverDelayMs, v => S.HoverDelayMs = (int)v);
        Note(p, "Com \"Clicar\" a ilha só abre quando você clica nela (recomendado: não abre sem querer e libera os gestos abaixo).");

        Section(p, "Atualizações");
        Check(p, "Verificar atualizações automaticamente (Velopack + GitHub Releases)", () => S.UpdateCheckEnabled, v => { S.UpdateCheckEnabled = v; Svc.Updates.ApplyInterval(); });
        Slide(p, "Verificar a cada (horas)", 1, 24, () => S.UpdateHours, v => { S.UpdateHours = (int)v; Svc.Updates.ApplyInterval(); });
        var upNote = Note(p, "Versão instalada: " + UpdateService.CurrentText + (Svc.Updates.Status.Length > 0 ? " — " + Svc.Updates.Status : ""));
        Btn(p, "Verificar agora", async () => { await Svc.Updates.CheckAsync(true); upNote.Text = "Versão instalada: " + UpdateService.CurrentText + " — " + Svc.Updates.Status; });
        Btn(p, "Atualizar agora (baixa e reinicia)", () => _ = Svc.Updates.InstallAsync());
        if (Svc.Updates.RollbackVersion is { } prev)
            Btn(p, $"Voltar para a versão {prev} (baixa e reinicia)", () => _ = Svc.Updates.RollbackAsync());
        if (S.UpdateHoldVersion.Length > 0)
            Btn(p, $"Retomar atualizações (pausadas na {S.UpdateHoldVersion})", () => Svc.Updates.ResumeUpdates());
        if (!Svc.Updates.IsInstalled) Note(p, "Esta cópia não foi instalada pelo Velopack (build de desenvolvimento): verificação e atualização ficam desativadas.");

        Section(p, "Recolher");
        Combo(p, "Animação ao recolher", new[] { ("Instantânea", CollapseMode.Instant), ("Rápida", CollapseMode.Fast), ("Suave", CollapseMode.Smooth) }, () => S.CollapseSpeed, v => S.CollapseSpeed = v);
        Slide(p, "Atraso ao tirar o mouse (ms)", 0, 2000, () => S.CollapseDelayMs, v => S.CollapseDelayMs = (int)v);
        Slide(p, "Recolher por inatividade (s, 0 = nunca)", 0, 30, () => S.IdleCollapseSeconds, v => S.IdleCollapseSeconds = v);
        Note(p, "O atraso conta a partir do momento em que o mouse sai da ilha. Com 0 ms ela recolhe na hora.");

        Section(p, "Janelas e Tela Cheia");
        Combo(p, "Em aplicativos em tela inteira", new[] { ("Ocultar", FullscreenMode.Hide), ("Visível, sem expandir", FullscreenMode.NoExpand), ("Normal", FullscreenMode.Keep) }, () => S.Fullscreen, v => S.Fullscreen = v);

        Section(p, "Energia");
        Check(p, "Modo economia automático em bateria (abaixo de 20%)", () => S.AutoEco, v => { S.AutoEco = v; Eco.Evaluate(); });
        Note(p, "Espaça o tique, desliga espectro/HUD e suspende clima e calendário até voltar à tomada. Nenhuma animação muda — o ganho vem de não trabalhar à toa.");

        Section(p, "Integração com o Sistema");
        Check(p, "Iniciar automaticamente com o Windows", () => S.StartWithWindows, v => S.StartWithWindows = v);
        Check(p, "Exibir ícone na bandeja do sistema", () => S.ShowTrayIcon, v => S.ShowTrayIcon = v);

        Section(p, "Sessões de Foco & Pomodoro");
        Slide(p, "Duração do foco (min)", 5, 90, () => S.FocusMinutes, v => S.FocusMinutes = (int)v);
        Slide(p, "Pausa curta (min)", 1, 30, () => S.ShortBreakMinutes, v => S.ShortBreakMinutes = (int)v);
        Slide(p, "Pausa longa (min)", 5, 60, () => S.LongBreakMinutes, v => S.LongBreakMinutes = (int)v);
        Slide(p, "Ciclos até a pausa longa", 2, 8, () => S.SessionsBeforeLongBreak, v => S.SessionsBeforeLongBreak = (int)v);
        Check(p, "Avançar fase automaticamente", () => S.AutoStartNextPhase, v => S.AutoStartNextPhase = v);
        Check(p, "Não perturbar durante o foco (segura os banners e entrega um resumo no fim)", () => S.FocusDnd, v => S.FocusDnd = v);
        Note(p, "As notificações continuam chegando ao Inbox; só o banner na ilha fica retido. Alarmes do Timer e o aviso de fim do foco aparecem normalmente.");
        Btn(p, "Restaurar todas as opções", danger: true, click: () => { if (MessageBox.Show("Deseja restaurar todas as configurações de fábrica?", "TzIsland", MessageBoxButton.YesNo) == MessageBoxResult.Yes) { Settings.Reset(); Close(); ShowSingle(); } });
        return p;
    }

    StackPanel ModulesTab()
    {
        var p = Panel();
        Section(p, "Módulos Corporativos");
        Note(p, "Módulos inativos não consomem recursos de CPU ou memória em segundo plano.");
        Note(p, "Arraste um cartão para qualquer ponto da lista — inclusive o vão entre dois e o espaço vazio no fim —: a barra da ilha acompanha na hora. O botão direito do mouse move sem arrastar, e as setas do teclado movem o cartão em foco.");

        // Prévia da barra: a ordem escolhida vira uma faixa de ícones + nomes, a mesma leitura de cima para baixo da
        // barra lateral da ilha. Antes a única pista da ordem era o texto da nota, e as setinhas não mostravam destino.
        var preview = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
        Host(p).Children.Add(PreviewBox("Prévia da barra", preview));

        // Os módulos são cartões arrastáveis: a ordem da lista é a ordem da barra (remontada a cada movimento).
        var tiles = new WrapPanel { Margin = new Thickness(-4, 0, -4, 0) };
        Host(p).Children.Add(tiles);
        var undoModules = UndoBar();
        Host(p).Children.Add(undoModules.Box);
        void FillModules()
        {
            var order = Modules.Order().ToList();
            preview.Children.Clear();
            var enabled = order.Where(Settings.Current.IsOn).ToList();
            if (enabled.Count == 0) preview.Children.Add(K.T("Nenhum módulo ligado — a barra da ilha fica só com a engrenagem.", 11.5, K.Muted));
            foreach (var id in enabled) preview.Children.Add(ModuleChip(id));
            tiles.Children.Clear();
            foreach (var id in order) tiles.Children.Add(ModuleTile(id, FillModules));
        }
        FillModules();
        DragList(ModuleDrag, tiles, FillModules,
            before => undoModules.Show("Ordem da barra alterada.", () => { ModuleDrag.Commit(before); FillModules(); }));
        Btn(p, "Restaurar ordem padrão da barra", () => { S.NavOrder = Modules.All.Select(m => m.Id).ToList(); Settings.Apply(SettingsChange.Modules); Close(); ShowSingle(); });

        Section(p, "Cartões da página Início");
        Note(p, "Os mesmos gestos da lista acima. Cada cartão ocupa na grade as colunas do seu tamanho — \"Tocando agora\" ocupa duas.");

        // Prévia da grade com as três colunas reais e o "Tocando agora" ocupando duas: a ordem deixa de ser abstrata.
        var homePreview = new ContentControl { Margin = new Thickness(0, 2, 0, 0) };
        Host(p).Children.Add(PreviewBox("Prévia da grade", homePreview));
        // Um cartão arrastado para outra seção não está na grade; sem esta linha a prévia parecia ter perdido o cartão.
        var away = Note(p, "");
        away.Visibility = Visibility.Collapsed;

        var homeTiles = new WrapPanel { Margin = new Thickness(-4, 0, 0, 0) };
        Host(p).Children.Add(homeTiles);
        var undoHome = UndoBar();
        Host(p).Children.Add(undoHome.Box);
        void FillHome()
        {
            var order = HomeWidgets.Order().ToList();
            // A prévia mostra a grade de verdade: só os cartões que estão na seção Início. Um cartão levado para
            // outra seção continua na lista (para poder ser desligado), mas não finge fazer parte da grade.
            var inHome = order.Where(id => HomeWidgets.IsOn(id) && HomeWidgets.Section(id) == "home").ToList();
            homePreview.Content = inHome.Count == 0
                ? K.T("Nenhum cartão no Início — a página fica só com o cabeçalho.", 11.5, K.Muted)
                : HomePreview(inHome);
            var elsewhere = order.Where(id => HomeWidgets.Section(id) != "home").ToList();
            away.Text = elsewhere.Count == 0 ? ""
                : "Fora da grade hoje: " + string.Join(", ", elsewhere.Select(id => HomeWidgets.Title(id) + " (em " + Modules.Title(HomeWidgets.Section(id)) + ")"))
                  + ". A ordem daqui vale quando voltarem para o Início.";
            away.Visibility = elsewhere.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            homeTiles.Children.Clear();
            foreach (var id in order) homeTiles.Children.Add(HomeTile(id, FillHome));
        }
        FillHome();
        DragList(HomeDrag, homeTiles, FillHome,
            before => undoHome.Show("Ordem do Início alterada.", () => { HomeDrag.Commit(before); FillHome(); }));
        Btn(p, "Restaurar cartões padrão do Início e de todas as seções", () => { S.HomeOrder = HomeWidgets.All.Select(w => w.Id).ToList(); S.HomeHidden.Clear(); S.CardOrder.Clear(); CardCatalog.SyncHomeNatives(); Settings.Apply(SettingsChange.Modules); Close(); ShowSingle(); });
        return p;
    }

    /// <summary>Caixa de uma prévia: legenda curta e o desenho dentro de um cartão.</summary>
    static FrameworkElement PreviewBox(string caption, FrameworkElement content)
    {
        var box = new StackPanel();
        box.Children.Add(K.T(caption, 11, K.Muted, true));
        box.Children.Add(content);
        return new Border
        {
            Background = K.Card, BorderBrush = K.Stroke, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
            Padding = new Thickness(12, 9, 8, 6), Margin = new Thickness(0, 6, 0, 12), Child = box
        };
    }

    /// <summary>
    /// O que muda entre as duas listas arrastáveis: formato do arraste (para uma não aceitar o cartão da outra), ordem
    /// atual, os dois movimentos e as palavras do menu.
    /// </summary>
    sealed record DragGroup(string Format, Func<IEnumerable<string>> Order, Action<IEnumerable<string>> Commit,
        Action<string, int> MoveTo, Action<string, int> Move, string Up, string Down, string First);

    static readonly DragGroup ModuleDrag = new("TzIsland.Module", Modules.Order, Modules.Commit, Modules.MoveTo, Modules.Move,
        "cima", "baixo", "o topo");
    static readonly DragGroup HomeDrag = new("TzIsland.HomeCard", HomeWidgets.Order, HomeWidgets.Commit, HomeWidgets.MoveTo,
        HomeWidgets.Move, "cima / esquerda", "baixo / direita", "o começo do Início");

    /// <summary>Cartão de um widget do Início: mesmo desenho e mesmos gestos dos cartões de módulo.</summary>
    static Border HomeTile(string id, Action refresh)
    {
        // Um cartão arrastado para outra seção continua na lista (é por aqui que ele é ligado e desligado), mas
        // dizer onde ele está evita a lista prometer um lugar na grade que a grade não tem.
        string where = HomeWidgets.Section(id);
        return DragCard(HomeDrag, id, HomeWidgets.Title(id), HomeGlyph(id, 15, K.Fg), HomeWidgets.IsOn(id),
            on => { S.HomeHidden[id] = !on; Settings.Apply(SettingsChange.Modules); }, refresh,
            where == "home" ? null : $"Hoje este cartão está em {Modules.Title(where)}; a ordem daqui vale quando ele voltar para o Início.");
    }

    /// <summary>Ícone do widget: o mesmo glifo do cabeçalho do cartão no Início.</summary>
    static FrameworkElement HomeGlyph(string id, double size, Brush tone)
        => Ico.Make(id switch
        {
            "system" => "monitor",
            "nowplaying" => "music",
            "sound" => "volume",
            "battery" => "battery",
            "weather" => "cloud",
            "agenda" => "calendar",
            _ => "clock",
        }, size, tone, 1.8);

    /// <summary>Prévia da grade do Início: três colunas, com "Tocando agora" ocupando duas, como no quadro real.</summary>
    static Grid HomePreview(IEnumerable<string> order)
    {
        var g = new Grid();
        for (int c = 0; c < 3; c++) g.ColumnDefinitions.Add(new ColumnDefinition());
        // O cursor está sempre na primeira célula livre (nada é colocado por cima de outro cartão), então basta
        // quebrar a linha quando o span não couber à direita.
        int row = 0, col = 0, rows = 0;
        foreach (var id in order)
        {
            // O span vem do cartão registrado (MovableCard.ColSpan), não do id: quando outro cartão passar a
            // ocupar duas colunas, a prévia acompanha sozinha.
            int span = Math.Clamp(CardCatalog.ColSpanOf("home." + id), 1, 3);
            if (col + span > 3) { row++; col = 0; }
            if (rows <= row) { rows = row + 1; g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); }
            var chip = HomeChip(id);
            Grid.SetRow(chip, row); Grid.SetColumn(chip, col); Grid.SetColumnSpan(chip, span);
            g.Children.Add(chip);
            col += span;
        }
        return g;
    }

    static Border HomeChip(string id)
        => Chip(HomeGlyph, id, 11, HomeWidgets.Title(id), new Thickness(9, 4, 9, 4), new Thickness(3));

    /// <summary>Ícone do módulo: a faísca da marca para IA, o traço fino da barra para os demais.</summary>
    static FrameworkElement ModuleGlyph(string id, double size, Brush tone)
        => id == "ai" ? Brand.Sparkle(size, tone) : Ico.Module(id, size, tone, 1.7);

    /// <summary>Pílula da prévia da barra: mesmo ícone e nome que o módulo mostra na ilha.</summary>
    static Border ModuleChip(string id)
        => Chip(ModuleGlyph, id, 12, Modules.Title(id), new Thickness(9, 3, 10, 3), new Thickness(0, 0, 5, 5));

    /// <summary>Pílula de qualquer uma das prévias: ícone pequeno e nome, dentro de uma borda arredondada.</summary>
    static Border Chip(Func<string, double, Brush, FrameworkElement> glyph, string id, double size, string title,
        Thickness padding, Thickness margin)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(glyph(id, size, K.Label).Vc());
        var t = K.T(title, 10.5, K.Label, true); t.Margin = new Thickness(6, 0, 0, 0); t.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(t);
        return new Border
        {
            Background = K.Raised, BorderBrush = K.Stroke, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
            Padding = padding, Margin = margin, Child = row
        };
    }

    /// <summary>
    /// Cartão de um módulo da barra. A ordem se muda arrastando o cartão sobre outro (metade esquerda = antes, direita =
    /// depois); o menu do botão direito repete o movimento sem arrastar. O cartão desligado fica apagado e continua no
    /// lugar, para não pular de posição quando for religado.
    /// </summary>
    static Border ModuleTile(string id, Action refresh) =>
        DragCard(ModuleDrag, id, Modules.Title(id), ModuleGlyph(id, 15, K.Fg), Settings.Current.IsOn(id),
            on => { Settings.Current.Modules[id] = on; Settings.Apply(SettingsChange.Modules); }, refresh);

    /// <summary>
    /// Cartão arrastável compartilhado pelas duas listas (barra da ilha e cartões do Início): alça, ícone, nome e
    /// interruptor. Quem aceita o drop é a lista (<see cref="DragList"/>), não o cartão: sem AllowDrop no painel o
    /// WPF pede o destino ao painel de trás (que só aceita arquivos) e o cursor vira o sinal de bloqueio.
    /// </summary>
    static Border DragCard(DragGroup group, string id, string title, FrameworkElement glyph, bool on,
        Action<bool> onToggle, Action refresh, string? hint = null)
    {
        var g = K.Cols("auto", "auto", "*", "auto");
        var grip = Ico.Make("grip", 14, K.Faint, 2).M(0, 0, 8, 0).Vc();
        grip.Cursor = Cursors.SizeAll;
        grip.ToolTip = "Arraste para mudar a ordem";
        var badge = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(9), Background = K.CardStrong, Margin = new Thickness(0, 0, 10, 0) };
        badge.Child = glyph;
        var name = K.T(title, 12, K.Fg, true);
        name.TextTrimming = TextTrimming.CharacterEllipsis; name.VerticalAlignment = VerticalAlignment.Center;
        name.ToolTip = title;
        var sw = new SwitchToggle { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        sw.SnapTo(on);

        var tile = new Border
        {
            Width = 268, CornerRadius = new CornerRadius(12), Background = K.Raised, BorderBrush = K.Stroke,
            BorderThickness = new Thickness(1), Padding = new Thickness(10, 9, 12, 9), Margin = new Thickness(4),
            Cursor = Cursors.Hand
        };
        g.Children.Add(grip); g.Children.Add(badge.At(col: 1)); g.Children.Add(name.At(col: 2)); g.Children.Add(sw.At(col: 3));
        tile.Child = g;

        void Paint()
        {
            tile.Background = sw.IsOn ? K.Raised : K.Card;
            g.Opacity = sw.IsOn ? 1 : 0.55;
        }
        Paint();
        sw.Toggled += v => { onToggle(v); Paint(); };

        // Arrastar começa na alça ou no cartão; o interruptor continua sendo só interruptor.
        Point down = default; bool armed = false;
        tile.PreviewMouseLeftButtonDown += (_, e) =>
        {
            armed = !Inside<SwitchToggle>(e.OriginalSource);
            if (armed) down = e.GetPosition(tile);
        };
        // Soltar sem arrastar desarma: senão um clique antigo voltaria a valer quando o mouse passasse por cima
        // deste cartão com o botão pressionado (arrastando outro cartão).
        tile.PreviewMouseLeftButtonUp += (_, _) => armed = false;
        tile.PreviewMouseMove += (_, e) =>
        {
            // O interruptor não arrasta; e um botão já solto (e.LeftButton) também desarma o gesto.
            if (!armed || e.LeftButton != MouseButtonState.Pressed) return;
            var d = e.GetPosition(tile) - down;
            if (Math.Abs(d.X) < 6 && Math.Abs(d.Y) < 6) return;
            armed = false;
            DragDrop.DoDragDrop(tile, new DataObject(group.Format, id), DragDropEffects.Move);
        };
        // Alternativa sem arrastar: menu de contexto, setas do teclado com o cartão em foco e nome para o leitor de tela.
        tile.Focusable = true;
        System.Windows.Automation.AutomationProperties.SetName(tile, title);
        tile.IsKeyboardFocusedChanged += (_, _) => TintBorder(tile, tile.IsKeyboardFocused);
        tile.KeyDown += (_, e) =>
        {
            int step = e.Key is System.Windows.Input.Key.Up or System.Windows.Input.Key.Left ? -1
                     : e.Key is System.Windows.Input.Key.Down or System.Windows.Input.Key.Right ? +1 : 0;
            if (step == 0) return;
            e.Handled = true;
            group.Move(id, step);
            tile.Dispatcher.InvokeAsync(refresh);
        };

        var menu = new ContextMenu();
        menu.Items.Add(Item("Mover para " + group.Up, () => { group.Move(id, -1); refresh(); }));
        menu.Items.Add(Item("Mover para " + group.Down, () => { group.Move(id, +1); refresh(); }));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Mover para " + group.First, () => { group.MoveTo(id, 0); refresh(); }));
        tile.ContextMenu = menu;
        if (hint != null) tile.ToolTip = hint;
        return tile;
    }

    /// <summary>
    /// Liga a lista inteira ao arraste: o cartão pode ser solto em qualquer ponto do painel — sobre outro cartão
    /// (metade esquerda = antes, direita = depois), no vão entre dois ou no espaço vazio do fim. Antes só o cartão
    /// era alvo, então soltar no espaço entre cartões devolvia o cursor de proibido justamente no gesto mais natural.
    /// </summary>
    static void DragList(DragGroup group, WrapPanel panel, Action refresh, Action<List<string>> onMoved)
    {
        panel.AllowDrop = true;
        panel.Background = Brushes.Transparent;      // sem pincel o vão entre dois cartões não recebe o arraste
        panel.MinHeight = 44;                        // faixa livre abaixo da última linha: também é destino válido
        Border? hot = null;
        var sv = Ancestor<ScrollViewer>(panel);
        Point ptr = default;                          // última posição do ponteiro, medida na rolagem da aba
        long beat = 0;
        var scroll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };

        void ClearHot() { if (hot != null) { TintBorder(hot, false); hot = null; } }

        // Índice de inserção: o cartão sob o ponteiro manda; fora de todos (vão, espaço vazio, abaixo da última
        // linha) vale o cartão mais próximo, pela borda mais perto do ponteiro.
        int InsertAt(Point p)
        {
            int at = 0, best = -1;
            double bestDist = double.MaxValue;
            for (int i = 0; i < panel.Children.Count; i++)
            {
                if (panel.Children[i] is not Border b) continue;
                var r = b.TransformToAncestor(panel).TransformBounds(new Rect(b.RenderSize));
                if (r.Contains(p)) return i + (p.X > r.Left + r.Width / 2 ? 1 : 0);
                double dx = Math.Max(Math.Max(r.Left - p.X, 0), p.X - r.Right);
                double dy = Math.Max(Math.Max(r.Top - p.Y, 0), p.Y - r.Bottom);
                double d = dx * dx + dy * dy;
                if (d >= bestDist) continue;
                bestDist = d; best = i;
                at = p.Y > r.Bottom ? i + 1 : p.Y < r.Top ? i : p.X > r.Left + r.Width / 2 ? i + 1 : i;
            }
            return best < 0 ? 0 : at;
        }

        // A seção do Início fica abaixo da dobra: sem rolagem automática não dá para levar um cartão de cima para
        // baixo num gesto só. O tique para sozinho quando o arraste para de mandar posições (drop fora, Esc).
        scroll.Tick += (_, _) =>
        {
            if (sv == null || Environment.TickCount64 - beat > 400) { scroll.Stop(); return; }
            const double edge = 46, step = 16;
            double dy = ptr.Y < edge ? -step : ptr.Y > sv.ActualHeight - edge ? step : 0;
            if (Math.Abs(dy) < 0.1) return;
            double to = Math.Clamp(sv.VerticalOffset + dy, 0, sv.ScrollableHeight);
            if (Math.Abs(to - sv.VerticalOffset) < 0.5) return;
            sv.ScrollToVerticalOffset(to);
        };

        panel.DragOver += (_, e) =>
        {
            if (!e.Data.GetDataPresent(group.Format)) return;      // outro arraste (arquivo, texto) segue o caminho normal
            e.Effects = DragDropEffects.Move;                      // nunca "bloqueado" dentro da própria lista
            e.Handled = true;
            beat = Environment.TickCount64;
            if (sv != null) ptr = e.GetPosition(sv);
            if (!scroll.IsEnabled) scroll.Start();
            int at = InsertAt(e.GetPosition(panel));
            var want = panel.Children.Count == 0 ? null : panel.Children[Math.Min(at, panel.Children.Count - 1)] as Border;
            if (ReferenceEquals(want, hot)) return;
            ClearHot();
            hot = want;
            if (hot != null) TintBorder(hot, true);
        };
        panel.DragLeave += (_, _) => { ClearHot(); scroll.Stop(); };
        panel.Drop += (_, e) =>
        {
            ClearHot();
            scroll.Stop();
            if (e.Data.GetData(group.Format) is not string src) return;
            e.Handled = true;
            var before = group.Order().ToList();
            group.MoveTo(src, InsertAt(e.GetPosition(panel)));
            // Remontar só depois que o arraste terminar: o cartão de origem ainda está no evento de drop.
            panel.Dispatcher.InvokeAsync(() =>
            {
                refresh();
                if (!group.Order().SequenceEqual(before)) onMoved(before);
            });
        };
    }

    /// <summary>Borda acesa como destino do arraste (e como foco do teclado).</summary>
    static void TintBorder(Border b, bool hot)
    {
        b.BorderBrush = hot ? K.Accent : K.Stroke;
        b.BorderThickness = new Thickness(hot ? 1.5 : 1);
    }

    /// <summary>Primeiro ancestral do tipo pedido (a rolagem da aba, por exemplo).</summary>
    static T? Ancestor<T>(DependencyObject? d)
        where T : DependencyObject
    {
        for (var p = d; p != null; p = p is Visual ? VisualTreeHelper.GetParent(p) : LogicalTreeHelper.GetParent(p))
            if (p is T t) return t;
        return null;
    }

    /// <summary>
    /// "Desfazer" depois de mover um cartão. O modo de edição da ilha cancela com Esc porque o gesto ainda existe;
    /// aqui ele já terminou, então a volta precisa de um botão — sem ele, um drop errado por uma posição só se
    /// conserta repetindo o gesto ou apagando a ordem inteira no "Restaurar padrão".
    /// </summary>
    static (Border Box, Action<string, Action> Show) UndoBar()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var text = K.T("", 11.5, K.Muted);
        text.VerticalAlignment = VerticalAlignment.Center;
        var link = new Button
        {
            Content = "Desfazer", Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            Foreground = K.Accent, Cursor = Cursors.Hand, Padding = new Thickness(8, 0, 4, 0),
            FontSize = 11.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center
        };
        row.Children.Add(text);
        row.Children.Add(link);
        var box = new Border
        {
            Background = K.Card, BorderBrush = K.Stroke, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 3, 6, 3),
            Margin = new Thickness(0, 2, 0, 4), HorizontalAlignment = HorizontalAlignment.Left,
            Visibility = Visibility.Collapsed, Child = row
        };
        Action? undo = null;
        link.Click += (_, _) => { undo?.Invoke(); box.Visibility = Visibility.Collapsed; };
        void Show(string message, Action back) { text.Text = message; undo = back; box.Visibility = Visibility.Visible; }
        return (box, Show);
    }

    static MenuItem Item(string text, Action click)
    {
        var m = new MenuItem { Header = text };
        m.Click += (_, _) => click();
        return m;
    }

    /// <summary>O clique começou dentro de um controle que tem o próprio comportamento (interruptor, botão)?</summary>
    static bool Inside<T>(object? source)
        where T : DependencyObject
    {
        for (var d = source as DependencyObject; d != null;
             d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
            if (d is T) return true;
        return false;
    }

    StackPanel Notifs()
    {
        var p = Panel();
        Section(p, "Notificações & Alertas");
        Check(p, "Exibir banner dinâmico na ilha ao receber eventos", () => S.BannerEnabled, v => S.BannerEnabled = v);
        Slide(p, "Duração do banner (s)", 2, 12, () => S.BannerSeconds, v => S.BannerSeconds = v, "0.0");
        Check(p, "Integrar à central de notificações do Windows", () => S.ListenWindowsNotifications, v => S.ListenWindowsNotifications = v);
        Check(p, "Exibir pré-visualização do conteúdo", () => S.NotificationPreview, v => S.NotificationPreview = v);
        Note(p, "Status da API de notificações do Windows: " + Svc.WinNotifs.Status);
        return p;
    }

    StackPanel Integrations()
    {
        var p = Panel();
        Section(p, "Serviço de Clima");
        var city = Text(p, "Localidade", () => S.City, _ => { });
        Btn(p, "Localizar coordenadas", async () =>
        {
            var r = await WeatherService.GeocodeAsync(city.Text);
            if (r == null) { MessageBox.Show("Cidade não encontrada."); return; }
            S.City = r.Value.Name; S.Latitude = r.Value.Lat; S.Longitude = r.Value.Lon; city.Text = r.Value.Name; Settings.Apply();
        });

        Section(p, "Calendários Externos");
        Text(p, "URLs de calendários iCalendar (.ics) — um por linha", () => string.Join("\n", S.IcsUrls), v => { S.IcsUrls = v.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList(); _ = Svc.Calendar.RefreshIcsAsync(); }, true);

        Section(p, "Endpoints de IA Personalizados");
        Text(p, "Formato: Nome|URL (ex.: Ollama Local|http://localhost:11434/v1/models)",
            () => string.Join("\n", S.Endpoints.Select(e => e.Name + "|" + e.Url)),
            v => S.Endpoints = v.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(l => l.Split('|', 2)).Select(a => new EndpointItem { Name = a[0], Url = a.Length > 1 ? a[1] : a[0] }).ToList(), true);

        Section(p, "Monitoramento de Diretórios");
        Check(p, "Monitorar pasta Downloads", () => S.WatchDownloads, v => S.WatchDownloads = v);
        Text(p, "Caminho de Downloads", () => S.DownloadsPath, v => S.DownloadsPath = v);
        Check(p, "Monitorar capturas de tela", () => S.WatchScreenshots, v => S.WatchScreenshots = v);
        Text(p, "Caminho de Capturas", () => S.ScreenshotsPath, v => S.ScreenshotsPath = v);

        Section(p, "Reconhecimento de Fala");
        Text(p, "Idioma do Ditado (código BCP-47, ex.: pt-BR, en-US)", () => S.DictationLanguage, v => S.DictationLanguage = v);
        return p;
    }

    StackPanel Hotkeys()
    {
        var p = Panel();
        Section(p, "Atalhos Globais do Sistema");
        Note(p, "Formatos aceitos: Ctrl+Alt+Space, Ctrl+Shift+D... Teclas modificadoras: Ctrl, Alt, Shift, Win.");
        Text(p, "Abrir a ilha / modo de edição dos cartões", () => S.ToggleHotkey, v => S.ToggleHotkey = v);
        Note(p, "Com a ilha fechada, este atalho abre a ilha. Com ela aberta, liga e desliga o modo de edição: os cartões tremem e você pode arrastá-los entre as seções (segure sobre um ícone da barra lateral para trocar de seção com o cartão na mão). Também dá para entrar pelo botão direito na ilha > Editar cartões.");
        Text(p, "Ativar / pausar ditado por voz", () => S.DictationHotkey, v => S.DictationHotkey = v);
        return p;
    }

    StackPanel Privacy()
    {
        var p = Panel();
        Section(p, "Sensores de Privacidade");
        Note(p, "Acesso à câmera e microfone é estritamente pontual. Nenhum fluxo é transmitido para a internet.");
        Check(p, "Monitorar uso do microfone por aplicativos", () => S.MonitorMicrophone, v => S.MonitorMicrophone = v);
        Check(p, "Habilitar módulo de Câmera (Mirror)", () => S.IsOn("mirror"), v => S.Modules["mirror"] = v);
        Check(p, "Habilitar módulo de Ditado de Voz", () => S.IsOn("dictation"), v => S.Modules["dictation"] = v);

        Section(p, "Letras e Área de Transferência");
        Check(p, "Buscar letras sincronizadas na internet (LRCLIB) quando a página de Mídia estiver aberta", () => S.LyricsEnabled, v => S.LyricsEnabled = v);
        Note(p, "Só o título, o artista e a duração da faixa são enviados ao buscar a letra. Nada mais sai do seu PC.");
        Check(p, "Histórico da área de transferência", () => S.IsOn("clipboard"), v => S.Modules["clipboard"] = v);
        Slide(p, "Itens no histórico (sem contar os fixados)", 10, 100, () => S.ClipboardMax, v => S.ClipboardMax = (int)v);
        Note(p, "O histórico comum fica só na memória e some ao sair do app; somente os itens que você fixa são salvos em disco. Conteúdo que gerenciadores de senha marcam como privado é ignorado.");
        Btn(p, "Limpar histórico da área de transferência (mantém os fixados)", () => Svc.Clipboard.ClearUnpinned());

        Section(p, "Armazenamento Local");
        Note(p, "Todos os dados de produtividade ficam salvos exclusivamente no seu computador, numa pasta do seu próprio perfil de usuário (pasta \"TzIsland\"). Nada é enviado para a internet. Use o botão abaixo para abrir essa pasta.");
        Btn(p, "Abrir pasta de dados no Explorador", () => Process.Start("explorer.exe", Settings.DataDir));
        Btn(p, "Limpar histórico do Inbox", () => Hub.Inbox.Clear());
        Btn(p, "Excluir dados de tarefas, notas e agenda…", danger: true, click: () =>
        {
            if (MessageBox.Show("Deseja apagar permanentemente todas as anotações, tarefas e eventos locais?", "TzIsland", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
            { Settings.WipeData(); MessageBox.Show("Dados removidos com sucesso."); }
        });
        return p;
    }
}
