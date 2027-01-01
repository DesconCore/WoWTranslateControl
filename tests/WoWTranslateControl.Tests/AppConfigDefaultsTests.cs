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
        Assert.Equal("en", cfg.ServerLanguage);
        Assert.Equal("pt-BR", cfg.MyLanguage);
        Assert.Equal("[PT]", cfg.DirectDisplayPrefix);
    }

    [Fact]
    public void IdiomasInvalidosVoltamAoPadrao()
    {
        var cfg = new AppConfig { ServerLanguage = "xx", MyLanguage = "" };
        cfg.NormalizeLanguages();
        Assert.Equal("en", cfg.ServerLanguage);
        Assert.Equal("pt-BR", cfg.MyLanguage);
    }

    [Fact]
    public void CodigosDeepLEMyMemory()
    {
        var es = LanguageCatalog.Find("es")!;
        Assert.Equal("ES", es.DeepLSource);
        Assert.Equal("es", es.MyMemoryCode);
        var zh = LanguageCatalog.Find("zh-CN")!;
        Assert.Equal("ZH", zh.DeepLSource);
        Assert.Equal("ZH-HANS", zh.DeepLTarget);
        Assert.Equal("zh-CN", zh.MyMemoryCode);
    }
}
