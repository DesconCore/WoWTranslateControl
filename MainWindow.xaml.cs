using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using WoWTranslateControl.Core;
using WoWTranslateControl.Models;

namespace WoWTranslateControl;

/// <summary>流量表格行视图模型。</summary>
public sealed class TrafficRow
{
    public string TimeText { get; init; } = "";
    public string KindName { get; init; } = "";
    public string RuleId { get; init; } = "";
    public string RuleName { get; init; } = "";
    public string Content { get; init; } = "";
    public int ElapsedMs { get; init; }
    /// <summary>聊天频道名（GUILD/SAY…）；null = 无频道标签的系统播报。</summary>
    public string? Channel { get; init; }
    /// <summary>频道显示文本（频道列绑定用；无标签显示 -，空白单元格会被误读为功能失效）。</summary>
    public string ChannelText
    {
        get
        {
            if (string.IsNullOrEmpty(Channel)) return "-";
            if (Channel == "ZH2EN") return "Envio";
            if (Channel.StartsWith("CHANNEL"))
            {
                var n = Channel.Length > 7 ? Channel[8..] : "";
                return string.IsNullOrEmpty(n) ? "Personalizado" : $"Personalizado {n}";
            }
            return Channel switch
            {
                "SAY" => "Local", "YELL" => "Gritar", "WHISPER" => "Sussurro",
                "PARTY" => "Grupo", "GUILD" => "Guilda", "RAID" => "Raide",
                "BATTLEGROUND" => "Campo de batalha", _ => Channel
            };
        }
    }
}

public partial class MainWindow : Window
{
    private AppConfig _cfg = new();
    private ProxyServer? _proxy;
    private Core.Glossary.GlossaryStore? _glossary;
    private System.Windows.Forms.NotifyIcon? _tray;

    private readonly ObservableCollection<TrafficRow> _allRows = new();
    private readonly ObservableCollection<TrafficRow> _view = new();

    /// <summary>标题栏固定部分（版本 + 署名）；翻译服务名动态追加。</summary>
    private string _baseTitle = "";

    private readonly DispatcherTimer _uiTimer;
    private readonly DispatcherTimer _clockTimer;

    // 代理事件在后台线程触发，先入队，再由 UI 定时器批量消费，
    // 避免战斗日志突发（每秒数十条）时逐条刷新把界面卡死。
    private readonly Queue<TrafficEntry> _pending = new();
    private readonly object _pendingSync = new();

    private readonly Queue<string> _pendingLog = new();
    private readonly object _logSync = new();

    private string _filterKind = "Todos";

    // Painel "Está funcionando?" (resumo rápido no topo da coluna esquerda)
    private bool _proxyOn;
    private readonly DateTime _startedAt = DateTime.Now;
    private DateTime? _lastTranslationAt;
    private string _lastTranslationInfo = "";

    public MainWindow()
    {
        InitializeComponent();

        // 标题版本号取自程序集版本（随 csproj <Version> 变化），避免 XAML 硬编码漂移
        Title = $"WoWTranslate Console v{System.Reflection.Assembly.GetEntryAssembly()!.GetName().Version!.ToString(3)}" +
                " — Tradução Direct DLL · ijnokmsc";
        _baseTitle = Title;
        UpdateTitleWithService();

        // 窗口/任务栏图标：从 exe 旁的 assets\app.ico 加载（XAML 相对 URI 在编译后的
        // BAML 里不指向 exe 目录，会抛异常，故用代码加载）
        try
        {
            Icon = System.Windows.Media.Imaging.BitmapFrame.Create(
                new Uri(Path.Combine(AppContext.BaseDirectory, "assets", "app.ico")));
        }
        catch { /* 图标缺失不影响功能 */ }

        _cfg = AppConfig.Load();
        TrafficGrid.ItemsSource = _view;

        LoadConfigToUi();
        UiLocalizer.Apply(this, _cfg.UiLanguage);
        UpdateOutgoingLabel();
        UpdateTitleWithService();

        _uiTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _uiTimer.Tick += (_, _) => FlushPending();
        _uiTimer.Start();

        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clockTimer.Tick += (_, _) => UpdateClock();
        _clockTimer.Start();

        // 底部「更新与项目」卡片：版本号 + 启动静默检测 GitHub Releases
        RunLocalVersion.Text = Core.UpdateChecker.LocalVersion();
        TxtHealthVersion.Text = Core.UpdateChecker.LocalVersion();
        UpdateHealthPanel();
        _ = RefreshUpdateStatusAsync(silent: true);

        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
        StateChanged += MainWindow_StateChanged;
        IsVisibleChanged += (_, _) => OnWindowStateEvent();
        // Activated dispara em todo Alt-Tab: so agenda redesenho se a janela
        // realmente esteve escondida/minimizada, nao a cada foco.
        Activated += (_, _) =>
        {
            if (_wasHiddenOrMinimized) OnWindowStateEvent();
        };
        Deactivated += (_, _) => OnWindowStateEvent();
        SourceInitialized += (_, _) =>
        {
            // Garante software rendering nesta janela mesmo se algo criou
            // superficie HW antes do App ctor valer.
            var src = System.Windows.Interop.HwndSource.FromHwnd(
                new System.Windows.Interop.WindowInteropHelper(this).Handle);
            if (src?.CompositionTarget != null)
                src.CompositionTarget.RenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
            // Bloqueio de cliques rapidos nos botoes da barra de titulo
            // (minimizar/maximizar/restaurar/fechar) e no duplo clique
            // no titulo: ver WindowCommandHook.
            src?.AddHook(WindowCommandHook);
            // Fundo solido garantido: nunca depender so do recurso do tema.
            if (Background == null)
                Background = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(0x1E, 0x1E, 0x2E));
        };
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        InitTray();
        RefreshDllStatus();
        // 初始定位到左栏顶部（初始化期间控件变更可能触发 BringIntoView 滚动）
        LeftScroll.ScrollToTop();

        Log(App.DebugMode
            ? "Modo debug: logs ligados pelo parâmetro -Debug (log da DLL / proxy_traffic.log)"
            : "Modo debug: desligado (nenhum log é gravado; para diagnosticar, inicie com -Debug)");


        // DLL 版本自愈：游戏目录 DLL 与本地资产 MD5 不一致时自动重新部署
        foreach (var l in Core.DllSwitcher.EnsureUpToDate(
                     TxtGameDir.Text.Trim(),
                     System.IO.Path.Combine(AppContext.BaseDirectory, "assets", "direct-dll")))
            Log(l);
        if (ValidateGameDir(true)) AutoDeployTrackB();
        // -Debug 时把 log=true 同步进游戏目录 json（已部署也会被启动同步跳过 json 更新），
        // 否则 DLL 日志永远开不了，排错无门
        // Sempre sincroniza o WoWTranslateDirect.json na abertura: sem isso, um
        // outgoingMode/outOff antigo na pasta do jogo (ex.: PARTY desligado)
        // continua valendo mesmo com a interface mostrando ligado.
        Dispatcher.BeginInvoke(new Action(SyncDirectConfigToGameDir), DispatcherPriority.Background);

        if (_cfg.ProxyAutoStart)
            Dispatcher.BeginInvoke(new Action(() =>
            {
                StartProxy();
                LeftScroll.ScrollToTop();
                if (string.IsNullOrWhiteSpace(TxtGameDir.Text))
                    TxtGameDir.Focus();
            }), DispatcherPriority.Background);
    }

    private bool _forceExit;
    private string? _lastWarnedBlacklistDir;   // 黑名单提示去重：同一目录只弹一次

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        // 关闭 → 缩托盘（托盘菜单的「退出」置 _forceExit 后才真正关闭）
        if (!_forceExit && _cfg.MinimizeToTray)
        {
            e.Cancel = true;
            _hideToTrayPending = false;
            HideToTrayNow();
            return;
        }

        _settleTimer?.Stop();
        _tray?.Dispose();
        _tray = null;
        _cfg.Save();
        _uiTimer.Stop();
        _clockTimer.Stop();

        // 关掉本程序时回收监听端口
        try { _proxy?.Dispose(); } catch { }
    }

    private void MainWindow_StateChanged(object? sender, EventArgs e)
    {
        // 最小化 → 缩托盘 (adiado e cancelavel, ver ScheduleHideToTray)
        if (WindowState == WindowState.Minimized && _cfg.MinimizeToTray)
            ScheduleHideToTray();
        OnWindowStateEvent();
    }

    // ===== Serializacao do estado da janela (cliques rapidos) =====
    // Clicar varias vezes minimizar/restaurar disparava Hide() sincrono
    // dentro do StateChanged + timers de repaint sobrepostos; o ultimo
    // restore caia na trava "_repainting" e era DESCARTADO, deixando a
    // janela preta. Agora: todo evento de estado incrementa a geracao e
    // reinicia UM timer de assentamento. So quando ficar quieto por
    // 350ms e que decide: visivel e nao minimizada -> redesenha uma vez;
    // minimizada -> esconde pra bandeja (se configurado). Nenhum pedido
    // e descartado: o ultimo estado sempre vence.
    private bool _wasHiddenOrMinimized;
    private int _stateGeneration;
    private DispatcherTimer? _settleTimer;
    private bool _hideToTrayPending;

    // ===== Bloqueio de cliques rapidos (pedido do Alan) =====
    // Mesmo com a serializacao acima, clicar varias vezes seguidas nos
    // botoes minimizar/maximizar/restaurar/fechar (ou duplo clique no
    // titulo, ou restaurar pela bandeja/taskbar) ainda podia deixar a
    // janela preta: o Windows comeca a animacao de uma transicao e o
    // clique seguinte chega no meio dela, com a janela ainda tratada
    // como segundo plano. Entao: aceita UMA transicao e bloqueia as
    // proximas por 700ms (tempo da animacao + assentamento de 350ms).
    // Clique bloqueado e ignorado por completo, nao enfileirado: vale
    // o primeiro clique, e depois de 700ms pode clicar de novo normal.
    private const int WindowCommandLockMs = 700;
    private DateTime _windowCommandLockUntilUtc = DateTime.MinValue;

    private bool TryAcquireWindowCommandLock()
    {
        var now = DateTime.UtcNow;
        if (now < _windowCommandLockUntilUtc) return false;
        _windowCommandLockUntilUtc = now.AddMilliseconds(WindowCommandLockMs);
        return true;
    }

    // Intercepta WM_SYSCOMMAND: e por ele que passam os botoes da barra
    // de titulo, o duplo clique no titulo (maximizar/restaurar), o menu
    // da janela e o clique na taskbar pra restaurar. Retornar handled
    // sem chamar o DefWindowProc cancela o comando antes de o Windows
    // comecar a transicao.
    private IntPtr WindowCommandHook(IntPtr hwnd, int msg, IntPtr wParam,
        IntPtr lParam, ref bool handled)
    {
        const int WM_SYSCOMMAND = 0x0112;
        if (msg == WM_SYSCOMMAND)
        {
            // Os 4 bits baixos de wParam sao uso interno do Windows.
            var command = wParam.ToInt32() & 0xFFF0;
            const int SC_MINIMIZE = 0xF020;
            const int SC_MAXIMIZE = 0xF030;
            const int SC_RESTORE = 0xF120;
            const int SC_CLOSE = 0xF060;
            if (command is SC_MINIMIZE or SC_MAXIMIZE or SC_RESTORE or SC_CLOSE)
            {
                if (!TryAcquireWindowCommandLock())
                    handled = true; // clique rapido demais: ignora
            }
        }
        return IntPtr.Zero;
    }

    private void OnWindowStateEvent()
    {
        if (!IsVisible || WindowState == WindowState.Minimized)
            _wasHiddenOrMinimized = true;
        _stateGeneration++;
        _settleTimer ??= CreateSettleTimer();
        _settleTimer.Stop();
        _settleTimer.Start();
    }

    private DispatcherTimer CreateSettleTimer()
    {
        var timer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(350),
        };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            OnWindowStateSettled(_stateGeneration);
        };
        return timer;
    }

    private void OnWindowStateSettled(int generation)
    {
        // Outro clique chegou enquanto assentava: o timer reiniciado
        // cuida do estado final; nao agir sobre estado velho.
        if (generation != _stateGeneration) return;

        if (WindowState == WindowState.Minimized)
        {
            // Assentou minimizada: agora sim esconde pra bandeja, fora da
            // animacao de minimizar e sem corrida com um restore rapido
            // (restore antes dos 350ms cancela via _hideToTrayPending).
            if (_hideToTrayPending && _cfg.MinimizeToTray)
            {
                _hideToTrayPending = false;
                HideToTrayNow();
            }
            return;
        }
        _hideToTrayPending = false;

        if (!IsVisible || !_wasHiddenOrMinimized) return;
        _wasHiddenOrMinimized = false;
        RepaintAfterSettle(generation);
    }

    private void RepaintAfterSettle(int generation)
    {
        // Sem ciclo Hidden->Visible e sem RedrawWindow com ERASE: apagar a
        // janela via Win32 pinta de preto (brush da classe) e o WPF pode
        // nao repintar por achar a arvore inalterada. So invalida o visual
        // depois que o estado assentou, em duas passadas (agora e +150ms,
        // esta so se nenhum clique novo chegou).
        void Pass()
        {
            if (!IsVisible || WindowState == WindowState.Minimized) return;
            try
            {
                if (Content is UIElement root)
                {
                    root.InvalidateMeasure();
                    root.InvalidateVisual();
                }
                InvalidateVisual();
                UpdateLayout();
            }
            catch { /* redesenho e melhor esforco */ }
        }
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (generation != _stateGeneration) return;
            Pass();
            FlushPending();
            UpdateClock();
        }), DispatcherPriority.Render);
        var second = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        second.Tick += (_, _) =>
        {
            second.Stop();
            if (generation == _stateGeneration) Pass();
        };
        second.Start();
    }

    private void ScheduleHideToTray()
    {
        // Nao esconder sincrono no StateChanged: durante a animacao de
        // minimizar, um clique rapido de restore brigava com o Hide() e
        // a janela voltava preta. Marca pendente; o assentamento esconde
        // so se continuar minimizada, e RestoreFromTray cancela.
        _hideToTrayPending = true;
        InitTray();
        if (_tray != null) _tray.Visible = _cfg.MinimizeToTray;
    }

    // ==================== 配置读写 ====================

    private bool _loadingUi;
    private void LoadConfigToUi()
    {
        _loadingUi = true;
        try { LoadConfigToUiInner(); } finally { _loadingUi = false; }
    }
    private void LoadConfigToUiInner()
    {
        TxtListenPort.Text = _cfg.ListenPort.ToString();

        ChkAutoStart.IsChecked = _cfg.ProxyAutoStart;
        ChkOnlyChannel.IsChecked = _cfg.TrafficOnlyChannel;
        ChkCache.IsChecked = _cfg.CacheEnabled;

        // 频道过滤
        ChkChanEnabled.IsChecked = _cfg.ChannelFilterEnabled;
        ChkChanSynth.IsChecked = _cfg.ChannelSynth;
        var synthNums = new HashSet<int>();
        foreach (var part in (_cfg.ChannelSynthNums ?? "").Split(',', '，'))
            if (int.TryParse(part.Trim(), out var v)) synthNums.Add(v);
        for (var i = 1; i <= 10; i++)
            ((System.Windows.Controls.CheckBox)FindName("ChkChanSynth" + i))!.IsChecked = synthNums.Contains(i);
        UpdateChanColorSwatch();
        ChkChanSay.IsChecked = _cfg.ChannelSay;
        ChkChanYell.IsChecked = _cfg.ChannelYell;
        ChkChanWhisper.IsChecked = _cfg.ChannelWhisper;
        ChkChanParty.IsChecked = _cfg.ChannelParty;
        ChkChanGuild.IsChecked = _cfg.ChannelGuild;
        ChkChanRaid.IsChecked = _cfg.ChannelRaid;
        ChkChanBg.IsChecked = _cfg.ChannelBattleground;
        ChkChanWorld.IsChecked = _cfg.ChannelWorld;
        ChkChanUntagged.IsChecked = _cfg.ChannelUntagged;

        // Serviços: DeepL/MyMemory cadastrados
        ReloadActiveProviderCombo();

        // 插件配置
        TxtGameDir.Text = _cfg.GameDir;

        // 托盘与 DLL 轨道
        ChkTray.IsChecked = _cfg.MinimizeToTray;
        // 日志开关由 -Debug 启动参数统一控制，复选框只作状态指示（不可勾选）
        ChkFileLog.IsChecked = App.DebugMode;
        ChkDllLog.IsChecked = App.DebugMode;
        ChkFileLog.IsEnabled = false;
        ChkDllLog.IsEnabled = false;
        // Track B 显示模式（v16 全自治驱动）
        foreach (System.Windows.Controls.ComboBoxItem item in CmbDirectDisplay.Items)
            if ((string)item.Tag == _cfg.DirectDisplayMode) { CmbDirectDisplay.SelectedItem = item; break; }
        TxtDirectPrefix.Text = _cfg.DirectDisplayPrefix;
        LoadLanguageCombos();
        foreach (System.Windows.Controls.ComboBoxItem item in CmbUiLanguage.Items)
            if ((string)item.Tag == UiLocalizer.Normalize(_cfg.UiLanguage)) { CmbUiLanguage.SelectedItem = item; break; }
        foreach (System.Windows.Controls.ComboBoxItem item in CmbDirectOutgoing.Items)
            if ((string)item.Tag == _cfg.DirectOutgoingMode) { CmbDirectOutgoing.SelectedItem = item; break; }


        // v41 发送消息过滤器：规则列表 + 外发频道开关（勾选 = 翻译）
        TxtOutgoingFilter.Text = _cfg.OutgoingFilterRules ?? "";
        var outOff = new HashSet<string>((_cfg.DirectOutgoingOffChannels ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()));
        foreach (var (ch, box) in OutChannels())
            box.IsChecked = !outOff.Contains(ch);

        _suppressSlider = true;

        ProxyPortText.Text = $" :{_cfg.ListenPort}";
    }

    private bool ReadConfigFromUi()
    {
        bool ok = true;
        if (!TryParseInt(TxtListenPort.Text, 1, 65535, v => _cfg.ListenPort = v, "Porta de escuta")) ok = false;
        return ok;
    }

    private bool TryParseInt(string text, int min, int max, Action<int> apply, string label)
    {
        if (int.TryParse(text.Trim(), out var v) && v >= min && v <= max)
        {
            apply(v);
            return true;
        }
        Log($"Parâmetro “{label}” inválido: {text} (faixa válida {min}–{max}); valor anterior mantido");
        return false;
    }

    private void BtnSaveCfg_Click(object sender, RoutedEventArgs e)
    {
        if (!ReadConfigFromUi()) return;
        _cfg.Save();
        ProxyPortText.Text = $" :{_cfg.ListenPort}";
        Log("Configuração salva no settings.json (mudança de porta exige reiniciar o proxy)");
        MessageBox.Show(this, "Configuração salva.\n\nMudança de porta vale após reiniciar o proxy de filtro.",
            "Salvo", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    // ==================== 服务控制 ====================

    private void BtnStartProxy_Click(object sender, RoutedEventArgs e) => StartProxy();
    private void BtnStopProxy_Click(object sender, RoutedEventArgs e) => StopProxy();

    private void BtnStartAll_Click(object sender, RoutedEventArgs e) => StartProxy();

    private void StartProxy()
    {
        ReadConfigFromUi();

        // 端口占用自动回退：从配置端口向上探测（最多 20 个）。
        // 新端口写回 settings 并同步游戏目录 WoWTranslateDirect.json——DLL 端点跟着变。
        var originalPort = _cfg.ListenPort;
        if (IsPortListening(originalPort))
        {
            var port = originalPort;
            for (var i = 0; i < 20 && IsPortListening(port); i++) port++;
            if (IsPortListening(port))
            {
                var msg = "Porta " + originalPort + " e as 20 seguintes estão ocupadas; não dá para iniciar o proxy de filtro." +
                          "Veja se outro programa está usando, ou defina a porta manualmente nas configurações.";
                Log(msg);
                MessageBox.Show(this, msg, "Conflito de porta", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            _cfg.ListenPort = port;
            _cfg.Save();
            TxtListenPort.Text = port.ToString();
            Log("Porta " + originalPort + " estava ocupada (outro proxy/instância antiga?); trocou automaticamente para " + port + " e salvou.");
        }

        _glossary ??= Core.Glossary.GlossaryStore.Load(
            System.IO.Path.Combine(AppContext.BaseDirectory, "glossary.json"));
        _proxy?.Dispose();
        _proxy = new ProxyServer(_cfg, _glossary);
        _proxy.OnTraffic += entry =>
        {
            lock (_pendingSync)
            {
                _pending.Enqueue(entry);
                // 极端突发时丢弃最旧的，保证界面不堆积
                while (_pending.Count > 3000) _pending.Dequeue();
            }
        };
        _proxy.OnLog += Log;

        try
        {
            _proxy.Start();
            BtnStartProxy.IsEnabled = false;
            BtnStopProxy.IsEnabled = true;
            KeepFocusStable();
            UpdateProxyDot(true);
            ProxyPortText.Text = $" :{_cfg.ListenPort}";
            // 端口回退后同步游戏目录 WoWTranslateDirect.json（DLL 端点端口 = 新监听端口）
            if (originalPort != _cfg.ListenPort)
            {
                try
                {
                    var gd = TxtGameDir.Text.Trim();
                    if (_lastDllStatus?.Current == Core.DllSwitcher.TrackDirect &&
                        Directory.Exists(gd))
                    {
                        Core.DllSwitcher.WriteDirectConfig(gd, _cfg.ListenPort,
                            _cfg.DirectDisplayMode, _cfg.DirectDisplayPrefix, _cfg.DirectOutgoingMode,
                            dllLog: App.DebugMode,
                            outFilter: _cfg.OutgoingFilterRules,
                            outOff: _cfg.DirectOutgoingOffChannels,
                            customColor: _cfg.CustomChannelColor,
                            serverLanguage: _cfg.ServerLanguage,
                            myLanguage: _cfg.MyLanguage);
                        Log("WoWTranslateDirect.json da pasta do jogo sincronizado — vale com /reload no jogo ou reiniciando o jogo");
                    }
                }
                catch (Exception ex) { Log("Falha ao sincronizar a configuração da pasta do jogo: " + ex.Message); }
            }
        }
        catch (Exception ex)
        {
            Log($"Falha ao iniciar o proxy: {ex.Message}");
            MessageBox.Show(this, $"Falha ao iniciar o proxy: {ex.Message}", "Erro",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static bool IsPortListening(int port)
    {
        try
        {
            using var c = new System.Net.Sockets.TcpClient();
            return c.ConnectAsync(System.Net.IPAddress.Loopback, port).Wait(150) && c.Connected;
        }
        catch { return false; }
    }

    private void StopProxy()
    {
        try { _proxy?.Stop(); } catch { }
        BtnStartProxy.IsEnabled = true;
        BtnStopProxy.IsEnabled = false;
        KeepFocusStable();
        UpdateProxyDot(false);
    }

    private void ChkAutoStart_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        _cfg.ProxyAutoStart = ChkAutoStart.IsChecked == true;
        _cfg.Save();
    }

    // ==================== 规则开关 ====================


    private void Channel_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        _cfg.ChannelFilterEnabled = ChkChanEnabled.IsChecked == true;
        _cfg.ChannelSynth = ChkChanSynth.IsChecked == true;
        var nums = new List<int>();
        for (var i = 1; i <= 10; i++)
            if (((System.Windows.Controls.CheckBox)FindName("ChkChanSynth" + i))?.IsChecked == true)
                nums.Add(i);
        _cfg.ChannelSynthNums = nums.Count == 0 ? "" : string.Join(",", nums);
        _cfg.ChannelSay = ChkChanSay.IsChecked == true;
        _cfg.ChannelYell = ChkChanYell.IsChecked == true;
        _cfg.ChannelWhisper = ChkChanWhisper.IsChecked == true;
        _cfg.ChannelParty = ChkChanParty.IsChecked == true;
        _cfg.ChannelGuild = ChkChanGuild.IsChecked == true;
        _cfg.ChannelRaid = ChkChanRaid.IsChecked == true;
        _cfg.ChannelBattleground = ChkChanBg.IsChecked == true;
        _cfg.ChannelWorld = ChkChanWorld.IsChecked == true;
        _cfg.ChannelUntagged = ChkChanUntagged.IsChecked == true;
        _cfg.Save();
    }

    // ==================== 综合译文颜色（v48） ====================

    private static System.Windows.Media.Color ParseChanColor(string? hex)
    {
        if (Core.DllSwitcher.TryParseHexColor(hex, out var r, out var g, out var b) &&
            r >= 0 && g >= 0 && b >= 0)
            return System.Windows.Media.Color.FromRgb((byte)(r * 255), (byte)(g * 255), (byte)(b * 255));
        return System.Windows.Media.Color.FromRgb(0x88, 0x88, 0x88);
    }

    private void UpdateChanColorSwatch()
    {
        var native = string.Equals((_cfg.CustomChannelColor ?? "").Trim(), "native", StringComparison.OrdinalIgnoreCase);
        ChanColorSwatch.Background = new System.Windows.Media.SolidColorBrush(
            native ? System.Windows.Media.Color.FromRgb(0xFF, 0xC9, 0x5C) : ParseChanColor(_cfg.CustomChannelColor));
    }

    private void BtnChanColor_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new System.Windows.Forms.ColorDialog { FullOpen = true };
        if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
        _cfg.CustomChannelColor = $"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}";
        _cfg.Save();
        UpdateChanColorSwatch();
        SyncDirectConfigToGameDir();
        Log($"Cor da tradução do canal geral definida como {_cfg.CustomChannelColor} (vale com /reload no jogo)");
    }

    private void BtnChanColorNative_Click(object sender, RoutedEventArgs e)
    {
        _cfg.CustomChannelColor = "native";
        _cfg.Save();
        UpdateChanColorSwatch();
        SyncDirectConfigToGameDir();
        Log("Tradução do canal geral na cor original: tag do canal colorida, texto branco (vale com /reload no jogo)");
    }

    private void BtnChanColorReset_Click(object sender, RoutedEventArgs e)
    {
        _cfg.CustomChannelColor = "";
        _cfg.Save();
        UpdateChanColorSwatch();
        SyncDirectConfigToGameDir();
        Log("Cor da tradução do canal geral voltou a ser por número (vale com /reload no jogo)");
    }



    // ==================== 翻译服务（Provider） ====================

    private bool _suppressServiceEvents;

    /// <summary>服务下拉条目。ToString 直接给 Label——不能用 KeyValuePair+DisplayMemberPath：
    /// 先设 ItemsSource 后设 DisplayMemberPath 时，WPF 关闭态选择框不刷新模板，
    /// 会把 ToString 的 "[Id, Nome]" 截断显示成一串乱码 ID。</summary>
    private sealed record SvcItem(string Id, string Label)
    {
        public override string ToString() => Label;
    }

    private void ReloadActiveProviderCombo()
    {
        _suppressServiceEvents = true;
        try
        {
            var items = _cfg.Providers.Select(p => new SvcItem(p.Id, p.Name)).ToList();
            CmbActiveProvider.ItemsSource = items;
            CmbActiveProvider.SelectedItem =
                items.FirstOrDefault(i => i.Id == _cfg.ActiveProviderId) ?? items.FirstOrDefault();
            UpdateTitleWithService();
        }
        finally { _suppressServiceEvents = false; }
    }

    /// <summary>标题栏追加当前翻译服务（服务控制下拉切换时同步刷新）。</summary>
    private void UpdateTitleWithService()
    {
        var svc = new Core.Providers.ProviderManager(_cfg).ActiveDisplayName;
        Title = _baseTitle + (UiLocalizer.IsEnglish ? " | Translation service: " : " | Serviço de tradução: ") + svc;
    }

    private void CmbActiveProvider_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_suppressServiceEvents || !IsLoaded) return;
        _cfg.ActiveProviderId = (CmbActiveProvider.SelectedItem as SvcItem)?.Id ?? _cfg.ActiveProviderId;
        _cfg.Save();
        var manager = new Core.Providers.ProviderManager(_cfg);
        Log($"Serviço de tradução trocado: {manager.ActiveDisplayName}");
    }

    private void BtnManageProviders_Click(object sender, RoutedEventArgs e)
    {
        ReadConfigFromUi();
        new ProviderWindow(_cfg) { Owner = this }.ShowDialog();
        // Serviço ativo excluído: cai pro primeiro restante; sem nenhum,
        // volta o MyMemory gratuito padrão.
        if (_cfg.Providers.Count == 0)
            _cfg.Providers.Add(new ProviderEntry { Name = "MyMemory", Type = "mymemory" });
        if (_cfg.Providers.All(p => p.Id != _cfg.ActiveProviderId))
            _cfg.ActiveProviderId = _cfg.Providers[0].Id;
        _cfg.Save();
        ReloadActiveProviderCombo();
        Log("Lista de serviços atualizada: " +
            string.Join(", ", _cfg.Providers.Select(p => p.Name)));
    }

    private async void BtnTestProvider_Click(object sender, RoutedEventArgs e)
    {
        BtnTestProvider.IsEnabled = false;
        try
        {
            TxtHealthTestResult.Text = await RunTranslationTestAsync();
        }
        finally
        {
            BtnTestProvider.IsEnabled = true;
        }
    }

    // ==================== 插件一键配置（需求 8） ====================

    private void BtnBrowseGameDir_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Escolher a pasta raiz do cliente do jogo",
        };
        if (dlg.ShowDialog(this) == true)
        {
            TxtGameDir.Text = dlg.FolderName;
            // 代码赋值 Text 不会触发 LostFocus，这里手动走一遍完整流程：
            // 校验（含黑名单弹窗）→ 状态栏刷新 → 自动部署
            ApplyGameDirChange();
        }
    }

    private void Cache_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        _cfg.CacheEnabled = ChkCache.IsChecked == true;
        _cfg.Save();
        if (!ChkCache.IsChecked == true) _proxy?.ClearCache();
    }

    private bool _suppressSlider;
    private void BtnClearCache_Click(object sender, RoutedEventArgs e)
    {
        _proxy?.ClearCache();
        Log("Cache de respostas limpo manualmente");
    }

    private void BtnGlossary_Click(object sender, RoutedEventArgs e)
    {
        // 术语表在主窗口启动时加载一次，代理与 UI 共用同一实例，避免双实例互写
        _glossary ??= Core.Glossary.GlossaryStore.Load(
            System.IO.Path.Combine(AppContext.BaseDirectory, "glossary.json"));
        new GlossaryWindow(_glossary, _cfg.UiLanguage) { Owner = this }.ShowDialog();
    }

    private void BtnResetStats_Click(object sender, RoutedEventArgs e)
    {
        if (_proxy != null)
        {
            Interlocked.Exchange(ref _proxy.TotalRequests, 0);
            Interlocked.Exchange(ref _proxy.FilteredCount, 0);
            Interlocked.Exchange(ref _proxy.CacheHitCount, 0);
            Interlocked.Exchange(ref _proxy.ServiceCount, 0);
            Interlocked.Exchange(ref _proxy.ErrorCount, 0);
        }
        _allRows.Clear();
        _view.Clear();
        UpdateStats();
        Log("Contadores zerados");
    }

    // ==================== 流量列表 ====================

    private void CmbFilter_SelectionChanged(object sender,
        System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (CmbFilter.SelectedItem is not System.Windows.Controls.ComboBoxItem item) return;
        _filterKind = item.Content?.ToString() ?? "Todos";
        RebuildView();
    }

    private void BtnClearTraffic_Click(object sender, RoutedEventArgs e)
    {
        _allRows.Clear();
        _view.Clear();
    }

    private static string KindToName(TrafficKind k) => k switch
    {
        TrafficKind.Filtered => "Filtrado",
        TrafficKind.CacheHit => "Cache",
        TrafficKind.Service => "Serviço",
        TrafficKind.ServiceError => "Erro",
        TrafficKind.BadRequest => "Pedido inválido",
        _ => k.ToString()
    };

    private bool MatchesFilter(string kindName) => _filterKind switch
    {
        "Todos" => true,
        "Filtrado" => kindName == "Filtrado",
        "Cache" => kindName == "Cache",
        "Serviço" => kindName == "Serviço",
        "Erro" => kindName is "Erro" or "Pedido inválido",
        _ => true
    };

    /// <summary>「只看频道聊天」：无频道标签的行（战斗日志/拾取/伤亡等系统播报）一律隐藏。</summary>
    private bool MatchesRow(TrafficRow r)
        => MatchesFilter(r.KindName) && (ChkOnlyChannel.IsChecked != true || r.Channel != null);

    private void ChkOnlyChannel_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        _cfg.TrafficOnlyChannel = ChkOnlyChannel.IsChecked == true;
        _cfg.Save();
        RebuildView();
    }

    private void RebuildView()
    {
        _view.Clear();
        foreach (var r in _allRows)
            if (MatchesRow(r)) _view.Add(r);
    }

    // ==================== 定时刷新 ====================

    private void FlushPending()
    {
        // Janela escondida na bandeja/minimizada: nao mexer na UI sem
        // superficie (linhas/log/scroll). A fila acumula e descarrega ao voltar.
        if (!IsVisible || WindowState == WindowState.Minimized) return;
        // ---- 流量 ----
        List<TrafficEntry> batch;
        lock (_pendingSync)
        {
            if (_pending.Count == 0) { batch = new List<TrafficEntry>(); }
            else
            {
                batch = new List<TrafficEntry>(_pending);
                _pending.Clear();
            }
        }

        if (batch.Count > 0)
        {
            var autoScroll = ChkAutoScroll.IsChecked == true;
            var firstIdx = _view.Count == 0 ? 0 : -1;

            foreach (var en in batch)
            {
                var kind = KindToName(en.Kind);
                var row = new TrafficRow
                {
                    TimeText = en.Time.ToString("HH:mm:ss"),
                    KindName = kind,
                    RuleId = en.RuleId,
                    RuleName = en.RuleName,
                    Content = en.Content,
                    ElapsedMs = en.ElapsedMs,
                    Channel = en.Channel
                };

                _allRows.Add(row);
                while (_allRows.Count > _cfg.LogMaxRows) _allRows.RemoveAt(0);

                if (MatchesRow(row))
                {
                    _view.Add(row);
                    while (_view.Count > _cfg.LogMaxRows) _view.RemoveAt(0);
                }

                if (en.Kind is TrafficKind.Service or TrafficKind.CacheHit)
                {
                    _lastTranslationAt = en.Time;
                    var snippet = en.Content.Replace("\n", " ").Trim();
                    if (snippet.Length > 60) snippet = snippet[..60] + "…";
                    _lastTranslationInfo =
                        $"{en.Time:HH:mm:ss} · {kind}" +
                        (string.IsNullOrEmpty(en.Channel) ? "" : $" · {row.ChannelText}") +
                        (en.ElapsedMs > 0 ? $" · {en.ElapsedMs}ms" : "") +
                        (snippet.Length > 0 ? $" — {snippet}" : "");
                }
            }

            if (autoScroll && _view.Count > 0)
                TrafficGrid.ScrollIntoView(_view[^1]);

            UpdateStats();
            UpdateHealthPanel();
        }

        // ---- 事件日志 ----
        List<string> logs;
        lock (_logSync)
        {
            logs = new List<string>(_pendingLog);
            _pendingLog.Clear();
        }
        if (logs.Count > 0)
        {
            TxtLog.AppendText(string.Join("\n", logs) + "\n");
            TxtLog.ScrollToEnd();
        }

    }

    private void UpdateStats()
    {
        if (_proxy == null) return;

        var total = Interlocked.Read(ref _proxy.TotalRequests);
        var filtered = Interlocked.Read(ref _proxy.FilteredCount);
        var cache = Interlocked.Read(ref _proxy.CacheHitCount);
        var service = Interlocked.Read(ref _proxy.ServiceCount);
        var error = Interlocked.Read(ref _proxy.ErrorCount);

        BarTotal.Text = total.ToString();
        BarFiltered.Text = filtered.ToString();
        BarCache.Text = cache.ToString();
        BarService.Text = service.ToString();
        BarError.Text = error.ToString();

        StatTotal.Text = total.ToString();
        StatFiltered.Text = filtered.ToString();
        StatCache.Text = cache.ToString();
        StatService.Text = service.ToString();
        StatError.Text = error.ToString();

        var notService = filtered + cache;
        if (total > 0)
        {
            var pct = 100.0 * notService / total;
            BarSaved.Text = $"Redução de carga {pct:F1}%";
            StatSaved.Text = $"{pct:F1}%";
            StatSavedDetail.Text =
                $"{notService} / {total} pedidos não foram ao serviço (filtrados {filtered} + cache {cache})." +
                "Linha de base: 609 de 680 pedidos (88,6%) eram ruído do sistema.";
        }
        else
        {
            BarSaved.Text = "Redução de carga —";
            StatSaved.Text = "—";
        }

        StatCacheInfo.Text = $"Itens no cache: {_proxy.CacheCount} (camada quente {_proxy.CacheHotCount})";

    }

    private void UpdateClock()
    {
        if (!IsVisible || WindowState == WindowState.Minimized) return;
        if (_lastTranslationAt != null) UpdateHealthPanel();
        UptimeText.Text = (DateTime.Now - _startedAt).ToString(@"hh\:mm\:ss");
    }

    /// <summary>
    /// 按钮 IsEnabled 变化会迁移键盘焦点（WPF 顺链 BringIntoView 把左栏滚到底），
    /// 需要把焦点收回固定位置；但游戏目录已设置时不落入该输入框（用户指定：
    /// 仅未设置时才自动跳转），改为交给窗口本身承接焦点。
    /// </summary>
    private void KeepFocusStable()
    {
        if (System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.Control c &&
            c.IsEnabled && c is not System.Windows.Controls.Button)
            return;   // 焦点在正常启用的非按钮控件上，不动
        if (string.IsNullOrWhiteSpace(TxtGameDir.Text))
            TxtGameDir.Focus();      // 未配置游戏目录：跳转到该输入框引导填写
        else
            System.Windows.Input.Keyboard.Focus(null);   // 已配置：清到窗口，不抢控件
    }

    private void UpdateProxyDot(bool on)
    {
        ProxyStateText.Text = on ? UiLocalizer.T(" em execução") : UiLocalizer.T(" parado");
        ProxyDot.Fill = on ? OkBrush() : ErrBrush();
        _proxyOn = on;
        UpdateHealthPanel();
    }

    // ==================== Painel "Está funcionando?" ====================

    private void UpdateHealthPanel()
    {
        if (TxtHealthVerdict == null) return; // XAML ainda carregando

        var dllOk = _lastDllStatus?.Current == Core.DllSwitcher.TrackDirect;
        HealthDllDot.Fill = dllOk ? OkBrush() : ErrBrush();
        TxtHealthDll.Text = _lastDllStatus == null
            ? UiLocalizer.T("verificando…")
            : dllOk ? UiLocalizer.IsEnglish ? "installed in the game folder ✔" : "implantada na pasta do jogo ✔" : _lastDllStatus.CurrentText;

        HealthProxyDot.Fill = _proxyOn ? OkBrush() : ErrBrush();
        TxtHealthProxy.Text = _proxyOn
            ? UiLocalizer.IsEnglish ? $"online on port {_cfg.ListenPort} ✔" : $"online na porta {_cfg.ListenPort} ✔"
            : UiLocalizer.IsEnglish ? "stopped — click “Start everything”" : "parado — clique em “Iniciar tudo”";

        var manager = new Core.Providers.ProviderManager(_cfg);
        var serviceOk = manager.ActiveEntry != null;
        HealthServiceDot.Fill = serviceOk ? OkBrush() : ErrBrush();
        TxtHealthService.Text = serviceOk
            ? manager.ActiveDisplayName + (UiLocalizer.IsEnglish ? " ✔ (automatic fallback)" : " ✔ (reserva automática)")
            : UiLocalizer.IsEnglish ? "no service — open Manage…" : "nenhum serviço — abra Gerenciar…";

        var missing = new List<string>();
        if (!dllOk) missing.Add(UiLocalizer.IsEnglish ? "DLL not installed" : "DLL não implantada");
        if (!_proxyOn) missing.Add(UiLocalizer.IsEnglish ? "proxy stopped" : "proxy parado");
        if (!serviceOk) missing.Add(UiLocalizer.IsEnglish ? "no translation service" : "sem serviço de tradução");
        TxtHealthVerdict.Text = missing.Count == 0
            ? (_lastTranslationAt == null
                ? UiLocalizer.IsEnglish ? "🟢 Everything on — say something in game to confirm" : "🟢 Tudo ligado — fale algo no jogo para confirmar"
                : UiLocalizer.IsEnglish ? "🟢 Everything working" : "🟢 Tudo funcionando")
            : (UiLocalizer.IsEnglish ? "🟠 Missing: " : "🟠 Falta: ") + string.Join(", ", missing);
    }

    private static string AgoText(DateTime t)
    {
        var s = (int)(DateTime.Now - t).TotalSeconds;
        if (s < 5) return "agora mesmo";
        if (s < 60) return $"há {s}s";
        if (s < 3600) return $"há {s / 60}min";
        return $"há {s / 3600}h";
    }

    private async void BtnHealthTest_Click(object sender, RoutedEventArgs e)
    {
        BtnHealthTest.IsEnabled = false;
        TxtHealthTestResult.Text = "Testando… mandando “Hello, how are you?” pro serviço";
        try
        {
            var result = await RunTranslationTestAsync();
            TxtHealthTestResult.Text = result;
        }
        finally
        {
            BtnHealthTest.IsEnabled = true;
            UpdateHealthPanel();
        }
    }

    /// <summary>Teste rápido do serviço; devolve o texto pronto pra mostrar e registra no log.</summary>
    private async System.Threading.Tasks.Task<string> RunTranslationTestAsync()
    {
        _cfg.Save();
        Log("Testando o serviço de tradução atual…");
        var manager = new Core.Providers.ProviderManager(_cfg);
        var ctx = new Core.Pipeline.TranslationContext("Hello, how are you?", Array.Empty<byte>(), _cfg);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var reply = await manager.TranslateAsync(ctx, CancellationToken.None);
        sw.Stop();
        Log(reply.Ok
            ? $"✅ Teste do serviço OK ({manager.ActiveDisplayName}, {sw.ElapsedMilliseconds}ms): {reply.Translated}"
            : $"❌ Teste do serviço falhou: {reply.Error}");
        return reply.Ok
            ? $"✅ Serviço respondeu em {sw.ElapsedMilliseconds}ms: “Hello, how are you?” → “{reply.Translated}”"
            : $"❌ Serviço não respondeu: {reply.Error}. Confira a chave/cota em Gerenciar…";
    }

    private static System.Windows.Media.Brush OkBrush() =>
        new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x66, 0xBB, 0x6A));
    private static System.Windows.Media.Brush WarnBrush() =>
        new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xFF, 0xB7, 0x4D));
    private static System.Windows.Media.Brush ErrBrush() =>
        new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xEF, 0x53, 0x50));

    private void Log(string msg)
    {
        lock (_logSync)
        {
            _pendingLog.Enqueue($"[{DateTime.Now:HH:mm:ss}] {msg}");
            while (_pendingLog.Count > 500) _pendingLog.Dequeue();
        }
    }

    private void BtnClearLog_Click(object sender, RoutedEventArgs e) => TxtLog.Clear();

    // ==================== 系统托盘 ====================

    private void Tray_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        _cfg.MinimizeToTray = ChkTray.IsChecked == true;
        _cfg.Save();
        if (_tray != null) _tray.Visible = _cfg.MinimizeToTray;
    }

    private void InitTray()
    {
        if (_tray != null) return;
        _tray = new System.Windows.Forms.NotifyIcon
        {
            Text = "WoWTranslate Console",
            Icon = CreateTrayIcon(),
            Visible = _cfg.MinimizeToTray,
        };
        _tray.DoubleClick += (_, _) => RestoreFromTray();

        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("Mostrar janela principal", null, (_, _) => RestoreFromTray());
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("Iniciar proxy", null,
            (_, _) => Dispatcher.BeginInvoke(new Action(StartProxy)));
        menu.Items.Add("Parar proxy", null,
            (_, _) => Dispatcher.BeginInvoke(new Action(StopProxy)));
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("Gerenciar glossário", null,
            (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Normal,
                new Action(() => BtnGlossary_Click(this, new RoutedEventArgs()))));
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("Sair", null, (_, _) => ExitFromTray());
        _tray.ContextMenuStrip = menu;
    }

    // Esconder imediato: so pelo X (Closing) ou pelo assentamento.
    private void HideToTrayNow()
    {
        // Estende o bloqueio: restaurar pela bandeja logo em seguida
        // (clique rapido) e ignorado ate a transicao assentar.
        _windowCommandLockUntilUtc =
            DateTime.UtcNow.AddMilliseconds(WindowCommandLockMs);
        InitTray();
        if (_tray != null) _tray.Visible = _cfg.MinimizeToTray;
        Hide();
    }

    private void RestoreFromTray()
    {
        // Mesmo bloqueio dos botoes da barra de titulo: duplo clique na
        // bandeja / "Mostrar janela" repetido em menos de 700ms nao
        // dispara Show()/Activate() de novo no meio da transicao.
        if (!TryAcquireWindowCommandLock()) return;
        // Cancela um esconder pendente: clique rapido de restore vence o
        // minimizar anterior, sem corrida Hide()/Show().
        _hideToTrayPending = false;
        _wasHiddenOrMinimized = true;
        // Ordem certa: sair de Minimized antes de mostrar, senao Show()
        // reexibe janela minimizada e os eventos disparam em cascata.
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Show();
        Activate();
        // Redesenho so apos assentar (350ms sem novo clique).
        OnWindowStateEvent();
    }

    private void ExitFromTray()
    {
        _forceExit = true;
        Close();
    }

    private static System.Drawing.Icon CreateTrayIcon()
    {
        // Bandeja usa o mesmo icone de traducao do exe/janela (assets\app.ico);
        // o desenho abaixo e so reserva se o arquivo faltar.
        try
        {
            var icoPath = Path.Combine(AppContext.BaseDirectory, "assets", "app.ico");
            if (File.Exists(icoPath)) return new System.Drawing.Icon(icoPath, 32, 32);
        }
        catch { /* cai no desenho reserva */ }

        using var bmp = new System.Drawing.Bitmap(32, 32);
        using (var g = System.Drawing.Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var bg = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(0x2D, 0x6C, 0xDF));
            using var path = new System.Drawing.Drawing2D.GraphicsPath();
            path.AddArc(0, 0, 12, 12, 180, 90);
            path.AddArc(20, 0, 12, 12, 270, 90);
            path.AddArc(20, 20, 12, 12, 0, 90);
            path.AddArc(0, 20, 12, 12, 90, 90);
            path.CloseFigure();
            g.FillPath(bg, path);
            using var font = new System.Drawing.Font("Segoe UI", 15f, System.Drawing.FontStyle.Bold);
            using var fg = System.Drawing.Brushes.White;
            var sz = g.MeasureString("A", font);
            g.DrawString("A", font, fg, (32 - sz.Width) / 2f, (32 - sz.Height) / 2f);
        }
        return System.Drawing.Icon.FromHandle(bmp.GetHicon());
    }

    // ==================== Direct DLL 部署（3.0 单轨） ====================

    private Core.DllSwitcher.SwitchStatus? _lastDllStatus;

    private void BtnRefreshDll_Click(object sender, RoutedEventArgs e) => RefreshDllStatus();

    private void RefreshDllStatus()
    {
        if (TxtDllStatus == null) return; // XAML 加载期事件防护
        var gameDir = TxtGameDir.Text.Trim();
        var assets = System.IO.Path.Combine(AppContext.BaseDirectory, "assets", "direct-dll");
        try
        {
            var status = Core.DllSwitcher.Probe(gameDir, assets);
            _lastDllStatus = status;
            TxtDllStatus.Text = $"Estado atual: {status.CurrentText}\n" + string.Join("\n", status.Details);

            UpdateDirectConfigHint();
            UpdateHealthPanel();
        }
        catch (Exception ex)
        {
            TxtDllStatus.Text = $"Falha na detecção: {ex.Message}";
            UpdateHealthPanel();
        }
    }

    private void BtnTrackDirect_Click(object sender, RoutedEventArgs e)
    {
        // 手动重装 = 解除卸载锁（SkipAutoDeploy），允许此后恢复自动部署
        if (_cfg.SkipAutoDeploy)
        {
            _cfg.SkipAutoDeploy = false;
            _cfg.Save();
            Log("Marca de desinstalação removida; implantação automática restaurada.");
        }
        // 走统一入口：黑名单会弹窗拒绝部署；否则执行部署
        ApplyGameDirChange();
    }

    // ==================== Track B 显示模式（v16 全自治驱动） ====================

    /// <summary>当前实际轨道为 direct 时，把显示设置同步到游戏目录 WoWTranslateDirect.json。</summary>
    private void SyncDirectConfigToGameDir()
    {
        if (!IsLoaded) return;
        _cfg.Save();
        try
        {
            var gameDir = TxtGameDir.Text.Trim();
            if (_lastDllStatus?.Current == Core.DllSwitcher.TrackDirect &&
                Directory.Exists(gameDir))
            {
                Core.DllSwitcher.WriteDirectConfig(gameDir, _cfg.ListenPort,
                    _cfg.DirectDisplayMode, _cfg.DirectDisplayPrefix, _cfg.DirectOutgoingMode,
                    dllLog: App.DebugMode,
                    outFilter: _cfg.OutgoingFilterRules,
                    outOff: _cfg.DirectOutgoingOffChannels,
                    customColor: _cfg.CustomChannelColor,
                            serverLanguage: _cfg.ServerLanguage,
                            myLanguage: _cfg.MyLanguage);
                Log($"WoWTranslateDirect.json da pasta do jogo atualizado (displayMode={_cfg.DirectDisplayMode}, outgoing={_cfg.DirectOutgoingMode}, log={App.DebugMode}; vale com /reload no jogo)");
            }
        }
        catch (Exception ex)
        {
            Log("Falha ao sincronizar a configuração de exibição Track B: " + ex.Message);
        }
        UpdateDirectConfigHint();
    }

    /// <summary>
    /// DLL 轨道卡的状态标记：对比界面配置与游戏目录 WoWTranslateDirect.json，
    /// 未同步/未部署/损坏时给出 ⚠ 提示。
    /// </summary>
    private void UpdateDirectConfigHint()
    {
        if (TxtDirectDisplayHint == null) return;
        try
        {
            if (_lastDllStatus?.Current != Core.DllSwitcher.TrackDirect)
            {
                TxtDirectDisplayHint.Text = "Direct DLL não implantada; ao mudar os ajustes acima, a configuração é gravada na pasta do jogo automaticamente.";
                return;
            }
            var jsonPath = Path.Combine(TxtGameDir.Text.Trim(), "WoWTranslateDirect.json");
            if (!File.Exists(jsonPath))
            {
                TxtDirectDisplayHint.Text = "⚠ A pasta do jogo ainda não tem WoWTranslateDirect.json; mude qualquer ajuste para gravar automaticamente; vale com /reload no jogo ou reiniciando o cliente.";
                return;
            }
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(jsonPath));
            string Get(string key) =>
                doc.RootElement.TryGetProperty(key, out var v) &&
                v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString() ?? "" : "";
            var synced = Get("displayMode") == _cfg.DirectDisplayMode &&
                         Get("displayPrefix") == _cfg.DirectDisplayPrefix &&
                         Get("outgoingMode") == _cfg.DirectOutgoingMode &&
                         Get("outFilter") == (_cfg.OutgoingFilterRules ?? "") &&
                         Get("outOff") == (_cfg.DirectOutgoingOffChannels ?? "");
            TxtDirectDisplayHint.Text = synced
                ? "✔ Sincronizado com a configuração da pasta do jogo; vale com /reload no jogo ou reiniciando o cliente."
                : "⚠ A configuração da interface difere da pasta do jogo; mude qualquer ajuste para gravar automaticamente; vale com /reload no jogo ou reiniciando o cliente.";
        }
        catch
        {
            TxtDirectDisplayHint.Text = "⚠ Falha ao ler o WoWTranslateDirect.json da pasta do jogo (pode estar corrompido); mude qualquer ajuste para regravar.";
        }
    }

    private void LoadLanguageCombos()
    {
        // Servidor: somente English (US). Meu idioma: todas as opções.
        foreach (var (combo, current, options) in new[]
                 {
                     (CmbServerLanguage, _cfg.ServerLanguage, LanguageCatalog.ServerOptions),
                     (CmbMyLanguage, _cfg.MyLanguage, LanguageCatalog.All),
                 })
        {
            combo.Items.Clear();
            foreach (var lang in options)
            {
                var item = new System.Windows.Controls.ComboBoxItem
                    { Content = lang.DisplayName, Tag = lang.Code };
                combo.Items.Add(item);
                if (lang.Code == current) combo.SelectedItem = item;
            }
        }
        UpdateOutgoingLabel();
    }

    private void UpdateOutgoingLabel()
    {
        var server = UiLocalizer.T(LanguageCatalog.ServerOrDefault(_cfg.ServerLanguage).DisplayName);
        var mine = UiLocalizer.T(LanguageCatalog.MineOrDefault(_cfg.MyLanguage).DisplayName);
        TxtOutgoingLabel.Text = UiLocalizer.IsEnglish
            ? $"Outgoing translation ({mine} → {server}):"
            : $"Tradução de envio ({mine} → {server}):";
        TxtLanguagePair.Text = $"{server} → {mine}";
        TxtLanguagePairDetail.Text = UiLocalizer.IsEnglish
            ? $"Other players' chat arrives in {mine}; what you say in {mine} goes out in {server}."
            : $"O chat dos outros chega em {mine}; o que você fala em {mine} sai em {server}.";
    }

    private void CmbUiLanguage_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _loadingUi) return;
        if (CmbUiLanguage.SelectedItem is not System.Windows.Controls.ComboBoxItem item) return;
        var code = UiLocalizer.Normalize((string)item.Tag);
        if (code == UiLocalizer.Normalize(_cfg.UiLanguage)) return;
        _cfg.UiLanguage = code;
        _cfg.Save();
        LoadLanguageCombos();
        UiLocalizer.Apply(this, code);
        UpdateOutgoingLabel();
        UpdateTitleWithService();
        UpdateProxyDot(_proxyOn);
        UpdateHealthPanel();
    }

    private void CmbLanguage_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _loadingUi) return;
        if (CmbServerLanguage.SelectedItem is not System.Windows.Controls.ComboBoxItem sItem ||
            CmbMyLanguage.SelectedItem is not System.Windows.Controls.ComboBoxItem mItem) return;
        var server = (string)sItem.Tag;
        var mine = (string)mItem.Tag;
        if (server == mine)
        {
            Log("Idioma do servidor e meu idioma não podem ser iguais; escolha outro.");
            _loadingUi = true;
            try { LoadLanguageCombos(); } finally { _loadingUi = false; }
            return;
        }
        if (server == _cfg.ServerLanguage && mine == _cfg.MyLanguage) return;
        _cfg.ServerLanguage = server;
        _cfg.MyLanguage = mine;
        _cfg.NormalizeLanguages();
        TxtDirectPrefix.Text = _cfg.DirectDisplayPrefix;
        UpdateOutgoingLabel();
        SyncDirectConfigToGameDir();
        Log($"Idiomas: servidor={LanguageCatalog.ServerOrDefault(server).DisplayName}, " +
            $"meu={LanguageCatalog.MineOrDefault(mine).DisplayName} — vale com /reload no jogo");
    }

    private void CmbDirectDisplay_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!IsLoaded || CmbDirectDisplay.SelectedItem is not System.Windows.Controls.ComboBoxItem item) return;
        var mode = (string)item.Tag;
        if (mode == _cfg.DirectDisplayMode) return;
        _cfg.DirectDisplayMode = mode;
        SyncDirectConfigToGameDir();
    }

    private void TxtDirectPrefix_LostFocus(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        var prefix = string.IsNullOrWhiteSpace(TxtDirectPrefix.Text) ? LanguageCatalog.MineOrDefault(_cfg.MyLanguage).Prefix : TxtDirectPrefix.Text;
        TxtDirectPrefix.Text = prefix;
        if (prefix == _cfg.DirectDisplayPrefix) return;
        _cfg.DirectDisplayPrefix = prefix;
        SyncDirectConfigToGameDir();
    }

    // ==================== 游戏目录校验 + 自动部署 ====================

    /// <summary>校验游戏根目录：目录存在即有效（不校验 Wow.exe/Data），但黑名单客户端直接判为无效。</summary>
    private bool ValidateGameDir(bool report)
    {
        var dir = TxtGameDir.Text.Trim();
        string status;
        var ok = false;
        Core.DllSwitcher.BlacklistHit? hit = null;

        if (dir.Length == 0) status = "⚠ Pasta do jogo não informada — informe para implantar a DLL de tradução automaticamente";
        else if (!Directory.Exists(dir)) status = "⚠ Pasta não existe: " + dir;
        else if ((hit = Core.DllSwitcher.DetectBlacklist(dir)) != null)
        {
            status = hit.BanRisk
                ? $"❌ {hit.Server}: {hit.Reason} — esta ferramenta causa banimento da conta nesse servidor; implantação recusada!"
                : $"❌ {hit.Server}: {hit.Reason}; implantação recusada.";
        }
        else { status = "✔ Pasta válida"; ok = true; }

        if (report)
        {
            TxtGameDirStatus.Text = status;
            TxtGameDirStatus.Foreground = hit != null
                ? (System.Windows.Media.Brush)FindResource("ErrBrush")
                : (System.Windows.Media.Brush)FindResource("TextDimBrush");
        }
        return ok;
    }

    /// <summary>
    /// 游戏目录变更的统一入口：保存配置 → 校验（含黑名单弹窗）→ 刷新状态 → 自动部署。
    /// 浏览按钮（代码赋值 Text 不触发 LostFocus）和输入框失焦都走这里。
    /// </summary>
    private void ApplyGameDirChange(bool allowAutoDeploy = true)
    {
        if (!IsLoaded) return;
        _cfg.GameDir = TxtGameDir.Text.Trim();
        _cfg.Save();
        var ok = ValidateGameDir(true);

        var dir = TxtGameDir.Text.Trim();
        var hit = Core.DllSwitcher.DetectBlacklist(dir);
        if (hit != null && !string.Equals(_lastWarnedBlacklistDir, dir, StringComparison.OrdinalIgnoreCase))
        {
            _lastWarnedBlacklistDir = dir;
            var msg = hit.BanRisk
                ? $"A pasta do jogo escolhida é do {hit.Server}.\n\n{hit.Reason}!\nEsta ferramenta causa banimento da conta nesse servidor; implantação recusada, pare de usar imediatamente."
                : $"A pasta do jogo escolhida é do {hit.Server}.\n\n{hit.Reason}; implantação recusada.";
            MessageBox.Show(this, msg, "Cliente não suportado", MessageBoxButton.OK,
                hit.BanRisk ? MessageBoxImage.Error : MessageBoxImage.Warning);
            Log("❌ " + msg.Replace("\n", " "));
        }
        else { _lastWarnedBlacklistDir = null; }   // 切回正常目录后，下次再选黑名单仍会提示

        RefreshDllStatus();
        if (ok && allowAutoDeploy) AutoDeployTrackB();
    }

    private void TxtGameDir_LostFocus(object sender, RoutedEventArgs e) => ApplyGameDirChange();

    /// <summary>游戏目录有效时自动部署主推轨道 B（用户无需选择轨道）。</summary>
    private void AutoDeployTrackB()
    {
        // 用户卸载后不再悄悄重装；点「重新部署 Direct DLL」可恢复（会清掉该标记）
        if (_cfg.SkipAutoDeploy)
        {
            Log("ℹ Implantação automática pulada (Direct DLL foi desinstalada antes); para reinstalar, clique em “Reimplantar Direct DLL”.");
            return;
        }
        try
        {
            var gameDir = TxtGameDir.Text.Trim();
            if (!Directory.Exists(gameDir)) return;
            var assets = System.IO.Path.Combine(AppContext.BaseDirectory, "assets", "direct-dll");
            var lines = Core.DllSwitcher.EnsureDeployed(gameDir, assets,
                _cfg.DirectDisplayMode, _cfg.DirectDisplayPrefix, _cfg.DirectOutgoingMode,
                listenPort: _cfg.ListenPort, dllLog: App.DebugMode,
                outFilter: _cfg.OutgoingFilterRules, outOff: _cfg.DirectOutgoingOffChannels,
                customColor: _cfg.CustomChannelColor,
                            serverLanguage: _cfg.ServerLanguage,
                            myLanguage: _cfg.MyLanguage);
            foreach (var l in lines) Log(l);
            RefreshDllStatus();
        }
        catch (Exception ex)
        {
            Log("Falha na implantação automática: " + ex.Message);
        }
    }

    private void CmbDirectOutgoing_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!IsLoaded || CmbDirectOutgoing.SelectedItem is not System.Windows.Controls.ComboBoxItem item) return;
        var mode = (string)item.Tag;
        if (mode == _cfg.DirectOutgoingMode) return;
        _cfg.DirectOutgoingMode = mode;
        SyncDirectConfigToGameDir();
    }

    // ==================== 卸载 Direct DLL（v41 智能卸载） ====================

    private void BtnUninstallDirect_Click(object sender, RoutedEventArgs e)
    {
        var gameDir = TxtGameDir.Text.Trim();
        if (MessageBox.Show(this,
                "A Direct DLL será desinstalada da pasta do jogo (dinput8.dll / WoWTranslateDirect.dll / dlls.txt / WoWTranslateDirect.json).\n\n" +
                "Os arquivos originais de antes da implantação serão restaurados do wtc_backup; depois de desinstalar, o console não reinstala sozinho — clique em “Reimplantar Direct DLL” para restaurar.\n\nContinuar a desinstalação?",
                "Desinstalar Direct DLL", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        var assets = System.IO.Path.Combine(AppContext.BaseDirectory, "assets", "direct-dll");
        foreach (var l in Core.DllSwitcher.UninstallDirect(gameDir, assets))
            Log(l);
        // 卸载生效才置防重装标记（未部署/被拒绝时不动）
        if (Core.DllSwitcher.Probe(gameDir, assets).Current != Core.DllSwitcher.TrackDirect)
        {
            _cfg.SkipAutoDeploy = true;
            _cfg.Save();
        }
        RefreshDllStatus();
    }

    // ==================== 发送消息过滤器（v41） ====================

    /// <summary>外发频道开关（勾选 = 翻译）：频道常量 ↔ 复选框。</summary>
    private (string Channel, System.Windows.Controls.CheckBox Box)[] OutChannels() => new[]
    {
        ("SAY", ChkOutSay), ("YELL", ChkOutYell), ("WHISPER", ChkOutWhisper),
        ("PARTY", ChkOutParty), ("GUILD", ChkOutGuild), ("OFFICER", ChkOutOfficer),
        ("RAID", ChkOutRaid), ("RAID_WARNING", ChkOutRaidWarn),
        ("BATTLEGROUND", ChkOutBg), ("CHANNEL", ChkOutChannel),
    };

    private string BuildOutgoingOffChannels() =>
        string.Join(",", OutChannels().Where(c => c.Box.IsChecked != true).Select(c => c.Channel));

    private void OutChannel_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _loadingUi) return;
        _cfg.DirectOutgoingOffChannels = BuildOutgoingOffChannels();
        _cfg.Save();
        SyncDirectConfigToGameDir();
    }

    private void TxtOutgoingFilter_LostFocus(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        var rules = TxtOutgoingFilter.Text.Replace("\r\n", "\n").TrimEnd('\n');
        TxtOutgoingFilter.Text = rules;
        if (rules == _cfg.OutgoingFilterRules) return;
        _cfg.OutgoingFilterRules = rules;
        _cfg.Save();
        SyncDirectConfigToGameDir();
    }

    // ==================== 更新与项目 ====================

    private string? _latestReleaseUrl;   // 检测到新版时的 Release 地址

    private async Task RefreshUpdateStatusAsync(bool silent)
    {
        if (!silent) TxtUpdateStatus.Text = "Verificando as Releases do GitHub…";
        var result = await Core.UpdateChecker.CheckAsync().ConfigureAwait(true);
        _latestReleaseUrl = result.HasUpdate ? (result.DownloadUrl ?? result.ReleaseUrl) : null;
        BtnCheckUpdate.Content = result.HasUpdate ? "Baixar nova versão" : "Verificar atualizações";
        if (result.HasUpdate)
            TxtUpdateStatus.Text = $"🎉 Nova versão {result.LatestVersion} (atual {result.LocalVersion}) — clique em “Baixar nova versão”";
        else if (result.Status == Core.UpdateChecker.CheckStatus.Failed)
            TxtUpdateStatus.Text = silent
                ? "Ainda não verificou atualizações."
                : "Não foi possível verificar agora (sem internet ou ainda sem Release publicada).";
        else
            TxtUpdateStatus.Text = $"✔ Já está na versão mais recente ({result.LocalVersion})";
        if (silent && result.HasUpdate && _latestReleaseUrl != null)
        {
            var answer = MessageBox.Show(
                $"Nova versão {result.LatestVersion} disponível (atual {result.LocalVersion}).\n\nAbrir a página de download agora?",
                "WoWTranslateControl — atualização", MessageBoxButton.YesNo, MessageBoxImage.Information);
            if (answer == MessageBoxResult.Yes) OpenUrl(_latestReleaseUrl);
        }
    }

    private async void BtnCheckUpdate_Click(object sender, RoutedEventArgs e)
    {
        // 若上次检测发现新版，按钮直接变「前往下载新版」
        if (_latestReleaseUrl != null)
        {
            OpenUrl(_latestReleaseUrl);
            return;
        }
        BtnCheckUpdate.IsEnabled = false;
        try { await RefreshUpdateStatusAsync(silent: false); }
        finally { BtnCheckUpdate.IsEnabled = true; }
    }

    private void BtnStar_Click(object sender, RoutedEventArgs e) => OpenUrl(Core.UpdateChecker.RepoUrl);

    private static void OpenUrl(string url)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url)
            { UseShellExecute = true });
        }
        catch (Exception ex) { MessageBox.Show("Não foi possível abrir o navegador: " + ex.Message, "Falha ao abrir", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
}
