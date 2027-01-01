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
        _cfg = cfg;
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
            TxtName.Text = TxtEndpoint.Text = TxtApiKey.Text = TxtModel.Text = TxtDeepLKey.Text = TxtContactEmail.Text = "";
            UpdateFormVisibility();
            return;
        }
        TxtName.Text = p.Name;
        TxtEndpoint.Text = p.Endpoint;
        TxtApiKey.Text = p.ApiKey;
        TxtModel.Text = p.Model;
        TxtDeepLKey.Text = p.Type == "deepl" ? p.ApiKey : "";
        TxtContactEmail.Text = p.Type == "mymemory" ? p.ContactEmail : "";
        TxtDeepLTest.Text = "";
        TxtMyMemoryTest.Text = "";
        UpdateFormVisibility();
    }

    private void UpdateFormVisibility()
    {
        var isDeepL = Selected?.Type == "deepl";
        var isMyMemory = Selected?.Type == "mymemory";
        TxtType.Text = isDeepL ? "DeepL (API oficial)"
            : isMyMemory ? "MyMemory (gratuito, sem chave)" : "Compatível com OpenAI";
        PnlOpenAi.Visibility = (isDeepL || isMyMemory) ? Visibility.Collapsed : Visibility.Visible;
        PnlDeepL.Visibility = isDeepL ? Visibility.Visible : Visibility.Collapsed;
        PnlMyMemory.Visibility = isMyMemory ? Visibility.Visible : Visibility.Collapsed;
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

    private async void BtnTestMyMemory_Click(object sender, RoutedEventArgs e)
    {
        BtnTestMyMemory.IsEnabled = false;
        TxtMyMemoryTest.Text = "Testando o MyMemory…";
        try
        {
            TxtMyMemoryTest.Text = await MyMemoryProvider.TestAsync(
                TxtContactEmail.Text, _cfg.UpstreamTimeoutSec);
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
                TxtDeepLKey.Text, _cfg.UpstreamTimeoutSec);
            TxtDeepLPlan.Text = DeepLProvider.PlanLabel(TxtDeepLKey.Text);
        }
        finally { BtnTestDeepL.IsEnabled = true; }
    }

    private void BtnAdd_Click(object sender, RoutedEventArgs e)
    {
        var entry = new ProviderEntry { Name = "Novo serviço compatível com OpenAI", Type = "openai" };
        _cfg.Providers.Add(entry);
        Saved = true;
        ReloadList();
        LstProviders.SelectedItem = entry;
        TxtName.SelectAll();
        TxtName.Focus();
        TxtHint.Text = "Adicionado; preencha o formulário e clique em “Salvar alterações”";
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
        if (p.Type == "openai" && !TxtEndpoint.Text.Trim().StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, "O endereço da API precisa ser a URL completa (com /v1/chat/completions).",
                "Aviso", MessageBoxButton.OK, MessageBoxImage.Warning);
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
            p.ApiKey = ""; p.Endpoint = ""; p.Model = "";
            TxtHint.Text = email.Length == 0
                ? "Salvo sem e-mail: cota de 5.000 caracteres/dia"
                : "Salvo com e-mail: cota de 50.000 caracteres/dia";
        }
        else if (p.Type == "deepl")
        {
            p.ApiKey = TxtDeepLKey.Text.Trim();
            p.Endpoint = ""; // endpoint automático pela chave (:fx = Free)
            p.Model = "";
            if (p.ApiKey.Length == 0)
                TxtHint.Text = "Salvo sem chave: o DeepL não traduz até colar a chave (llama local assume)";
        }
        else
        {
            p.Endpoint = TxtEndpoint.Text.Trim();
            p.ApiKey = TxtApiKey.Text.Trim();
            p.Model = TxtModel.Text.Trim();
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
