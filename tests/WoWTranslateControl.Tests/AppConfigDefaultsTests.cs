using WoWTranslateControl.Models;
using Xunit;

namespace WoWTranslateControl.Tests;

public class AppConfigDefaultsTests
{
    [Fact]
    public void PadroesSemIA()
    {
        var cfg = new AppConfig();
        Assert.Equal(8080, cfg.ListenPort);
        Assert.True(cfg.ProxyAutoStart);
        Assert.Equal(30, cfg.ProviderTimeoutSec);
    }

    [Fact]
    public void IdiomasPadraoInglesPortugues()
    {
        var cfg = new AppConfig();
        cfg.NormalizeLanguages();
        Assert.Equal("en-US", cfg.ServerLanguage);
        Assert.Equal("pt-BR", cfg.MyLanguage);
        Assert.Equal("[PT]", cfg.DirectDisplayPrefix);
    }

    [Fact]
    public void IdiomasInvalidosVoltamAoPadrao()
    {
        var cfg = new AppConfig { ServerLanguage = "xx", MyLanguage = "" };
        cfg.NormalizeLanguages();
        Assert.Equal("en-US", cfg.ServerLanguage);
        Assert.Equal("pt-BR", cfg.MyLanguage);
    }

    [Fact]
    public void IdiomaDoProgramaSoPortuguesOuIngles()
    {
        var cfg = new AppConfig();
        cfg.NormalizeLanguages();
        Assert.Equal("pt-BR", cfg.UiLanguage);
        cfg.UiLanguage = "en";
        cfg.NormalizeLanguages();
        Assert.Equal("en-US", cfg.UiLanguage);
        cfg.UiLanguage = "es-ES";
        cfg.NormalizeLanguages();
        Assert.Equal("pt-BR", cfg.UiLanguage);
    }

    [Fact]
    public void CodigosDeepLEMyMemory()
    {
        var es = LanguageCatalog.Find("es")!;
        Assert.Equal("es-ES", es.Code);
        Assert.Equal("ES", es.DeepLSource);
        Assert.Equal("es-ES", es.MyMemoryCode);
        Assert.Equal("ES-419", LanguageCatalog.Find("es-MX")!.DeepLTarget);
        Assert.Equal("EN-GB", LanguageCatalog.Find("en-GB")!.DeepLTarget);
        var zh = LanguageCatalog.Find("zh-CN")!;
        Assert.Equal("ZH", zh.DeepLSource);
        Assert.Equal("ZH-HANS", zh.DeepLTarget);
        Assert.Equal("zh-CN", zh.MyMemoryCode);
        Assert.Equal("ZH-HANT", LanguageCatalog.Find("zh-TW")!.DeepLTarget);
        Assert.Null(LanguageCatalog.Find("ja"));
        Assert.Null(LanguageCatalog.Find("nl"));
        Assert.Equal(12, LanguageCatalog.All.Count);
    }
}
