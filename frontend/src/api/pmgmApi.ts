Warning: truncated output (original token count: 55817)
Total output lines: 1701

import { technicalGrant } from './dynamicAccess'
import { MockAssemblyStore, type AssemblyAttestationList, type AssemblyBalancesPayload, type AssemblyCloseResult, type AssemblyEvaluateResult, type AssemblyAttestationPayload, type AssemblyClosureReadiness, type AssemblyDebtBlockPayload, type AssemblyListResponse, type AssemblyListing, type AssemblyReviewPayload, type AssemblySummary, type CreateAssemblyPayload } from './assemblyApi'
import { type FormSchemaSnapshot, type FormSchemaVersionsResponse, type PublishFormSchema, coreCandidateFormFields } from './candidateFormTypes'
import { mockFormHistory, mockFormVersion, publishMockFormVersion } from './candidateFormMock'
import { demoAccountCandidates } from './membershipApi'
import { UserAccountsDemo, type AccountCandidates, type AccountUser, type AccountInventoryItem, type AccountLifecycleAction, type AccountLifecyclePolicy, type AccountLifecycleRequest, type AccountLifecycleResult, type CreateUserAccount, type UserAccountCreated, type AccessResetRequest, type AccessResetResult, type ChangeAccountEmailRequest, type ChangeAccountEmailResult, type SupportViewStartRequest, type SupportCorrectionStatus, type SupportCorrectionGrant, type SupportCorrectionGrantRequest, type SupportCorrectionRequest, type MySupportCorrection, type SupportNotice, type SupportResendRequest } from './userAccounts'
import type { SupportViewStart } from './supportViewAs'
import { aggregateViewAccess, chileDate, type ViewAccess } from './dynamicViewAccess'
export interface HospitalariaContributionRate { id:string;amount:number;effectiveFrom:string;effectiveUntil:string|null }
export interface HospitalariaContributionObligation { id:string;organizationId:string;taller:string;rateId:string;periodYear:number;periodMonth:number;currency:'CLP';amountDue:number;status:'pending'|'submitted'|'observed'|'reconciled';paymentDate:string|null;paymentReference:string|null;reviewedAtUtc:string|null;reviewNotes:string|null }

import { initialTariff, tariffAt, tariffRate, demoWorkshopLocation, zoneFromLocation, nextTariffPeriod, type TariffVersion, type RegisterTariff, type OfficialSchedule } from './treasuryTariffs'
import { DynamicAccessClient, treasuryAccess, tariffAccess, hospitalariaAccess, grandHospitalariaAccess, grandTreasuryAccess, type GrandTreasuryAccess, type GrandHospitalariaAccess, type HospitalariaAccess, type TariffAccess, type TreasuryAccess, type AccessAction } from './dynamicAccess'
import { SUPPORT_VIEW_PROFILES,type SupportViewProfile } from './supportViewProfiles'
import { getDemoProfile, type DemoProfileKey } from '../demoProfiles'
import { chileCivilDate } from '../admissionDates'
import { correctWithdrawalDateDemo, type WithdrawalDateCorrectionRequest, type WithdrawalDateCorrectionResponse, reviewWithdrawalSignatureDemo, withdrawalReviewFixture, type WithdrawalSignatureReviewRequest, type WithdrawalSignatureDecision } from './admissionWithdrawalEvidence'
import { adjustMockReceipt } from './lodgeReceiptAdjustments'
import { affiliationModeForDate } from '../admissionDates'
import { ExternalIncorporationDemo, type ExternalIncorporationRequest } from './externalIncorporation'
export type { ExternalIncorporationRequest } from './externalIncorporation'
import { lookupDemoAdmissionPeople, validateDemoAdmissionIdentity, type AdmissionPersonSearch, type AdmissionPersonSearchResponse } from './admissionLookup'
import { type SpaceRequest, type SpaceRequestList, type SpaceRequestStatus, mockSpaceRequests } from './spaceRequests'
export type { AdmissionPersonOption } from './admissionLookup'
export interface CandidatePublication { displayName: string; workshopName: string; workshopNumber: string | null; publishedFromUtc: string; publishedUntilUtc: string | null; requiredDays: number; elapsedDays: number; complianceDateUtc: string; ruleCode: string; status: string }
export interface CandidatePortalResponse { culture: string; portal: string; total: number; items: CandidatePublication[] }
export interface SystemInfo { project: string; api: string; version: string; runtime: string; culture: string; institutionalTimeZone: string; defaultCurrency: string }
export interface SessionCapabilities {
  canApproveTransfers: boolean
  canRunRegimenInteriorReports: boolean
  canManageGrandSecretariat: boolean
  canManageTreasuryRegularity: boolean
  canManageHospitalariaRegularity: boolean
  canEvaluateCeremonies: boolean
  canReviewCeremonies: boolean
  canValidateCeremonyInternalAffairs: boolean
  canAuthorizeCeremonies: boolean
  canManagePrivacy: boolean
  canReadLodgeSecretariat?: boolean
  canManageLodgeSecretariat?: boolean
  canManageLodgeTreasury?: boolean
  canReadLodgeHospitalaria?: boolean
  canManageLodgeHospitalaria?: boolean
  canApproveLodgeExpenses?: boolean
  canConfigureSystem?: boolean
  canManageAccessProfiles?: boolean
  canReadLodgeCouncilSummary?: boolean
  canManageLodgeCouncilSummaryAccess?: boolean
  canManageAnyWorkshopProfile?: boolean
  canManageApprenticeInstruction?: boolean
  canManageFellowcraftInstruction?: boolean
  canManageMasterInstruction?: boolean
  canReadOrderApprenticeInstructions?: boolean
  canReadOrderFellowcraftInstructions?: boolean
  canReadOrderMasterInstructions?: boolean
  canReadAllOrderInstructions?: boolean
  /** Perfil institucional Bibliotecario (Biblioteca Virtual completa). */
  canManageLibrary?: boolean
  /** Perfil institucional Comunicaciones (revista y Boletín mensual). */
  canManageCommunications?: boolean
  /** Cualquier Hermano autenticado consulta los documentos oficiales publicados según su grado. */
  canReadOfficialDocuments?: boolean
  /** Solo el perfil Gran Archivero publica y retira publicaciones. */
  canPublishOfficialDocuments?: boolean
  canEditOrderOffices?: boolean
}
/** `retired_workshop` (#1035 T2c): todos sus ámbitos de Taller están dados de baja; sin ámbito operativo, solo consulta histórica propia. */
export interface SessionProfile { displayName: string; accessScope: 'order' | 'organization' | 'authenticated' | 'retired_workshop'; capabilities: SessionCapabilities; canChangeOwnEmail?: boolean }
export interface OrderOffice { id:string; memberId:string; officeType:string; period:string; startDate:string|null; endDate:string|null; reason?:string|null; supportType?:string|null; supportReference?:string|null; supportDate?:string|null; supportAuthority?:string|null; member?:string }
export interface OrderOfficeCatalog { offices:OrderOffice[]; officeOptions:{code:string;name:string;category:string;isAdjunct:boolean}[] }
export type TreasuryTerritory = 'santiago' | 'other_oriente' | 'peru'
export interface OrganizationOption { id: string; name: string; number: string | null; type: string }
export interface TreasuryTerritoryOption extends OrganizationOption { treasuryTerritory: TreasuryTerritory | null; city?:string|null; country?:string|null; orienteCode?:string|null }
export interface OrganizationOptionsResponse { total: number; items: OrganizationOption[] }
export interface SystemSetting { code: string; category: string; label: string; valueType: 'integer' | 'text' | 'list'; value: string; effectiveFrom: string; sourceReference: string; status: string }
export interface SystemSettingsResponse { total: number; items: SystemSetting[] }
export interface CreateSystemSettingVersionRequest { value: string; effectiveFrom: string; sourceReference: string }
export interface SystemSettingVersion { id: string; value: string; effectiveFrom: string; effectiveTo: string | null; sourceReference: string; status: string; createdAtUtc: string }
export interface SystemSettingVersionsResponse { total: number; items: SystemSettingVersion[] }
export interface AuditLogEvent { id:string; occurredAtUtc:string; user:string; ipAddress:string; menu:string|null; submenu:string|null; summary:string; action:string; result:'success'|'rejected'|'observed'; correlationId:string }
export interface AuditLogResponse { total:number; page:number; pageSize:number; immutable:boolean; items:AuditLogEvent[] }
export interface SupportDiagnosticEntry { occurredAtUtc:string; severity:'error'|'warning'; statusCode:number; method:string; route:string; correlationId:string }
export interface SupportDiagnosticsResponse { total:number; limit:number; capacity:number; volatileStorage:boolean; source:string; note:string; items:SupportDiagnosticEntry[] }
export interface SupportLodgeDataHealthItem { resource:string; relation:string; present:boolean; schemaUsable:boolean; selectGranted:boolean; requiredColumnsPresent:boolean }
export interface SupportLodgeProbeItem { resource:string; result:'ok'|'failed' }
export interface SupportLodgeProbeResponse { status:'ready'|'attention'; mode:string; scope:string; note:string; items:SupportLodgeProbeItem[] }
export interface SupportLodgeDataHealthResponse { status:'ready'|'attention'; mode:string; scope:string; note:string; checkedAtUtc:string; items:SupportLodgeDataHealthItem[] }
export interface SupportDiagnosticFilters { severity?:'error'|'warning'; route?:string; from?:string; to?:string; limit?:number }
export type LodgeFeeType = 'normal' | 'student' | 'senior' | 'spouse' | 'past_active'
export interface LodgeFeePlan { id: string; organizationId: string; feeType: LodgeFeeType; memberAmount: number; currency?:'CLP'|'USD'; grandTreasuryAmount: number | null; workshopAmount: number | null; rateAvailable?: boolean; effectiveFrom: string; effectiveUntil: string | null; isActive: boolean }
export interface LodgeTreasurySummary { organizationId: string; currency?: 'CLP'|'USD'; periodYear: number; periodMonth: number; members: number; memberExpected: number; collected: number; receivable: number; grandTreasuryExpected: number; workshopMarginProjected: number; paid: number; partial: number; overdue: number; trafficLight: 'green' | 'amber' | 'red' | 'no_data' }
export interface LodgeTreasuryPayment { id:string; receiptNumber:string; amount:number; paymentMethod:'cash'|'transfer'|'deposit'|'other'; paymentDate:string; reference:string|null; idempotencyKey?:string }
export interface LodgeReceiptAdjustment { id:string;kind:'void'|'correction';effectiveDate:string;reason:string;cashAmount:number;recordedBySubject:string;recordedAtUtc:string;idempotencyKey?:string;requestPayload?:string }
export interface LodgeReceiptAdjustmentRequest { kind:'void'|'correction';effectiveDate:string;reason:string;idempotencyKey:string;allocations:{chargeId:string;amount:number}[];allocationId?:string|null;amount?:number|null }
export interface LodgeMemberReceipt { id:string; idempotencyKey?:string; memberId:string; memberDisplayName:string; receiptNumber:string; amount:number; currency:'CLP'|'USD'; paymentMethod:LodgeTreasuryPayment['paymentMethod']; paymentDate:string; reference:string|null; allocatedAmount:number; unappliedBalance:number; adjustments?:LodgeReceiptAdjustment[]; allocations:{id:string;chargeId:string;periodYear:number;periodMonth:number;amount:number;effectiveDate?:string|null;reversesAllocationId?:string|null;adjustmentId?:string|null}[] }
export interface LodgeTreasuryChargePeriod { chargeId:string; periodYear:number; periodMonth:number; currency?:'CLP'|'USD'; chargedAmount:number; paidAmount:number; balance:number; status:'overdue'|'due'|'partial'|'paid'|'future_due'|'advance_partial'|'advance_paid' }
export interface LodgeTreasuryCharge { grandTreasuryAmount?:number; id:string; memberId:string; memberDisplayName:string; memberAmount:number; feeType?:LodgeFeeType; monthlyFeeAmount?:number; maxPaymentAmount?:number; paidAmount:number; balance:number; status:'pending'|'partial'|'paid'; periods?:LodgeTreasuryChargePeriod[]; payments:LodgeTreasuryPayment[] }
export interface LodgeTreasuryExpense { id:string; organizationId:string; currency?:'CLP'|'USD'; category:string; amount:number; expenseDate:string; description:string; evidenceReference:string|null; approvalStatus:'pending_approval'|'approved'; recordedBySubject:string; approvedBySubject:string|null; approvedAtUtc:string|null; recordedAtUtc:string }
export interface LodgeTreasuryIncome { id:string; organizationId:string; category:string; amount:number; incomeDate:string; description:string; evidenceReference:string|null; recordedBySubject:string; recordedAtUtc:string }
export interface LodgeCashSummary { organizationId:string; currency?:'CLP'|'USD'; asOf:string; openingBalance:number; cumulativeIncome:number; cumulativeExpense:number; cumulativeBalance:number; monthIncome:number; monthExpense:number; monthBalance:number; pendingExpenses:number }
export interface LodgeTreasuryReconciliation { id:string; organizationId:string; currency?:'CLP'|'USD'; from:string; to:string; openingBalance:number; income:number; authorizedExpenses:number; pendingExpenses:number; closingBalance:number; observedBalance:number; difference:number; movementCount:number; evidenceReference:string|null; notes:string|null; recordedBySubject:string; recordedAtUtc:string }
export interface UnrecoveredDue { id:string;organizationId:string;withdrawalRequestId:string;chargeId:string;memberId:string;memberDisplayName:string;periodYear:number;periodMonth:number;recognitionDate:string;currency:string;chargedAmount:number;paidAmount:number;amount:number;evidenceReference:string;recordedBySubject:string;recordedAtUtc:string }
export interface UnrecoveredDueCandidate { withdrawalRequestId:string;memberId:string;memberDisplayName:string;withdrawalDate:string;currency:string;outstandingAmount:number }
export interface RecognizeUnrecoveredDuesRequest { withdrawalRequestId:string;recognitionDate:string;currency:string;nonPaymentConfirmed:boolean;evidenceReference:string }
export interface LodgeTreasuryReport { unrecoveredDuesTotal?:number;unrecoveredDues?:UnrecoveredDue[]; organizationId:string; currency?:'CLP'|'USD'; from:string; to:string; openingBalance:number; income:number; authorizedExpenses:number; pendingExpenses:number; closingBalance:number; observedBalance:number|null; difference:number|null; reconciliationHistory?:LodgeTreasuryReconciliation[]; monthlyTotals?:{period:string;type:'ingreso'|'egreso';category:string;debit:number;credit:number;net:number;pendingAmount:number;count:number}[]; movements:{transactionId:string;date:string;type:'ingreso'|'egreso';category:string;description:string;amount:number;status:string;reference:string|null;paymentMethod?:string|null;recordedBySubject:string;recordedAtUtc:string;approvedBySubject:string|null;approvedAtUtc:string|null}[] }
export interface LodgeTreasuryYearClosure { id:string; organizationId:string; currency?:'CLP'|'USD'; accountingYear:number; openingBalance:number; income:number; authorizedExpenses:number; closingBalance:number; movementCount:number; closedBySubject:string; closedAtUtc:string }
export interface LodgeTreasuryConfiguration { organizationId:string; currency?:'CLP'|'USD'; openingBalance:number; openingBalanceDate:string; incomeCategories:string; expenseCategories:string }
export interface InstitutionalSpace { id: string; code: string; name: string; spaceType: 'temple' | 'secretariat_room'; location: string | null; capacity: number | null; status?: string; isAvailable?: boolean }
export interface SpaceAvailabilityResponse { fromUtc: string; toUtc: string; total: number; available: number; items: InstitutionalSpace[] }
export type SecretariatDocumentType = 'decree' | 'plancha' | 'communication' | 'ceremony_authorization' | 'ceremony_authorization_plancha'
export type SecretariatPlanchaKind = 'formal_communication' | 'ceremony_authorization'
export interface SecretariatDocument { id: string; documentType: SecretariatDocumentType; planchaKind: SecretariatPlanchaKind | null; documentCode: string; title: string; content: string; organizationId: string | null; relatedCeremonyRequestId: string | null; spaceReservationId: string | null; status: string; issuedAtUtc: string; issuedBySubject: string }
export interface SecretariatDocumentsResponse { total: number; items: SecretariatDocument[] }
export interface GrandSecretariatTenidaItem {
  recordId: string
  lodge: { id: string; name: string; number: string | null }
  meetingId: string
  meetingDate: string
  meetingType: string
  grade: string
  ceremonyType: CeremonyType | null
  modality: 'in_person' | 'virtual'
  title: string | null
  meetingStatus: string
  extractDocumentVersionId: string
  submissionStatus: 'submitted' | 'received' | 'observed'
  submittedAtUtc: string
  reviewedAtUtc: string | null
  reviewNotes: string | null
}
export interface GrandSecretariatTenidasResponse { total: number; items: GrandSecretariatTenidaItem[] }
export interface CreateSpaceRequest { code: string; name: string; spaceType: 'temple' | 'secretariat_room'; location?: string | null; capacity?: number | null }
export interface CreateReservationRequest { spaceId: string; organizationId: string; ceremonyRequestId?: string | null; purpose: string; startsAtUtc: string; endsAtUtc: string; notes?: string | null }
export interface IssueDocumentRequest { documentType: 'decree' | 'plancha'; planchaKind?: 'formal_communication' | null; title: string; content: string; organizationId?: string | null }
export type CeremonyType = 'initiation' | 'affiliation' | 'wage_increase' | 'exaltation' | 'incorporation'
export interface CreateAdmissionCaseRequest {
  organizationId: string
  admissionType: 'affiliation' | 'incorporation'
  affiliationMode?: 'simple' | 'activation' | null
  withdrawalLetterGrantedDate?: string | null
  memberId?: string | null
  personId: string
  originOrganizationId?: string | null
  originLodgeName?: string | null
  originLodgeNumber?: string | null
  originObedience?: string | null
  degree?: string | null
  wageIncreaseEvidenceApplies?: boolean
  exaltationEvidenceApplies?: boolean
  hasPeaceAndFriendshipPact?: boolean | null
  previousRejectionDate?: string | null
  rejectionCausesRemedied?: boolean | null
}
export interface AdmissionCaseResponse { id: string; organizationId: string; admissionType: string; affiliationMode: string | null; withdrawalLetterGrantedDate: string | null; memberId: string | null; personId: string; status: string; createdAtUtc: string }
export interface AdmissionEvidenceItem { id: string; admissionCaseId: string; evidenceType: string; documentVersionId: string | null; evidenceDate: string | null; sourceReference: string | null; reviewStatus: string; reviewedAtUtc: string | null; notes: string | null; createdAtUtc: string }
export interface AdmissionDecisionItem { id: string; admissionCaseId: string; decisionType: string; status: string; asOfDate: string; sourceReference: string | null; notes: string | null; recordedBySubject?: string; recordedAtUtc: string }
export interface AdmissionCaseDetail extends AdmissionCaseResponse { evidence: AdmissionEvidenceItem[]; decisions: AdmissionDecisionItem[] }
export interface AdmissionCaseListItem extends AdmissionCaseResponse { evidenceCount: number; latestEvidenceStatus: string | null }
export interface AddAdmissionEvidenceRequest { evidenceType: string; documentVersionId: string; evidenceDate?: string | null; sourceReference?: string | null; notes?: string | null }
export interface AdmissionEvidenceReviewRequest { status: 'approved' | 'observed' | 'rejected'; asOfDate: string; sourceReference: string; notes?: string | null }
export interface AdmissionProcedureResponse { caseId: string; status: string; canProceedToCeremonyRequest: boolean; requirements: Array<{code:string;status:string;reason:string}>; actions: {canManageLodge:boolean;canReviewSignature:boolean;canReviewArticle23:boolean;canProvideGrandMasterDecision:boolean} }
export type AdmissionProcedureAction = 'decisiones/presentacion-primer-grado' | 'decisiones/tercer-grado' | 'decisiones/balotaje-primer-grado' | 'comision-informacion' | 'comision-informacion/conclusion' | 'revision-articulo-2-3' | 'decisiones/indulto-gran-maestria' | 'decisiones/reconocimiento-regularidad' | 'decisiones/gran-maestria-aceptacion-especial'
export interface AdmissionProcedurePayload { status?: 'approved' | 'rejected'; asOfDate?: string; sourceReference: string; notes?: string | null; memberIds?: string[]; appointmentDate?: string; completed?: boolean; approved?: boolean; hasRayamiento?: boolean; hasTribunalForcedWithdrawal?: boolean; originObedienceRecognized?: boolean | null }
export interface MaterializeAdmissionRequest { effectiveDate: string; evidenceReference: string }
export interface MaterializeAdmissionResponse { idempotent: boolean; membershipId?: string; admissionCaseId?: string; memberId?: string; effectiveDate?: string | null; membership?: { id: string; memberId: string; organizationId: string; startDate: string | null; status: string } }
export type CeremonyRequestStatus = 'draft' | 'under_review' | 'eligible' | 'observed' | 'rejected' | 'authorized'
export type CeremonyValidationStatus = 'pending' | 'approved' | 'observed' | 'rejected' | 'not_applicable' | 'exception_approved'
export interface GrandSecretariatCeremonyQueueItem {
  id: string; organizationId: string; organizationName: string; organizationNumber: string | null; ceremonyType: CeremonyType; proposedDate: string | null; status: string; formalAuthorizationIssued: boolean
  spaceReservationId: string | null; spaceName: string | null; reservationStartsAtUtc: string | null; reservationEndsAtUtc: string | null; createdAtUtc: string
}
export interface GrandSecretariatCeremonyQueueResponse { total: number; items: GrandSecretariatCeremonyQueueItem[] }
export interface CeremonyQueueRequirement { code: string; name: string; status: string; reason: string }
export interface CeremonyQueuePublication { status: string; requiredDays: number; completedDays: number; publishedFromUtc: string; publishedUntilUtc: string | null }
export interface CeremonyRightSummary { amount: number; currency: string; paid: number; balance: number; source: string }
export interface TreasuryCeremonyRightItem extends CeremonyRightSummary { id: string; organizationId: string; organizationName: string; organizationNumber: string | null; ceremonyType: CeremonyType; proposedDate: string | null; subjectDisplayName: string }
export interface TreasuryCeremonyRightsResponse { total: number; items: TreasuryCeremonyRightItem[]; unpriced?:{id:string;organizationId:string;organizationName:string;ceremonyType:string;reason:string}[] }
export interface CeremonyQueueEligibility { status: string; canAuthorize: boolean; requirements: CeremonyQueueRequirement[]; publication: CeremonyQueuePublication | null; ceremonyRight?: CeremonyRightSummary | null }
export interface AdvancementLiveEligibility {
  canAuthorize: boolean
  requirements: CeremonyQueueRequirement[]
  advancement?: {
    ruleVersion: string
    meetingAttendance: number
    instructionAttendance: number
    certifiedPaperCount: number
    twoDifferentKindsCertified: boolean
    institutionalContinuityCertified: boolean
    decision: { canProceed: boolean; mode: string; requirements: { code: string; name: string; minimum: number; achieved: number; complies: boolean; status: string }[] }
  } | null
}
export interface AdvancementPaperAttestationCandidate {
  workPaperDocumentId: string
  workPaperVersionId: string
  title: string
  meetingId: string
  extractVersionId: string
  fullMinuteVersionId: string
  presentationDate: string
}
export interface AdvancementPaperAttestation {
  id: string
  workPaperDocumentId: string
  workPaperVersionId: string
  workKind: string
  meetingId: string
  presentationDate: string
  status: string
  councilApprovalReference: string | null
  reviewedAtUtc: string | null
}
export type AdvancementPresentationRequest = Omit<AdvancementPaperAttestationCandidate, 'title'> & { workKind: 'degree_symbolism' | 'masonic_general_culture' }
export interface AdvancementAttestationReviewRequest { approved: boolean; councilApprovalReference: string | null; reviewNotes: string | null }
export interface CeremonyQueueActions {
  canValidateInternalAffairs: boolean
  canPublishCandidate: boolean
  canAuthorize: boolean
  canAuthorizeAfterLiveReview?: boolean
  canSubmitAdvancementEvidence?: boolean
  canReviewAdvancementEvidence?: boolean
}
export interface CeremonyReviewQueueItem {
  id: string
  organizationId: string
  organizationName: string
  organizationNumber: string | null
  ceremonyType: CeremonyType
  subjectDisplayName: string
  proposedDate: string | null
  status: CeremonyRequestStatus | string
  eligibility: CeremonyQueueEligibility
  actions: CeremonyQueueActions
  createdAtUtc: string
}
export interface CeremonyReviewQueueResponse { total: number; items: CeremonyReviewQueueItem[] }
export interface CeremonyInternalAffairsValidationRequest { status: Exclude<CeremonyValidationStatus, 'pending' | 'not_applicable'>; sourceReference?: string | null; notes?: string | null }
export interface InitiationCompletionResponse { id: string; status: string; memberId: string; membershipStatus: string; degree: string; effectiveDate: string; documentCode: string }
export interface InitialDeliberationRequest { deliberationDate: string; presentVoters: number; votesInFavor: number; minimumWaitingDays?: number; sourceReference: string }
export interface InitialDeliberationResponse { id: string; validationStatus: 'approved' | 'observed' | 'rejected'; code: string; reason: string; ceremonyStatus: string }
export interface CandidatePublicationWorkflowResponse { id: string; ceremonyRequestId: string; publishedFromUtc: string; requiredDays: number; ruleCode: string; status: string; alreadyPublished: boolean; notificationRecipients: number; notificationsCreated: number }
export type CandidateInterviewResult = 'favorable' | 'desfavorable'
export interface CandidateInterviewEvidence { interviewDate: string; interviewerDisplayName: string; summary: string; result: CandidateInterviewResult; documentVersionId: string }
export interface InterviewPackageRequest { asOfDate: string; interviews: CandidateInterviewEvidence[]; confidentialQuestionnaireAvailable: boolean; confidentialQuestionnaireReference: string | null; autobiographyAvailable: boolean; autobiographyReference: string | null }
export interface InterviewPackageResponse { id: string; validationStatus: 'approved' | 'observed' | 'rejected'; code: string; reason: string; completedInterviews: number; ceremonyStatus: string }
export interface InterviewDocumentResponse { interviewId: string; documentVersionId: string; fileName: string; result: CandidateInterviewResult; summary: string; sizeBytes: number }
export interface ThirdDegreeReviewRequest { reviewDate: string; presentVoters: number; votesInFavor: number; votesAgainst: number; abstentions: number; openVoteApproved: boolean; sourceReference: string }
export interface ThirdDegreeReviewResponse { thirdDegree: { id: string; status: 'approved' | 'observed' | 'rejected'; code: string; reason: string }; status: string }
export interface FinalBallotRound { procedureNumber: 1 | 2 | 3; eligibleVoters: number; whiteBallots: number; blackBallots: number }
export interface FinalBallotRequest { ballotDate: string; ballots: FinalBallotRound[]; ballotApproved: boolean; sourceReference: string }
export interface FinalBallotResponse { id: string; validationStatus: 'approved' | 'observed' | 'rejected'; asOfDate: string; code: string; reason: string; ceremonyStatus: string }
export interface InitiationRequestSubmission { submissionDate: string; proposedCeremonyDate: string; venerableApproval: boolean; secretaryDisplayName: string; sourceReference: string }
export interface InitiationRequestSubmissionResponse { id: string; validationStatus: 'approved'; proposedDate: string; ceremonyStatus: string; alreadySubmitted: boolean }
export interface OrderRejectionAlert { personId: string; firstNames: string; lastNames: string; workshopName: string; workshopNumber: string | null; rejectionDate: string; reason: string; sourceReference: string | null; notes: string | null }
export interface OrderRejectionAlertResponse { total: number; items: OrderRejectionAlert[] }
export interface RePresentationReviewRow {
  requestId:string; validationId:string; organizationId:string; workshopName:string;
  personName:string; status:string; sourceReference:string|null; recordedAtUtc:string; requestStatus:string;
  originalEvidenceId?:string; originalSourceReference?:string|null
}
export interface RePresentationReviewResponse { total:number; items:RePresentationReviewRow[] }
export interface RePresentationReviewDecision { status:'approved'|'observed'|'rejected'; sourceReference:string; notes?:string|null }
export interface RegimenInteriorSummary {
  scope: 'order' | 'organization'; organizationId: string | null; asOf: string; period: { from: string; to: string }
  members: { totalRelated: number; currentlyAffiliated: number; active: number; inactive: number; currentWithBlockingStatus: number }
  events: { voluntaryWithdrawals: number; forcedWithdrawals: number; reinstatements: number; deaths: number; transfers: number }
  financialRegularity: { source: string; currentAffiliations: number; upToDate: number; delinquent: number; pending: number; exempt: number; withoutStatus: number; delinquentMembersDistinct: number }
  degreeDistribution: Record<string, number>; pendingTransfers: number
}
export type TreasuryRegularityStatus = 'up_to_date' | 'delinquent' | 'pending' | 'exempt'
export type HospitalariaRegularityStatus = 'up_to_date' | 'overdue' | 'pending' | 'exempt'
export interface WorkshopRegularitySnapshot {
  id?: string; organizationId?: string; memberId?: string | null; scope?: string; status: string; asOfDate: string; sourceReference?: string | null; notes?: string | null; recordedAtUtc?: string
}
export interface WorkshopRegularityRequest { status: string; asOfDate: string; sourceReference?: string | null; notes?: string | null }

export type HospitalariaMovementType = 'income' | 'expense'
export type HospitalariaMovementCategory = 'death_replenishment' | 'annual_replenishment_fund' | 'charity_bag' | 'voluntary_contribution' | 'initiation_fee' | 'charity_aid' | 'supplies' | 'ceremony'
export interface LodgeHospitalariaMovement {
  id:string; organizationId:string; movementType:HospitalariaMovementType; category:HospitalariaMovementCategory; amount:number; movementDate:string
  memberReference:string|null; destination:string|null; evidenceReference:string|null; observation:string|null
  approvalStatus:'pending_approval'|'approved'|'not_required'; approvalSource:'venerable_master'|'lodge_council'|null; councilDecisionId:string|null
  approvedBySubject:string|null; approvedAtUtc:string|null; recordedAtUtc:string
}
export interface CreateLodgeHospitalariaMovementRequest {
  movementType:HospitalariaMovementType; category:HospitalariaMovementCategory; amount:number; movementDate:string
  memberReference?:string|null; destination?:string|null; evidenceReference?:string|null; observation?:string|null
}
export interface LodgeHospitalariaSummary {
  organizationId:string; from:string; to:string; income:number; approvedExpenses:number; periodNet:number; pendingExpenses:number; movements:number
  categories:Array<{category:string;total:number;count:number}>; items:LodgeHospitalariaMovement[]
}
export interface HospitalariaCouncilAidDecision { id:string; sessionId:string; sessionDate:string; subject:string; amount:number|null }
export interface HospitalariaCouncilFinancialReview { id:string; sessionId:string; sessionDate:string; periodLabel:string; conclusion:string }
export interface HospitalariaMonthlySubmission {
  id:string; organizationId:string; periodYear:number; periodMonth:number; cutoffDate:string
  incomeAmount:number; approvedExpenseAmount:number; periodNetAmount:number; movementCount:number; pendingExpenseCount:number
  replenishmentDueAmount:number; replenishmentPaidAmount:number; differenceAmount:number; paymentReference:string|null
  councilFinancialReviewId:string|null; status:'draft'|'submitted'|'observed'|'reconciled'; sourceReference:string|null
  createdAtUtc:string; submittedAtUtc:string|null; reviewedAtUtc:string|null; reviewNotes:string|null
}
export interface UpsertHospitalariaMonthlySubmissionRequest {
  replenishmentDueAmount:number; replenishmentPaidAmount:number; paymentReference?:string|null; councilFinancialReviewId?:string|null; sourceReference?:string|null
}
export interface GrandHospitalariaSubmission extends HospitalariaMonthlySubmission {
  organizationName:string; organizationNumber:string|null
}
export interface HospitalariaSubmissionListResponse<T = HospitalariaMonthlySubmission> { total:number; items:T[] }


export interface HospitalariaReplenishmentRate { decreeNumber?:string|null; decreeDate?:string|null; id:string; amountPerActiveMember:number; effectiveFrom:string; effectiveUntil:string|null; sourceReference:string; createdBySubject?:string }
export interface DeathReplenishmentPayment { id:string; amount:number; paymentMethod:string; paymentDate:string; receiptNumber:string; reference:string }
export interface DeathReplenishmentObligation { id:string; caseId:string; deathDate:string; deceasedDisplayName:string; memberId:string; memberDisplayName:string; amountDue:number; paidAmount:number; balance:number; status:'pending'|'partial'|'paid'; payments:DeathReplenishmentPayment[] }
export interface DeathReplenishmentTransfer { id:string; organizationId:string; organizationName?:string; submissionNumber?:number; amount:number; expectedAmount:number; transferDate:string; reference:string; status:'submitted'|'observed'|'reconciled'; reviewNotes?:string|null }
export interface DeathReplenishmentCase { id:string; deathDate:string; deceasedDisplayName:string; amountPerActiveMember:number; obligatedMembers:number; dueAmount:number; paidAmount:number; pendingMembers:number; transfers:DeathReplenishmentTransfer[] }
export interface WorkshopDeathReplenishments { organizationId:string; items:DeathReplenishmentObligation[]; cases:Array<{caseId:string;deathDate:string;deceasedDisplayName:string;dueAmount:number;paidAmount:number;allPaid:boolean;transfer:Pick<DeathReplenishmentTransfer,'id'|'amount'|'reference'|'status'|'transferDate'>|null}> }

export interface TreasuryStatementLine {
  id: string; memberId: string | null; membershipId: string | null; degreeCodeAtCutoff: string; officeCodeAtCutoff: string | null
  rut?: string | null; firstNames?: string | null; lastNames?: string | null
  baseAmount: number; adjustmentAmount: number; payableAmount: number; adjustmentType: string | null; authorizationReference: string | null
  observation: string | null; identityMatchStatus: string; contributionType: LodgeFeeType
}
export interface TreasuryFeeBreakdown { feeType: LodgeFeeType; members: number; amount: number }
export interface TreasuryStatementPayment { id: string; paymentMethod: string; paymentDate: string; amount: number; payerDisplayName: string | null; reference: string | null; recordedAtUtc?: string }
export interface TreasuryStatement {
  id: string; organizationId: string; periodYear: number; periodMonth: number; cutoffDate: string; status: string; currency?:'CLP'|'USD'; sourceReference: string | null
  expectedAmount: number; transferAmount: number; depositAmount: number; paidAmount: number; differenceAmount: number; unresolvedIdentities: number
  feeBreakdown: TreasuryFeeBreakdown[]; lines: TreasuryStatementLine[]; payments: TreasuryStatementPayment[]; submittedAtUtc: string | null; reconciledAtUtc: string | null; bankReceiptConfirmedBySubject?:string|null; bankReceiptConfirmedAtUtc?:string|null; closedAtUtc: string | null
}
export interface CreateTreasuryStatementRequest { periodYear: number; periodMonth: number; cutoffDate: string; sourceReference?: string | null }
export interface TreasuryStatementSummary { id: string; organizationId: string; periodYear: number; periodMonth: number; cutoffDate: string; status: string; sourceReference: string | null; submittedAtUtc: string | null; reconciledAtUtc: string | null; closedAtUtc: string | null }
export interface TreasuryStatementListResponse { total: number; items: TreasuryStatementSummary[] }
export interface GenerateTreasuryLinesRequest { apprenticeAmount: number; fellowcraftAmount: number; masterAmount: number }
export interface AddTreasuryPaymentRequest { paymentMethod: 'transfer' | 'deposit'; paymentDate: string; amount: number; payerDisplayName?: string | null; payerRut?: string | null; reference?: string | null }
export type AccessTokenProvider = () => Promise<string | null>
export interface PmgmApiClientOptions { baseUrl?: string; getAccessToken?: AccessTokenProvider; useMocks?: boolean; onUnauthorized?: () => Promise<void> }

export class PmgmApiHttpError extends Error { constructor(readonly status: number, message: string, readonly code?: string) { super(message); this.name = 'PmgmApiHttpError' } }

const mockCandidates: CandidatePublication[] = [
  { displayName: 'Persona Demostrativa Uno', workshopName: 'Taller Demostrativo Nº 1', workshopNumber: '1', publishedFromUtc: '2026-08-25T15:00:00Z', publishedUntilUtc: null, requiredDays: 20, elapsedDays: 13, complianceDateUtc: '2026-09-14T15:00:00Z', ruleCode: 'initiation.publication.minimum_days', status: 'published' },
  { displayName: 'Persona Demostrativa Dos', workshopName: 'Taller Demostrativo Nº 23', workshopNumber: '23', publishedFromUtc: '2026-08-15T18:00:00Z', publishedUntilUtc: null, requiredDays: 20, elapsedDays: 23, complianceDateUtc: '2026-09-04T18:00:00Z', ruleCode: 'initiation.publication.minimum_days', status: 'published' },
]
const mockSession: SessionProfile = {
  displayName: 'Usuario demostrativo',
  accessScope: 'order',
  capabilities: {
    canApproveTransfers: true,
    canRunRegimenInteriorReports: true,
    canManageGrandSecretariat: true,
    canManageTreasuryRegularity: true,
    canManageHospitalariaRegularity: true,
    canEvaluateCeremonies: true,
    canReviewCeremonies: true,
    canValidateCeremonyInternalAffairs: true,
    canAuthorizeCeremonies: true,
    canManagePrivacy: true,
    canManageLodgeTreasury: true,
    canConfigureSystem: true,
    canManageAccessProfiles: true,
  },
}
const publicationFieldsCode = 'system.publication.candidate.visible_fields'
const approvedPublicationFields = 'Fotografía|Nombre completo|Taller'
const chileToday = () => new Intl.DateTimeFormat('sv-SE', { timeZone: 'America/Santiago' }).format(new Date())
const defaultMockSystemSettings: SystemSetting[] = [
  { code:publicationFieldsCode,category:'Publicaciones',label:'Campos de publicación aprobados',valueType:'list',value:approvedPublicationFields,effectiveFrom:'2026-01-01',sourceReference:'Decisión aprobada REQ-025',status:'default' },
  { code:'system.workflow.initiation.approval_steps',category:'Flujos',label:'Aprobaciones de iniciación',valueType:'list',value:'Régimen Interior|Gran Tesorería|Gran Hospitalaria|Gran Secretaría|Gran Maestría',effectiveFrom:'2026-01-01',sourceReference:'Protocolo 2026',status:'default' },
  { code:'system.publication.candidate.minimum_days',category:'Publicaciones',label:'Días mínimos de publicación',valueType:'integer',value:'20',effectiveFrom:'2026-01-01',sourceReference:'Protocolo 2026',status:'default' },
  { code:'system.interviews.minimum_count',category:'Procesos',label:'Entrevistas mínimas',valueType:'integer',value:'3',effectiveFrom:'2026-01-01',sourceReference:'Protocolo 2026',status:'default' },
  { code:'system.rejection.block_months',category:'Procesos',label:'Meses de bloqueo tras rechazo',valueType:'integer',value:'12',effectiveFrom:'2026-01-01',sourceReference:'Reglamento General art. 1.5',status:'default' },
  { code:'system.library.document_types',category:'Biblioteca',label:'Tipos de publicación',valueType:'list',value:'Plancha|Libro|Revista|Ritual|Historia|Circular',effectiveFrom:'2026-01-01',sourceReference:'Catálogo institucional QA',status:'default' },
  { code:'system.library.catalog_fields',category:'Biblioteca',label:'Campos de catalogación',valueType:'list',value:'Autor|Título|Grado|Tema|Fecha|Palabras clave',effectiveFrom:'2026-01-01',sourceReference:'Catálogo in…35817 tokens truncated…ganizationId: string, payload: WorkshopRegularityRequest): Promise<WorkshopRegularitySnapshot> {
    if (this.useMocks) { this.assertMockGrandHospitalariaAccess('write'); const snapshot = mockRegularitySnapshot(organizationId, payload, 'hospitalaria'); this.mockHospitalaria.set(organizationId, snapshot); return snapshot }
    return this.postJson<WorkshopRegularitySnapshot>(`/api/hospitalaria/talleres/${encodeURIComponent(organizationId)}/regularidad`, payload)
  }

  async getSecretariatAvailability(fromUtc: string, toUtc: string): Promise<SpaceAvailabilityResponse> { if (this.useMocks) { const items = this.mockSpaces.map(space => ({ ...space, isAvailable: !this.mockBusySpaces.has(space.id) })); return { fromUtc, toUtc, total: items.length, available: items.filter(x => x.isAvailable).length, items } } const query = new URLSearchParams({ fromUtc, toUtc }); return this.request<SpaceAvailabilityResponse>(`/api/gran-secretaria/espacios/disponibilidad?${query}`) }
  async getSecretariatDocuments(): Promise<SecretariatDocumentsResponse> { if (this.useMocks) return { total: this.mockDocuments.length, items: [...this.mockDocuments] }; return this.request<SecretariatDocumentsResponse>('/api/gran-secretaria/documentos') }
  async getSubmittedTenidas(): Promise<GrandSecretariatTenidasResponse> {
    if (this.useMocks) return { total: this.mockSubmittedTenidas.length, items: this.mockSubmittedTenidas.map(item => ({ ...item, lodge: { ...item.lodge } })) }
    return this.request<GrandSecretariatTenidasResponse>('/api/gran-secretaria/tenidas')
  }
  async reviewSubmittedTenida(recordId: string, decision: 'received' | 'observed', notes?: string | null): Promise<{ id:string; status:string }> {
    if (this.useMocks) {
      const item=this.mockSubmittedTenidas.find(value=>value.recordId===recordId); if(!item) throw new Error('La Tenida remitida no existe.')
      item.submissionStatus=decision; item.reviewedAtUtc=new Date().toISOString(); item.reviewNotes=notes?.trim()||null
      return { id: recordId, status: item.submissionStatus }
    }
    return this.postJson<{ id:string; status:string }>(`/api/gran-secretaria/tenidas/${encodeURIComponent(recordId)}/revision`, { decision, notes: notes ?? null })
  }
  async downloadSubmittedTenidaExtract(recordId: string): Promise<Blob> {
    if (this.useMocks) return new Blob(['Extracto PDF demostrativo'], { type: 'application/pdf' })
    const headers=new Headers({ Accept:'application/pdf' }); const token=await this.getAccessToken?.(); if(!token) throw new Error('Debe ingresar para descargar el extracto.'); headers.set('Authorization', `Bearer ${token}`)
    const response=await fetch(`${this.baseUrl}/api/gran-secretaria/tenidas/${encodeURIComponent(recordId)}/extracto`, { credentials:'omit', redirect:'error', cache:'no-store', headers })
    if(!response.ok){ if(response.status===401) await this.onUnauthorized?.(); throw new PmgmApiHttpError(response.status, response.status===403?'Su cuenta no tiene permiso para descargar este extracto.':`La API respondió ${response.status} ${response.statusText}.`) }
    return response.blob()
  }
  async getSecretariatCeremonyQueue(): Promise<GrandSecretariatCeremonyQueueResponse> { if (this.useMocks) return { total: this.mockCeremonies.length, items: this.mockCeremonies.map(item => ({ ...item })) }; return this.request<GrandSecretariatCeremonyQueueResponse>('/api/institutional/gran-secretaria/ceremonias-autorizadas') }
  async createSecretariatSpace(payload: CreateSpaceRequest): Promise<InstitutionalSpace> { if (this.useMocks) { const space: InstitutionalSpace = { id: crypto.randomUUID(), ...payload, location: payload.location ?? null, capacity: payload.capacity ?? null, status: 'active' }; this.mockSpaces.push(space); return space } return this.postJson<InstitutionalSpace>('/api/gran-secretaria/espacios', payload) }
  async createSecretariatReservation(payload: CreateReservationRequest): Promise<{ id: string; status: string }> {
    if (this.useMocks) {
      if (this.mockBusySpaces.has(payload.spaceId)) throw new Error('El templo o sala ya está reservado en ese horario.')
      const ceremony = payload.ceremonyRequestId ? this.mockCeremonies.find(item => item.id === payload.ceremonyRequestId) : undefined
      if (payload.ceremonyRequestId && !ceremony) throw new Error('La ceremonia indicada no existe en la bandeja autorizada.')
      if (ceremony && ceremony.organizationId !== payload.organizationId) throw new Error('La ceremonia no corresponde al Taller indicado.')
      const id = crypto.randomUUID(); this.mockBusySpaces.add(payload.spaceId)
      if (ceremony) { const space = this.mockSpaces.find(item => item.id === payload.spaceId); ceremony.spaceReservationId = id; ceremony.spaceName = space?.name ?? 'Espacio institucional'; ceremony.reservationStartsAtUtc = payload.startsAtUtc; ceremony.reservationEndsAtUtc = payload.endsAtUtc }
      return { id, status: 'reserved' }
    }
    return this.postJson<{ id: string; status: string }>('/api/gran-secretaria/reservas', payload)
  }
  async issueSecretariatDocument(payload: IssueDocumentRequest): Promise<SecretariatDocument> { if (this.useMocks) { const kind=payload.documentType==='plancha'?(payload.planchaKind??'formal_communication'):null; const document: SecretariatDocument = { id: crypto.randomUUID(), documentType: payload.documentType, planchaKind: kind, documentCode: `${payload.documentType === 'decree' ? 'DEC' : 'PLA-COM'}-DEMO-${String(this.mockDocuments.length + 1).padStart(3, '0')}`, title: payload.title, content: payload.content, organizationId: payload.organizationId ?? null, relatedCeremonyRequestId: null, spaceReservationId: null, status: 'issued', issuedAtUtc: new Date().toISOString(), issuedBySubject: 'demo' }; this.mockDocuments.unshift(document); return document } return this.postJson<SecretariatDocument>('/api/gran-secretaria/documentos', payload) }
  async issueSecretariatCeremonyAuthorization(ceremonyRequestId: string, spaceReservationId: string | null = null): Promise<SecretariatDocument> {
    if (this.useMocks) {
      const ceremony = this.mockCeremonies.find(item => item.id === ceremonyRequestId); if (!ceremony) throw new Error('La ceremonia indicada no existe.'); if (ceremony.formalAuthorizationIssued) throw new Error('La ceremonia ya cuenta con autorización formal vigente.'); if (spaceReservationId && ceremony.spaceReservationId !== spaceReservationId) throw new Error('La reserva indicada no corresponde a esta ceremonia.'); ceremony.formalAuthorizationIssued = true
      const document: SecretariatDocument = { id: crypto.randomUUID(), documentType: 'plancha', planchaKind: 'ceremony_authorization', documentCode: `PLA-AUT-CER-DEMO-${String(this.mockDocuments.length + 1).padStart(3, '0')}`, title: `Plancha de Autorización de Ceremonia — ${ceremonyTypeLabel(ceremony.ceremonyType)}`, content: `Plancha formal de autorización demostrativa para ${ceremony.organizationName}. No constituye Decreto.`, organizationId: ceremony.organizationId, relatedCeremonyRequestId: ceremony.id, spaceReservationId, status: 'issued', issuedAtUtc: new Date().toISOString(), issuedBySubject: 'demo' }; this.mockDocuments.unshift(document); return document
    }
    return this.postJson<SecretariatDocument>(`/api/gran-secretaria/ceremonias/${encodeURIComponent(ceremonyRequestId)}/autorizacion`, { spaceReservationId })
  }

  private requireMockReviewCeremony(id: string): CeremonyReviewQueueItem { const item = this.mockReviewCeremonies.find(value => value.id === id); if (!item) throw new Error('La ceremonia indicada no existe en la bandeja.'); return item }
  private requireMockTreasuryStatement(id: string): TreasuryStatement { const item = this.mockTreasuryStatements.get(id); if (!item) throw new Error('El cuadro mensual indicado no existe.'); return item }
  private ensureMockHospitalariaMovements(organizationId:string):LodgeHospitalariaMovement[]{
    let items=this.mockLodgeHospitalariaMovements.get(organizationId)
    if(!items){items=defaultHospitalariaMovements(organizationId);this.mockLodgeHospitalariaMovements.set(organizationId,items)}
    return items
  }
  private requireMockHospitalariaMovement(id:string):LodgeHospitalariaMovement{for(const rows of this.mockLodgeHospitalariaMovements.values()){const item=rows.find(x=>x.id===id);if(item)return item}throw new Error('El movimiento de Hospitalaria no existe.')}
  private requireMockHospitalariaSubmission(id:string):HospitalariaMonthlySubmission{const item=[...this.mockHospitalariaSubmissions.values()].find(x=>x.id===id);if(!item)throw new Error('La rendición de Hospitalaria no existe.');return item}
  async listAllSpaceRequests(status?: SpaceRequestStatus): Promise<SpaceRequestList> {
    if (this.useMocks) { const items = mockSpaceRequests.listAll(status); return { total: items.length, items } }
    return this.request<SpaceRequestList>(`/api/gran-secretaria/solicitudes-espacio${status ? `?status=${status}` : ''}`)
  }
  async approveSpaceRequest(id: string, spaceId: string): Promise<SpaceRequest> {
    if (this.useMocks) return mockSpaceRequests.decide(id, 'approved', null)
    return this.postJson<SpaceRequest>(`/api/gran-secretaria/solicitudes-espacio/${encodeURIComponent(id)}/aprobar`, { spaceId })
  }
  async rejectSpaceRequest(id: string, reason: string): Promise<SpaceRequest> {
    if (this.useMocks) return mockSpaceRequests.decide(id, 'rejected', reason)
    return this.postJson<SpaceRequest>(`/api/gran-secretaria/solicitudes-espacio/${encodeURIComponent(id)}/rechazar`, { reason })
  }
  private postJson<T>(path: string, payload: unknown): Promise<T> { return this.request<T>(path, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload) }) }
  private async optionalGet<T>(path: string): Promise<T | null> { try { return await this.request<T>(path) } catch (error) { if (error instanceof PmgmApiHttpError && error.status === 404) return null; throw error } }
  async createAdmissionCase(payload: CreateAdmissionCaseRequest): Promise<AdmissionCaseResponse> {
    if (this.useMocks) {
      validateDemoAdmissionIdentity(payload, this.externalIncorporationDemo.people)
      if (payload.admissionType === 'affiliation') {
        const expected = affiliationModeForDate(payload.withdrawalLetterGrantedDate ?? '')
        if (!expected) throw new Error('Indique una fecha válida de otorgamiento de la Carta de Retiro Voluntario, sin fecha futura.')
        if (payload.affiliationMode !== expected) throw new Error('La modalidad no corresponde a la antigüedad de la Carta de Retiro Voluntario.')
      }
      return { id: crypto.randomUUID(), organizationId: payload.organizationId, admissionType: payload.admissionType, affiliationMode: payload.affiliationMode ?? null, withdrawalLetterGrantedDate: payload.withdrawalLetterGrantedDate ?? null, memberId: payload.memberId ?? null, personId: payload.personId, status: 'under_review', createdAtUtc: new Date().toISOString() }
    }
    return this.postJson<AdmissionCaseResponse>('/api/admisiones/expedientes', payload)
  }

  async searchAdmissionPeople(input: AdmissionPersonSearch): Promise<AdmissionPersonSearchResponse> {
    if (this.useMocks) return lookupDemoAdmissionPeople(input, this.externalIncorporationDemo.people)
    return this.request<AdmissionPersonSearchResponse>(`/api/admisiones/personas-busqueda?${new URLSearchParams({ ...input, query: input.query.trim() })}`)
  }

  async createExternalIncorporation(payload: ExternalIncorporationRequest): Promise<AdmissionCaseResponse> {
    if (this.useMocks) return this.externalIncorporationDemo.create(payload)
    return this.postJson<AdmissionCaseResponse>('/api/admisiones/incorporaciones/persona-nueva', payload)
  }

  async getAdmissionCase(caseId: string): Promise<AdmissionCaseDetail> {
    if (this.useMocks) {
      const item = this.withdrawalReviewDemo
      if (caseId !== item.id) throw new Error('La demo sólo expone el expediente sintético demo-crv-review.')
      return { id: item.id, organizationId: defaultMockOrganizations.find(x => x.number === '23')!.id, admissionType: item.admissionType, affiliationMode: item.affiliationMode, withdrawalLetterGrantedDate: item.withdrawalLetterGrantedDate, memberId: 'demo-member-1', personId: 'demo-person-1', status: item.status, createdAtUtc: item.createdAtUtc, evidence: item.letters.map(letter => ({ id: letter.id, admissionCaseId: item.id, evidenceType: 'withdrawal_letter', documentVersionId: letter.documentVersionId, evidenceDate: letter.evidenceDate, sourceReference: 'SYNTHETIC', reviewStatus: letter.reviewStatus, reviewedAtUtc: letter.reviewedAtUtc, notes: null, createdAtUtc: letter.createdAtUtc })), decisions: item.decisions }
    }
    const response = await this.request<{ admissionCase: AdmissionCaseResponse; evidence: AdmissionEvidenceItem[]; decisions: AdmissionDecisionItem[] }>(`/api/admisiones/expedientes/${encodeURIComponent(caseId)}`)
    return { ...response.admissionCase, evidence: response.evidence, decisions: response.decisions }
  }

  async listAdmissionCases(organizationId?: string, status?: string): Promise<{ total: number; items: AdmissionCaseListItem[] }> {
    if (this.useMocks) {
      return { total: 1, items: [{ id: this.withdrawalReviewDemo.id, organizationId: defaultMockOrganizations.find(x => x.number === '23')!.id, admissionType: this.withdrawalReviewDemo.admissionType, affiliationMode: this.withdrawalReviewDemo.affiliationMode, withdrawalLetterGrantedDate: this.withdrawalReviewDemo.withdrawalLetterGrantedDate, memberId: 'demo-member-1', personId: 'demo-person-1', status: this.withdrawalReviewDemo.status, createdAtUtc: this.withdrawalReviewDemo.createdAtUtc, evidenceCount: this.withdrawalReviewDemo.letters.length, latestEvidenceStatus: this.withdrawalReviewDemo.letters[0]?.reviewStatus ?? null }] }
    }
    const query = new URLSearchParams()
    if (organizationId) query.set('organizationId', organizationId)
    if (status) query.set('status', status)
    return this.request<{ total: number; items: AdmissionCaseListItem[] }>('/api/admisiones/expedientes' + (query.size ? '?' + query.toString() : ''))
  }

  async addAdmissionEvidence(caseId: string, payload: AddAdmissionEvidenceRequest): Promise<AdmissionEvidenceItem> {
    if (this.useMocks) throw new Error('La carga operativa requiere una API institucional; la demo sólo muestra evidencia sintética.')
    return this.postJson<AdmissionEvidenceItem>(`/api/admisiones/expedientes/${encodeURIComponent(caseId)}/evidencias`, payload)
  }

  async reviewAdmissionEvidence(caseId: string, evidenceId: string, payload: AdmissionEvidenceReviewRequest): Promise<{ evidence: AdmissionEvidenceItem; decision: AdmissionDecisionItem }> {
    if (this.useMocks) throw new Error('La revisión operativa requiere una API institucional; la demo sólo muestra evidencia sintética.')
    return this.postJson<{ evidence: AdmissionEvidenceItem; decision: AdmissionDecisionItem }>(`/api/admisiones/expedientes/${encodeURIComponent(caseId)}/evidencias/${encodeURIComponent(evidenceId)}/revision`, payload)
  }

  async getAdmissionProcedure(caseId: string, demoProfileKey: DemoProfileKey = 'brother'): Promise<AdmissionProcedureResponse> {
    if (this.useMocks) {
      const c = await this.getAdmissionCase(caseId)
      const capabilities = getDemoProfile(demoProfileKey).capabilities
      const required = ['article_2_3_review', 'lodge_first_degree_presentation', 'lodge_third_degree_approval', 'lodge_first_degree_ballot']
      const requirements = required.map(code => ({ code, status: c.decisions.find(x => x.decisionType === code)?.status ?? 'observed', reason: 'Registro sintético de demostración; la autorización institucional se realiza en la API instalada.' }))
      return { caseId, status: 'observed', canProceedToCeremonyRequest: false, requirements, actions: { canManageLodge: capabilities.canManageLodgeSecretariat === true, canReviewSignature: capabilities.canManageGrandSecretariat, canReviewArticle23: capabilities.canValidateCeremonyInternalAffairs, canProvideGrandMasterDecision: demoProfileKey === 'grandMaster' || demoProfileKey === 'grandLodge' } }
    }
    return this.request<AdmissionProcedureResponse>(`/api/admisiones/expedientes/${encodeURIComponent(caseId)}/habilitacion-procedimiento`)
  }

  async recordAdmissionProcedure(caseId: string, action: AdmissionProcedureAction, payload: AdmissionProcedurePayload): Promise<AdmissionDecisionItem> {
    if (this.useMocks) {
      if (caseId !== this.withdrawalReviewDemo.id || this.withdrawalReviewDemo.status === 'resolved') throw new Error('Seleccione el expediente sintético abierto de demostración.')
      if (!payload.sourceReference.trim()) throw new Error('Debe indicar la referencia institucional.')
      const types: Record<AdmissionProcedureAction, string> = { 'decisiones/presentacion-primer-grado':'lodge_first_degree_presentation', 'decisiones/tercer-grado':'lodge_third_degree_approval', 'decisiones/balotaje-primer-grado':'lodge_first_degree_ballot', 'comision-informacion':'information_commission_appointed', 'comision-informacion/conclusion':'information_commission_completed', 'revision-articulo-2-3':'article_2_3_review', 'decisiones/indulto-gran-maestria':'grand_master_pardon', 'decisiones/reconocimiento-regularidad':'grand_master_regularity_recognition', 'decisiones/gran-maestria-aceptacion-especial':'grand_master_special_acceptance' }
      const decision = { id: crypto.randomUUID(), admissionCaseId: caseId, decisionType: types[action], status: payload.status ?? ((payload.completed === false || payload.approved === false || payload.hasRayamiento || payload.hasTribunalForcedWithdrawal) ? 'rejected' : 'approved'), asOfDate: payload.asOfDate ?? payload.appointmentDate ?? chileCivilDate(), sourceReference: payload.sourceReference.trim(), notes: payload.notes ?? null, recordedBySubject: 'synthetic-demo', recordedAtUtc: new Date().toISOString() }
      this.withdrawalReviewDemo.decisions.unshift(decision)
      return decision
    }
    return this.postJson<AdmissionDecisionItem>(`/api/admisiones/expedientes/${encodeURIComponent(caseId)}/${action}`, payload)
  }

  async createAdmissionCeremony(caseId: string, payload: { proposedDate: string; notes?: string | null }): Promise<{id:string;status:string;alreadyCreated:boolean}> {
    if (this.useMocks) throw new Error('La solicitud formal requiere la API institucional y sus requisitos completos. La demo conserva únicamente registros sintéticos.')
    return this.postJson(`/api/admisiones/expedientes/${encodeURIComponent(caseId)}/solicitud-ceremonia`, payload)
  }

  async materializeAdmissionCase(caseId: string, payload: MaterializeAdmissionRequest): Promise<MaterializeAdmissionResponse> {
    if (this.useMocks) {
      if (caseId !== this.withdrawalReviewDemo.id) throw new Error('La demo de materialización usa el expediente sintético demo-crv-review.')
      const existing = this.withdrawalReviewDemo.decisions.find(x => x.decisionType === 'membership_materialized')
      if (existing && (existing.asOfDate !== payload.effectiveDate || existing.sourceReference !== payload.evidenceReference.trim())) throw new Error('El expediente ya fue materializado con otros antecedentes.')
      if (existing) return { idempotent: true, membership: { id: 'demo-membership-materialized', memberId: 'demo-member-1', organizationId: defaultMockOrganizations.find(x => x.number === '23')!.id, startDate: payload.effectiveDate, status: 'active' } }
      this.withdrawalReviewDemo.status = 'resolved'
      this.withdrawalReviewDemo.decisions.unshift({ id: crypto.randomUUID(), admissionCaseId: caseId, decisionType: 'membership_materialized', status: 'approved', asOfDate: payload.effectiveDate, sourceReference: payload.evidenceReference.trim(), notes: 'Materialización sintética de demostración.', recordedBySubject: 'secretaria-demo', recordedAtUtc: new Date().toISOString() })
      return { idempotent: false, membershipId: 'demo-membership-materialized', admissionCaseId: caseId }
    }
    return this.postJson<MaterializeAdmissionResponse>(`/api/admisiones/expedientes/${encodeURIComponent(caseId)}/materializar`, payload)
  }

  async reviewWithdrawalLetterSignature(caseId: string, payload: WithdrawalSignatureReviewRequest): Promise<WithdrawalSignatureDecision> {
    if (this.useMocks) {
      if (caseId !== this.withdrawalReviewDemo.id) throw new Error('La demo de revisión usa únicamente el expediente sintético demo-crv-review; la vista operativa sigue pendiente.')
      return reviewWithdrawalSignatureDemo(this.withdrawalReviewDemo, payload)
    }
    return this.postJson<WithdrawalSignatureDecision>(`/api/admisiones/expedientes/${encodeURIComponent(caseId)}/verificaciones/carta-retiro-firma-manuscrita`, payload)
  }

  async correctWithdrawalLetterDate(caseId: string, payload: WithdrawalDateCorrectionRequest): Promise<WithdrawalDateCorrectionResponse> {
    if (this.useMocks) {
      if (caseId !== this.withdrawalReviewDemo.id) throw new Error('La corrección demo usa únicamente el expediente sintético demo-crv-review; el panel operativo sigue pendiente.')
      return correctWithdrawalDateDemo(this.withdrawalReviewDemo, payload)
    }
    return this.postJson<WithdrawalDateCorrectionResponse>(`/api/admisiones/expedientes/${encodeURIComponent(caseId)}/carta-retiro/correccion-fecha`, payload)
  }

  async getOrderOfficeCatalog(): Promise<OrderOfficeCatalog> {
    if (this.useMocks) return { offices: [], officeOptions: [
      { code: 'grand_master', name: 'Gran Maestro', category: 'administrative', isAdjunct: false },
      { code: 'grand_orator', name: 'Gran Orador/a', category: 'administrative', isAdjunct: false },
      { code: 'grand_secretary', name: 'Gran Secretario/a', category: 'administrative', isAdjunct: false },
      { code: 'grand_treasurer', name: 'Gran Tesorero/a', category: 'administrative', isAdjunct: false },
      { code: 'grand_hospitalaria', name: 'Gran Hospitalario/a', category: 'administrative', isAdjunct: false },
      { code: 'internal_affairs', name: 'Régimen Interior', category: 'administrative', isAdjunct: false },
    ] }
    return this.request<OrderOfficeCatalog>('/api/orden/cargos')
  }

  async registerOrderOffice(payload: Record<string, unknown>): Promise<OrderOffice> {
    if (this.useMocks) return { id: crypto.randomUUID(), memberId: String(payload.memberId ?? 'demo-member'), officeType: String(payload.officeCode), period: String(payload.period ?? 'Orden'), startDate: String(payload.startDate), endDate: payload.endDate ? String(payload.endDate) : null }
    return this.request<OrderOffice>('/api/orden/cargos', { method: 'POST', body: JSON.stringify(payload) })
  }

  private async request<T>(path: string, init: RequestInit = {}): Promise<T> {
    const headers = new Headers(init.headers); headers.set('Accept', 'application/json')
    // Un cuerpo JSON (string) sin Content-Type explícito lo rechaza la API con 415.
    if (typeof init.body === 'string' && !headers.has('Content-Type')) headers.set('Content-Type', 'application/json')
    const token = await this.getAccessToken?.(); if (!token) throw new Error('Debe ingresar para consultar la información institucional.'); headers.set('Authorization', `Bearer ${token}`)
    const response = await fetch(`${this.baseUrl}${path}`, { ...init, credentials: 'omit', redirect: 'error', cache: 'no-store', headers })
    if (!response.ok) {
      if (response.status === 401) await this.onUnauthorized?.()
      let message = ''; let code: string | undefined
      try { const body = await response.clone().json() as { message?: string; code?: string }; message = typeof body.message === 'string' ? body.message : ''; code = typeof body.code === 'string' && body.code.length <= 64 ? body.code : undefined } catch { /* respuesta sin JSON */ }
      if (response.status === 403) message = 'Su cuenta no tiene permiso para realizar esta operación.'
      throw new PmgmApiHttpError(response.status, message || `La API respondió ${response.status} ${response.statusText}.`, code)
    }
    return response.json() as Promise<T>
  }
}

export function createDefaultPmgmApiClient(getAccessToken?: AccessTokenProvider, onUnauthorized?: () => Promise<void>): PmgmApiClient { const baseUrl = import.meta.env.VITE_API_BASE_URL ?? ''; const useMocks = import.meta.env.VITE_USE_MOCKS === 'true'; const url = new URL(baseUrl || '/', window.location.origin); if (url.origin !== window.location.origin || url.username || url.password || url.search || url.hash) throw new Error('La API debe usar el mismo origen mediante el proxy institucional.'); return new PmgmApiClient({ baseUrl, useMocks, getAccessToken, onUnauthorized }) }
function sleep(milliseconds: number): Promise<void> { return new Promise(resolve => window.setTimeout(resolve, milliseconds)) }
function mockInitialDeliberation(ceremonyRequestId: string, payload: InitialDeliberationRequest): InitialDeliberationResponse {
  if (!payload.sourceReference.trim()) throw new Error('Debe indicar la referencia del acta o extracto que respalda la deliberación.')
  if (payload.presentVoters <= 0) return { id: ceremonyRequestId, validationStatus: 'observed', code: 'initial_deliberation.quorum', reason: 'Debe existir al menos una persona habilitada presente para registrar la votación.', ceremonyStatus: 'under_review' }
  if (payload.votesInFavor < 0 || payload.votesInFavor > payload.presentVoters) return { id: ceremonyRequestId, validationStatus: 'observed', code: 'initial_deliberation.votes', reason: 'La cantidad de votos favorables no es válida.', ceremonyStatus: 'under_review' }
  const elapsedDays = dateOnlyDayNumber(payload.deliberationDate) - dateOnlyDayNumber('2026-09-12')
  const minimumWaitingDays = payload.minimumWaitingDays ?? 7
  if (elapsedDays < minimumWaitingDays) return { id: ceremonyRequestId, validationStatus: 'observed', code: 'initial_deliberation.waiting_period', reason: `Deben transcurrir al menos ${minimumWaitingDays} días desde la presentación; han transcurrido ${elapsedDays}.`, ceremonyStatus: 'under_review' }
  if (payload.votesInFavor !== payload.presentVoters) return { id: ceremonyRequestId, validationStatus: 'rejected', code: 'initial_deliberation.unanimity', reason: 'La aprobación inicial requiere unanimidad de las personas presentes.', ceremonyStatus: 'rejected' }
  return { id: ceremonyRequestId, validationStatus: 'approved', code: 'initial_deliberation.approved', reason: 'Se cumple el plazo mínimo y la votación inicial fue unánime.', ceremonyStatus: 'under_review' }
}
function dateOnlyDayNumber(value: string) { const [year, month, day] = value.split('-').map(Number); if (!year || !month || !day) throw new Error('La fecha de deliberación no es válida.'); return Math.floor(Date.UTC(year, month - 1, day) / 86_400_000) }
function ceremonyTypeLabel(type: CeremonyType) { return type === 'initiation' ? 'Iniciación' : type === 'wage_increase' ? 'Aumento de salario' : 'Exaltación' }
function defaultHospitalariaMovements(organizationId:string):LodgeHospitalariaMovement[]{
  return [
    {id:`hosp-income-${organizationId}`,organizationId,movementType:'income',category:'charity_bag',amount:185000,movementDate:'2026-09-05',memberReference:null,destination:null,evidenceReference:'TENIDA-DEMO-2026-09-05',observation:'Tronco de Beneficencia · dato ficticio',approvalStatus:'not_required',approvalSource:null,councilDecisionId:null,approvedBySubject:null,approvedAtUtc:null,recordedAtUtc:'2026-09-05T23:00:00Z'},
    {id:`hosp-aid-${organizationId}`,organizationId,movementType:'expense',category:'charity_aid',amount:45000,movementDate:'2026-09-10',memberReference:'Referencia reservada DEMO-001',destination:'Socorro reservado · demo',evidenceReference:'AYUDA-DEMO-001',observation:'Antecedente sensible ficticio; sólo Taller.',approvalStatus:'pending_approval',approvalSource:null,councilDecisionId:null,approvedBySubject:null,approvedAtUtc:null,recordedAtUtc:'2026-09-10T18:00:00Z'}
  ]
}
function mockHospitalariaCouncilAidDecisions(organizationId:string):HospitalariaCouncilAidDecision[]{return[{id:`council-aid-${organizationId}`,sessionId:`council-session-${organizationId}`,sessionDate:'2026-09-11',subject:'Socorro reservado · referencia demo',amount:45000}]}
function mockHospitalariaCouncilFinancialReviews(organizationId:string):HospitalariaCouncilFinancialReview[]{return[{id:`council-review-${organizationId}`,sessionId:`council-session-review-${organizationId}`,sessionDate:'2026-09-15',periodLabel:'2026-09',conclusion:'Estado mensual de Hospitalaria revisado por Consejo · demo'}]}
function summarizeMockHospitalaria(organizationId:string,from:string,to:string,items:LodgeHospitalariaMovement[]):LodgeHospitalariaSummary{const income=items.filter(x=>x.movementType==='income').reduce((a,x)=>a+x.amount,0);const approvedExpenses=items.filter(x=>x.movementType==='expense'&&x.approvalStatus==='approved').reduce((a,x)=>a+x.amount,0);const pendingExpenses=items.filter(x=>x.movementType==='expense'&&x.approvalStatus==='pending_approval').length;const categories=[...new Set(items.map(x=>x.category))].map(category=>({category,total:items.filter(x=>x.category===category).reduce((a,x)=>a+x.amount,0),count:items.filter(x=>x.category===category).length}));return{organizationId,from,to,income,approvedExpenses,periodNet:income-approvedExpenses,pendingExpenses,movements:items.length,categories,items:items.map(x=>({...x}))}}
function currentMonthStart(){const d=new Date();return new Intl.DateTimeFormat('en-CA',{timeZone:'America/Santiago',year:'numeric',month:'2-digit'}).format(d)+'-01'}
function currentMonthEnd(){const p=currentMonthStart().slice(0,7).split('-').map(Number);return monthEnd(p[0],p[1])}
function monthEnd(year:number,month:number){return `${year}-${String(month).padStart(2,'0')}-${String(new Date(Date.UTC(year,month,0)).getUTCDate()).padStart(2,'0')}`}
function cloneHospitalariaSubmission(item:HospitalariaMonthlySubmission):HospitalariaMonthlySubmission{return{...item}}
function mockSnapshotAsOf(snapshot: WorkshopRegularitySnapshot | undefined, asOf?: string): WorkshopRegularitySnapshot | null { if (!snapshot) return null; if (asOf && snapshot.asOfDate > asOf) return null; return { ...snapshot } }

function defaultLodgeFeePlans(organizationId: string): LodgeFeePlan[] { return [
  { id: `fee-normal-${organizationId}`, organizationId, feeType: 'normal', memberAmount: 26000, grandTreasuryAmount: 21000, workshopAmount: 5000, effectiveFrom: '2026-01-01', effectiveUntil: null, isActive: true },
  { id: `fee-student-${organizationId}`, organizationId, feeType: 'student', memberAmount: 10000, grandTreasuryAmount: 8000, workshopAmount: 2000, effectiveFrom: '2026-01-01', effectiveUntil: null, isActive: true },
  { id: `fee-senior-${organizationId}`, organizationId, feeType: 'senior', memberAmount: 12000, grandTreasuryAmount: 10000, workshopAmount: 2000, effectiveFrom: '2026-01-01', effectiveUntil: null, isActive: true },
  { id: `fee-spouse-${organizationId}`, organizationId, feeType: 'spouse', memberAmount: 15000, grandTreasuryAmount: 13000, workshopAmount: 2000, effectiveFrom: '2026-01-01', effectiveUntil: null, isActive: true },
] }
function mockEffectiveLodgeFeePlan(plans:LodgeFeePlan[],feeType:LodgeFeeType,periodYear:number,periodMonth:number):LodgeFeePlan|undefined{
  const cutoff=new Date(Date.UTC(periodYear,periodMonth,0)).toISOString().slice(0,10)
  return plans.filter(plan=>plan.feeType===feeType&&plan.effectiveFrom<=cutoff&&(plan.effectiveUntil===null||plan.effectiveUntil>=cutoff)).sort((a,b)=>b.effectiveFrom.localeCompare(a.effectiveFrom))[0]
}
function summarizeMockLodgeTreasury(organizationId:string,periodYear:number,periodMonth:number,charges:LodgeTreasuryCharge[],plans:LodgeFeePlan[]):LodgeTreasurySummary{
  const memberExpected=charges.reduce((sum,charge)=>sum+charge.memberAmount,0)
  const collected=charges.reduce((sum,charge)=>sum+charge.paidAmount,0)
  const receivable=charges.reduce((sum,charge)=>sum+charge.balance,0)
  const grandTreasuryExpected=charges.reduce((sum,charge)=>{
    if(charge.feeType==='past_active')return sum
    if(charge.grandTreasuryAmount!==undefined)return sum+charge.grandTreasuryAmount
    if(!charge.feeType)throw new Error(`El cargo ficticio de ${charge.memberDisplayName} no tiene categoría de cuota.`)
    const plan=mockEffectiveLodgeFeePlan(plans,charge.feeType,periodYear,periodMonth)
    if(!plan||plan.grandTreasuryAmount===null)throw new Error(`No hay aporte institucional vigente para ${charge.feeType} en ${periodYear}-${String(periodMonth).padStart(2, '0')}.`)
    return sum+plan.grandTreasuryAmount
  },0)
  const paid=charges.filter(charge=>charge.status==='paid').length
  const partial=charges.filter(charge=>charge.status==='partial').length
  const pending=charges.filter(charge=>charge.status==='pending').length
  return{organizationId,periodYear,periodMonth,members:charges.length,memberExpected,collected,receivable,grandTreasuryExpected,workshopMarginProjected:memberExpected-grandTreasuryExpected,paid,partial,overdue:pending,trafficLight:charges.length===0?'no_data':receivable===0?'green':collected>0?'amber':'red'}
}
function mockTreasuryCharges(organizationId:string):LodgeTreasuryCharge[]{return[
  {id:`charge-1-${organizationId}`,memberId:'member-demo-001',memberDisplayName:'Andrea Demostrativa',feeType:'normal',memberAmount:26000,monthlyFeeAmount:26000,paidAmount:26000,balance:0,status:'paid',payments:[{id:'pay-demo-001',receiptNumber:'REC-DEMO-001',amount:26000,paymentMethod:'transfer',paymentDate:'2026-09-05',reference:'TRX-DEMO-001'}]},
  {id:`charge-2-${organizationId}`,memberId:'member-demo-002',memberDisplayName:'Beatriz Demostrativa',feeType:'normal',memberAmount:26000,monthlyFeeAmount:26000,paidAmount:13000,balance:13000,status:'partial',payments:[{id:'pay-demo-002',receiptNumber:'REC-DEMO-002',amount:13000,paymentMethod:'cash',paymentDate:'2026-09-09',reference:null}]},
  {id:`charge-3-${organizationId}`,memberId:'member-demo-003',memberDisplayName:'Carolina Demostrativa',feeType:'spouse',memberAmount:15000,monthlyFeeAmount:15000,paidAmount:0,balance:15000,status:'pending',payments:[]}
]}
function mockTreasuryExpenses(organizationId:string):LodgeTreasuryExpense[]{return[
  {id:`expense-1-${organizationId}`,organizationId,category:'Servicios',amount:42000,expenseDate:'2026-09-12',description:'Servicio operativo del Taller · dato ficticio',evidenceReference:'PDF-RESPALDO-DEMO-001',approvalStatus:'pending_approval',recordedBySubject:'tesoreria-demo',approvedBySubject:null,approvedAtUtc:null,recordedAtUtc:'2026-09-12T18:00:00Z'}
]}
function cloneTreasuryCharge(item:LodgeTreasuryCharge):LodgeTreasuryCharge{return{...item,payments:item.payments.map(x=>({...x}))}}
function mockRegularitySnapshot(organizationId: string, payload: WorkshopRegularityRequest, prefix: string): WorkshopRegularitySnapshot { return { id: `${prefix}-${crypto.randomUUID()}`, organizationId, scope: 'organization', status: payload.status, asOfDate: payload.asOfDate, sourceReference: payload.sourceReference ?? null, notes: payload.notes ?? null, recordedAtUtc: new Date().toISOString() } }
function mockTreasuryStatement(organizationId: string, payload: CreateTreasuryStatementRequest, currency:'CLP'|'USD'='CLP'): TreasuryStatement { return { id: crypto.randomUUID(), organizationId, periodYear: payload.periodYear, periodMonth: payload.periodMonth, cutoffDate: payload.cutoffDate, status: 'draft', currency, sourceReference: payload.sourceReference ?? null, expectedAmount: 0, transferAmount: 0, depositAmount: 0, paidAmount: 0, differenceAmount: 0, unresolvedIdentities: 0, feeBreakdown:[], lines: [], payments: [], submittedAtUtc: null, reconciledAtUtc: null, closedAtUtc: null } }
function recalculateMockTreasury(statement: TreasuryStatement) { statement.expectedAmount = statement.lines.reduce((total, line) => total + line.payableAmount, 0); statement.transferAmount = statement.payments.filter(payment => payment.paymentMethod === 'transfer').reduce((total, payment) => total + payment.amount, 0); statement.depositAmount = statement.payments.filter(payment => payment.paymentMethod === 'deposit').reduce((total, payment) => total + payment.amount, 0); statement.paidAmount = statement.transferAmount + statement.depositAmount; statement.differenceAmount = statement.expectedAmount - statement.paidAmount; statement.feeBreakdown=Array.from(statement.lines.reduce((map,line)=>{const current=map.get(line.contributionType)??{feeType:line.contributionType,members:0,amount:0};current.members++;current.amount+=line.payableAmount;map.set(line.contributionType,current);return map},new Map<LodgeFeeType,TreasuryFeeBreakdown>()).values()) }
function cloneTreasuryStatement(statement: TreasuryStatement): TreasuryStatement { return { ...statement, feeBreakdown:statement.feeBreakdown.map(item=>({...item})), lines: statement.lines.map(line => ({ ...line })), payments: statement.payments.map(payment => ({ ...payment })) } }
function cloneCeremonyQueueItem(item: CeremonyReviewQueueItem): CeremonyReviewQueueItem { return { ...item, eligibility: { ...item.eligibility, publication: item.eligibility.publication ? { ...item.eligibility.publication } : null, ceremonyRight: item.eligibility.ceremonyRight ? { ...item.eligibility.ceremonyRight } : null, requirements: item.eligibility.requirements.map(value => ({ ...value })) }, actions: { ...item.actions } } }
function recomputeMockEligibility(item: CeremonyReviewQueueItem) { const blocked = item.eligibility.requirements.some(value => value.status === 'rejected'); const observed = item.eligibility.requirements.some(value => value.status === 'observed'); item.eligibility.canAuthorize = !blocked && !observed; item.eligibility.status = item.eligibility.canAuthorize ? 'complies' : observed ? 'observed' : 'does_not_comply'; item.actions.canAuthorize = item.eligibility.canAuthorize }
function mockRegimenSummary(filters: { organizationId?: string; asOf?: string; from?: string }): RegimenInteriorSummary {
  const asOf = filters.asOf ?? '2026-09-08'
  const from = filters.from ?? '2026-01-01'
  const scoped = !!filters.organizationId
  const multiplier = scoped ? 1 : 20
  const affiliated = 24 * multiplier
  return {
    scope: scoped ? 'organization' : 'order',
    organizationId: filters.organizationId ?? null,
    asOf,
    period: { from, to: asOf },
    members: { totalRelated: affiliated, currentlyAffiliated: affiliated, active: affiliated, inactive: 0, currentWithBlockingStatus: 0 },
    events: { voluntaryWithdrawals: 0, forcedWithdrawals: 0, reinstatements: 0, deaths: 0, transfers: 0 },
    financialRegularity: { source: 'Gran Tesorería · escenario QA', currentAffiliations: affiliated, upToDate: affiliated, delinquent: 0, pending: 0, exempt: 0, withoutStatus: 0, delinquentMembersDistinct: 0 },
    degreeDistribution: { master: 12 * multiplier, fellowcraft: 5 * multiplier, apprentice: 5 * multiplier, past_active: 2 * multiplier },
    pendingTransfers: 0,
  }
}

function groupWorkshopDeathCases(organizationId:string,items:DeathReplenishmentObligation[],cases:DeathReplenishmentCase[]){return [...new Set(items.map(x=>x.caseId))].map(caseId=>{const rows=items.filter(x=>x.caseId===caseId);const transfer=cases.find(x=>x.id===caseId)?.transfers.filter(x=>x.organizationId===organizationId).sort((a,b)=>(b.submissionNumber??1)-(a.submissionNumber??1))[0];return{caseId,deathDate:rows[0].deathDate,deceasedDisplayName:rows[0].deceasedDisplayName,dueAmount:rows.reduce((n,x)=>n+x.amountDue,0),paidAmount:rows.reduce((n,x)=>n+x.paidAmount,0),allPaid:rows.every(x=>x.status==='paid'),transfer:transfer?{id:transfer.id,amount:transfer.amount,reference:transfer.reference,status:transfer.status,transferDate:transfer.transferDate}:null}})}

function localDateForTreasury(value:Date):string { return new Intl.DateTimeFormat('sv-SE',{timeZone:'America/Santiago',year:'numeric',month:'2-digit',day:'2-digit'}).format(value) }

