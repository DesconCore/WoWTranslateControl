using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using WoWTranslateControl.Core.Hardware;
using WoWTranslateControl.Models;

namespace WoWTranslateControl;

public partial class SetupWizardWindow : Window
{
    private readonly AppConfig _cfg;
    private ModelAdvisor.Recommendation? _recommendation;
    private System.Collections.Generic.List<LlamaBuildInfo>? _builds;
    private CancellationTokenSource? _cts;
    private string? _downloadedModelFile;
    private bool _busy;

    public SetupWizardWindow(AppConfig cfg)
    {
        InitializeComponent();
        _cfg = cfg;
        // 关窗即停：下载中关闭窗口会取消下载并清理 .tmp 残留，
        // 否则后台任务会一直占用文件，且新开的向导无法控制旧下载
        Closing += (_, _) =>
        {
            if (_busy)
            {
                _cts?.Cancel();
                Log("Janela fechada: download parado, arquivos temporários limpos");
            }
        };
        Loaded += async (_, _) => await InitializeAsync().ConfigureAwait(false);
    }

    private async Task InitializeAsync()
    {
        // WMI/子进程探测是阻塞调用，丢线程池避免卡 UI
        var (gpu, ram) = await Task.Run(() =>
            (HardwareDetector.GetGpu(), HardwareDetector.GetRamGb())).ConfigureAwait(false);

        var rec = ModelAdvisor.Recommend(gpu, ram);
        _recommendation = rec;

        await Dispatcher.InvokeAsync(() =>
        {
            TxtHardware.Text = $"GPU: {gpu.Name} (VRAM {(gpu.VramMb > 0 ? gpu.VramMb + "MB" : "desconhecida")}）    " +
                               $"RAM: {ram}GB núcleos lógicos: {HardwareDetector.GetLogicalCores()}";
            TxtAdvice.Text = rec.Summary;
            Log($"Recomendado: build {rec.LlamaAssetContains} + {rec.Model.FileName}");

            CmbModel.ItemsSource = ModelAdvisor.Models;
            CmbModel.SelectedItem = rec.Model;
            TxtStatus.Text = "Detecção concluída";
        });

        await RefreshBuildsAsync().ConfigureAwait(false);
    }

    private async Task RefreshBuildsAsync()
    {
        await Dispatcher.InvokeAsync(() =>
        {
            BtnRefreshBuilds.IsEnabled = false;
            TxtBuildNote.Text = "Buscando a lista de arquivos da Release mais recente do llama.cpp…";
        });
        var (builds, error) = await ModelAdvisor.FetchLlamaBuilds(_cts?.Token ?? CancellationToken.None)
            .ConfigureAwait(false);

        await Dispatcher.InvokeAsync(() =>
        {
            BtnRefreshBuilds.IsEnabled = true;
            // 手动部署支持：已放好 llama-server.exe 的用户无需再下载构建
            if (File.Exists(Path.Combine(LlamaDir, "llama-server.exe")))
            {
                TxtBuildNote.Text = $"✔ {LlamaDir}\\llama-server.exe já existe — llama.cpp pronto, sem precisar baixar de novo; para trocar de versão, escolha um build abaixo e baixe por cima.";
                if (builds.Count > 0)
                {
                    _builds = ModelAdvisor.OrderBuilds(builds, _recommendation!);
                    CmbBuild.ItemsSource = _builds;
                    CmbBuild.SelectedIndex = 0;
                ReportLlamaDirUsage();
                }
                return;
            }
            if (builds.Count == 0)
            {
                TxtBuildNote.Text = string.IsNullOrEmpty(error)
                    ? "Nenhum build Windows nas últimas 30 releases do GitHub (o formato pode ter mudado); baixe o zip manualmente na página de Releases do llama.cpp e extraia na pasta llama (mantenha o llama-server.exe)."
                    : error;
                return;
            }
            _builds = ModelAdvisor.OrderBuilds(builds, _recommendation!);
            CmbBuild.ItemsSource = _builds;
            // 默认选中推荐的第一个
            CmbBuild.SelectedIndex = 0;
            TxtBuildNote.Text = $"{_builds.Count} builds disponíveis. Recomendado: {(_recommendation!.LlamaAssetContains.Contains("cuda") ? "CUDA" : "CPU")}" +
                                "; a versão CUDA também precisa do runtime cudart extraído junto. Se o download estiver lento, baixe o zip manualmente, coloque na pasta llama e clique em “Atualizar” para reconhecer.";
        });
    }

    private void Log(string msg)
    {
        TxtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}\n");
        TxtLog.ScrollToEnd();
    }

    private async void BtnRefreshBuilds_Click(object sender, RoutedEventArgs e)
        => await RefreshBuildsAsync().ConfigureAwait(false);

    private string LlamaDir => _cfg.LlamaDir;

    private async void BtnDownloadBuild_Click(object sender, RoutedEventArgs e)
    {
        if (CmbBuild.SelectedItem is not LlamaBuildInfo build) return;
        var dest = Path.Combine(LlamaDir, build.AssetName);

        // 手动下载支持：zip 已放入 llama 目录 → 跳过下载，直接解压
        if (File.Exists(dest))
        {
            Log($"{build.AssetName} já existe; pulando o download e extraindo direto…");
            ExtractBuildZip(dest);
            return;
        }
        await RunDownload(build.Url, dest, () => ExtractBuildZip(dest)).ConfigureAwait(false);
    }

    /// <summary>解压 llama.cpp / cudart 构建包到 llama 目录（阻塞几秒，UI 线程可接受）。</summary>
    private void ExtractBuildZip(string zipPath)
    {
        Log($"Extraindo {Path.GetFileName(zipPath)} para {LlamaDir} …");
        try
        {
            // 后台线程解压（数秒），完成后回 UI 报告
            Task.Run(() => System.IO.Compression.ZipFile.ExtractToDirectory(
                zipPath, LlamaDir, overwriteFiles: true)).GetAwaiter().GetResult();
            TxtStatus.Text = "Build do llama.cpp extraído";
            Log($"Extração concluída: {LlamaDir}\\llama-server.exe deve estar pronto; volte à janela principal para iniciar o llama-server");
            try { System.IO.File.Delete(zipPath); } catch { }
            TxtStatus.Text = "Build do llama.cpp extraído (instalador apagado para liberar espaço)";
            ReportLlamaDirUsage();
        }
        catch (Exception ex)
        {
            TxtStatus.Text = "Extração automática falhou; extraia manualmente";
            Log($"Extração automática falhou: {ex.Message}. Extraia {zipPath} manualmente para {LlamaDir} (mantenha o llama-server.exe)");
        }
    }

    private async void BtnDownloadModel_Click(object sender, RoutedEventArgs e)
    {
        if (CmbModel.SelectedItem is not ModelInfo model) return;
        var dest = Path.Combine(LlamaDir, model.FileName);
        if (File.Exists(dest))
        {
            Log($"Modelo já existe: {dest}; pulando o download (também dá para baixar o gguf manualmente para esse caminho)");
            _downloadedModelFile = model.FileName;
            BtnApplyModel.IsEnabled = true;
            TxtStatus.Text = "Modelo pronto; clique em “Usar este modelo” para gravar na configuração";
            return;
        }
        await RunDownload(model.Url, dest, () =>
        {
            _downloadedModelFile = model.FileName;
            BtnApplyModel.IsEnabled = true;
            TxtStatus.Text = "Download do modelo concluído; clique em “Usar este modelo” para gravar na configuração";
            Log("Download do modelo concluído");
            ReportLlamaDirUsage();
        }).ConfigureAwait(false);
    }

    private async Task RunDownload(string url, string dest, Action onDone)
    {
        SetBusy(true);
        try { Directory.CreateDirectory(LlamaDir); } catch { }
        _cts = new CancellationTokenSource();
        // 先写 .tmp，完成后原子改名——半截文件永远是 .tmp，取消/失败时整只清理
        var tmp = dest + ".tmp";
        Progress<(long received, long total)> progress = new(t =>
        {
            var pct = t.total > 0 ? t.received * 100.0 / t.total : 0;
            Progress.Value = pct;
            TxtStatus.Text = t.total > 0
                ? $"{Path.GetFileName(dest)}  {t.received / 1048576.0:F0}/{t.total / 1048576.0:F0} MB（{pct:F1}%）"
                : $"{Path.GetFileName(dest)}  {t.received / 1048576.0:F0} MB";
        });
        try
        {
            Log($"Iniciando download: {url}");
            TxtStatus.Text = $"Baixando: {Path.GetFileName(dest)}";
            // 不带 ConfigureAwait(false)：下载完成后回到 UI 线程，
            // 使 catch/finally 里的 UI 操作与 onDone 回调线程安全
            //（v25 崩溃根因：threadpool 续体上调 SetBusy/Progress 抛跨线程异常）
            await Downloader.DownloadAsync(url, tmp, progress, _cts.Token);
            if (File.Exists(dest)) File.Delete(dest);
            File.Move(tmp, dest);
            onDone();
        }
        catch (OperationCanceledException)
        {
            TryDeletePartial(tmp);
            Log("Download parado; temporários incompletos limpos (arquivo original intacto)");
            TxtStatus.Text = "Download parado";
        }
        catch (Exception ex)
        {
            TryDeletePartial(tmp);
            Log($"Download falhou: {ex.Message} (temporários incompletos limpos)");
            Log($"Dá para baixar manualmente (endereço na linha “Iniciando download” acima), colocar em {Path.GetDirectoryName(dest)} e tentar de novo: " +
                "com o zip do llama.cpp no lugar, baixar o mesmo arquivo no assistente dispara a extração automática, ou extraia você mesmo na pasta llama; " +
                "o gguf do modelo no lugar já conta como pronto.");
            TxtStatus.Text = "Download falhou (veja o log)";
        }
        finally
        {
            SetBusy(false);
            Progress.Value = 0;
        }
    }

    /// <summary>清理未完成的下载残留（.tmp 半截文件）。成品 dest 不动——保留上一次的好文件。</summary>
    private void TryDeletePartial(string tmp)
    {
        try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
    }

    private void BtnCancelDownload_Click(object sender, RoutedEventArgs e)
    {
        if (_cts == null) return;
        _cts.Cancel();
        Log("Parando o download…");
        BtnCancelDownload.IsEnabled = false;
    }

    // ==================== llama 目录大文件检测 / 清理 ====================

    private sealed record LargeFile(string Name, long Size, string Kind, bool Reclaimable);

    /// <summary>扫描 llama 目录中 >50MB 的文件并分类：程序 / 使用中模型 / 冗余项。</summary>
    private System.Collections.Generic.List<LargeFile> ScanLlamaDir()
    {
        var list = new System.Collections.Generic.List<LargeFile>();
        try
        {
            var dir = new DirectoryInfo(LlamaDir);
            if (!dir.Exists) return list;
            foreach (var f in dir.GetFiles())
            {
                if (f.Length < 50L * 1024 * 1024) continue;
                string kind;
                var reclaimable = false;
                if (string.Equals(f.Name, "llama-server.exe", StringComparison.OrdinalIgnoreCase))
                    kind = "Programa";
                else if (string.Equals(f.Name, _cfg.ModelFile, StringComparison.OrdinalIgnoreCase))
                    kind = "Modelo em uso";
                else if (f.Name.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase))
                { kind = "Modelo sem uso"; reclaimable = true; }
                else if (f.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                { kind = "Instalador antigo"; reclaimable = true; }
                else if (f.Name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                { kind = "Temporário residual"; reclaimable = true; }
                else kind = "Outro arquivo grande";
                list.Add(new LargeFile(f.Name, f.Length, kind, reclaimable));
            }
        }
        catch { }
        return list;
    }

    private void ReportLlamaDirUsage()
    {
        var items = ScanLlamaDir();
        if (items.Count == 0) return;
        Log("Arquivos grandes na pasta llama (>50MB):");
        foreach (var it in items)
            Log($"  [{it.Kind}] {it.Name}  {it.Size / 1048576.0:F0} MB" +
                (it.Reclaimable ? " ← redundante, pode limpar" : ""));
        var reclaim = items.Where(i => i.Reclaimable).Sum(i => i.Size);
        if (reclaim > 0)
            Log($" Total liberável: {reclaim / 1048576.0:F0} MB — clique em “Limpar arquivos grandes sem uso”");
    }

    private void BtnCleanLlamaDir_Click(object sender, RoutedEventArgs e)
    {
        var targets = ScanLlamaDir().Where(i => i.Reclaimable).ToList();
        if (targets.Count == 0)
        {
            Log("Sem arquivos grandes redundantes para limpar na pasta llama");
            TxtStatus.Text = "Nada redundante para limpar";
            return;
        }
        var bs = Convert.ToChar(92);
        var msg = "Estes arquivos serão apagados (o modelo em uso e o llama-server.exe não são tocados):" + bs.ToString() + "n" + bs.ToString() + "n" +
                  string.Join(bs.ToString() + "n", targets.Select(t => $"[{t.Kind}] {t.Name}  {t.Size / 1048576.0:F0} MB")) +
                  bs + 'n' + bs + $"Total liberável: {targets.Sum(t => t.Size) / 1048576.0:F0} MB. Confirmar exclusão?";
        if (MessageBox.Show(msg, "Confirmar limpeza", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;
        var freed = 0L;
        var failed = 0;
        foreach (var t in targets)
        {
            try
            {
                System.IO.File.Delete(Path.Combine(LlamaDir, t.Name));
                freed += t.Size;
            }
            catch (Exception ex)
            {
                failed++;
                Log($"Falha ao apagar [{t.Name}]: {ex.Message} (arquivo pode estar em uso)");
            }
        }
        Log($"Limpeza concluída: {targets.Count - failed} arquivos apagados, {freed / 1048576.0:F0} MB liberados" +
            (failed > 0 ? $"; {failed} exclusões falharam (veja o log)" : ""));
        TxtStatus.Text = $"Limpeza concluída, {freed / 1048576.0:F0} MB liberados";
        ReportLlamaDirUsage();
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        BtnDownloadBuild.IsEnabled = !busy;
        BtnDownloadModel.IsEnabled = !busy;
        BtnRefreshBuilds.IsEnabled = !busy;
        BtnCancelDownload.IsEnabled = busy;
    }

    private void BtnApplyModel_Click(object sender, RoutedEventArgs e)
    {
        if (_downloadedModelFile == null) return;
        _cfg.LlamaDir = LlamaDir;
        _cfg.ModelFile = _downloadedModelFile;
        _cfg.Save();
        Log($"Gravado na configuração: pasta llama {LlamaDir}, modelo {_downloadedModelFile}. Vale ao reiniciar o llama-server.");
        TxtStatus.Text = "Configuração aplicada (vale ao reiniciar o llama-server)";
    }
}
