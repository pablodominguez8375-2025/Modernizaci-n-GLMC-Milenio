namespace PMGM.Api.Modules.CandidateIntake;

/// <summary>
/// Reglas de dominio del procedimiento de insinuación 2026.
/// Los plazos se validan en backend y los valores configurables se reciben como parámetros.
/// </summary>
public static class CandidateIntakeWorkflowPolicy
{
    public const int InitialDeliberationMinimumWaitingDays = 7;

    public static CandidateWorkflowDecision EvaluateInitialDeliberation(
        DateOnly presentationDate,
        DateOnly deliberationDate,
        int presentVoters,
        int votesInFavor,
        int minimumWaitingDays = InitialDeliberationMinimumWaitingDays)
    {
        if (minimumWaitingDays < 0)
            throw new ArgumentOutOfRangeException(nameof(minimumWaitingDays));
        if (deliberationDate < presentationDate)
            return CandidateWorkflowDecision.Blocked("initial_deliberation.date", "La deliberación no puede ser anterior a la presentación de la insinuación.");
        if (presentVoters <= 0)
            return CandidateWorkflowDecision.Blocked("initial_deliberation.quorum", "Debe existir al menos una persona habilitada presente para registrar la votación.");
        if (votesInFavor < 0 || votesInFavor > presentVoters)
            return CandidateWorkflowDecision.Blocked("initial_deliberation.votes", "La cantidad de votos favorables no es válida.");

        var elapsedDays = deliberationDate.DayNumber - presentationDate.DayNumber;
        if (elapsedDays < minimumWaitingDays)
        {
            return CandidateWorkflowDecision.Blocked(
                "initial_deliberation.waiting_period",
                $"Deben transcurrir al menos {minimumWaitingDays} días desde la presentación; han transcurrido {elapsedDays}.");
        }

        if (votesInFavor != presentVoters)
        {
            return CandidateWorkflowDecision.Rejected(
                "initial_deliberation.unanimity",
                "La aprobación inicial requiere unanimidad de las personas presentes.");
        }

        return CandidateWorkflowDecision.Allowed(
            "initial_deliberation.approved",
            "Se cumple el plazo mínimo y la votación inicial fue unánime.");
    }

    public static CandidateWorkflowDecision EvaluateInterviewPackage(
        int completedInterviews,
        bool confidentialQuestionnaireAvailable,
        bool autobiographyAvailable)
    {
        if (completedInterviews < 0)
            throw new ArgumentOutOfRangeException(nameof(completedInterviews));

        if (completedInterviews < 3)
        {
            return CandidateWorkflowDecision.Blocked(
                "third_degree_review.interviews",
                $"El expediente requiere al menos tres entrevistas completas; actualmente registra {completedInterviews}.");
        }

        if (!confidentialQuestionnaireAvailable)
        {
            return CandidateWorkflowDecision.Blocked(
                "third_degree_review.confidential_questionnaire",
                "Falta el Cuestionario Confidencial requerido para la revisión de tercer grado.");
        }

        if (!autobiographyAvailable)
        {
            return CandidateWorkflowDecision.Blocked(
                "third_degree_review.autobiography",
                "Falta la autobiografía requerida para la revisión de tercer grado.");
        }

        return CandidateWorkflowDecision.Allowed(
            "third_degree_review.package_complete",
            $"El expediente contiene {completedInterviews} entrevistas, el Cuestionario Confidencial y la autobiografía.");
    }

    public const int MaximumBlackBallotsToApprove = 3;

    public static CandidateWorkflowDecision EvaluateThirdDegreeOpenVote(
        int presentVoters,
        int votesInFavor,
        int votesAgainst,
        int abstentions,
        bool approved)
    {
        if (presentVoters <= 0)
            return CandidateWorkflowDecision.Blocked("third_degree_review.quorum", "Debe registrarse al menos una persona presente en la votación abierta.");
        if (votesInFavor < 0 || votesAgainst < 0 || abstentions < 0 || votesInFavor + votesAgainst + abstentions != presentVoters)
            return CandidateWorkflowDecision.Blocked("third_degree_review.vote_totals", "La suma de votos favorables, desfavorables y abstenciones debe coincidir con la asistencia registrada.");

        // Votación abierta = a mano alzada, sin balotas: se aprueba solo por unanimidad de los asistentes.
        var unanimous = votesInFavor == presentVoters;
        return approved && unanimous
            ? CandidateWorkflowDecision.Allowed(
                "third_degree_review.approved",
                "La votación abierta de tercer grado fue unánime entre los asistentes.")
            : CandidateWorkflowDecision.Rejected(
                "third_degree_review.rejected",
                unanimous
                    ? "La votación abierta de tercer grado no fue favorable."
                    : "La votación abierta de tercer grado requiere unanimidad de los asistentes.");
    }

    public static CandidateWorkflowDecision EvaluateFinalBallot(
        DateOnly publicationDate,
        DateOnly ballotDate,
        bool thirdDegreeOpenVoteApproved,
        int minimumPublicationDays)
    {
        if (minimumPublicationDays < 1)
            throw new ArgumentOutOfRangeException(nameof(minimumPublicationDays));
        if (!thirdDegreeOpenVoteApproved)
        {
            return CandidateWorkflowDecision.Blocked(
                "first_degree_ballot.third_degree_review",
                "No puede realizarse el balotaje mientras la votación abierta de tercer grado no esté aprobada.");
        }
        if (ballotDate < publicationDate)
        {
            return CandidateWorkflowDecision.Blocked(
                "first_degree_ballot.date",
                "La fecha del balotaje no puede ser anterior a la publicación.");
        }

        var elapsedDays = ballotDate.DayNumber - publicationDate.DayNumber;
        if (elapsedDays < minimumPublicationDays)
        {
            return CandidateWorkflowDecision.Blocked(
                "first_degree_ballot.publication_period",
                $"Deben transcurrir al menos {minimumPublicationDays} días corridos desde la publicación; han transcurrido {elapsedDays}.");
        }

        return CandidateWorkflowDecision.Allowed(
            "first_degree_ballot.ready",
            "El expediente cumple la revisión de tercer grado y el plazo mínimo de publicación para efectuar el balotaje.");
    }

    public static CandidateWorkflowDecision EvaluateFinalBallotRounds(
        IReadOnlyCollection<CandidateBallotRound> rounds,
        bool approved)
    {
        if (rounds.Count == 0)
            return CandidateWorkflowDecision.Blocked("first_degree_ballot.rounds", "Debe registrarse al menos un trámite de balotaje.");
        if (rounds.Count > 3 || rounds.Any(x => x.ProcedureNumber is < 1 or > 3) || rounds.Select(x => x.ProcedureNumber).Distinct().Count() != rounds.Count)
            return CandidateWorkflowDecision.Blocked("first_degree_ballot.procedures", "Cada trámite debe ser único y corresponder al primero, segundo o tercero.");
        if (rounds.Any(x => x.EligibleVoters <= 0 || x.WhiteBallots < 0 || x.BlackBallots < 0 || x.WhiteBallots + x.BlackBallots != x.EligibleVoters))
            return CandidateWorkflowDecision.Blocked("first_degree_ballot.counts", "En cada trámite, la suma de balotas blancas y negras debe coincidir con las personas habilitadas.");

        // Reglamento: tres o más balotas negras en el trámite definitivo equivalen a rechazo.
        var definitive = rounds.OrderByDescending(x => x.ProcedureNumber).First();
        var blackLimitReached = definitive.BlackBallots >= MaximumBlackBallotsToApprove;
        return approved && !blackLimitReached
            ? CandidateWorkflowDecision.Allowed("first_degree_ballot.approved", "El balotaje definitivo fue favorable.")
            : CandidateWorkflowDecision.Rejected(
                "first_degree_ballot.rejected",
                blackLimitReached
                    ? $"El trámite definitivo registró {definitive.BlackBallots} balotas negras; tres o más equivalen a rechazo."
                    : "El balotaje definitivo fue desfavorable.");
    }

    public static CandidateWorkflowDecision EvaluateInitiationRequestSubmission(
        DateOnly submissionDate,
        DateOnly proposedCeremonyDate,
        bool venerableApproval,
        string? secretaryDisplayName)
    {
        if (proposedCeremonyDate < submissionDate)
            return CandidateWorkflowDecision.Blocked("initiation_request.proposed_date", "La fecha propuesta de ceremonia no puede ser anterior a la solicitud.");
        if (!venerableApproval)
            return CandidateWorkflowDecision.Blocked("initiation_request.venerable_approval", "La solicitud formal requiere confirmación del Venerable Maestro.");
        if (string.IsNullOrWhiteSpace(secretaryDisplayName) || secretaryDisplayName.Trim().Length > 240)
            return CandidateWorkflowDecision.Blocked("initiation_request.secretary", "Debe indicar la Secretaría responsable.");
        return CandidateWorkflowDecision.Allowed("initiation_request.submitted", "La solicitud formal de Iniciación está completa.");
    }

    public static CandidateWorkflowDecision EvaluateRePresentation(
        DateOnly rejectionDate,
        DateOnly newPresentationDate,
        bool rejectionCausesRemedied)
    {
        if (newPresentationDate < rejectionDate)
        {
            return CandidateWorkflowDecision.Blocked(
                "representation.date",
                "La nueva presentación no puede ser anterior al rechazo previo.");
        }

        var earliestDate = rejectionDate.AddYears(1);
        if (newPresentationDate < earliestDate)
        {
            return CandidateWorkflowDecision.Blocked(
                "representation.minimum_year",
                $"La nueva presentación sólo puede efectuarse desde el {earliestDate:yyyy-MM-dd}.");
        }

        if (!rejectionCausesRemedied)
        {
            return CandidateWorkflowDecision.Blocked(
                "representation.causes_remedied",
                "Debe quedar constancia de que fueron subsanadas las causas del rechazo anterior.");
        }

        return CandidateWorkflowDecision.Allowed(
            "representation.allowed",
            "Ha transcurrido al menos un año y consta la subsanación de las causas del rechazo anterior.");
    }
}

public sealed record CandidateBallotRound(int ProcedureNumber, int EligibleVoters, int WhiteBallots, int BlackBallots);

public sealed record CandidateWorkflowDecision(
    bool CanProceed,
    bool IsRejected,
    string Code,
    string Reason)
{
    public static CandidateWorkflowDecision Allowed(string code, string reason)
        => new(true, false, code, reason);

    public static CandidateWorkflowDecision Blocked(string code, string reason)
        => new(false, false, code, reason);

    public static CandidateWorkflowDecision Rejected(string code, string reason)
        => new(false, true, code, reason);
}
