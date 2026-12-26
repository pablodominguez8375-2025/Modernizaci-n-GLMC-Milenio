namespace PMGM.Api.Modules.Ceremonies;

public static class CeremonyCodes
{
    public static class Type
    {
        public const string Initiation = "initiation";
        public const string Affiliation = "affiliation";
        public const string WageIncrease = "wage_increase";
        public const string Exaltation = "exaltation";
        public const string Incorporation = "incorporation";
    }

    public static class RequestStatus
    {
        public const string Draft = "draft";
        public const string UnderReview = "under_review";
        public const string Eligible = "eligible";
        public const string Observed = "observed";
        public const string Rejected = "rejected";
        public const string Authorized = "authorized";
        public const string Completed = "completed";
    }

    public static class ValidationType
    {
        public const string InternalAffairs = "internal_affairs";
        public const string Treasury = "treasury";
        public const string Hospitalaria = "hospitalaria";
        public const string TreasuryReview = "treasury_review";
        public const string HospitalariaReview = "hospitalaria_review";
        public const string GrandMaster = "grand_master";
        public const string AdmissionProcedure = "admission_procedure";
        public const string CandidatePublication = "candidate_publication";
        public const string CandidatePublicationReview = "candidate_publication_review";
        public const string CandidateInitialDeliberation = "candidate_initial_deliberation";
        public const string CandidateInterviewPackage = "candidate_interview_package";
        public const string CandidateThirdDegreeReview = "candidate_third_degree_review";
        public const string CandidateFinalBallot = "candidate_final_ballot";
        public const string CandidateCeremonySubmission = "candidate_ceremony_submission";
        public const string CandidateRepresentationReview = "candidate_representation_review";
        public const string SpaceAvailability = "space_availability";
        public const string CeremonyRightPayment = "ceremony_right_payment";
        public const string AdvancementEligibility = "advancement_eligibility";
        public const string GraduateTreasuryStanding = "graduate_treasury_standing";
        public const string LodgeAgreement = "lodge_agreement";
    }

    public static class ValidationStatus
    {
        public const string Pending = "pending";
        public const string Approved = "approved";
        public const string Observed = "observed";
        public const string Rejected = "rejected";
        public const string NotApplicable = "not_applicable";
        public const string ExceptionApproved = "exception_approved";
    }

    public static class PublicationStatus
    {
        public const string Scheduled = "scheduled";
        public const string Published = "published";
        public const string Suspended = "suspended";
        public const string Completed = "completed";
        public const string Cancelled = "cancelled";
    }

    public static class Rules
    {
        public const string InitiationPublicationMinimumDays = "initiation.publication.minimum_days";
    }
}
