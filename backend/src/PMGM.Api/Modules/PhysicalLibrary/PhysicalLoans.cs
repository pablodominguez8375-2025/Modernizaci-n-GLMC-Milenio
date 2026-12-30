namespace PMGM.Api.Modules.PhysicalLibrary;

public static class PhysicalLoanStatus
{
    /// <summary>Pedido del Hermano: aún sin ejemplar asignado.</summary>
    public const string Requested = "requested";
    /// <summary>Apartado: un ejemplar lo espera hasta <see cref="PhysicalBookLoan.PickupBy"/>.</summary>
    public const string Ready = "ready";
    public const string Active = "active";
    public const string Returned = "returned";
    public const string Cancelled = "cancelled";
}

/// <summary>Pedido y préstamo de un libro. La identidad del Hermano solo la ven él mismo y el Bibliotecario.</summary>
public sealed class PhysicalBookLoan
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid MemberId { get; init; }
    public Guid BookId { get; init; }
    public PhysicalBook Book { get; init; } = null!;
    /// <summary>Biblioteca física donde se retira y se devuelve.</summary>
    public Guid PlaceId { get; set; }
    public PhysicalLibraryPlace Place { get; set; } = null!;
    public Guid? CopyId { get; set; }
    public PhysicalBookCopy? Copy { get; set; }
    public required string Status { get; set; }
    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;
    public DateOnly? PickupBy { get; set; }
    public DateOnly? LoanedOn { get; set; }
    public DateOnly? DueOn { get; set; }
    public DateOnly? ReturnedOn { get; set; }
    public int Renewals { get; set; }
    /// <summary>member | librarian | expired: quién o qué anuló el pedido.</summary>
    public string? CancelledBy { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? UpdatedBySubject { get; set; }
}

/// <summary>Parámetros de préstamo que cambia el Bibliotecario (Sponsor, 30-12-2026). Una sola fila; sin fila rigen estos valores iniciales.</summary>
public sealed class PhysicalLoanSettings
{
    public const int SingletonId = 1;
    public int Id { get; init; } = SingletonId;
    public int LoanDays { get; set; } = 30;
    public int RenewalDays { get; set; } = 15;
    public int MaxRenewals { get; set; } = 1;
    public int MaxLoans { get; set; } = 2;
    public int NoticeDaysBefore { get; set; } = 3;
    public int HoldDays { get; set; } = 7;
    /// <summary>Quien tiene un libro atrasado no puede pedir ni llevar otro hasta devolverlo.</summary>
    public bool BlockWhenOverdue { get; set; } = true;
    /// <summary>Además de la bandeja, los avisos de préstamo salen por correo si el Hermano tiene uno registrado y el correo del sistema está configurado.</summary>
    public bool EmailNotices { get; set; } = true;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? UpdatedBySubject { get; set; }
}

public sealed record LoanSettingsRequest(int LoanDays, int RenewalDays, int MaxRenewals, int MaxLoans, int NoticeDaysBefore, int HoldDays, bool BlockWhenOverdue, bool EmailNotices = true);
public sealed record BookRequestRequest(Guid BookId, Guid PlaceId);
public sealed record LendRequest(Guid MemberId, string? Label);
public sealed record HoldRequest(string? Label);
public sealed record ReturnRequest(string? Condition);

public static class PhysicalLoanRules
{
    public static string? Validate(LoanSettingsRequest r)
    {
        if (r.LoanDays is < 1 or > 180) return "Los días de préstamo deben estar entre 1 y 180.";
        if (r.RenewalDays is < 1 or > 90) return "Los días de cada renovación deben estar entre 1 y 90.";
        if (r.MaxRenewals is < 0 or > 10) return "Las renovaciones deben estar entre 0 y 10.";
        if (r.MaxLoans is < 1 or > 20) return "La cantidad de libros por Hermano debe estar entre 1 y 20.";
        if (r.NoticeDaysBefore is < 1 or > 15) return "El aviso previo debe estar entre 1 y 15 días.";
        if (r.HoldDays is < 1 or > 30) return "Los días para retirar un libro apartado deben estar entre 1 y 30.";
        return null;
    }

    /// <summary>Número escrito o leído con el lector: «LIB-000014», «lib 14» o «14».</summary>
    public static int? ParseLabel(string? value)
    {
        var text = (value ?? "").Trim().ToUpperInvariant();
        if (text.StartsWith("LIB", StringComparison.Ordinal)) text = text[3..].TrimStart('-', ' ', '\'');
        return text.Length is > 0 and <= 9 && text.All(char.IsAsciiDigit) && int.TryParse(text, out var number) && number > 0 ? number : null;
    }

    /// <returns>null si se puede renovar; si no, el motivo.</returns>
    public static string? RenewalProblem(PhysicalBookLoan loan, PhysicalLoanSettings s, bool someoneWaits, bool byMember, DateOnly today)
    {
        if (loan.Status != PhysicalLoanStatus.Active) return "El préstamo ya no está vigente.";
        if (byMember && loan.DueOn < today) return "El libro está atrasado: debe devolverse en la biblioteca.";
        if (loan.Renewals >= s.MaxRenewals) return s.MaxRenewals == 0 ? "Los préstamos no se renuevan." : "Ya se usaron las renovaciones permitidas.";
        if (someoneWaits) return "Otro Hermano espera este libro, por lo que no se puede renovar.";
        return null;
    }

    /// <summary>La renovación suma días desde el vencimiento; si ya venció, desde hoy.</summary>
    public static DateOnly RenewedDue(DateOnly due, DateOnly today, PhysicalLoanSettings s) => (due > today ? due : today).AddDays(s.RenewalDays);

    /// <summary>Etapa de aviso que corresponde hoy; cada etapa se envía una sola vez por vencimiento.</summary>
    public static string? NoticeStage(DateOnly due, DateOnly today, int daysBefore)
    {
        var left = due.DayNumber - today.DayNumber;
        return left > daysBefore ? null : left > 0 ? "previo" : left == 0 ? "hoy" : left > -7 ? "atraso" : "atraso-7";
    }
}
