using PMGM.Api.Modules.Notifications;
using PMGM.Api.Modules.PhysicalLibrary;
using Xunit;

namespace PMGM.Api.Tests.PhysicalLibrary;

public sealed class PhysicalLoanMailTests
{
    [Theory]
    [InlineData("hermano@example.invalid", "hermano@example.invalid")]
    [InlineData("  hermano@example.invalid  ", "hermano@example.invalid")]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("sin-arroba", null)]
    [InlineData("a@b@c", null)]
    [InlineData("con espacio@example.invalid", null)]
    public void CleanEmail_acepta_solo_un_correo_usable(string? value, string? expected)
        => Assert.Equal(expected, PhysicalLoanMail.CleanEmail(value));

    [Fact]
    public void Compose_agrega_firma_institucional_y_aviso_automatico()
    {
        var body = PhysicalLoanMail.Compose("Q:.H:., el libro «El simbolismo» debe devolverse el 5 de enero.");
        Assert.StartsWith("Q:.H:., el libro", body);
        Assert.Contains("Biblioteca física de nuestra Orden", body);
        Assert.Contains("aviso automático", body);
    }

    [Fact]
    public void Un_envio_exitoso_queda_entregado()
        => Assert.Equal(NotificationCodes.DeliveryStatus.Delivered, PhysicalLoanMail.StatusAfter(true, 1));

    [Fact]
    public void Un_fallo_se_reintenta_y_al_quinto_intento_queda_en_cola_muerta()
    {
        for (var attempt = 1; attempt < PhysicalLoanMail.MaxAttempts; attempt++)
            Assert.Equal(NotificationCodes.DeliveryStatus.Failed, PhysicalLoanMail.StatusAfter(false, attempt));
        Assert.Equal(NotificationCodes.DeliveryStatus.DeadLetter, PhysicalLoanMail.StatusAfter(false, PhysicalLoanMail.MaxAttempts));
    }

    [Fact]
    public void La_espera_crece_de_15_a_60_minutos()
    {
        Assert.Equal(TimeSpan.FromMinutes(15), PhysicalLoanMail.RetryDelay(1));
        Assert.Equal(TimeSpan.FromMinutes(45), PhysicalLoanMail.RetryDelay(3));
        Assert.Equal(TimeSpan.FromMinutes(60), PhysicalLoanMail.RetryDelay(9));
    }
}
