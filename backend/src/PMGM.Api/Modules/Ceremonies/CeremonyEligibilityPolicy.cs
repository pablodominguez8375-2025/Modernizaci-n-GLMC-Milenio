using PMGM.Api.Modules.Hospitalaria;
using PMGM.Api.Modules.Treasury;

namespace PMGM.Api.Modules.Ceremonies;

public static class CeremonyEligibilityPolicy
{
    // Sobrecarga de compatibilidad para consumidores antiguos. Los flujos institucionales
    // nuevos deben utilizar la firma que recibe explícitamente grandMasterStatus.
    public static CeremonyEligibilityDecision Evaluate(
        string ceremonyType,
        string? regimenInteriorStatus,
        string? treasuryStatus,
        string? hospitalariaStatus,
        CandidatePublicationEvidence? publication)
        => Evaluate(
            ceremonyType,
            regimenInteriorStatus,
            treasuryStatus,
            hospitalariaStatus,
            CeremonyCodes.ValidationStatus.Approved,
            publication,
            ceremonyRightPaid: true);

    public static CeremonyEligibilityDecision Evaluate(
        string ceremonyType,
        string? regimenInteriorStatus,
        string? treasuryStatus,
        string? hospitalariaStatus,
        string? grandMasterStatus,
        CandidatePublicationEvidence? publication,
        bool ceremonyRightPaid = true,
        AdvancementEligibilityDecision? advancement = null,
        string? candidateFinalBallotStatus = null,
        string? candidateRePresentationReviewStatus = null,
        string? requestStatus = null,
        IReadOnlyList<string>? missingAnnexes = null,
        string? treasuryReviewStatus = null,
        string? hospitalariaReviewStatus = null,
        bool requireDepartmentReviews = false,
        GraduateDuesStanding? graduateDues = null)
    {
        var requirements = new List<CeremonyRequirementResult>
        {
            EvaluateRegimenInterior(regimenInteriorStatus),
            EvaluateTreasury(treasuryStatus),
            EvaluateHospitalaria(hospitalariaStatus),
            EvaluateGrandMaster(grandMasterStatus),
            EvaluateCeremonyRight(ceremonyType, ceremonyRightPaid)
        };

        // Decisión humana del departamento (si existe): una corrección o rechazo vigente bloquea hasta que valide de nuevo.
        // Decisión del Sponsor (25-dic-2026): la validación humana de Gran Tesorería y Gran Hospitalaria es obligatoria en las cinco ceremonias.
        // Quien llama con requireDepartmentReviews=false (pruebas de política) conserva el comportamiento previo: sólo cuenta si hay decisión.
        if (requireDepartmentReviews || treasuryReviewStatus is not null)
            requirements.Add(EvaluateDepartmentReview(CeremonyCodes.ValidationType.TreasuryReview, "Revisión de Gran Tesorería", treasuryReviewStatus, "Gran Tesorería"));
        if (requireDepartmentReviews || hospitalariaReviewStatus is not null)
            requirements.Add(EvaluateDepartmentReview(CeremonyCodes.ValidationType.HospitalariaReview, "Revisión de Gran Hospitalaria", hospitalariaReviewStatus, "Gran Hospitalaria"));

        if (ceremonyType == CeremonyCodes.Type.Initiation)
        {
            requirements.Add(EvaluatePublication(publication));
            requirements.Add(EvaluateFinalBallot(candidateFinalBallotStatus));
            if (candidateRePresentationReviewStatus is not null)
                requirements.Add(EvaluateRePresentationReview(candidateRePresentationReviewStatus));
        }

        // Decisión del Sponsor (24-dic-2026): los anexos del Protocolo 2026 son obligatorios.
        // null = quien llama no evaluó anexos (se conserva el comportamiento previo).
        if (missingAnnexes is not null)
            requirements.Add(EvaluateAnnexes(missingAnnexes));

        if (ceremonyType is CeremonyCodes.Type.WageIncrease or CeremonyCodes.Type.Exaltation)
        {
            requirements.Add(EvaluateAdvancement(ceremonyType, advancement));
            // Reglamento Art. 3.2 a: el graduante debe estar a plomo con el Tesoro de la Logia.
            // null = quien llama no evaluó la regularidad personal (se conserva el comportamiento previo).
            if (graduateDues is not null)
                requirements.Add(EvaluateGraduateDues(graduateDues));
        }

        var stateRequirement = CeremonyAuthorizationStatePolicy.EvaluateRequirement(requestStatus);
        if (stateRequirement is not null) requirements.Add(stateRequirement);

        var overall = requirements.Any(x => x.Status == CeremonyCodes.ValidationStatus.Rejected)
            ? "does_not_comply"
            : requirements.Any(x => x.Status == CeremonyCodes.ValidationStatus.Observed)
                ? "observed"
                : "complies";

        return new CeremonyEligibilityDecision(
            overall,
            overall == "complies",
            requirements);
    }

    /// <summary>
    /// Guard institucional compartido por la matriz y el POST /autorizar.
    /// Sin regla versionada y evaluación de las tres fuentes, el avance no puede autorizarse.
    /// </summary>
    private static CeremonyRequirementResult EvaluateAdvancement(
        string ceremonyType,
        AdvancementEligibilityDecision? advancement)
    {
        var expectedDegree = ceremonyType == CeremonyCodes.Type.WageIncrease ? 1 : 2;
        if (advancement is null || !advancement.Applies ||
            advancement.SourceDegree != expectedDegree ||
            string.IsNullOrWhiteSpace(advancement.RuleVersion) ||
            advancement.Requirements.Count != 3)
        {
            return new(CeremonyCodes.ValidationType.AdvancementEligibility,
                "Asistencia, instrucciones y planchas", CeremonyCodes.ValidationStatus.Observed,
                "Pendiente: evaluar los tres requisitos del grado con una regla institucional vigente y evidencia verificable.");
        }

        var ordinarilyApproved = advancement.Mode == AdvancementEligibilityModes.Ordinary &&
                                advancement.Requirements.All(x => x.Complies);
        var dispensationApproved = advancement.Mode == AdvancementEligibilityModes.Dispensation &&
                                   advancement.Dispensation?.Status == AdvancementDispensationStatuses.Approved;
        if (advancement.CanProceed && (ordinarilyApproved || dispensationApproved))
        {
            return new(CeremonyCodes.ValidationType.AdvancementEligibility,
                "Asistencia, instrucciones y planchas", CeremonyCodes.ValidationStatus.Approved,
                dispensationApproved
                    ? $"Elegibilidad por dispensa documentada; regla {advancement.RuleVersion}."
                    : $"Elegibilidad ordinaria acreditada; regla {advancement.RuleVersion}.");
        }

        return new(CeremonyCodes.ValidationType.AdvancementEligibility,
            "Asistencia, instrucciones y planchas", CeremonyCodes.ValidationStatus.Rejected,
            "No se cumplen los mínimos configurados de asistencia, instrucciones y planchas o falta una dispensa institucional validada.");
    }

    private static CeremonyRequirementResult EvaluateGraduateDues(GraduateDuesStanding dues)
    {
        const string label = "Graduante a plomo con el Tesoro del Taller";
        if (!dues.GraduateIdentified)
        {
            return new(CeremonyCodes.ValidationType.GraduateTreasuryStanding, label, CeremonyCodes.ValidationStatus.Observed,
                "La solicitud no identifica al graduante; no se puede verificar que esté a plomo con el Tesoro del Taller.");
        }

        if (dues.OverduePeriods == 0)
        {
            return new(CeremonyCodes.ValidationType.GraduateTreasuryStanding, label, CeremonyCodes.ValidationStatus.Approved,
                "El graduante no tiene cuotas vencidas con el Tesoro del Taller (Reglamento Art. 3.2 a).");
        }

        return new(CeremonyCodes.ValidationType.GraduateTreasuryStanding, label, CeremonyCodes.ValidationStatus.Observed,
            dues.OverduePeriods == 1
                ? "El graduante tiene 1 cuota mensual vencida con el Tesoro del Taller; debe regularizarla (Reglamento Art. 3.2 a)."
                : $"El graduante tiene {dues.OverduePeriods} cuotas mensuales vencidas con el Tesoro del Taller; debe regularizarlas (Reglamento Art. 3.2 a).");
    }

    private static CeremonyRequirementResult EvaluateCeremonyRight(string ceremonyType, bool paid)
    {
        if (ceremonyType is not (CeremonyCodes.Type.Initiation or CeremonyCodes.Type.WageIncrease or
            CeremonyCodes.Type.Exaltation or CeremonyCodes.Type.Affiliation or CeremonyCodes.Type.Incorporation))
        {
            return new(CeremonyCodes.ValidationType.CeremonyRightPayment, "Derecho de ceremonia", CeremonyCodes.ValidationStatus.Approved,
                "Este trámite no tiene un derecho de ceremonia configurado.");
        }

        return paid
            ? new(CeremonyCodes.ValidationType.CeremonyRightPayment, "Derecho de ceremonia", CeremonyCodes.ValidationStatus.Approved,
                "El derecho de ceremonia está pagado según el libro de Tesorería.")
            : new(CeremonyCodes.ValidationType.CeremonyRightPayment, "Derecho de ceremonia", CeremonyCodes.ValidationStatus.Rejected,
                "El derecho de ceremonia registra saldo pendiente en Tesorería.");
    }

    private static CeremonyRequirementResult EvaluateRegimenInterior(string? status)
    {
        if (status is CeremonyCodes.ValidationStatus.Approved or CeremonyCodes.ValidationStatus.ExceptionApproved)
        {
            return new("regimen_interior", "Régimen Interior", CeremonyCodes.ValidationStatus.Approved, "Aprobación vigente registrada.");
        }

        if (status == CeremonyCodes.ValidationStatus.Observed)
        {
            return new("regimen_interior", "Régimen Interior", CeremonyCodes.ValidationStatus.Observed, "La solicitud tiene observaciones pendientes de Régimen Interior.");
        }

        return new("regimen_interior", "Régimen Interior", CeremonyCodes.ValidationStatus.Rejected, "No existe una aprobación habilitante de Régimen Interior.");
    }

    private static CeremonyRequirementResult EvaluateTreasury(string? status)
    {
        if (status is TreasuryCodes.RegularityStatus.UpToDate or TreasuryCodes.RegularityStatus.Exempt)
        {
            return new("gran_tesoreria", "Gran Tesorería", CeremonyCodes.ValidationStatus.Approved, "El Taller se encuentra al día para la fecha evaluada.");
        }

        return new("gran_tesoreria", "Gran Tesorería", CeremonyCodes.ValidationStatus.Rejected,
            status is null
                ? "No existe validación de regularidad del Taller en Gran Tesorería."
                : "El Taller no se encuentra al día en Gran Tesorería.");
    }

    private static CeremonyRequirementResult EvaluateHospitalaria(string? status)
    {
        if (status is HospitalariaCodes.RegularityStatus.UpToDate or HospitalariaCodes.RegularityStatus.Exempt)
        {
            return new("gran_hospitalaria", "Gran Hospitalaria", CeremonyCodes.ValidationStatus.Approved, "El Taller se encuentra al día en reposiciones u obligaciones hospitalarias.");
        }

        return new("gran_hospitalaria", "Gran Hospitalaria", CeremonyCodes.ValidationStatus.Rejected,
            status is null
                ? "No existe validación de regularidad del Taller en Gran Hospitalaria."
                : "El Taller presenta reposiciones u obligaciones hospitalarias pendientes.");
    }

    private static CeremonyRequirementResult EvaluateGrandMaster(string? status)
    {
        if (status == CeremonyCodes.ValidationStatus.Approved)
        {
            return new("gran_maestria", "Gran Maestría", CeremonyCodes.ValidationStatus.Approved,
                "Visto bueno de Gran Maestría registrado.");
        }

        if (status is null or CeremonyCodes.ValidationStatus.Pending or CeremonyCodes.ValidationStatus.Observed)
        {
            return new("gran_maestria", "Gran Maestría", CeremonyCodes.ValidationStatus.Observed,
                "El visto bueno de Gran Maestría está pendiente o presenta observaciones.");
        }

        return new("gran_maestria", "Gran Maestría", CeremonyCodes.ValidationStatus.Rejected,
            "Gran Maestría no ha otorgado un visto bueno habilitante para la ceremonia.");
    }


    // La misma compuerta que exige POST /autorizar debe aparecer en la matriz GET /elegibilidad.
    // Sólo el último balotaje formalmente aprobado habilita una Iniciación.
    private static CeremonyRequirementResult EvaluateFinalBallot(string? status)
    {
        if (status == CeremonyCodes.ValidationStatus.Approved)
        {
            return new(CeremonyCodes.ValidationType.CandidateFinalBallot, "Balotaje de primer grado",
                CeremonyCodes.ValidationStatus.Approved, "El balotaje definitivo fue aprobado y registrado.");
        }

        if (status == CeremonyCodes.ValidationStatus.Rejected)
        {
            return new(CeremonyCodes.ValidationType.CandidateFinalBallot, "Balotaje de primer grado",
                CeremonyCodes.ValidationStatus.Rejected, "El último balotaje registrado no fue aprobado.");
        }

        return new(CeremonyCodes.ValidationType.CandidateFinalBallot, "Balotaje de primer grado",
            CeremonyCodes.ValidationStatus.Observed,
            "Se requiere registrar un balotaje de primer grado aprobado; sin resultado vigente no puede autorizarse la Iniciación.");
    }

    private static CeremonyRequirementResult EvaluateDepartmentReview(string code, string name, string? status, string department)
        => status is null
            ? new(code, name, CeremonyCodes.ValidationStatus.Observed,
                $"Falta la validación de {department}: debe revisar la solicitud y validarla antes de que Gran Secretaría la autorice.")
            : status == CeremonyCodes.ValidationStatus.Approved
                ? new(code, name, CeremonyCodes.ValidationStatus.Approved, "El departamento validó la solicitud.")
                : new(code, name, CeremonyCodes.ValidationStatus.Observed,
                    "El departamento pidió correcciones: el Taller debe subsanar y el departamento volver a validar.");

    public const string AnnexesRequirementCode = "anexos_solicitud";

    private static CeremonyRequirementResult EvaluateAnnexes(IReadOnlyList<string> missingLabels)
        => missingLabels.Count == 0
            ? new(AnnexesRequirementCode, "Anexos de la solicitud de ceremonia",
                CeremonyCodes.ValidationStatus.Approved, "Todos los anexos obligatorios fueron adjuntados.")
            : new(AnnexesRequirementCode, "Anexos de la solicitud de ceremonia",
                CeremonyCodes.ValidationStatus.Observed,
                "Faltan anexos obligatorios: " + string.Join("; ", missingLabels) + ". El Taller debe adjuntarlos antes de autorizar la ceremonia.");

    private static CeremonyRequirementResult EvaluateRePresentationReview(string status)
    {
        var normalized = PMGM.Api.Modules.CandidateIntake.CandidateRePresentationReviewPolicy.EligibilityStatus(status);
        var reason = normalized == CeremonyCodes.ValidationStatus.Approved
            ? "Régimen Interior verificó formalmente la subsanación documentada."
            : normalized == CeremonyCodes.ValidationStatus.Rejected
                ? "Régimen Interior rechazó la subsanación: la nueva presentación no está habilitada."
                : "La constancia de subsanación espera resolución favorable de Régimen Interior.";
        return new(CeremonyCodes.ValidationType.CandidateRepresentationReview,
            "Revisión de nueva presentación", normalized, reason);
    }

    private static CeremonyRequirementResult EvaluatePublication(CandidatePublicationEvidence? publication)
    {
        if (publication is null)
        {
            return new("publicacion_insinuado", "Publicación del insinuado", CeremonyCodes.ValidationStatus.Rejected,
                "El insinuado no registra una publicación válida.");
        }

        if (publication.Status is not CeremonyCodes.PublicationStatus.Published and not CeremonyCodes.PublicationStatus.Completed)
        {
            return new("publicacion_insinuado", "Publicación del insinuado", CeremonyCodes.ValidationStatus.Rejected,
                "La publicación del insinuado no se encuentra en un estado válido para computar el plazo.");
        }

        if (publication.CompletedDays < publication.RequiredDays)
        {
            return new("publicacion_insinuado", "Publicación del insinuado", CeremonyCodes.ValidationStatus.Rejected,
                $"Se requieren {publication.RequiredDays} días de publicación y se han cumplido {publication.CompletedDays} días válidos.");
        }

        return new("publicacion_insinuado", "Publicación del insinuado", CeremonyCodes.ValidationStatus.Approved,
            $"Cumple {publication.CompletedDays} días válidos de publicación; mínimo exigido: {publication.RequiredDays}.");
    }
}

public sealed record CandidatePublicationEvidence(
    Guid PublicationId,
    string Status,
    int RequiredDays,
    int CompletedDays,
    string RuleCode);

public sealed record CeremonyRequirementResult(
    string Code,
    string Name,
    string Status,
    string Reason);

public sealed record CeremonyEligibilityDecision(
    string Status,
    bool CanAuthorize,
    IReadOnlyList<CeremonyRequirementResult> Requirements);

/// <summary>Regularidad personal del graduante en la tesorería de su Taller: cuotas de meses ya vencidos sin pagar.</summary>
public sealed record GraduateDuesStanding(bool GraduateIdentified, int OverduePeriods);
