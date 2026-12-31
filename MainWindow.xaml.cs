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
    private LlamaServerManager? _llama;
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
    private readonly Queue<string> _pendingOutput = new();
    private readonly object _outputSync = new();

    private string _filterKind = "Todos";

    // Painel "Está funcionando?" (resumo rápido no topo da coluna esquerda)
    private bool _proxyOn;
    private LlamaState _llamaState = LlamaState.Stopped;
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
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        InitTray();
        RefreshDllStatus();
        // 初始定位到左栏顶部（初始化期间控件变更可能触发 BringIntoView 滚动）
        LeftScroll.ScrollToTop();

        var orphans = LlamaServerManager.KillOrphans();
        if (orphans > 0)
            Log($"Processos órfãos do llama-server da sessão anterior limpos × {orphans}");
        _llama = new LlamaServerManager(_cfg);
        _llama.OnStateChanged += OnLlamaStateChanged;
        _llama.OnLog += Log;
        _llama.OnOutput += line =>
        {
            lock (_outputSync)
            {
                _pendingOutput.Enqueue(line);
                while (_pendingOutput.Count > 200) _pendingOutput.Dequeue();
            }
        };

        Log($"Configuração carregada: pasta llama {_cfg.LlamaDir}, modelo {_cfg.ModelFile}, " +
            $"escuta {_cfg.ListenPort} → upstream {_cfg.UpstreamPort}");
        Log(App.DebugMode
            ? "Modo debug: todos os logs ligados pelo parâmetro -Debug (log da DLL / proxy_traffic.log / llama_mem.csv)"
            : "Modo debug: desligado (nenhum log é gravado; para diagnosticar, inicie com -Debug)");

        // 便携化：运行目录下生成 llama.cpp 目录（新用户把下载/解压的文件放这里即可）
        try { Directory.CreateDirectory(_cfg.LlamaDir); } catch { }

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

        if (_cfg.AutoStartLlama || _cfg.ProxyAutoStart)
            Dispatcher.BeginInvoke(new Action(() =>
            {
                // 首次使用（还没装 llama.cpp）不自动启动 llama-server——
                // 空跑只会报"executável não encontrado"，应引导走向导
                var needsLlama = new Core.Providers.ProviderManager(_cfg).NeedsLlama;
                if (_cfg.AutoStartLlama && !needsLlama)
                    Log("O serviço atual é uma API remota; pulando a inicialização automática do llama-server");
                else if (_cfg.AutoStartLlama)
                {
                    if (File.Exists(Path.Combine(_cfg.LlamaDir, "llama-server.exe")))
                        StartLlama();
                    else
                        Log("llama.cpp não detectado (falta llama-server.exe); inicialização automática do llama-server pulada. " +
                            "Abra o “Assistente de ambiente e download” para baixar, ou coloque os arquivos na pasta llama e inicie manualmente.");
                }
                if (_cfg.ProxyAutoStart) StartProxy();
                // 启动过程禁用/启用按钮会移动键盘焦点，WPF 顺链 BringIntoView
                // 把左栏滚到底部（用户误以为"as regras de filtro cobriram os outros cartões"）——
                // 全部服务就绪后滚回顶部；仅未设置游戏目录时才聚焦该输入框引导填写
                LeftScroll.ScrollToTop();
                if (string.IsNullOrWhiteSpace(TxtGameDir.Text))
                    TxtGameDir.Focus();
            }), DispatcherPriority.Background);
    }

    private bool _forceExit;
    private int _memSampleTick;
    private string? _lastWarnedBlacklistDir;   // 黑名单提示去重：同一目录只弹一次

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        // 关闭 → 缩托盘（托盘菜单的「退出」置 _forceExit 后才真正关闭）
        if (!_forceExit && _cfg.MinimizeToTray)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }

        _tray?.Dispose();
        _tray = null;
        _cfg.Save();
        _uiTimer.Stop();
        _clockTimer.Stop();

        // 关掉本程序时一并回收子进程与监听端口，避免残留占用 8080/8081
        try { _proxy?.Dispose(); } catch { }
        try { _llama?.Dispose(); } catch { }
    }

    private void MainWindow_StateChanged(object? sender, EventArgs e)
    {
        // 最小化 → 缩托盘
        if (WindowState == WindowState.Minimized && _cfg.MinimizeToTray)
            HideToTray();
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
        TxtLlamaDir.Text = _cfg.LlamaDir;
        TxtModel.Text = _cfg.ModelFile;
        TxtThreads.Text = _cfg.Threads.ToString();
        TxtContext.Text = _cfg.ContextSize.ToString();
        TxtUpstreamPort.Text = _cfg.UpstreamPort.ToString();
        TxtListenPort.Text = _cfg.ListenPort.ToString();
        TxtMaxTokens.Text = _cfg.MaxTokensCeil.ToString();
        TxtGpuLayers.Text = _cfg.GpuLayers.ToString();

        ChkAutoStart.IsChecked = _cfg.AutoStartLlama && _cfg.ProxyAutoStart;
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

        // 翻译服务（v50 添加模式）：下拉 = 本地 llama + 已添加条目
        ReloadActiveProviderCombo();
        TxtSystemPrompt.Text = _cfg.SystemPrompt;
        ReloadLlamaModelCombo(_cfg.ModelFile);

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
        foreach (System.Windows.Controls.ComboBoxItem item in CmbDirectOutgoing.Items)
            if ((string)item.Tag == _cfg.DirectOutgoingMode) { CmbDirectOutgoing.SelectedItem = item; break; }

        // llama 自动重启（v41）
        TxtLlamaMemLimit.Text = _cfg.LlamaMemLimitMB.ToString();
        ChkLlamaAutoRestart.IsChecked = _cfg.LlamaAutoRestart;

        // v41 发送消息过滤器：规则列表 + 外发频道开关（勾选 = 翻译）
        TxtOutgoingFilter.Text = _cfg.OutgoingFilterRules ?? "";
        var outOff = new HashSet<string>((_cfg.DirectOutgoingOffChannels ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()));
        foreach (var (ch, box) in OutChannels())
            box.IsChecked = !outOff.Contains(ch);

        _suppressSlider = true;

        ProxyPortText.Text = $" :{_cfg.ListenPort} → :{_cfg.UpstreamPort}";
    }

    private bool ReadConfigFromUi()
    {
        bool ok = true;

        _cfg.LlamaDir = TxtLlamaDir.Text.Trim();
        _cfg.ModelFile = TxtModel.Text.Trim();

        if (!TryParseInt(TxtThreads.Text, 1, 128, v => _cfg.Threads = v, "threads")) ok = false;
        if (!TryParseInt(TxtContext.Text, 256, 131072, v => _cfg.ContextSize = v, "contexto")) ok = false;
        if (!TryParseInt(TxtUpstreamPort.Text, 1, 65535, v => _cfg.UpstreamPort = v, "Porta upstream")) ok = false;
        if (!TryParseInt(TxtListenPort.Text, 1, 65535, v => _cfg.ListenPort = v, "Porta de escuta")) ok = false;
        if (!TryParseInt(TxtMaxTokens.Text, 16, 8192, v => _cfg.MaxTokensCeil = v, "Limite de tokens")) ok = false;
        if (!TryParseInt(TxtGpuLayers.Text, -1, 999, v => _cfg.GpuLayers = v, "camadas GPU")) ok = false;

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
        ProxyPortText.Text = $" :{_cfg.ListenPort} → :{_cfg.UpstreamPort}";
        Log("Configuração salva no settings.json (mudanças de porta/parâmetro exigem reiniciar o serviço)");
        MessageBox.Show(this, "Configuração salva.\n\nMudanças de porta, threads etc. valem após reiniciar o llama-server / proxy de filtro.",
            "Salvo", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void BtnResetPrompt_Click(object sender, RoutedEventArgs e)
    {
        TxtSystemPrompt.Text = AppConfig.DefaultSystemPrompt;
        Log("Prompt padrão restaurado; clique em “Salvar configuração” para valer.");
    }

    // ==================== 服务控制 ====================

    private void BtnStartLlama_Click(object sender, RoutedEventArgs e) => StartLlama();
    private void BtnStopLlama_Click(object sender, RoutedEventArgs e) => StopLlama();
    private void BtnStartProxy_Click(object sender, RoutedEventArgs e) => StartProxy();
    private void BtnStopProxy_Click(object sender, RoutedEventArgs e) => StopProxy();

    private void BtnStartAll_Click(object sender, RoutedEventArgs e)
    {
        // v50：非本地服务不需要 llama-server 进程
        var manager = new Core.Providers.ProviderManager(_cfg);
        if (manager.NeedsLlama)
            StartLlama();
        else
            Log($"Serviço atual: {manager.ActiveDisplayName}; pulando o llama-server (volte para “llama local” para o iniciar-tudo incluí-lo)");
        // 代理不依赖模型就绪（未命中过滤时会等上游），可立即启动
        StartProxy();
    }

    private void StartLlama()
    {
        ReadConfigFromUi();
        if (_llama == null) return;
        if (_llama.Start())
        {
            BtnStartLlama.IsEnabled = false;
            BtnStopLlama.IsEnabled = true;
            KeepFocusStable();
        }
    }

    private void StopLlama()
    {
        _llama?.Stop();
        BtnStartLlama.IsEnabled = true;
        BtnStopLlama.IsEnabled = false;
        KeepFocusStable();
    }

    private void StartProxy()
    {
        ReadConfigFromUi();

        // 端口占用自动回退：从配置端口向上探测（最多 20 个，避开 llama 上游端口）。
        // 新端口写回 settings 并同步游戏目录 WoWTranslateDirect.json——DLL 端点跟着变。
        var originalPort = _cfg.ListenPort;
        if (LlamaServerManager.IsPortListening(originalPort))
        {
            var port = originalPort;
            for (var i = 0; i < 20 && LlamaServerManager.IsPortListening(port); i++)
            {
                port++;
                if (port == _cfg.UpstreamPort) port++;   // 避开 llama-server
            }
            if (LlamaServerManager.IsPortListening(port))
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
            ProxyPortText.Text = $" :{_cfg.ListenPort} → :{_cfg.UpstreamPort}";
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
                            customColor: _cfg.CustomChannelColor);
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
        var on = ChkAutoStart.IsChecked == true;
        _cfg.AutoStartLlama = on;
        _cfg.ProxyAutoStart = on;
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
            var items = new List<SvcItem>
            {
                new(Core.Providers.ProviderManager.LocalId, "llama-server local (IA local)"),
            };
            items.AddRange(_cfg.Providers.Select(p => new SvcItem(p.Id, p.Name)));
            CmbActiveProvider.ItemsSource = items;
            CmbActiveProvider.SelectedItem =
                items.FirstOrDefault(i => i.Id == _cfg.ActiveProviderId) ?? items[0];
            UpdateTitleWithService();
            RefreshLlamaUiVisibility();
        }
        finally { _suppressServiceEvents = false; }
    }

    /// <summary>标题栏追加当前翻译服务（服务控制下拉切换时同步刷新）。</summary>
    private void UpdateTitleWithService()
    {
        var svc = new Core.Providers.ProviderManager(_cfg).ActiveDisplayName;
        Title = _baseTitle + " | Serviço de tradução: " + svc;
    }

    /// <summary>
    /// llama 相关 UI 仅在本地推理服务下显示：远程 API 服务用不到 llama-server，
    /// 隐藏模型下拉/启停/重启/内存阈值/自动重启，以及整张「推理参数」卡片。
    /// 顶部状态条的 llama-server 指示灯保留（一眼看出它到底有没有在跑）。
    /// </summary>
    private void RefreshLlamaUiVisibility()
    {
        if (LlamaModelRow == null) return;   // InitializeComponent 之前
        var needsLlama = _cfg.ActiveProviderId == Core.Providers.ProviderManager.LocalId ||
                         _cfg.Providers.All(p => p.Id != _cfg.ActiveProviderId);
        var vis = needsLlama ? Visibility.Visible : Visibility.Collapsed;
        LlamaModelRow.Visibility = vis;
        LlamaStartStopRow.Visibility = vis;
        LlamaRestartMemRow.Visibility = vis;
        ChkLlamaAutoRestart.Visibility = vis;
        InferenceParamsCard.Visibility = vis;
    }

    private void CmbActiveProvider_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_suppressServiceEvents || !IsLoaded) return;
        _cfg.ActiveProviderId = (CmbActiveProvider.SelectedItem as SvcItem)?.Id ?? "local";
        _cfg.Save();
        var manager = new Core.Providers.ProviderManager(_cfg);
        Log($"Serviço de tradução trocado: {manager.ActiveDisplayName}" +
            (manager.NeedsLlama ? "" : " (não precisa do llama-server; o iniciar-tudo pula ele)"));
        RefreshLlamaUiVisibility();
    }

    private void BtnManageProviders_Click(object sender, RoutedEventArgs e)
    {
        ReadConfigFromUi();
        new ProviderWindow(_cfg) { Owner = this }.ShowDialog();
        // 当前服务被删除 → 回落本地 llama
        if (_cfg.ActiveProviderId != Core.Providers.ProviderManager.LocalId &&
            _cfg.Providers.All(p => p.Id != _cfg.ActiveProviderId))
            _cfg.ActiveProviderId = Core.Providers.ProviderManager.LocalId;
        _cfg.Save();
        ReloadActiveProviderCombo();
        Log("Lista de serviços atualizada: " +
            (_cfg.Providers.Count == 0
                ? "só llama local"
                : string.Join("、", _cfg.Providers.Select(p => p.Name))));
    }

    private void ReloadLlamaModelCombo(string? select)
    {
        _suppressServiceEvents = true;
        try
        {
            var files = new List<string>();
            try
            {
                if (Directory.Exists(_cfg.LlamaDir))
                    files = Directory.GetFiles(_cfg.LlamaDir, "*.gguf")
                        .Select(Path.GetFileName).Where(n => !string.IsNullOrEmpty(n)).Select(n => n!)
                        .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
            }
            catch { }
            CmbLlamaModel.ItemsSource = files;
            CmbLlamaModel.SelectedItem = files.FirstOrDefault(f =>
                string.Equals(f, select, StringComparison.OrdinalIgnoreCase)) ?? files.FirstOrDefault();
        }
        finally { _suppressServiceEvents = false; }
    }

    private void CmbLlamaModel_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_suppressServiceEvents || !IsLoaded) return;
        if (CmbLlamaModel.SelectedItem is not string model) return;
        _cfg.ModelFile = model;
        TxtModel.Text = model;
        _cfg.Save();
        if (_llama is { State: LlamaState.Running or LlamaState.Starting })
        {
            Log($"Modelo trocado: {model}; reiniciando o llama-server para valer…");
            Task.Run(() => _llama?.Restart("troca de modelo"));
        }
        else
        {
            Log($"Modelo selecionado: {model} (vale na próxima inicialização do llama-server)");
        }
    }

    private void SyncSystemPromptFromUi()
    {
        // 系统提示词：保留用户输入的换行与缩进，仅去掉首尾空白；空则回退默认
        var prompt = TxtSystemPrompt.Text.Trim();
        _cfg.SystemPrompt = prompt.Length > 0 ? prompt : AppConfig.DefaultSystemPrompt;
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

    private void BtnWizard_Click(object sender, RoutedEventArgs e)
    {
        ReadConfigFromUi();
        new SetupWizardWindow(_cfg) { Owner = this }.ShowDialog();
        // 向导可能改了 llama 目录/模型配置，回填 UI
        LoadConfigToUi();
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
        new GlossaryWindow(_glossary) { Owner = this }.ShowDialog();
    }

    private void BtnResetStats_Click(object sender, RoutedEventArgs e)
    {
        if (_proxy != null)
        {
            Interlocked.Exchange(ref _proxy.TotalRequests, 0);
            Interlocked.Exchange(ref _proxy.FilteredCount, 0);
            Interlocked.Exchange(ref _proxy.CacheHitCount, 0);
            Interlocked.Exchange(ref _proxy.ModelCount, 0);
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
        TrafficKind.Model => "Modelo",
        TrafficKind.UpstreamError => "Erro",
        TrafficKind.BadRequest => "Pedido inválido",
        _ => k.ToString()
    };

    private bool MatchesFilter(string kindName) => _filterKind switch
    {
        "Todos" => true,
        "Filtrado" => kindName == "Filtrado",
        "Cache" => kindName == "Cache",
        "Modelo" => kindName == "Modelo",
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

                if (en.Kind is TrafficKind.Model or TrafficKind.CacheHit)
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

        // ---- llama 输出 ----
        List<string> outs;
        lock (_outputSync)
        {
            outs = new List<string>(_pendingOutput);
            _pendingOutput.Clear();
        }
        if (outs.Count > 0)
        {
            TxtOutput.AppendText(string.Join("\n", outs) + "\n");
            if (ChkFollowOutput.IsChecked == true) TxtOutput.ScrollToEnd();
        }
    }

    private void UpdateStats()
    {
        if (_proxy == null) return;

        var total = Interlocked.Read(ref _proxy.TotalRequests);
        var filtered = Interlocked.Read(ref _proxy.FilteredCount);
        var cache = Interlocked.Read(ref _proxy.CacheHitCount);
        var model = Interlocked.Read(ref _proxy.ModelCount);
        var error = Interlocked.Read(ref _proxy.ErrorCount);

        BarTotal.Text = total.ToString();
        BarFiltered.Text = filtered.ToString();
        BarCache.Text = cache.ToString();
        BarModel.Text = model.ToString();
        BarError.Text = error.ToString();

        StatTotal.Text = total.ToString();
        StatFiltered.Text = filtered.ToString();
        StatCache.Text = cache.ToString();
        StatModel.Text = model.ToString();
        StatError.Text = error.ToString();

        var notModel = filtered + cache;
        if (total > 0)
        {
            var pct = 100.0 * notModel / total;
            BarSaved.Text = $"Redução de carga {pct:F1}%";
            StatSaved.Text = $"{pct:F1}%";
            StatSavedDetail.Text =
                $"{notModel} / {total} pedidos não foram ao modelo (filtrados {filtered} + cache {cache})." +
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
        if (_lastTranslationAt != null) UpdateHealthPanel();
        if (_llama == null) return;
        UptimeText.Text = _llama.Uptime.ToString(@"hh\:mm\:ss");

        // llama 内存占用监控（每秒采样显示；CSV 仅 -Debug 调试模式落盘）
        var mem = _llama.WorkingSetMB;
        LlamaPidText.Text = _llama.Pid is int p && _llama.State is LlamaState.Running or LlamaState.Starting
            ? (mem.HasValue ? $"PID {p} · {mem.Value:N0} MB" : $"PID {p}")
            : "";
        if (App.DebugMode && ++_memSampleTick >= 60)
        {
            _memSampleTick = 0;
            if (mem.HasValue && _llama.Pid is int mp)
            {
                try
                {
                    var csv = Path.Combine(AppContext.BaseDirectory, "llama_mem.csv");
                    if (!File.Exists(csv))
                        File.AppendAllText(csv, "time,pid,working_set_mb" + Environment.NewLine);
                    File.AppendAllText(csv,
                        $"{DateTime.Now:yyyy-MM-dd HH:mm:ss},{mp},{mem.Value:F1}" + Environment.NewLine);
                }
                catch { /* 日志写失败不影响服务 */ }
            }
        }

        // v41 内存超限自动重启：Running 且连续 60 秒超阈值 → 重启（重启后 10 分钟冷却）
        _llama.CheckMemoryRestart();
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

    private void OnLlamaStateChanged(LlamaState s)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            var (text, brush) = s switch
            {
                LlamaState.Running => ("em execução", OkBrush()),
                LlamaState.Starting => ("iniciando…", WarnBrush()),
                LlamaState.Crashed => ("saiu com erro", ErrBrush()),
                _ => ("parado", ErrBrush())
            };
            LlamaStateText.Text = " " + text;
            LlamaDot.Fill = brush;
            _llamaState = s;
            UpdateHealthPanel();
            LlamaPidText.Text = _llama?.Pid is int p && s != LlamaState.Stopped ? $"PID {p}" : "";

            BtnStartLlama.IsEnabled = s is LlamaState.Stopped or LlamaState.Crashed;
            BtnStopLlama.IsEnabled = s is LlamaState.Running or LlamaState.Starting;
            BtnRestartLlama.IsEnabled = s is LlamaState.Running or LlamaState.Starting;
            KeepFocusStable();
        }));
    }

    private void UpdateProxyDot(bool on)
    {
        ProxyStateText.Text = on ? " em execução" : " parado";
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
            ? "verificando…"
            : dllOk ? "implantada na pasta do jogo ✔" : _lastDllStatus.CurrentText;

        HealthProxyDot.Fill = _proxyOn ? OkBrush() : ErrBrush();
        TxtHealthProxy.Text = _proxyOn
            ? $"online na porta {_cfg.ListenPort} ✔"
            : "parado — clique em “Iniciar tudo”";

        var modelOk = _llamaState == LlamaState.Running;
        HealthModelDot.Fill = modelOk ? OkBrush()
            : _llamaState == LlamaState.Starting ? WarnBrush() : ErrBrush();
        TxtHealthModel.Text = _llamaState switch
        {
            LlamaState.Running => string.IsNullOrWhiteSpace(_cfg.ModelFile)
                ? "serviço online ✔" : $"{_cfg.ModelFile} online ✔",
            LlamaState.Starting => "iniciando… aguarde ficar verde",
            LlamaState.Crashed => "saiu com erro — veja o log e reinicie",
            _ => "parado — clique em “Iniciar tudo”",
        };

        TxtHealthLast.Text = _lastTranslationAt == null
            ? "nenhuma ainda nesta sessão — fale algo no jogo"
            : $"{_lastTranslationInfo} ({AgoText(_lastTranslationAt.Value)})";

        var missing = new List<string>();
        if (!dllOk) missing.Add("DLL não implantada");
        if (!_proxyOn) missing.Add("proxy parado");
        if (!modelOk) missing.Add("modelo parado");
        TxtHealthVerdict.Text = missing.Count == 0
            ? (_lastTranslationAt == null
                ? "🟢 Tudo ligado — fale algo no jogo para confirmar"
                : "🟢 Tudo funcionando")
            : "🟠 Falta: " + string.Join(", ", missing);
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
        SyncSystemPromptFromUi();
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
            ? $"✅ Modelo respondeu em {sw.ElapsedMilliseconds}ms: “Hello, how are you?” → “{reply.Translated}”"
            : $"❌ Modelo não respondeu: {reply.Error}. Confira se o llama-server está verde acima.";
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

    private void BtnClearOutput_Click(object sender, RoutedEventArgs e)
    {
        TxtOutput.Clear();
        _llama?.ClearOutput();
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
        menu.Items.Add("Iniciar todos os serviços (llama + proxy)", null,
            (_, _) => Dispatcher.BeginInvoke(new Action(() => { StartLlama(); StartProxy(); })));
        menu.Items.Add("Parar todos os serviços", null,
            (_, _) => Dispatcher.BeginInvoke(new Action(() => { StopLlama(); StopProxy(); })));
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("Gerenciar glossário", null,
            (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Normal,
                new Action(() => BtnGlossary_Click(this, new RoutedEventArgs()))));
        menu.Items.Add("Assistente de ambiente e download", null,
            (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Normal,
                new Action(() => BtnWizard_Click(this, new RoutedEventArgs()))));
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("Sair", null, (_, _) => ExitFromTray());
        _tray.ContextMenuStrip = menu;
    }

    private void HideToTray()
    {
        InitTray();
        if (_tray != null) _tray.Visible = _cfg.MinimizeToTray;
        Hide();
    }

    private void RestoreFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void ExitFromTray()
    {
        _forceExit = true;
        Close();
    }

    private static System.Drawing.Icon CreateTrayIcon()
    {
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
            var sz = g.MeasureString("T", font);
            g.DrawString("T", font, fg, (32 - sz.Width) / 2f, (32 - sz.Height) / 2f);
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
                    customColor: _cfg.CustomChannelColor);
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
        var prefix = string.IsNullOrWhiteSpace(TxtDirectPrefix.Text) ? "[PT]" : TxtDirectPrefix.Text;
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
                customColor: _cfg.CustomChannelColor);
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

    // ==================== llama 重启与内存阈值（v41） ====================

    private void BtnRestartLlama_Click(object sender, RoutedEventArgs e)
    {
        if (_llama == null) return;
        // Stop 最长等 3 秒退出，放后台避免卡 UI；状态经 OnStateChanged 回 UI
        System.Threading.Tasks.Task.Run(() => _llama.Restart("reinício manual"));
    }

    private void TxtLlamaMemLimit_LostFocus(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        if (!int.TryParse(TxtLlamaMemLimit.Text.Trim(), out var mb)) mb = 4096;
        mb = Math.Clamp(mb, 512, 65536);
        TxtLlamaMemLimit.Text = mb.ToString();
        if (mb == _cfg.LlamaMemLimitMB) return;
        _cfg.LlamaMemLimitMB = mb;
        _cfg.Save();
        Log($"Limite de memória do llama definido em {mb} MB (60s acima do limite reinicia sozinho; 10 min de espera após reiniciar)");
    }

    private void ChkLlamaAutoRestart_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        _cfg.LlamaAutoRestart = ChkLlamaAutoRestart.IsChecked == true;
        _cfg.Save();
        Log($"Reinício automático do llama (limite de memória/travamento): {(_cfg.LlamaAutoRestart ? "ligado" : "desligado")}");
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
