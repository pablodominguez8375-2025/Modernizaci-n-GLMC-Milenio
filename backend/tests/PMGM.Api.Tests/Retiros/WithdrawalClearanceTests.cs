using PMGM.Api.Modules.Membership;
using Xunit;

namespace PMGM.Api.Tests.Retiros;

public sealed class WithdrawalClearanceTests
{
    [Fact]
    public void Al_dia_no_genera_pendientes()
    {
        Assert.True(WithdrawalClearance.TreasuryItem(0).Ok);
        Assert.True(WithdrawalClearance.HospitalariaItem(0).Ok);
        Assert.True(WithdrawalClearance.LibraryItem(0, 0, 0).Ok);
    }

    [Fact]
    public void Tesoreria_y_hospitalaria_informan_cantidades()
    {
        Assert.Equal("Tiene 1 mes de cuota vencida.", WithdrawalClearance.TreasuryItem(1).Summary);
        Assert.Equal("Tiene 3 meses de cuota vencida.", WithdrawalClearance.TreasuryItem(3).Summary);
        Assert.Equal("Tiene 2 reposiciones pendientes.", WithdrawalClearance.HospitalariaItem(2).Summary);
    }

    [Fact]
    public void Biblioteca_informa_prestamos_atrasos_y_apartados_sin_decir_titulos()
    {
        var item = WithdrawalClearance.LibraryItem(2, 1, 1);
        Assert.False(item.Ok);
        Assert.Equal("Tiene 2 libros en préstamo, 1 está atrasado, 1 libro apartado sin retirar.", item.Summary);
    }
}
