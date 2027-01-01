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
}
