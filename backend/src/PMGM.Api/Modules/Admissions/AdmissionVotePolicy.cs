namespace PMGM.Api.Modules.Admissions;

/// <summary>
/// Reglas de votación de afiliación e incorporación (Reglamento General 2.4):
/// en 3.er grado se resuelve a mano alzada con los dos tercios de los Maestros presentes;
/// el balotaje secreto de 1.er grado se hace con balotas y tres o más negras rechazan.
/// El resultado siempre se calcula con los conteos; nunca lo declara quien registra.
/// </summary>
public static class AdmissionVotePolicy
{
    public const int MaximumBlackBallotsToApprove = 3;

    public sealed record Result(bool IsValid, bool Approved, string Reason);

    public static Result EvaluateThirdDegreeOpenVote(int presentMasters, int votesInFavor, int votesAgainst)
    {
        if (presentMasters < 1 || votesInFavor < 0 || votesAgainst < 0)
            return new(false, false, "Indique los Maestros presentes y los votos a favor y en contra.");
        if (votesInFavor + votesAgainst > presentMasters)
            return new(false, false, "Los votos a favor y en contra no pueden superar a los Maestros presentes.");
        var approved = votesInFavor * 3 >= presentMasters * 2;
        return new(true, approved, approved
            ? "La votación a mano alzada reunió los dos tercios de los Maestros presentes."
            : "La votación a mano alzada no reunió los dos tercios de los Maestros presentes.");
    }

    public static Result EvaluateFirstDegreeBallot(int participants, int whiteBallots, int blackBallots)
    {
        if (participants < 1 || whiteBallots < 0 || blackBallots < 0)
            return new(false, false, "Indique los votantes y las balotas blancas y negras.");
        if (whiteBallots + blackBallots != participants)
            return new(false, false, "Las balotas blancas y negras deben sumar los hermanos que participaron.");
        var approved = blackBallots < MaximumBlackBallotsToApprove;
        return new(true, approved, approved
            ? "Menos de tres balotas negras: el balotaje no rechaza."
            : "Tres o más balotas negras: el balotaje rechaza.");
    }
}
