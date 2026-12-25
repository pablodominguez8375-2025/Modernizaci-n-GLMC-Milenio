namespace PMGM.Api.Modules.CandidateIntake;

/// <summary>Reglamento 1.1: para ser iniciado se requiere tener al menos 18 años cumplidos a la fecha de la ceremonia.</summary>
public static class CandidateAgePolicy
{
    public const int MinimumAge = 18;
    public const string UnderageCode = "candidate_underage";

    public static int AgeOn(DateOnly birthDate, DateOnly onDate)
    {
        var age = onDate.Year - birthDate.Year;
        if (onDate < birthDate.AddYears(age)) age--;
        return age;
    }

    /// <summary>Sin fecha de nacimiento registrada no se puede verificar: el expediente lo exige para quedar completo, pero no se bloquea aquí.</summary>
    public static bool IsAdultOn(DateOnly? birthDate, DateOnly ceremonyDate)
        => birthDate is null || AgeOn(birthDate.Value, ceremonyDate) >= MinimumAge;

    public static string Message(DateOnly birthDate, DateOnly ceremonyDate)
        => $"El candidato tendrá {AgeOn(birthDate, ceremonyDate)} años a la fecha de la ceremonia; el Reglamento (1.1) exige al menos {MinimumAge}. Proponga una fecha posterior a su cumpleaños {MinimumAge}.";
}
