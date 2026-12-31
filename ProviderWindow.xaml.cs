using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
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
            TxtName.Text = TxtEndpoint.Text = TxtApiKey.Text = TxtModel.Text = "";
            return;
        }
        TxtName.Text = p.Name;
        TxtEndpoint.Text = p.Endpoint;
        TxtApiKey.Text = p.ApiKey;
        TxtModel.Text = p.Model;
        TxtGoogleSl.Text = p.GoogleSl;
        TxtGoogleTl.Text = p.GoogleTl;
        UpdateFormVisibility();
    }

    private void UpdateFormVisibility()
    {
        // 类型由条目决定（谷歌免费/免费 API 为内置预设，自定义添加恒为 OpenAI 兼容），不可改
        var google = Selected?.Type == "google";
        TxtType.Text = google ? "Google Tradutor (grátis)" : "Compatível com OpenAI";
        PnlOpenAi.Visibility = google ? Visibility.Collapsed : Visibility.Visible;
        PnlGoogle.Visibility = google ? Visibility.Visible : Visibility.Collapsed;
    }

    private void BtnAdd_Click(object sender, RoutedEventArgs e)
    {
        // 自定义添加恒为 OpenAI 兼容；谷歌免费/免费 API 是内置预设，不提供手工创建
        var entry = new ProviderEntry { Name = "Novo serviço compatível com OpenAI", Type = "openai" };
        _cfg.Providers.Add(entry);
        Saved = true;
        ReloadList();
        LstProviders.SelectedItem = entry;
        TxtName.SelectAll();
        TxtName.Focus();
        TxtHint.Text = "Adicionado; preencha o formulário e clique em “Salvar alterações”";
    }

    private void BtnAddFreeApi_Click(object sender, RoutedEventArgs e)
    {
        var existing = _cfg.Providers.FirstOrDefault(p =>
            string.Equals(p.Endpoint, ProviderEntry.FreeApiEndpoint, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
        {
            LstProviders.SelectedItem = existing;
            TxtHint.Text = "A API grátis já está na lista (tipo compatível com OpenAI, não é o Google Tradutor)";
            return;
        }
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
        p.Endpoint = TxtEndpoint.Text.Trim();
        p.ApiKey = TxtApiKey.Text.Trim();
        p.Model = TxtModel.Text.Trim();
        p.GoogleSl = string.IsNullOrWhiteSpace(TxtGoogleSl.Text) ? "auto" : TxtGoogleSl.Text.Trim();
        p.GoogleTl = string.IsNullOrWhiteSpace(TxtGoogleTl.Text) ? "pt-BR" : TxtGoogleTl.Text.Trim();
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
