using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using WoWTranslateControl.Core.Providers;
using WoWTranslateControl.Models;

namespace WoWTranslateControl;

/// <summary>
/// 翻译服务管理对话框（v50 Provider 添加模式）：增删改 Providers 列表。
/// 条目直接编辑 AppConfig.Providers 内存对象，「保存并关闭」后由调用方重新加载下拉。
/// </summary>
public partial class ProviderWindow : Window
{
    private readonly AppConfig _cfg;

    /// <summary>列表内容是否有改动（调用方据此重新加载下拉）。</summary>
    public bool Saved { get; private set; }

    public ProviderWindow(AppConfig cfg)
    {
        InitializeComponent();
        // Mesmo icone de traducao da janela principal.
        try
        {
            Icon = System.Windows.Media.Imaging.BitmapFrame.Create(
                new Uri(System.IO.Path.Combine(AppContext.BaseDirectory, "assets", "app.ico")));
        }
        catch { /* icone ausente nao afeta a janela */ }
        // Nunca abrir maior que a área útil da tela (escala alta/tela baixa
        // escondia os botões de baixo): o conteúdo rola, o rodapé fica fixo.
        var work = SystemParameters.WorkArea;
        if (Width > work.Width) Width = Math.Max(MinWidth, work.Width);
        if (Height > work.Height) Height = Math.Max(MinHeight, work.Height);
        _cfg = cfg;
        Core.UiLocalizer.Apply(this, cfg.UiLanguage);
        ReloadList();
        if (LstProviders.Items.Count > 0)
            LstProviders.SelectedIndex = 0;
        UpdateFormVisibility();
    }

    private void ReloadList()
    {
        LstProviders.ItemsSource = null;
        LstProviders.ItemsSource = _cfg.Providers;
    }

    private ProviderEntry? Selected => LstProviders.SelectedItem as ProviderEntry;

    private void LstProviders_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => LoadEntryToForm();

    private void LoadEntryToForm()
    {
        var p = Selected;
        TxtEditingName.Text = p?.Name ?? "(nenhum selecionado)";
        if (p == null)
        {
            TxtName.Text = TxtDeepLKey.Text = TxtContactEmail.Text = TxtLibreUrl.Text = TxtLibreKey.Text = "";
            UpdateFormVisibility();
            return;
        }
        TxtName.Text = p.Name;
        TxtDeepLKey.Text = p.Type == "deepl" ? p.ApiKey : "";
        TxtContactEmail.Text = p.Type == "mymemory" ? p.ContactEmail : "";
        TxtLibreUrl.Text = p.Type == "libretranslate" ? p.BaseUrl : "";
        TxtLibreKey.Text = p.Type == "libretranslate" ? p.ApiKey : "";
        TxtDeepLTest.Text = "";
        TxtMyMemoryTest.Text = "";
        TxtLibreTest.Text = "";
        UpdateFormVisibility();
    }

    private void UpdateFormVisibility()
    {
        var isDeepL = Selected?.Type == "deepl";
        var isMyMemory = Selected?.Type == "mymemory";
        var isLibre = Selected?.Type == "libretranslate";
        TxtType.Text = isDeepL ? "DeepL (API oficial)"
            : isLibre ? "LibreTranslate (local, gratuito)"
            : "MyMemory (gratuito, sem chave)";
        PnlDeepL.Visibility = isDeepL ? Visibility.Visible : Visibility.Collapsed;
        PnlMyMemory.Visibility = isMyMemory ? Visibility.Visible : Visibility.Collapsed;
        PnlLibre.Visibility = isLibre ? Visibility.Visible : Visibility.Collapsed;
        TxtDeepLPlan.Text = isDeepL ? DeepLProvider.PlanLabel(TxtDeepLKey.Text) : "";
        TxtMyMemoryQuota.Text = isMyMemory ? MyMemoryProvider.QuotaLabel(TxtContactEmail.Text) : "";
    }

    private void BtnAddDeepL_Click(object sender, RoutedEventArgs e)
    {
        var entry = new ProviderEntry { Name = "DeepL", Type = "deepl" };
        _cfg.Providers.Add(entry);
        Saved = true;
        ReloadList();
        LstProviders.SelectedItem = entry;
        TxtDeepLKey.Focus();
        TxtHint.Text = "DeepL adicionado; cole sua chave de API e clique em \u201cSalvar alterações\u201d";
    }

    private void BtnAddMyMemory_Click(object sender, RoutedEventArgs e)
    {
        var entry = new ProviderEntry { Name = "MyMemory", Type = "mymemory" };
        _cfg.Providers.Add(entry);
        Saved = true;
        ReloadList();
        LstProviders.SelectedItem = entry;
        TxtContactEmail.Focus();
        TxtHint.Text = "MyMemory adicionado; e-mail é opcional (cota maior), clique em \u201cSalvar alterações\u201d";
    }

    private void BtnAddLibre_Click(object sender, RoutedEventArgs e)
    {
        var entry = new ProviderEntry { Name = "LibreTranslate", Type = "libretranslate" };
        _cfg.Providers.Add(entry);
        Saved = true;
        ReloadList();
        LstProviders.SelectedItem = entry;
        TxtLibreUrl.Focus();
        TxtHint.Text = "LibreTranslate adicionado; confira a URL do servidor local e clique em \u201cSalvar alterações\u201d";
    }

    private void BtnDownloadLibre_Click(object sender, RoutedEventArgs e)
    {
        // Abre a pagina oficial de instalacao: o servidor local nao vem
        // com o programa, precisa ser baixado/instalado a parte.
        const string url = "https://docs.libretranslate.com/guides/installation/";
        try
        {
            System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch
        {
            TxtLibreTest.Text = "Abra no navegador: " + url;
        }
    }

    private async void BtnTestLibre_Click(object sender, RoutedEventArgs e)
    {
        BtnTestLibre.IsEnabled = false;
        TxtLibreTest.Text = "Testando o LibreTranslate local…";
        try
        {
            TxtLibreTest.Text = await LibreTranslateProvider.TestAsync(
                TxtLibreUrl.Text, TxtLibreKey.Text, _cfg.ProviderTimeoutSec,
                _cfg.ServerLanguage, _cfg.MyLanguage);
        }
        finally { BtnTestLibre.IsEnabled = true; }
    }

    private async void BtnTestMyMemory_Click(object sender, RoutedEventArgs e)
    {
        BtnTestMyMemory.IsEnabled = false;
        TxtMyMemoryTest.Text = "Testando o MyMemory…";
        try
        {
            TxtMyMemoryTest.Text = await MyMemoryProvider.TestAsync(
                TxtContactEmail.Text, _cfg.ProviderTimeoutSec,
                _cfg.ServerLanguage, _cfg.MyLanguage);
            TxtMyMemoryQuota.Text = MyMemoryProvider.QuotaLabel(TxtContactEmail.Text);
        }
        finally { BtnTestMyMemory.IsEnabled = true; }
    }

    private async void BtnTestDeepL_Click(object sender, RoutedEventArgs e)
    {
        BtnTestDeepL.IsEnabled = false;
        TxtDeepLTest.Text = "Testando a chave no DeepL…";
        try
        {
            TxtDeepLTest.Text = await DeepLProvider.TestKeyAsync(
                TxtDeepLKey.Text, _cfg.ProviderTimeoutSec,
                _cfg.ServerLanguage, _cfg.MyLanguage);
            TxtDeepLPlan.Text = DeepLProvider.PlanLabel(TxtDeepLKey.Text);
        }
        finally { BtnTestDeepL.IsEnabled = true; }
    }

    private void BtnDelete_Click(object sender, RoutedEventArgs e)
    {
        var p = Selected;
        if (p == null) return;
        if (MessageBox.Show(this, $"Excluir o serviço “{p.Name}”?", "Confirmar exclusão",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;
        _cfg.Providers.Remove(p);
        Saved = true;
        ReloadList();
        LoadEntryToForm();
        TxtHint.Text = "Excluído";
    }

    private void BtnSaveEntry_Click(object sender, RoutedEventArgs e)
    {
        var p = Selected;
        if (p == null)
        {
            MessageBox.Show(this, "Selecione um serviço na lista acima (ou clique em “Adicionar…”).",
                "Aviso", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var name = TxtName.Text.Trim();
        if (name.Length == 0)
        {
            MessageBox.Show(this, "O nome não pode ficar vazio.", "Aviso", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        p.Name = name;
        if (p.Type == "mymemory")
        {
            var email = TxtContactEmail.Text.Trim();
            if (email.Length > 0 && !MyMemoryProvider.IsValidEmail(email))
            {
                MessageBox.Show(this, "E-mail de contato inválido. Corrija ou deixe vazio (cota de 5.000 caracteres/dia).",
                    "Aviso", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            p.ContactEmail = email;
            p.ApiKey = "";
            TxtHint.Text = email.Length == 0
                ? "Salvo sem e-mail: cota de 5.000 caracteres/dia"
                : "Salvo com e-mail: cota de 50.000 caracteres/dia";
        }
        else if (p.Type == "libretranslate")
        {
            p.BaseUrl = LibreTranslateProvider.NormalizeUrl(TxtLibreUrl.Text);
            TxtLibreUrl.Text = p.BaseUrl;
            p.ApiKey = TxtLibreKey.Text.Trim();
            p.ContactEmail = "";
            TxtHint.Text = "Salvo: LibreTranslate em " + p.BaseUrl;
        }
        else if (p.Type == "deepl")
        {
            p.ApiKey = TxtDeepLKey.Text.Trim();
            if (p.ApiKey.Length == 0)
                TxtHint.Text = "Salvo sem chave: o DeepL não traduz até colar a chave (MyMemory assume)";
        }
        Saved = true;
        ReloadList();
        LstProviders.SelectedItem = p;
        TxtEditingName.Text = p.Name;
        TxtHint.Text = "Salvo";
    }

    private void BtnOk_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }
}
