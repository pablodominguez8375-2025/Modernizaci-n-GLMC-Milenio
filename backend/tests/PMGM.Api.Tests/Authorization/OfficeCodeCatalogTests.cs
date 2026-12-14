using PMGM.Api.Modules.Bootstrap;
using Xunit;

namespace PMGM.Api.Tests.Authorization;

public sealed class OfficeCodeCatalogTests
{
    [Theory]
    [InlineData("worshipful_master", "venerable_maestro")]
    [InlineData("venerable_master", "venerable_maestro")]
    [InlineData("first_warden", "primer_vigilante")]
    [InlineData("hospitalaria", "hospitalario")]
    [InlineData("grand_master", "gran_maestro")]
    [InlineData("internal_affairs", "regimen_interior")]
    public void Los_alias_historicos_se_normalizan_al_codigo_canonico(string alias, string canonical)
        => Assert.Equal(canonical, OfficeCodeCatalog.Canonicalize(alias));

    [Fact]
    public void El_catalogo_canonico_no_contiene_identificadores_ingleses()
    {
        Assert.DoesNotContain(BootstrapCodes.AllOffices, x => x.Code.Contains("worshipful", StringComparison.Ordinal));
        Assert.DoesNotContain(BootstrapCodes.AllOffices, x => x.Code.Contains("warden", StringComparison.Ordinal));
        Assert.DoesNotContain(BootstrapCodes.AllOffices, x => x.Code.Contains("grand_", StringComparison.Ordinal));
    }
}
