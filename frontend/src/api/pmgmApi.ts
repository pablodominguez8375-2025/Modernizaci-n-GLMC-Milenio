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
import { type SpaceRequest, type SpaceRequestList, type SpaceRequestStatus, demoTempleBookings, mockSpaceRequests } from './spaceRequests'
export type { AdmissionPersonOption } from './admissionLookup'
export interface CandidatePublication { displayName: string; workshopName: string; workshopNumber: string | null; publishedFromUtc: string; publishedUntilUtc: string | null; requiredDays: number; elapsedDays: number; complianceDateUtc: string; ruleCode: string; status: string; commune?: string | null; originKind?: 'brother' | 'internet' | 'social_media' | 'other' | null }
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
  canReadLodgeTreasury?: boolean
  canReadLodgeHospitalaria?: boolean
  canManageLodgeHospitalaria?: boolean
  canApproveLodgeExpenses?: boolean
  canConfirmCeremonyAgreement?: boolean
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
  /** Perfil institucional Administración de Museo (administra el Museo de la Orden). */
  canManageMuseum?: boolean
  canViewDelegatedWorkshops?: boolean
  canManageAdvancementRules?: boolean
  /** Cualquier Hermano autenticado consulta los documentos oficiales publicados según su grado. */
  canReadOfficialDocuments?: boolean
  canReadMuseum?: boolean
  /** Solo el perfil Bibliotecario administra la Biblioteca física y ve sus reportes. */
  canManagePhysicalLibrary?: boolean
  /** Solo el perfil Gran Archivero publica y retira publicaciones. */
  canPublishOfficialDocuments?: boolean
  canEditOrderOffices?: boolean
  canReadOrderOffices?: boolean
}
/** `retired_workshop` (#1035 T2c): todos sus ámbitos de Taller están dados de baja; sin ámbito operativo, solo consulta histórica propia. */
export interface PlatformAccount { accountType: 'master' | 'superuser'; displayName: string; mobilePhone: string; loginName: string; email: string; loginNameFollowsEmail: boolean }
export interface SessionProfile { displayName: string; accessScope: 'order' | 'organization' | 'authenticated' | 'retired_workshop'; capabilities: SessionCapabilities; canChangeOwnEmail?: boolean }
export interface OrderOffice { id:string; memberId:string; officeType:string; period:string; startDate:string|null; endDate:string|null; reason?:string|null; supportType?:string|null; supportReference?:string|null; supportDate?:string|null; supportAuthority?:string|null; member?:string }
export type MuseumKind = 'news' | 'person' | 'milestone' | 'album' | 'museum_history'
export interface MuseumEntry { id:string; kind:MuseumKind|string; title:string; summary:string|null; body:string|null; sources:string|null; category:string|null; birthYear:number|null; deathYear:number|null; eventYear:number|null; eventYearEnd?:number|null; eventNote?:string|null; meetingStartsAtUtc?:string|null; meetingEndsAtUtc?:string|null; meetingPlace?:string|null; minimumDegree:number; imagePlacement?:string; status:string; publishedAtUtc:string|null; notifiedAtUtc:string|null; updatedAtUtc:string }
export interface MuseumEntryInput { kind?:string; title?:string; summary?:string|null; body?:string|null; sources?:string|null; category?:string|null; birthYear?:number|null; deathYear?:number|null; eventYear?:number|null; eventYearEnd?:number|null; eventNote?:string|null; meetingStartsAtUtc?:string|null; meetingEndsAtUtc?:string|null; meetingPlace?:string|null; minimumDegree?:number; imagePlacement?:string }
export interface MuseumManagementFilter { kind?:string; status?:string; degree?:number; q?:string; page?:number; pageSize?:number }
export interface MuseumManagementPage { items:MuseumEntry[]; total:number; page:number; pageSize:number }
export interface OrderOfficeCatalog { offices:OrderOffice[]; officeOptions:{code:string;name:string;category:string;isAdjunct:boolean;multiHolder?:boolean}[] }
export interface OrderOfficeMember { id:string; name:string; institutionalNumber?:string|null; degree?:string|null }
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
export interface AuditLogQuery { user?:string; menu?:string; result?:'success'|'rejected'|'observed'; from?:string; to?:string; page?:number; pageSize?:number }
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
export interface InstitutionalSpace { id: string; code: string; name: string; spaceType: 'temple' | 'secretariat_room'; location: string | null; city?: string | null; capacity: number | null; status?: string; isAvailable?: boolean }
export interface SpaceReservationDetail { id: string; spaceId: string; spaceName: string; organizationId: string; ceremonyRequestId: string | null; purpose: string; startsAtUtc: string; endsAtUtc: string; status: string }
export interface SpaceAvailabilityResponse { fromUtc: string; toUtc: string; total: number; available: number; items: InstitutionalSpace[] }
export type SecretariatDocumentType = 'decree' | 'plancha' | 'communication' | 'ceremony_authorization' | 'ceremony_authorization_plancha'
export type SecretariatPlanchaKind = 'formal_communication' | 'ceremony_authorization'
export interface SecretariatDocument { id: string; documentType: SecretariatDocumentType; planchaKind: SecretariatPlanchaKind | null; documentCode: string; title: string; content: string; organizationId: string | null; relatedCeremonyRequestId: string | null; spaceReservationId: string | null; status: string; issuedAtUtc: string; issuedBySubject: string; hasFile?: boolean; fileName?: string | null }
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
export interface CreateSpaceRequest { code: string; name: string; spaceType: 'temple' | 'secretariat_room'; location?: string | null; city?: string | null; capacity?: number | null }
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
export interface AdmissionDecisionItem { presentVoters?: number | null; votesInFavor?: number | null; votesAgainst?: number | null; whiteBallots?: number | null; blackBallots?: number | null; id: string; admissionCaseId: string; decisionType: string; status: string; asOfDate: string; sourceReference: string | null; notes: string | null; recordedBySubject?: string; recordedAtUtc: string }
export interface AdmissionCaseDetail extends AdmissionCaseResponse { evidence: AdmissionEvidenceItem[]; decisions: AdmissionDecisionItem[] }
export interface AdmissionCaseListItem extends AdmissionCaseResponse { evidenceCount: number; latestEvidenceStatus: string | null }
export interface AddAdmissionEvidenceRequest { evidenceType: string; documentVersionId: string; evidenceDate?: string | null; sourceReference?: string | null; notes?: string | null }
export interface AdmissionEvidenceReviewRequest { status: 'approved' | 'observed' | 'rejected'; asOfDate: string; sourceReference: string; notes?: string | null }
export interface AdmissionProcedureResponse { caseId: string; status: string; canProceedToCeremonyRequest: boolean; requirements: Array<{code:string;status:string;reason:string}>; actions: {canManageLodge:boolean;canReviewSignature:boolean;canReviewArticle23:boolean;canProvideGrandMasterDecision:boolean} }
export type AdmissionProcedureAction = 'decisiones/presentacion-primer-grado' | 'decisiones/tercer-grado' | 'decisiones/balotaje-primer-grado' | 'comision-informacion' | 'comision-informacion/conclusion' | 'declaracion-retiro-forzoso' | 'revision-articulo-2-2' | 'revision-articulo-2-3' | 'decisiones/indulto-gran-maestria' | 'decisiones/reconocimiento-regularidad' | 'decisiones/gran-maestria-aceptacion-especial'
export interface AdmissionProcedurePayload { presentVoters?: number; votesInFavor?: number; votesAgainst?: number; whiteBallots?: number; blackBallots?: number; status?: 'approved' | 'rejected'; asOfDate?: string; sourceReference: string; notes?: string | null; memberIds?: string[]; appointmentDate?: string; completed?: boolean; favorable?: boolean; approved?: boolean; hasRayamiento?: boolean; hasTribunalForcedWithdrawal?: boolean; originObedienceRecognized?: boolean | null; cause?: string; hasForcedWithdrawal?: boolean; letterDate?: string; duesPaid?: boolean | null; chamberFavorableResolution?: boolean | null; issuingLodgeActive?: boolean | null; grandMasterAuthorization?: boolean }
export interface MaterializeAdmissionRequest { effectiveDate: string; evidenceReference: string }
export interface MaterializeAdmissionResponse { idempotent: boolean; membershipId?: string; admissionCaseId?: string; memberId?: string; effectiveDate?: string | null; membership?: { id: string; memberId: string; organizationId: string; startDate: string | null; status: string } }
export interface AdvancementRequestItem { id: string; ceremonyType: 'wage_increase' | 'exaltation'; memberId: string | null; memberName: string; proposedDate: string | null; status: string; notes: string | null; createdAtUtc: string; agreementReference: string | null; venerableConfirmed: boolean; chamberApprovalDate?: string | null; chamberVote?: { presentMasters: number; votesInFavor: number; votesAgainst: number } | null; dispensationStatus?: string | null; reviewNote?: string | null; reviewAction?: string | null; /** Solo la demo: simulación de requisitos del Taller pendientes. */ requirementsPending?: boolean; annexesStatus?: string; annexes?: AdvancementRequestAnnex[] }
export type AdvancementDispensationType = 'meeting_attendance' | 'instruction_attendance' | 'work_papers' | 'seniority_months'
export interface AdvancementDispensationDeclarationPayload { instance: string; actaNumber: string; approvalDate: string; types: AdvancementDispensationType[]; requirementAndReduction: string }
/** Dispensa del Art. 3.4 en texto plano: la declara el Taller y la revisa Régimen Interior. */
export interface AdvancementDispensationView { requestId: string; status: string; plainText?: boolean; instance?: string; actaNumber?: string; approvalDate?: string; types?: AdvancementDispensationType[]; text?: string; resolutionReference?: string | null; resolutionNotes?: string | null }
export interface AdvancementRequestAnnex { code: string; label: string; required: boolean; condition: string | null; present: boolean; reference: string | null }
export interface AdvancementAnnexSubmission { code: string; present: boolean; reference: string | null }
export interface CreateAdvancementRequestPayload { organizationId: string; ceremonyType: 'wage_increase' | 'exaltation'; memberId: string; proposedDate: string | null; notes: string | null; lodgeAgreementReference: string; chamberApprovalDate: string; /** Votación de la Cámara del Medio (Reglamento 3.3, 2/3 de los Maestros asistentes); el servidor calcula el resultado. */ presentMasters: number; votesInFavor: number; votesAgainst: number; /** Solo la demo: el servidor real calcula el grado actual. */ currentDegree?: number; /** Solo la demo: fecha de ingreso para simular los requisitos del Taller. */ memberStartDate?: string | null }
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
  canReviewTreasury?: boolean
  canReviewHospitalaria?: boolean
}
export type CeremonyDepartment = 'treasury' | 'hospitalaria'
export type CeremonyDepartmentDecision = 'validate' | 'request_correction' | 'reject'
export interface CeremonyDepartmentReviewResponse { id: string; requestStatus: string; decision: CeremonyDepartmentDecision; returnedToLodge: boolean; noticesCreated: number }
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
export type CeremonyReviewDecision = 'observe' | 'request_antecedents' | 'reject'
export interface CeremonyReviewHistoryItem { id: string; action: string; occurredAtUtc: string; actorDisplayName: string | null; result: string; metadataJson: string | null }
export interface CeremonyReviewNote { sourceReference: string | null; status: string; notes: string | null; recordedAtUtc: string }
export interface CeremonyReviewHistoryResponse { total: number; items: CeremonyReviewHistoryItem[]; notes?: CeremonyReviewNote[] }
export interface CeremonyProtocolAnnex { code:string; label:string; required:boolean; condition:string|null; present:boolean; reference:string|null }
export interface CeremonyProtocolResponse { requestId:string; ceremonyType:string; status:string; recipients:string[]; annexes:CeremonyProtocolAnnex[]; missingAnnexes:string[]; approvals:Record<string, unknown>; canIssuePlancha:boolean }
export interface CeremonyAnnexVerificationResponse { id:string; validationType:string; status:string; complete:boolean }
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
  { displayName: 'Persona Demostrativa Uno', workshopName: 'Taller Demostrativo Nº 1', workshopNumber: '1', publishedFromUtc: '2026-08-25T15:00:00Z', publishedUntilUtc: null, requiredDays: 20, elapsedDays: 13, complianceDateUtc: '2026-09-14T15:00:00Z', ruleCode: 'initiation.publication.minimum_days', status: 'published', commune: 'Providencia', originKind: 'internet' },
  { displayName: 'Persona Demostrativa Dos', workshopName: 'Taller Demostrativo Nº 23', workshopNumber: '23', publishedFromUtc: '2026-08-15T18:00:00Z', publishedUntilUtc: null, requiredDays: 20, elapsedDays: 23, complianceDateUtc: '2026-09-04T18:00:00Z', ruleCode: 'initiation.publication.minimum_days', status: 'published', commune: 'Ñuñoa', originKind: 'brother' },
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
  { code:'system.library.catalog_fields',category:'Biblioteca',label:'Campos de catalogación',valueType:'list',value:'Autor|Título|Grado|Tema|Fecha|Palabras clave',effectiveFrom:'2026-01-01',sourceReference:'Catálogo institucional QA',status:'default' },
  { code:'system.archive.document_series',category:'Gran Archivo',label:'Series documentales',valueType:'list',value:'Decretos|Actas Gran Asamblea|Correspondencia|Patrimonio histórico',effectiveFrom:'2026-01-01',sourceReference:'Clasificación institucional QA',status:'default' },
  { code:'system.archive.retention_policy',category:'Gran Archivo',label:'Política de conservación',valueType:'text',value:'Según tabla de retención institucional vigente',effectiveFrom:'2026-01-01',sourceReference:'Política institucional',status:'default' },
  { code:'system.documents.allowed_extensions',category:'Gestor documental',label:'Extensiones permitidas',valueType:'list',value:'pdf|docx|xlsx|jpg|png',effectiveFrom:'2026-01-01',sourceReference:'Seguridad documental',status:'default' },
  { code:'system.documents.maximum_size_mb',category:'Gestor documental',label:'Tamaño máximo por archivo (MB)',valueType:'integer',value:'50',effectiveFrom:'2026-01-01',sourceReference:'Seguridad documental',status:'default' },
  { code:'system.treasury.cutoff_day',category:'Tesorería',label:'Día de corte mensual',valueType:'integer',value:'5',effectiveFrom:'2026-01-01',sourceReference:'Configuración financiera QA',status:'default' },
  { code:'system.hospitalaria.replacement_days',category:'Hospitalaria',label:'Plazo de reposición (días)',valueType:'integer',value:'30',effectiveFrom:'2026-01-01',sourceReference:'Configuración hospitalaria QA',status:'default' },
  { code:'system.notifications.reminder_days',category:'Notificaciones',label:'Anticipación de recordatorios (días)',valueType:'integer',value:'3',effectiveFrom:'2026-01-01',sourceReference:'Configuración operativa QA',status:'default' },
  { code:'system.security.session_minutes',category:'Seguridad',label:'Duración de sesión (minutos)',valueType:'integer',value:'30',effectiveFrom:'2026-01-01',sourceReference:'Política de seguridad',status:'default' },
  { code:'system.permissions.system_administrators',category:'Perfiles y permisos',label:'Administradores habilitados',valueType:'list',value:'Superadministrador|Administrador Gran Logia',effectiveFrom:'2026-01-01',sourceReference:'Matriz de perfiles Proyecto Centenario',status:'default' },
  { code:'system.permissions.lodge_venerable',category:'Perfiles y permisos',label:'Venerable Maestro',valueType:'list',value:'Gestión del Taller|Insinuados|Circuito de iniciación|Aprobar egresos|Firmar documentos|Ceremonias',effectiveFrom:'2026-01-01',sourceReference:'Matriz de perfiles Proyecto Centenario',status:'default' },
  { code:'system.permissions.lodge_secretariat',category:'Perfiles y permisos',label:'Secretaría del Taller',valueType:'list',value:'Datos administrativos|Tenidas y asistencia|Actas|Insinuados|Documentos',effectiveFrom:'2026-01-01',sourceReference:'Matriz de perfiles Proyecto Centenario',status:'default' },
  { code:'system.permissions.lodge_treasury',category:'Perfiles y permisos',label:'Tesorería del Taller',valueType:'list',value:'Planes de cuota|Ingresos|Egresos|Estado de pagos|Reportes de Tesorería',effectiveFrom:'2026-01-01',sourceReference:'Matriz de perfiles Proyecto Centenario',status:'default' },
  { code:'system.permissions.lodge_hospitalaria',category:'Perfiles y permisos',label:'Hospitalaria del Taller',valueType:'list',value:'Aportes|Egresos|Reposiciones|Estado de obligaciones|Reportes de Hospitalaria',effectiveFrom:'2026-01-01',sourceReference:'Matriz de perfiles Proyecto Centenario',status:'default' },
  { code:'system.permissions.lodge_orator',category:'Perfiles y permisos',label:'Orador del Taller',valueType:'list',value:'Revisión normativa|Firmar retiros|Firmar documentos definidos|Consulta de actas',effectiveFrom:'2026-01-01',sourceReference:'Matriz de perfiles Proyecto Centenario',status:'default' },
  { code:'system.permissions.lodge_first_warden',category:'Perfiles y permisos',label:'Primer Vigilante',valueType:'list',value:'Docencia de Compañeros|Seguimiento formativo|Evaluaciones docentes',effectiveFrom:'2026-01-01',sourceReference:'Matriz de perfiles Proyecto Centenario',status:'default' },
  { code:'system.permissions.lodge_second_warden',category:'Perfiles y permisos',label:'Segundo Vigilante',valueType:'list',value:'Docencia de Aprendices|Seguimiento formativo|Evaluaciones docentes',effectiveFrom:'2026-01-01',sourceReference:'Matriz de perfiles Proyecto Centenario',status:'default' },
  { code:'system.permissions.lodge_past_master',category:'Perfiles y permisos',label:'Ex Venerable Maestro',valueType:'list',value:'Apoyo docente|Consulta histórica|Acompañamiento al Taller',effectiveFrom:'2026-01-01',sourceReference:'Matriz de perfiles Proyecto Centenario',status:'default' },
  { code:'system.permissions.grand_dignitaries',category:'Perfiles y permisos',label:'Grandes dignatarios',valueType:'list',value:'Régimen Interior|Gran Tesorería|Gran Hospitalaria|Gran Secretaría|Gran Archivo|Gran Maestría',effectiveFrom:'2026-01-01',sourceReference:'Matriz de perfiles Proyecto Centenario',status:'default' },
  { code:'system.backup.schedule',category:'Respaldo y restauración',label:'Programación de respaldo',valueType:'text',value:'Diario 02:00 America/Santiago',effectiveFrom:'2026-01-01',sourceReference:'Política de continuidad QA',status:'default' },
  { code:'system.backup.retention_days',category:'Respaldo y restauración',label:'Retención de respaldos (días)',valueType:'integer',value:'30',effectiveFrom:'2026-01-01',sourceReference:'Política de continuidad QA',status:'default' },
  { code:'system.backup.offsite_required',category:'Respaldo y restauración',label:'Copia externa obligatoria',valueType:'text',value:'Sí',effectiveFrom:'2026-01-01',sourceReference:'Política de continuidad QA',status:'default' },
  { code:'system.mail.smtp_host',category:'Correo electrónico',label:'Servidor SMTP',valueType:'text',value:'smtp.ejemplo.cl',effectiveFrom:'2026-01-01',sourceReference:'Configuración demostrativa',status:'default' },
  { code:'system.mail.smtp_port',category:'Correo electrónico',label:'Puerto SMTP',valueType:'integer',value:'587',effectiveFrom:'2026-01-01',sourceReference:'Configuración demostrativa',status:'default' },
  { code:'system.mail.sender_address',category:'Correo electrónico',label:'Cuenta remitente',valueType:'text',value:'notificaciones@ejemplo.cl',effectiveFrom:'2026-01-01',sourceReference:'Configuración demostrativa',status:'default' },
  { code:'system.mail.sender_name',category:'Correo electrónico',label:'Nombre del remitente',valueType:'text',value:'Gran Logia Mixta de Chile',effectiveFrom:'2026-01-01',sourceReference:'Configuración demostrativa',status:'default' },
  { code:'system.mail.security',category:'Correo electrónico',label:'Seguridad de transporte',valueType:'list',value:'STARTTLS',effectiveFrom:'2026-01-01',sourceReference:'Configuración demostrativa',status:'default' },
  { code:'system.brand.organization_name',category:'Identidad visual',label:'Nombre institucional',valueType:'text',value:'Gran Logia Mixta de Chile',effectiveFrom:'2026-01-01',sourceReference:'Identidad institucional QA',status:'default' },
  { code:'system.brand.primary_color',category:'Identidad visual',label:'Color institucional principal',valueType:'text',value:'#06148E',effectiveFrom:'2026-01-01',sourceReference:'Identidad institucional QA',status:'default' },
  { code:'system.brand.secondary_color',category:'Identidad visual',label:'Azul institucional complementario',valueType:'text',value:'#004AD4',effectiveFrom:'2026-01-01',sourceReference:'Línea Base Maestra LB-PC-2026-09-17',status:'default' },
  { code:'system.brand.gold_color',category:'Identidad visual',label:'Dorado institucional',valueType:'text',value:'#F3C609',effectiveFrom:'2026-01-01',sourceReference:'Línea Base Maestra LB-PC-2026-09-17',status:'default' },
  { code:'system.brand.accent_color',category:'Identidad visual',label:'Dorado institucional fuerte',valueType:'text',value:'#FBAE17',effectiveFrom:'2026-01-01',sourceReference:'Línea Base Maestra LB-PC-2026-09-17',status:'default' },
  { code:'system.brand.logo_reference',category:'Identidad visual',label:'Referencia del logotipo',valueType:'text',value:'logo-institucional.svg',effectiveFrom:'2026-01-01',sourceReference:'Identidad institucional QA',status:'default' },
  { code:'system.identity.provider',category:'Usuarios',label:'Proveedor de identidad',valueType:'text',value:'Keycloak',effectiveFrom:'2026-01-01',sourceReference:'Arquitectura de identidad',status:'default' },
  { code:'system.identity.require_mfa_admins',category:'Usuarios',label:'MFA obligatorio para administradores',valueType:'text',value:'Sí',effectiveFrom:'2026-01-01',sourceReference:'Política de seguridad',status:'default' },
  { code:'system.access.profile_definitions',category:'Usuarios',label:'Definiciones independientes de perfiles',valueType:'text',value:'[]',effectiveFrom:'2026-01-01',sourceReference:'Modelo de acceso Proyecto Centenario',status:'default' },
  { code:'system.access.user_assignments',category:'Usuarios',label:'Asignaciones de perfiles a usuarios',valueType:'text',value:'[]',effectiveFrom:'2026-01-01',sourceReference:'Modelo de acceso Proyecto Centenario',status:'default' },
  { code:'system.privacy.contact_email',category:'Privacidad',label:'Correo de contacto para derechos del titular (Ley 21.719)',valueType:'text',value:'juridico@granlogiamixta.cl',effectiveFrom:'2026-01-01',sourceReference:'Departamento jurídico · indicado por el PO el 13-10-2026',status:'default' },
  { code:'system.access.review_frequency_days',category:'Auditoría de accesos',label:'Frecuencia de certificación (días)',valueType:'integer',value:'90',effectiveFrom:'2026-01-01',sourceReference:'Política de revisión de accesos',status:'default' },
]
export const defaultPrivacyContactEmail = 'juridico@granlogiamixta.cl'
type MockOrganizationOption = OrganizationOption & { treasuryTerritory: TreasuryTerritory | null }
const defaultMockOrganizations: MockOrganizationOption[] = [1, ...Array.from({ length: 18 }, (_, index) => index + 2), 23].map(number => ({
  id: number === 1 ? '11111111-1111-1111-1111-111111111111' : number === 23 ? '23232323-2323-2323-2323-232323232323' : `00000000-0000-0000-0000-${String(number).padStart(12, '0')}`,
  name: `Taller Demostrativo Nº ${number}`,
  number: String(number),
  type: 'workshop',
  treasuryTerritory: 'santiago',
}))
const defaultMockSpaces: InstitutionalSpace[] = [
  { id: 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa', code: 'TEMP-01', name: 'Templo Principal', spaceType: 'temple', location: 'Sede institucional', city: 'Santiago', capacity: 80, status: 'active' },
  { id: 'cccccccc-cccc-cccc-cccc-cccccccccccc', code: 'TEMP-02', name: 'Templo Anexo', spaceType: 'temple', location: 'Sede institucional', city: 'Santiago', capacity: 40, status: 'active' },
  { id: 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb', code: 'SEC-01', name: 'Sala de Secretaría', spaceType: 'secretariat_room', location: 'Sede institucional', city: 'Santiago', capacity: 16, status: 'active' },
  { id: 'eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee', code: 'TEMP-V01', name: 'Templo Valparaíso', spaceType: 'temple', location: 'Sede regional', city: 'Valparaíso', capacity: 60, status: 'active' },
]
const defaultMockCeremonies: GrandSecretariatCeremonyQueueItem[] = [
  { id: 'cccccccc-1111-1111-1111-111111111111', organizationId: defaultMockOrganizations[1].id, organizationName: defaultMockOrganizations[1].name, organizationNumber: '23', ceremonyType: 'wage_increase', proposedDate: '2026-09-18', status: 'authorized', formalAuthorizationIssued: false, spaceReservationId: null, spaceName: null, reservationStartsAtUtc: null, reservationEndsAtUtc: null, createdAtUtc: '2026-09-07T16:00:00Z' },
  { id: 'cccccccc-2222-2222-2222-222222222222', organizationId: defaultMockOrganizations[0].id, organizationName: defaultMockOrganizations[0].name, organizationNumber: '1', ceremonyType: 'exaltation', proposedDate: '2026-09-20', status: 'authorized', formalAuthorizationIssued: false, spaceReservationId: 'dddddddd-dddd-dddd-dddd-dddddddddddd', spaceName: defaultMockSpaces[0].name, reservationStartsAtUtc: '2026-09-20T22:00:00Z', reservationEndsAtUtc: '2026-09-21T01:00:00Z', createdAtUtc: '2026-09-07T17:00:00Z' },
  { id: 'cccccccc-3333-3333-3333-333333333333', organizationId: defaultMockOrganizations[1].id, organizationName: defaultMockOrganizations[1].name, organizationNumber: '23', ceremonyType: 'affiliation', proposedDate: '2026-10-10', status: 'authorized', formalAuthorizationIssued: false, spaceReservationId: null, spaceName: null, reservationStartsAtUtc: null, reservationEndsAtUtc: null, createdAtUtc: '2026-09-08T12:00:00Z' },
]
const defaultMockReviewCeremonies: CeremonyReviewQueueItem[] = [
  {
    id: 'eeeeeeee-1111-1111-1111-111111111111', organizationId: defaultMockOrganizations[0].id, organizationName: defaultMockOrganizations[0].name, organizationNumber: '1', ceremonyType: 'wage_increase', subjectDisplayName: 'Hermano Demostrativo', proposedDate: '2026-09-25', status: 'under_review', createdAtUtc: '2026-09-08T13:00:00Z',
    eligibility: { status: 'does_not_comply', canAuthorize: false, publication: null, ceremonyRight: { amount: 31000, currency: 'CLP', paid: 10000, balance: 21000, source: 'Decreto N.º 1.759 — cuotas 2026' }, requirements: [
      { code: 'regimen_interior', name: 'Régimen Interior', status: 'approved', reason: 'Aprobación vigente registrada.' },
      { code: 'gran_tesoreria', name: 'Gran Tesorería', status: 'approved', reason: 'El Taller se encuentra al día para la fecha evaluada.' },
      { code: 'gran_hospitalaria', name: 'Gran Hospitalaria', status: 'approved', reason: 'El Taller se encuentra al día en reposiciones u obligaciones hospitalarias.' },
      { code: 'graduate_treasury_standing', name: 'Graduante a plomo con el Tesoro del Taller', status: 'approved', reason: 'El graduante no tiene cuotas vencidas con el Tesoro del Taller (Reglamento Art. 3.2 a).' },
      { code: 'ceremony_right_payment', name: 'Derecho de ceremonia', status: 'rejected', reason: 'El derecho de ceremonia registra saldo pendiente en Tesorería.' },
    ] },
    actions: { canValidateInternalAffairs: true, canPublishCandidate: false, canAuthorize: false, canReviewTreasury: true, canReviewHospitalaria: true },
  },
  {
    id: 'eeeeeeee-2222-2222-2222-222222222222', organizationId: defaultMockOrganizations[1].id, organizationName: defaultMockOrganizations[1].name, organizationNumber: '23', ceremonyType: 'initiation', subjectDisplayName: 'Persona Demostrativa Uno', proposedDate: '2026-10-03', status: 'under_review', createdAtUtc: '2026-09-08T13:15:00Z',
    eligibility: { status: 'does_not_comply', canAuthorize: false, publication: { status: 'published', requiredDays: 20, completedDays: 13, publishedFromUtc: '2026-08-26T15:00:00Z', publishedUntilUtc: null }, ceremonyRight: { amount: 41000, currency: 'CLP', paid: 0, balance: 41000, source: 'Decreto N.º 1.759 — cuotas 2026' }, requirements: [
      { code: 'regimen_interior', name: 'Régimen Interior', status: 'rejected', reason: 'No existe una aprobación habilitante de Régimen Interior.' },
      { code: 'gran_tesoreria', name: 'Gran Tesorería', status: 'approved', reason: 'El Taller se encuentra al día para la fecha evaluada.' },
      { code: 'gran_hospitalaria', name: 'Gran Hospitalaria', status: 'approved', reason: 'El Taller se encuentra al día en reposiciones u obligaciones hospitalarias.' },
      { code: 'ceremony_right_payment', name: 'Derecho de ceremonia', status: 'rejected', reason: 'El derecho de ceremonia registra saldo pendiente en Tesorería.' },
      { code: 'publicacion_insinuado', name: 'Publicación del insinuado', status: 'rejected', reason: 'Se requieren 20 días de publicación y se han cumplido 13 días válidos.' },
      { code: 'candidate_final_ballot', name: 'Balotaje de primer grado', status: 'observed', reason: 'Se requiere registrar un balotaje de primer grado aprobado; sin resultado vigente no puede autorizarse la Iniciación.' },
      { code: 'anexos_solicitud', name: 'Anexos de la solicitud de ceremonia', status: 'observed', reason: 'Faltan anexos obligatorios: Formulario de Solicitud de Ceremonias 2026. El Taller debe adjuntarlos antes de autorizar la ceremonia.' },
    ] },
    actions: { canValidateInternalAffairs: true, canPublishCandidate: false, canAuthorize: false, canReviewTreasury: true, canReviewHospitalaria: true },
  },
]

const demoViewAsAccounts:AccountUser[]=[
 {subject:'demo:brother',name:'Hermano Demostrativo',email:'hermano.demo@ejemplo.cl',enabled:true,kind:'member'},
 {subject:'demo:lodgeSecretary',name:'Secretario Demostrativo',email:'secretario.demo@ejemplo.cl',enabled:true,kind:'member'},
 {subject:'demo:librarian',name:'Bibliotecario Demostrativo',email:'biblioteca.demo@ejemplo.cl',enabled:true,kind:'member'},
 {subject:'demo:supportUser',name:'Soporte Demostrativo',email:'soporte.demo@ejemplo.cl',enabled:true,kind:'superuser'},
]
export class PmgmApiClient {
  private readonly mockUnrecoveredDues = new Map<string,UnrecoveredDue[]>()
  private readonly withdrawalReviewDemo = withdrawalReviewFixture()
  private readonly externalIncorporationDemo = new ExternalIncorporationDemo()
  private readonly baseUrl: string
  private readonly getAccessToken?: AccessTokenProvider
  readonly useMocks: boolean
  private readonly onUnauthorized?: () => Promise<void>
  private readonly mockTariffs:TariffVersion[] = [structuredClone(initialTariff)]
  private readonly mockOrganizations: MockOrganizationOption[] = [...defaultMockOrganizations]
  private readonly mockSpaces = [...defaultMockSpaces]
  private readonly mockBusySpaces = new Set<string>([defaultMockSpaces[0].id])
  private readonly mockDocuments: SecretariatDocument[] = []
  private readonly mockSubmittedTenidas: GrandSecretariatTenidaItem[] = [
    {
      recordId: 'gs-tenida-demo-001', lodge: { id: defaultMockOrganizations[1].id, name: defaultMockOrganizations[1].name, number: '23' },
      meetingId: 'dddddddd-dddd-dddd-dddd-dddddddddddd', meetingDate: '2026-09-12', meetingType: 'regular', grade: 'all', ceremonyType: null,
      modality: 'in_person', title: 'Tenida Regular — Primera implementación', meetingStatus: 'held',
      extractDocumentVersionId: 'extract-demo-001', submissionStatus: 'submitted', submittedAtUtc: '2026-09-13T13:00:00Z', reviewedAtUtc: null, reviewNotes: null,
    },
  ]
  // QA only: uploaded interview files live in browser memory for this session.
  private readonly mockInterviewDocuments = new Map<string, { file: Blob; fileName: string; metadata: CandidateInterviewEvidence }>()
  private readonly mockCeremonies = defaultMockCeremonies.map(item => ({ ...item }))
  // Decisión del Sponsor (25-dic-2026): la validación humana de Gran Tesorería y Gran Hospitalaria es obligatoria para autorizar.
  private readonly mockReviewCeremonies = defaultMockReviewCeremonies.map(item => withMockDepartmentReviews(cloneCeremonyQueueItem(item)))
  private readonly mockCeremonyRightPayments = new Map<string, { payload: string; receiptNumber: string; paidTotal: number; balance: number }>()
  private readonly mockTreasury = new Map<string, WorkshopRegularitySnapshot>([[defaultMockOrganizations[0].id, { id: 'treasury-demo-1', organizationId: defaultMockOrganizations[0].id, scope: 'organization', status: 'up_to_date', asOfDate: '2026-09-08', sourceReference: 'TES-DEMO-001', notes: null, recordedAtUtc: '2026-09-08T12:00:00Z' }]])
  private readonly mockTreasuryStatements = new Map<string, TreasuryStatement>()
  private readonly mockHospitalaria = new Map<string, WorkshopRegularitySnapshot>([[defaultMockOrganizations[0].id, { id: 'hospitalaria-demo-1', organizationId: defaultMockOrganizations[0].id, status: 'up_to_date', asOfDate: '2026-09-08', sourceReference: 'HOSP-DEMO-001', notes: null, recordedAtUtc: '2026-09-08T12:05:00Z' }]])
  private readonly mockLodgeHospitalariaMovements = new Map<string, LodgeHospitalariaMovement[]>()
  private readonly mockHospitalariaSubmissions = new Map<string, HospitalariaMonthlySubmission>()
  private mockContributionRates:HospitalariaContributionRate[]=[{id:'contribution-rate-demo',amount:6000,effectiveFrom:chileToday(),effectiveUntil:null}]
  private readonly mockContributions:HospitalariaContributionObligation[]=[]
  private readonly mockRecordedDeaths=new Set<string>()
  private readonly mockDeathReplenishmentCases: DeathReplenishmentCase[] = []
  private readonly mockDeathReplenishmentObligations = new Map<string, DeathReplenishmentObligation[]>()
  private mockReplenishmentRate: HospitalariaReplenishmentRate = { id: 'rate-demo', amountPerActiveMember: 1500, effectiveFrom: '2026-01-01', effectiveUntil: null, sourceReference: 'Referencia ficticia de decreto', decreeNumber:'DEMO-1500', decreeDate:'2026-01-01' }
  private readonly mockLodgeFeePlans = new Map<string, LodgeFeePlan[]>()
  private readonly mockLodgeTreasuryCharges = new Map<string, LodgeTreasuryCharge[]>()
  private readonly mockLodgeMemberReceipts = new Map<string, LodgeMemberReceipt[]>()
  private readonly mockLodgeTreasuryExpenses = new Map<string, LodgeTreasuryExpense[]>()
  private readonly mockLodgeTreasuryIncomes = new Map<string, LodgeTreasuryIncome[]>()
  private readonly mockLodgeTreasuryConfigurations = new Map<string, LodgeTreasuryConfiguration>()
  private readonly mockLodgeTreasuryYearClosures = new Map<string, LodgeTreasuryYearClosure[]>()
  private readonly mockLodgeTreasuryReconciliations = new Map<string, LodgeTreasuryReconciliation[]>()
  private mockSmtpConfigured = false
  private readonly mockSystemSettings = defaultMockSystemSettings.map(item => ({ ...item }))
  private readonly mockSystemSettingVersions = new Map<string, SystemSettingVersion[]>()

  demoAccessSubject = 'demo:brother'
  private readonly userAccountsDemo = new UserAccountsDemo(demoAccountCandidates(),()=>getDemoProfile(this.demoAccessSubject.slice(5) as DemoProfileKey).capabilities.canConfigureSystem===true,()=>this.demoAccessSubject==='demo:systemAdmin',demoViewAsAccounts,()=>this.demoAccessSubject,()=>this.demoAccessSubject==='demo:supportUser')
  async getUserAccountCandidates():Promise<AccountCandidates>{if(this.useMocks)return this.userAccountsDemo.candidatesForCreation();return this.request('/api/system/user-accounts/eligible-members')}
  async getUserAccounts():Promise<{items:AccountUser[];configured:boolean}>{if(this.useMocks)return this.userAccountsDemo.list();return this.request('/api/system/user-accounts')}
  async getUserAccountInventory():Promise<{items:AccountInventoryItem[];configured:boolean}>{if(this.useMocks)return this.userAccountsDemo.inventory();return this.request('/api/system/user-accounts/inventory')}
  async getUserAccountLifecyclePolicy():Promise<AccountLifecyclePolicy>{if(this.useMocks)return this.userAccountsDemo.lifecyclePolicy();return this.request('/api/system/user-accounts/lifecycle-policy')}
  async runUserAccountLifecycle(subject:string,action:AccountLifecycleAction,request:AccountLifecycleRequest):Promise<AccountLifecycleResult>{if(this.useMocks)return this.userAccountsDemo.lifecycleAction(subject,action,request);return this.postJson<AccountLifecycleResult>(`/api/system/user-accounts/${encodeURIComponent(subject)}/${action}`,request)}
  getPlatformAccount():Promise<PlatformAccount>{return this.request('/api/session/platform-account')}
  updatePlatformAccount(b:{displayName:string;mobilePhone:string}):Promise<{displayName:string;mobilePhone:string}>{return this.request('/api/session/platform-account',{method:'PUT',body:JSON.stringify(b)})}
  changeOwnEmail(email:string):Promise<{email:string}>{return this.request('/api/session/my-email',{method:'POST',body:JSON.stringify({email})})}
  changeSuperuserAccountEmail(s:string,r:ChangeAccountEmailRequest):Promise<ChangeAccountEmailResult>{return this.request(`/api/system/user-accounts/${encodeURIComponent(s)}/change-email`,{method:'POST',body:JSON.stringify(r)})}
  async resetUserAccountAccess(subject:string,request:AccessResetRequest):Promise<AccessResetResult>{if(this.useMocks)return this.userAccountsDemo.resetAccess(subject,request);return this.request(`/api/system/user-accounts/${encodeURIComponent(subject)}/password-recovery`,{method:'POST',body:JSON.stringify(request)})}
  async startSupportView(request:SupportViewStartRequest):Promise<SupportViewStart>{if(this.useMocks)return this.userAccountsDemo.startViewAs(request);return this.postJson<SupportViewStart>('/api/system/support/view-as',request)}
  async getSupportViewProfiles():Promise<SupportViewProfile[]>{if(this.useMocks)return SUPPORT_VIEW_PROFILES;return (await this.request<{items:SupportViewProfile[]}>('/api/system/support/view-as/profiles')).items}
  async endSupportView(sessionId:string):Promise<void>{if(this.useMocks)return;await this.request(`/api/system/support/view-as/${encodeURIComponent(sessionId)}/end`,{method:'POST'})}
  async getSupportCorrectionStatus():Promise<SupportCorrectionStatus>{if(this.useMocks)return this.userAccountsDemo.correctionStatus();return this.request('/api/system/support/corrections')}
  async grantSupportCorrection(request:SupportCorrectionGrantRequest):Promise<SupportCorrectionGrant>{if(this.useMocks)return this.userAccountsDemo.grantCorrection(request);return this.request('/api/system/support/corrections/grants',{method:'POST',body:JSON.stringify(request)})}
  async revokeSupportCorrection(grantId:string):Promise<void>{if(this.useMocks){this.userAccountsDemo.revokeCorrectionGrant(grantId);return}await this.request(`/api/system/support/corrections/grants/${encodeURIComponent(grantId)}/revoke`,{method:'POST'})}
  async correctAsSupport(request:SupportCorrectionRequest):Promise<{status:string;label?:string}>{if(this.useMocks)return this.userAccountsDemo.correct(request);return this.request('/api/system/support/corrections',{method:'POST',body:JSON.stringify(request)})}
  async getSupportNotices(targetSubject:string):Promise<SupportNotice[]>{if(this.useMocks)return this.userAccountsDemo.listNotices(targetSubject);return (await this.request<{items:SupportNotice[]}>(`/api/system/support/corrections/notices?targetSubject=${encodeURIComponent(targetSubject)}`)).items}
  async resendSupportNotice(request:SupportResendRequest):Promise<{status:string;label?:string}>{if(this.useMocks)return this.userAccountsDemo.resendNotice(request);return this.request('/api/system/support/corrections/resend',{method:'POST',body:JSON.stringify(request)})}
  async getMySupportCorrections():Promise<MySupportCorrection[]>{if(this.useMocks)return this.userAccountsDemo.myCorrections();return (await this.request<{items:MySupportCorrection[]}>('/api/session/support-corrections')).items}
  async createUserAccount(request:CreateUserAccount):Promise<UserAccountCreated>{if(this.useMocks)return this.userAccountsDemo.create(request);return this.postJson<UserAccountCreated>('/api/system/user-accounts',request)}
  readonly dynamicAccess: DynamicAccessClient
  private canMockManageGrandTreasury(){return getDemoProfile(this.demoAccessSubject.slice(5) as DemoProfileKey).capabilities.canManageTreasuryRegularity}
  async getViewAccess(): Promise<ViewAccess> {
    if(this.useMocks)return aggregateViewAccess(this.dynamicAccess.snapshot(),this.demoAccessSubject,chileDate())
    return this.request('/api/session/view-access')
  }
  async authorizeViewPrint(viewCode:string,organizationId?:string):Promise<{allowed:boolean}>{
    if(this.useMocks){const catalog=this.dynamicAccess.snapshot();const scopes=organizationId?[organizationId]:[...new Set(catalog.assignments.filter(a=>a.subject===this.demoAccessSubject).map(a=>a.organizationId))];if(!scopes.length)scopes.push(null);if(!scopes.every(org=>!catalog.assignments.some(a=>a.subject===this.demoAccessSubject&&a.organizationId===org)||technicalGrant(catalog,this.demoAccessSubject,viewCode,'print',org,chileDate())))throw new Error('Tu perfil no permite imprimir esta vista.');return {allowed:true}}
    return this.request(`/api/session/views/${encodeURIComponent(viewCode)}/print${organizationId?'?organizationId='+encodeURIComponent(organizationId):''}`,{method:'POST'})
  }
  async getGrandTreasuryAccess():Promise<GrandTreasuryAccess> {
    if(this.useMocks){if(!this.canMockManageGrandTreasury())throw new Error('Sin permiso para administrar Gran Tesorería.');return grandTreasuryAccess(this.dynamicAccess.snapshot(),this.demoAccessSubject,chileCivilDate())}
    return this.request('/api/tesoreria/acceso')
  }
  private assertMockGrandTreasuryAccess(action:AccessAction){
    if(this.useMocks&&(!this.canMockManageGrandTreasury()||!grandTreasuryAccess(this.dynamicAccess.snapshot(),this.demoAccessSubject,chileCivilDate()).actions.includes(action)))throw new Error('El perfil no permite esta acción de Gran Tesorería.')
  }
  private assertMockStatementRead(organizationId:string){if(!this.useMocks)return;if(this.canMockManageGrandTreasury())this.assertMockGrandTreasuryAccess('view');else this.assertMockTreasuryAccess(organizationId,'view')}
  async getGrandHospitalariaAccess():Promise<GrandHospitalariaAccess> {
    if(this.useMocks){
      if(!getDemoProfile(this.demoAccessSubject.slice(5) as DemoProfileKey).capabilities.canManageHospitalariaRegularity)throw new Error('Sin permiso para administrar Gran Hospitalaria.')
      return grandHospitalariaAccess(this.dynamicAccess.snapshot(),this.demoAccessSubject,chileCivilDate())
    }
    return this.request('/api/hospitalaria/acceso')
  }
  private assertMockGrandHospitalariaAccess(action:AccessAction){
    if(this.useMocks&&(!getDemoProfile(this.demoAccessSubject.slice(5) as DemoProfileKey).capabilities.canManageHospitalariaRegularity||!grandHospitalariaAccess(this.dynamicAccess.snapshot(),this.demoAccessSubject,chileCivilDate()).actions.includes(action)))throw new Error('El perfil no permite esta acción de Gran Hospitalaria.')
  }
  async getHospitalariaAccess(organizationId:string):Promise<HospitalariaAccess> {
    if(this.useMocks)return hospitalariaAccess(this.dynamicAccess.snapshot(),this.demoAccessSubject,organizationId,chileCivilDate())
    return this.request(`/api/gestion-logial/hospitalaria/talleres/${encodeURIComponent(organizationId)}/acceso`)
  }
  private assertMockHospitalariaAccess(organizationId:string,action:AccessAction){
    if(this.useMocks&&!hospitalariaAccess(this.dynamicAccess.snapshot(),this.demoAccessSubject,organizationId,chileCivilDate()).actions.includes(action))throw new Error('El perfil no permite esta acción de Hospitalaria en el Taller seleccionado.')
  }
  async getTreasuryAccess(organizationId:string):Promise<TreasuryAccess> {
    if(this.useMocks)return treasuryAccess(this.dynamicAccess.snapshot(),this.demoAccessSubject,organizationId,chileCivilDate())
    return this.request(`/api/session/treasury-access?organizationId=${encodeURIComponent(organizationId)}`)
  }
  private assertMockTreasuryAccess(organizationId:string,action:AccessAction){
    if(this.useMocks&&!treasuryAccess(this.dynamicAccess.snapshot(),this.demoAccessSubject,organizationId,chileCivilDate()).actions.includes(action))throw new Error('El perfil no permite esta acción de Tesorería en el Taller seleccionado.')
  }
  async authorizeTreasuryPrint(organizationId:string){
    this.assertMockTreasuryAccess(organizationId,'print')
    if(!this.useMocks)await this.request(`/api/gestion-logial/tesoreria/talleres/${encodeURIComponent(organizationId)}/imprimir`,{method:'POST'})
  }
  constructor(options: PmgmApiClientOptions = {}) { this.baseUrl = (options.baseUrl ?? '').replace(/\/$/, ''); this.getAccessToken = options.getAccessToken; this.useMocks = options.useMocks ?? false; this.onUnauthorized = options.onUnauthorized; this.dynamicAccess = new DynamicAccessClient((path, init) => this.request(path, init), this.useMocks, id => this.mockOrganizations.some(o => o.id === id && o.type === 'workshop')); for (const item of this.mockSystemSettings) if (item.code !== publicationFieldsCode) this.mockSystemSettingVersions.set(item.code,[{id:`base-${item.code}`,value:item.value,effectiveFrom:item.effectiveFrom,effectiveTo:null,sourceReference:item.sourceReference,status:item.status,createdAtUtc:'2026-01-01T00:00:00Z'}]) }

  async getCandidatePortal(): Promise<CandidatePortalResponse> { if (this.useMocks) { await sleep(120); return { culture: 'es-CL', portal: 'Insinuados en período de publicación', total: mockCandidates.length, items: mockCandidates } } return this.request<CandidatePortalResponse>('/api/ceremonias/portal-insinuados') }
  async getSystemInfo(): Promise<SystemInfo> { if (this.useMocks) return { project: 'Proyecto Milenio — Modernización Gran Logia Mixta de Chile', api: 'PMGM.Api', version: '0.12.1', runtime: '.NET 10', culture: 'es-CL', institutionalTimeZone: 'America/Santiago', defaultCurrency: 'CLP' }; return this.request<SystemInfo>('/api/system/info') }
  async getSessionProfile(): Promise<SessionProfile> { if (this.useMocks) { const demo = getDemoProfile(this.demoAccessSubject.slice(5) as DemoProfileKey); return { ...mockSession, accessScope: demo?.accessScope ?? mockSession.accessScope } } return this.request<SessionProfile>('/api/session/me') }
  async getOrganizationOptions(): Promise<OrganizationOptionsResponse> { if (this.useMocks) return { total: this.mockOrganizations.length, items: this.mockOrganizations.map(({id,name,number,type})=>({id,name,number,type})) }; return this.request<OrganizationOptionsResponse>('/api/institutional/organizations/options') }
  private mockZone(id:string):TreasuryTerritory|null{const org=this.mockOrganizations.find(x=>x.id===id);const geo=demoWorkshopLocation(id,org?.treasuryTerritory??null);return zoneFromLocation(geo.city,geo.country)}
  async getTariffAccess():Promise<TariffAccess>{
    if(this.useMocks){if(!getDemoProfile(this.demoAccessSubject.slice(5) as DemoProfileKey).capabilities.canManageTreasuryRegularity)throw new Error('Sin permiso para administrar decretos.');return tariffAccess(this.dynamicAccess.snapshot(),this.demoAccessSubject,chileCivilDate())}
    return this.request('/api/tesoreria/tarifarios/decretos/acceso')
  }
  private async assertMockTariffAccess(action:AccessAction){if(this.useMocks&&!(await this.getTariffAccess()).actions.includes(action))throw new Error('El perfil no permite esta acción del tarifario.')}
  async getTariffVersions():Promise<{version:number;total:number;items:TariffVersion[]}>{if(this.useMocks){await this.assertMockTariffAccess('view');return{version:Math.max(...this.mockTariffs.map(x=>x.version)),total:this.mockTariffs.length,items:structuredClone(this.mockTariffs)}}return this.request('/api/tesoreria/tarifarios/decretos')}
  async registerTariff(payload:RegisterTariff):Promise<TariffVersion>{if(this.useMocks){await this.assertMockTariffAccess('create');const max=Math.max(...this.mockTariffs.map(x=>x.version));if(payload.expectedVersion!==max)throw new Error('El tarifario cambió. Recargue antes de confirmar.');if(!payload.number.trim()||!payload.sourceReference.trim()||payload.effectiveFrom<nextTariffPeriod(chileToday())||payload.decreeDate>payload.effectiveFrom||(payload.effectiveUntil&&payload.effectiveUntil<payload.effectiveFrom))throw new Error('Revise decreto, respaldo y vigencia futura.');const entries=[...payload.rates.map(x=>({...x,key:`cuota:${x.territory}:${x.feeType}`})),...payload.ceremonyRights.map(x=>({...x,key:`ceremonia:${x.territory}:${x.ceremonyType}`})),...payload.unemployment.map(x=>({...x,key:`cesantia:${x.territory}:${x.quarter}`}))];if(new Set(entries.map(x=>x.key)).size!==entries.length||entries.some(x=>x.amount<0||!Number.isFinite(x.amount)||Number(x.amount.toFixed(x.currency==='CLP'?0:2))!==x.amount)||payload.rates.some(x=>x.feeType==='past_active'&&x.amount!==0))throw new Error('Revise montos, duplicados, moneda y exención Past Activo.');const row:TariffVersion={...structuredClone(payload),id:crypto.randomUUID(),version:max+1};this.mockTariffs.push(row);return structuredClone(row)}return this.postJson('/api/tesoreria/tarifarios/decretos',payload)}
  async getOfficialFeeSchedule(organizationId?:string,asOf=chileToday()):Promise<OfficialSchedule>{if(this.useMocks){if(organizationId)this.assertMockTreasuryAccess(organizationId,'view');const row=tariffAt(this.mockTariffs,asOf);if(!row)throw new Error('No existe un decreto publicado vigente para esta fecha.');const territory=organizationId?this.mockZone(organizationId):null;if(organizationId&&!territory)throw new Error('Complete el Oriente y país en la Ficha del Taller.');return{...structuredClone(row),asOf,territory,items:row.rates.filter(x=>!territory||x.territory===territory)}}return this.request(`/api/tesoreria/tarifario-cuotas?asOf=${asOf}${organizationId?`&organizationId=${encodeURIComponent(organizationId)}`:''}`)}
  async getTreasuryTerritories():Promise<{total:number;items:TreasuryTerritoryOption[]}>{if(this.useMocks){this.assertMockGrandTreasuryAccess('view');return{total:this.mockOrganizations.length,items:this.mockOrganizations.map(item=>({...item,...demoWorkshopLocation(item.id,item.treasuryTerritory),treasuryTerritory:this.mockZone(item.id)}))}};return this.request('/api/tesoreria/talleres/orientes')}
  async getTreasuryTerritory(organizationId:string):Promise<{organizationId:string;territory:TreasuryTerritory|null}>{if(this.useMocks){if(this.canMockManageGrandTreasury())this.assertMockGrandTreasuryAccess('view');const item=this.mockOrganizations.find(value=>value.id===organizationId);if(!item)throw new Error('El Taller no existe.');return{organizationId,territory:this.mockZone(organizationId)}}return this.request(`/api/tesoreria/talleres/${encodeURIComponent(organizationId)}/oriente`)}

  /** Institutional form editing remains server-authorized by CanConfigureSystem. */
  async getFormSchemaCatalog(): Promise<{ forms: { formCode: string; trustedCoreKeys: string[]; description: string }[] }> {
    if (this.useMocks) return { forms: [{
      formCode: 'candidate_profile', description: 'Ficha privada de Insinuado',
      trustedCoreKeys: coreCandidateFormFields.map(field => field.key),
    }] }
    return this.request('/api/system/forms/catalog')
  }

  async getFormSchemaVersions(): Promise<FormSchemaVersionsResponse> {
    if (this.useMocks) return mockFormHistory()
    return this.request<FormSchemaVersionsResponse>('/api/system/forms/candidate_profile/versions')
  }

  async getFormSchemaVersion(version: number): Promise<FormSchemaSnapshot> {
    if (this.useMocks) return mockFormVersion(version)
    return this.request<FormSchemaSnapshot>(
      '/api/system/forms/candidate_profile/versions/' + encodeURIComponent(String(version)))
  }

  async publishFormSchemaVersion(payload: PublishFormSchema): Promise<{ version: number }> {
    if (this.useMocks) {
      const saved = publishMockFormVersion(payload)
      return { version: saved.version }
    }
    return this.request<{ version: number }>(
      '/api/system/forms/candidate_profile/versions', {
        method: 'POST', headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(payload),
      })
  }

  /** La contraseña SMTP nunca se devuelve; no usar el catálogo versionado para secretos. */
  async getGoogleSmtpCredentialStatus(): Promise<{ configured: boolean; encryptionReady: boolean; transportReady: boolean; reason: string }> {
    if (this.useMocks) return { configured: this.mockSmtpConfigured, encryptionReady: true,
      transportReady: this.mockSmtpConfigured, reason: this.mockSmtpConfigured ? 'ready_to_test' : 'missing_password' }
    return this.request('/api/system/mail/credentials')
  }
  async saveGoogleSmtpPassword(password: string): Promise<{ configured: boolean }> {
    if (this.useMocks) {
      if (password.replace(/ /g, '').trim().length < 12) throw new Error('Ingrese una contraseña de aplicación válida.')
      this.mockSmtpConfigured = true
      return { configured: true }
    }
    return this.postJson('/api/system/mail/credentials', { password })
  }
  async testGoogleSmtp(recipient: string): Promise<{ sent: boolean; message: string }> {
    if (this.useMocks) {
      if (!this.mockSmtpConfigured) throw new Error('Primero guarde la contraseña de aplicación.')
      return { sent: false, message: 'Demostración: no se envió ningún correo. Use el servidor QA real para probar el envío.' }
    }
    return this.postJson('/api/system/mail/test', { recipient })
  }
  async getSystemSettings(): Promise<SystemSettingsResponse> {
    if (this.useMocks) return { total: this.mockSystemSettings.length, items: this.mockSystemSettings.map(item => {
      if (item.code !== publicationFieldsCode) return { ...item }
      const today = chileToday()
      const current = (this.mockSystemSettingVersions.get(item.code) ?? []).find(version =>
        version.effectiveFrom <= today && (!version.effectiveTo || version.effectiveTo >= today))
      const baseline = defaultMockSystemSettings.find(value => value.code === publicationFieldsCode)!
      return current ? { ...baseline, value: current.value, effectiveFrom: current.effectiveFrom, sourceReference: current.sourceReference, status: 'active' } : { ...baseline }
    }) }
    return this.request<SystemSettingsResponse>('/api/system/settings/')
  }
  /** Correo de contacto para los derechos del titular (parámetro «system.privacy.contact_email»). Si el servicio no responde, se usa el valor institucional por defecto. */
  async getPrivacyContact(): Promise<{ email: string }> {
    if (this.useMocks) return { email: this.mockSystemSettings.find(item => item.code === 'system.privacy.contact_email')?.value ?? defaultPrivacyContactEmail }
    try { const response = await this.request<{ email?: string }>('/api/privacy/contact'); return { email: response.email || defaultPrivacyContactEmail } } catch { return { email: defaultPrivacyContactEmail } }
  }
  async createSystemSettingVersion(code: string, payload: CreateSystemSettingVersionRequest): Promise<SystemSetting> {
    if (this.useMocks) {
      const item = this.mockSystemSettings.find(value => value.code === code)
      if (!item) throw new Error('El parámetro no pertenece al catálogo administrable.')
      if (!payload.value.trim() || !payload.sourceReference.trim()) throw new Error('Valor y fundamento son obligatorios.')
      const versions = this.mockSystemSettingVersions.get(code) ?? []
      let value = payload.value.trim()
      const publicationPolicy = code === publicationFieldsCode
      if (publicationPolicy) {
        const fields = value.split('|').map(field => field.trim()).filter(Boolean)
        const approved = approvedPublicationFields.toLocaleLowerCase('es-CL').split('|')
        const normalized = fields.map(field => field.toLocaleLowerCase('es-CL'))
        if (fields.length !== 3 || new Set(normalized).size !== 3 || normalized.some(field => !approved.includes(field)))
          throw new Error('La publicación requiere exclusivamente Fotografía, Nombre completo y Taller.')
        if (payload.effectiveFrom < chileToday()) throw new Error('La política debe aplicar hacia adelante.')
        if (versions.some(version => version.effectiveFrom >= payload.effectiveFrom))
          throw new Error('La nueva vigencia debe ser posterior a las versiones ya registradas.')
        value = approvedPublicationFields
        const previous = versions.find(version => !version.effectiveTo || version.effectiveTo >= payload.effectiveFrom)
        if (previous) {
          previous.effectiveTo = new Date(Date.parse(payload.effectiveFrom + 'T12:00:00Z') - 86400000).toISOString().slice(0, 10)
          previous.status = 'retired'
        }
      }
      const status = payload.effectiveFrom > (publicationPolicy ? chileToday() : new Date().toISOString().slice(0, 10)) ? 'scheduled' : 'active'
      Object.assign(item, { value, effectiveFrom: payload.effectiveFrom, sourceReference: payload.sourceReference.trim(), status })
      versions.unshift({ id: crypto.randomUUID(), value: item.value, effectiveFrom: item.effectiveFrom, effectiveTo: null, sourceReference: item.sourceReference, status, createdAtUtc: new Date().toISOString() })
      this.mockSystemSettingVersions.set(code, versions)
      return { ...item }
    }
    return this.postJson<SystemSetting>(`/api/system/settings/${encodeURIComponent(code)}`, payload)
  }
  async getSystemSettingVersions(code: string): Promise<SystemSettingVersionsResponse> { if(this.useMocks){const items=this.mockSystemSettingVersions.get(code)??[];return{total:items.length,items:items.map(item=>({...item}))}} return this.request<SystemSettingVersionsResponse>(`/api/system/settings/${encodeURIComponent(code)}/versions`) }
  async getAuditLog(query:AuditLogQuery={}):Promise<AuditLogResponse>{
    const page=Math.max(1,query.page??1),pageSize=Math.min(200,Math.max(1,query.pageSize??50))
    if(this.useMocks){
      const m=[['Sistema','Usuarios','Asignó perfil temporal','system.access.assignment.created'],['Sistema','Correo','Probó configuración SMTP','system.mail.connection.tested'],['Acceso','Inicio de sesión','Intento de autenticación rechazado','identity.login.rejected'],['Acceso','Inicio de sesión','Inicio de sesión','identity.login.succeeded']]
      const all:AuditLogEvent[]=Array.from({length:120},(_,n)=>({id:`audit-${n+1}`,occurredAtUtc:new Date(Date.UTC(2026,11,31,15)-n*36e5).toISOString(),user:['Administrador QA','Usuario QA','Secretaría QA'][n%3],ipAddress:`192.0.2.${10+n%20}`,menu:m[n%4][0],submenu:m[n%4][1],summary:m[n%4][2],action:m[n%4][3],result:n%4===2?'rejected':'success',correlationId:`qa-audit-${n+1}`}))
      const t=(v?:string)=>v?Date.parse(v):NaN,a=t(query.from),b=t(query.to),w=query.user?.trim().toLowerCase()??''
      const f=all.filter(x=>x.user.toLowerCase().includes(w)&&(!query.result||x.result===query.result)&&!(Date.parse(x.occurredAtUtc)<a)&&!(Date.parse(x.occurredAtUtc)>b))
      return{total:f.length,page,pageSize,immutable:true,items:f.slice((page-1)*pageSize,page*pageSize)}
    }
    const p=new URLSearchParams({page:String(page),pageSize:String(pageSize)})
    for(const k of ['user','menu','result','from','to'] as const){const v=query[k]?.trim();if(v)p.set(k,v)}
    return this.request<AuditLogResponse>(`/api/system/audit-events?${p}`)
  }

  /** #688 — repite en solo lectura las tres consultas de «Talleres (supervisión)» para un Taller; sin filas ni datos personales. */
  async getSupportLodgeQueryProbe(organizationId:string):Promise<SupportLodgeProbeResponse>{
    if(this.useMocks){
      return {status:'attention',mode:'read_only_queries',scope:'gestion_logial_taller',note:'Datos ficticios de demostración.',items:[{resource:'tenidas',result:'ok'},{resource:'miembros',result:'ok'},{resource:'instrucciones',result:'failed'}]}
    }
    return this.request<SupportLodgeProbeResponse>(`/api/system/support/lodge-query-probe/${encodeURIComponent(organizationId)}`)
  }

  /** #688 — estado de tablas/columnas/permisos de Talleres (solo metadatos; GET explícito). */
  async getSupportLodgeDataHealth():Promise<SupportLodgeDataHealthResponse>{
    if(this.useMocks){
      const ok=(resource:string,relation:string)=>({resource,relation,present:true,schemaUsable:true,selectGranted:true,requiredColumnsPresent:true})
      return {status:'attention',mode:'read_only_catalog',scope:'gestion_logial_taller',note:'Datos ficticios de demostración: solo metadatos del esquema y permisos del rol API; no garantiza que las consultas reales respondan 200.',checkedAtUtc:new Date().toISOString(),items:[
        ok('tenidas','core.lodge_meetings'),
        {...ok('instrucciones','core.lodge_instruction_sessions'),requiredColumnsPresent:false},
        ok('miembros','core.memberships'),ok('miembros','core.members'),ok('miembros','core.people')]}
    }
    return this.request<SupportLodgeDataHealthResponse>('/api/system/support/lodge-data-health')
  }

  async getSupportDiagnostics(filters:SupportDiagnosticFilters={}):Promise<SupportDiagnosticsResponse>{
    if(this.useMocks){
      const items:SupportDiagnosticEntry[]=[
        {occurredAtUtc:'2026-10-23T22:41:05Z',severity:'error',statusCode:500,method:'GET',route:'/api/gestion-logial/talleres/{organizationId:guid}/tenidas',correlationId:'qa-synthetic-http-500'},
        {occurredAtUtc:'2026-10-23T22:40:10Z',severity:'warning',statusCode:403,method:'GET',route:'/api/system/settings/',correlationId:'qa-synthetic-http-403'}
      ]
      const matching=items.filter(item=>
        (!filters.severity||item.severity===filters.severity)&&
        (!filters.route||item.route.toLowerCase().includes(filters.route.toLowerCase()))&&
        (!filters.from||item.occurredAtUtc>=filters.from)&&
        (!filters.to||item.occurredAtUtc<=filters.to))
      return {total:matching.length,limit:filters.limit??100,capacity:500,volatileStorage:true,source:'qa-demo-memory',note:'Datos exclusivamente ficticios de demostración.',items:matching.slice(0,filters.limit??100)}
    }
    const query=new URLSearchParams()
    if(filters.severity)query.set('severity',filters.severity)
    if(filters.route)query.set('route',filters.route)
    if(filters.from)query.set('from',filters.from)
    if(filters.to)query.set('to',filters.to)
    query.set('limit',String(filters.limit??100))
    return this.request<SupportDiagnosticsResponse>('/api/system/support/diagnostics?'+query.toString())
  }

  async createLodgeFeePlan(organizationId: string, payload: { feeType: LodgeFeeType; memberAmount: number; grandTreasuryAmount: number; effectiveFrom: string; effectiveUntil?: string | null }): Promise<LodgeFeePlan> {
    this.assertMockTreasuryAccess(organizationId,'create')
    if (this.useMocks) {
      const territory=this.mockZone(organizationId)
      const official=tariffRate(this.mockTariffs,payload.feeType,territory,payload.effectiveFrom)?.amount??null
      if(official===null)throw new Error('No existe una tarifa institucional CLP aplicable para esta categoría, Oriente y vigencia.')
      if(payload.memberAmount<official)throw new Error('La cuota local no puede ser inferior al aporte decretado a Gran Tesorería.')
      const plans = this.mockLodgeFeePlans.get(organizationId) ?? []
      if (plans.some(item => item.feeType === payload.feeType && item.isActive)) throw new Error('Ya existe una cuota activa del mismo tipo para esa vigencia.')
      const plan = { id: crypto.randomUUID(), organizationId, ...payload, grandTreasuryAmount:official, effectiveUntil: payload.effectiveUntil ?? null, workshopAmount: payload.memberAmount - official, isActive: true }
      plans.push(plan); this.mockLodgeFeePlans.set(organizationId, plans); return { ...plan }
    }
    return this.postJson<LodgeFeePlan>(`/api/gestion-logial/tesoreria/talleres/${encodeURIComponent(organizationId)}/planes-cuota`, payload)
  }
  async getLodgeFeePlans(organizationId: string, asOf=chileToday()): Promise<{ total: number; items: LodgeFeePlan[] }> {
    this.assertMockTreasuryAccess(organizationId,'view')
    if (this.useMocks) {
      let plans = this.mockLodgeFeePlans.get(organizationId)
      if (!plans) { plans = defaultLodgeFeePlans(organizationId); this.mockLodgeFeePlans.set(organizationId, plans) }
      const territory=this.mockZone(organizationId)
      return { total: plans.length, items: plans.map(item => {const official=tariffRate(this.mockTariffs,item.feeType,territory,asOf)?.amount??null;return{...item,grandTreasuryAmount:official,memberAmount:official===null?item.memberAmount:official+(item.workshopAmount??0),workshopAmount:item.workshopAmount,rateAvailable:official!==null}}) }
    }
    return this.request<{ total: number; items: LodgeFeePlan[] }>(`/api/gestion-logial/tesoreria/talleres/${encodeURIComponent(organizationId)}/planes-cuota?asOf=${asOf}`)
  }
  async generateLodgeCharges(organizationId: string, periodYear: number, periodMonth: number): Promise<LodgeTreasurySummary> {
    this.assertMockTreasuryAccess(organizationId,'create')
    if (this.useMocks) {
      const key = `${organizationId}:${periodYear}-${periodMonth}`
      if(this.mockLodgeTreasuryCharges.has(key))return this.getLodgeTreasurySummary(organizationId,periodYear,periodMonth)
      const current = await this.getLodgeTreasuryCharges(organizationId, periodYear, periodMonth)
      const cutoff=`${periodYear}-${String(periodMonth).padStart(2,'0')}-01`
      const plans = (await this.getLodgeFeePlans(organizationId,cutoff)).items
      const charges = current.items.map(charge => {
        if (!charge.feeType) throw new Error(`El cargo ficticio de ${charge.memberDisplayName} no tiene categoría de cuota.`)
        const plan = mockEffectiveLodgeFeePlan(plans, charge.feeType, periodYear, periodMonth)
        if (charge.feeType !== 'past_active' && !plan) throw new Error(`No hay una tarifa vigente para ${charge.feeType} en ${periodYear}-${String(periodMonth).padStart(2, '0')}.`)
        const memberAmount = charge.feeType === 'past_active' ? charge.memberAmount : plan!.memberAmount
        if (charge.paidAmount > memberAmount) throw new Error(`Los pagos registrados de ${charge.memberDisplayName} superan la tarifa vigente; no se regeneró el cargo.`)
        const balance = memberAmount - charge.paidAmount
        return { ...charge, memberAmount, monthlyFeeAmount: memberAmount, balance, status: balance === 0 ? 'paid' as const : charge.paidAmount > 0 ? 'partial' as const : 'pending' as const }
      })
      this.mockLodgeTreasuryCharges.set(key, charges)
      return summarizeMockLodgeTreasury(organizationId, periodYear, periodMonth, charges, plans)
    }
    return this.postJson<LodgeTreasurySummary>(`/api/gestion-logial/tesoreria/talleres/${encodeURIComponent(organizationId)}/cargos/generar`, { periodYear, periodMonth, assignments: [] })
  }
  async getLodgeTreasurySummary(organizationId: string, periodYear: number, periodMonth: number, currency='CLP'): Promise<LodgeTreasurySummary> {
    this.assertMockTreasuryAccess(organizationId,'view')
    if (this.useMocks) {
      const charges = await this.getLodgeTreasuryCharges(organizationId, periodYear, periodMonth)
      const plans = (await this.getLodgeFeePlans(organizationId)).items
      return summarizeMockLodgeTreasury(organizationId, periodYear, periodMonth, charges.items, plans)
    }
    return this.request<LodgeTreasurySummary>(`/api/gestion-logial/tesoreria/talleres/${encodeURIComponent(organizationId)}/resumen?year=${periodYear}&month=${periodMonth}&currencyCode=${currency}`)
  }
  async getLodgeTreasuryCharges(organizationId:string,periodYear:number,periodMonth:number,currency='CLP'):Promise<{total:number;items:LodgeTreasuryCharge[]}>{
    this.assertMockTreasuryAccess(organizationId,'view')
    if(this.useMocks){const key=`${organizationId}:${periodYear}-${periodMonth}`;let items=this.mockLodgeTreasuryCharges.get(key);if(!items){items=mockTreasuryCharges(organizationId).map(c=>({...c,grandTreasuryAmount:tariffRate([initialTariff],c.feeType??'normal','santiago','2026-01-01')?.amount??0,id:`${c.id}:${periodYear}-${String(periodMonth).padStart(2,'0')}`,periods:[{chargeId:`${c.id}:${periodYear}-${String(periodMonth).padStart(2,'0')}`,periodYear,periodMonth,currency:currency as 'CLP'|'USD',chargedAmount:c.memberAmount,paidAmount:c.paidAmount,balance:c.balance,status:c.status==='paid'?'paid':c.status==='partial'?'partial':'due'}]}));this.mockLodgeTreasuryCharges.set(key,items)}return{total:items.length,items:items.map(c=>{const cutoff=`${periodYear}-${String(periodMonth).padStart(2,'0')}-${String(new Date(Date.UTC(periodYear,periodMonth,0)).getUTCDate()).padStart(2,'0')}`;const projected=cloneTreasuryCharge(c);projected.payments=projected.payments.filter(p=>p.paymentDate<=cutoff);projected.paidAmount=projected.payments.reduce((sum,p)=>sum+p.amount,0);projected.balance=projected.memberAmount-projected.paidAmount;projected.status=projected.balance<=0?'paid':projected.paidAmount>0?'partial':'pending';projected.periods=projected.periods?.map(p=>({...p,paidAmount:projected.paidAmount,balance:projected.balance,status:projected.status==='paid'?'paid':projected.status==='partial'?'partial':'due'}));return projected})}}
    return this.request(`/api/gestion-logial/tesoreria/talleres/${encodeURIComponent(organizationId)}/cargos?year=${periodYear}&month=${periodMonth}&currencyCode=${currency}`)
  }
  async addLodgeTreasuryPayment(chargeId:string,payload:{amount:number;paymentMethod:LodgeTreasuryPayment['paymentMethod'];paymentDate:string;reference?:string|null;idempotencyKey:string}):Promise<LodgeTreasuryPayment&{paidAmount:number;balance:number;status:LodgeTreasuryCharge['status']}>{
    if(this.useMocks){const owner=[...this.mockLodgeTreasuryCharges.entries()].flatMap(([organizationId,items])=>items.filter(x=>x.id===chargeId).map(charge=>({organizationId,charge}))).at(0);if(!owner)throw new Error('El cargo indicado no existe.');this.assertMockTreasuryAccess(owner.organizationId.slice(0,owner.organizationId.lastIndexOf(':')),'write');const charge=owner.charge;const replay=charge.payments.find(x=>x.idempotencyKey===payload.idempotencyKey);if(replay){if(replay.amount!==payload.amount||replay.paymentDate!==payload.paymentDate||replay.paymentMethod!==payload.paymentMethod||replay.reference!==(payload.reference?.trim()||null))throw new Error('La clave ya fue utilizada con datos de pago distintos.');return{...replay,paidAmount:charge.paidAmount,balance:charge.balance,status:charge.status}}if(this.mockYearIsClosed(owner.organizationId,Number(payload.paymentDate.slice(0,4))))throw new Error('La fecha de pago pertenece a un ejercicio cerrado.');if(payload.amount<=0||payload.amount>charge.balance)throw new Error('El abono debe ser positivo y no superar el saldo.');const reference=payload.reference?.trim()||null;if(reference&&charge.payments.some(x=>x.amount===payload.amount&&x.paymentDate===payload.paymentDate&&x.paymentMethod===payload.paymentMethod&&x.reference?.toLocaleLowerCase('es-CL')===reference.toLocaleLowerCase('es-CL')))throw new Error('Este pago ya fue registrado para el mismo cargo, fecha, monto, medio y referencia.');const payment:LodgeTreasuryPayment={id:crypto.randomUUID(),receiptNumber:`REC-DEMO-${String(charge.payments.length+1).padStart(3,'0')}`,amount:payload.amount,paymentMethod:payload.paymentMethod,paymentDate:payload.paymentDate,reference,idempotencyKey:payload.idempotencyKey};charge.payments.unshift(payment);charge.paidAmount+=payment.amount;charge.balance-=payment.amount;charge.status=charge.balance===0?'paid':'partial';return{...payment,paidAmount:charge.paidAmount,balance:charge.balance,status:charge.status}}
    return this.postJson<LodgeTreasuryPayment&{paidAmount:number;balance:number;status:LodgeTreasuryCharge['status']}>(`/api/gestion-logial/tesoreria/cargos/${encodeURIComponent(chargeId)}/pagos`,payload)
  }
  async recordLodgeMemberReceipt(organizationId:string,payload:{memberId:string;amount:number;paymentMethod:LodgeTreasuryPayment['paymentMethod'];paymentDate:string;reference?:string|null;idempotencyKey:string;currency:'CLP'|'USD';allocations:{chargeId:string;amount:number}[]}):Promise<LodgeMemberReceipt>{
    this.assertMockTreasuryAccess(organizationId,'write')
    if(this.useMocks){const replay=[...(this.mockLodgeMemberReceipts.get(organizationId)??[])].find(x=>x.idempotencyKey===payload.idempotencyKey);if(replay){if(replay.amount!==payload.amount||replay.paymentDate!==payload.paymentDate||replay.memberId!==payload.memberId)throw new Error('La clave ya fue utilizada con datos distintos.');return structuredClone(replay)}if(new Set(payload.allocations.map(a=>a.chargeId)).size!==payload.allocations.length)throw new Error('Indique destinos sin repeticiones.');if(payload.amount<=0||payload.allocations.some(x=>x.amount<=0)||payload.allocations.reduce((sum,x)=>sum+x.amount,0)>payload.amount)throw new Error('La recepción y sus imputaciones deben ser válidas.');if(this.mockYearIsClosed(organizationId,Number(payload.paymentDate.slice(0,4))))throw new Error('La fecha de recepción pertenece a un ejercicio cerrado.');const entries=[...this.mockLodgeTreasuryCharges.entries()].flatMap(([key,items])=>items.filter(charge=>charge.memberId===payload.memberId&&key.startsWith(organizationId+':')).map(charge=>({key,charge})));const byId=new Map(entries.map(x=>[x.charge.id,x]));const allocations=payload.allocations.map(item=>{const target=byId.get(item.chargeId);if(!target||target.charge.periods?.some(p=>p.chargeId===item.chargeId&&p.currency!==payload.currency))throw new Error('El período debe pertenecer al mismo hermano, Taller y moneda.');if(item.amount>target.charge.balance)throw new Error('La imputación supera el saldo del período seleccionado.');const period=target.charge.periods?.find(p=>p.chargeId===item.chargeId);return{id:crypto.randomUUID(),chargeId:item.chargeId,periodYear:period?.periodYear??Number(target.key.slice(-7,-3)),periodMonth:period?.periodMonth??Number(target.key.slice(-2)),amount:item.amount}});const receiptId=crypto.randomUUID();const receipt:LodgeMemberReceipt={id:receiptId,idempotencyKey:payload.idempotencyKey,memberId:payload.memberId,memberDisplayName:entries[0]?.charge.memberDisplayName??'Hermano de demostración',receiptNumber:`REC-DEMO-${receiptId.slice(0,8)}`,amount:payload.amount,currency:payload.currency,paymentMethod:payload.paymentMethod,paymentDate:payload.paymentDate,reference:payload.reference?.trim()||null,allocatedAmount:allocations.reduce((sum,x)=>sum+x.amount,0),unappliedBalance:payload.amount-allocations.reduce((sum,x)=>sum+x.amount,0),allocations};for(const allocation of allocations){const charge=byId.get(allocation.chargeId)!.charge;const payment:LodgeTreasuryPayment={id:receiptId,receiptNumber:receipt.receiptNumber,amount:allocation.amount,paymentMethod:payload.paymentMethod,paymentDate:payload.paymentDate,reference:receipt.reference,idempotencyKey:payload.idempotencyKey};charge.payments.unshift(payment);charge.paidAmount+=allocation.amount;charge.balance-=allocation.amount;charge.status=charge.balance===0?'paid':'partial'}const rows=this.mockLodgeMemberReceipts.get(organizationId)??[];rows.unshift(receipt);this.mockLodgeMemberReceipts.set(organizationId,rows);return structuredClone(receipt)}
    return this.postJson<LodgeMemberReceipt>(`/api/gestion-logial/tesoreria/talleres/${encodeURIComponent(organizationId)}/pagos`,payload)
  }
  async adjustLodgeMemberReceipt(receiptId:string,payload:LodgeReceiptAdjustmentRequest):Promise<LodgeReceiptAdjustment>{
    if(this.useMocks){const entry=[...this.mockLodgeMemberReceipts.entries()].find(([,rows])=>rows.some(r=>r.id===receiptId));if(!entry)throw new Error('La recepción no existe.');this.assertMockTreasuryAccess(entry[0],payload.kind==='void'?'delete':'edit');const [organizationId,rows]=entry;const receipt=rows.find(r=>r.id===receiptId)!;const charges=new Map([...this.mockLodgeTreasuryCharges.entries()].filter(([key])=>key.startsWith(organizationId+':')).flatMap(([,items])=>items.map(c=>[c.id,c] as const)));return adjustMockReceipt(receipt,payload,charges,date=>this.mockYearIsClosed(organizationId,Number(date.slice(0,4))))}
    return this.postJson(`/api/gestion-logial/tesoreria/recibos/${encodeURIComponent(receiptId)}/ajustes`,payload)
  }
  async getLodgeMemberReceipts(organizationId:string,unappliedOnly=true):Promise<{total:number;items:LodgeMemberReceipt[]}>{
    this.assertMockTreasuryAccess(organizationId,'view')
    if(this.useMocks){const rows=this.mockLodgeMemberReceipts.get(organizationId)??[];const items=rows.filter(x=>!unappliedOnly||x.unappliedBalance>0);return{total:items.length,items:structuredClone(items)}}
    return this.request(`/api/gestion-logial/tesoreria/talleres/${encodeURIComponent(organizationId)}/recibos?unappliedOnly=${unappliedOnly}`)
  }
  async allocateLodgeMemberReceipt(receiptId:string,allocations:{chargeId:string;amount:number}[]):Promise<{receiptId:string;receiptNumber:string;allocatedAmount:number;unappliedBalance:number}>{
    if(this.useMocks){const owner=[...this.mockLodgeMemberReceipts.values()].flat().find(x=>x.id===receiptId);if(!owner)throw new Error('La recepción no existe.');this.assertMockTreasuryAccess([...this.mockLodgeMemberReceipts.entries()].find(([,rows])=>rows.includes(owner))![0],'write');if(owner.adjustments?.some(a=>a.kind==='void'))throw new Error('El recibo está anulado.');if(!allocations.length||new Set(allocations.map(a=>a.chargeId)).size!==allocations.length)throw new Error('Indique destinos válidos y sin repeticiones.');const effectiveDate=[new Intl.DateTimeFormat('en-CA',{timeZone:'America/Santiago',year:'numeric',month:'2-digit',day:'2-digit'}).format(new Date()),owner.paymentDate,...(owner.adjustments??[]).map(a=>a.effectiveDate)].sort().at(-1)!;if(this.mockYearIsClosed([...this.mockLodgeMemberReceipts.entries()].find(([,rows])=>rows.includes(owner))![0],Number(effectiveDate.slice(0,4))))throw new Error('La imputación requiere un ejercicio abierto.');if(allocations.reduce((sum,x)=>sum+x.amount,0)>owner.unappliedBalance)throw new Error('La imputación supera el saldo a favor.');const allCharges=[...this.mockLodgeTreasuryCharges.entries()].flatMap(([key,items])=>items.map(charge=>({key,charge})));const byId=new Map(allCharges.map(x=>[x.charge.id,x]));for(const item of allocations){const target=byId.get(item.chargeId);if(!target||target.charge.memberId!==owner.memberId||!target.key.startsWith([...this.mockLodgeMemberReceipts.entries()].find(([,rows])=>rows.includes(owner))?.[0]+':')||item.amount<=0||item.amount>target.charge.balance)throw new Error('El período o monto de imputación no es válido.')}for(const item of allocations){const target=byId.get(item.chargeId)!;owner.allocations.push({id:crypto.randomUUID(),effectiveDate,...item,periodYear:target.charge.periods?.find(p=>p.chargeId===item.chargeId)?.periodYear??Number(target.key.slice(-7,-3)),periodMonth:target.charge.periods?.find(p=>p.chargeId===item.chargeId)?.periodMonth??Number(target.key.slice(-2))});owner.allocatedAmount+=item.amount;owner.unappliedBalance-=item.amount;const payment:LodgeTreasuryPayment={id:owner.id,receiptNumber:owner.receiptNumber,amount:item.amount,paymentMethod:owner.paymentMethod,paymentDate:effectiveDate,reference:owner.reference};target.charge.payments.unshift(payment);target.charge.paidAmount+=item.amount;target.charge.balance-=item.amount;target.charge.status=target.charge.balance===0?'paid':'partial'}return{receiptId:owner.id,receiptNumber:owner.receiptNumber,allocatedAmount:owner.allocatedAmount,unappliedBalance:owner.unappliedBalance}}
    return this.postJson(`/api/gestion-logial/tesoreria/recibos/${encodeURIComponent(receiptId)}/imputaciones`,{allocations})
  }
  async getLodgeTreasuryExpenses(organizationId:string,from:string,to:string,currency='CLP'):Promise<{total:number;items:LodgeTreasuryExpense[]}>{
    this.assertMockTreasuryAccess(organizationId,'view')
    if(this.useMocks){let items=this.mockLodgeTreasuryExpenses.get(organizationId);if(!items){items=mockTreasuryExpenses(organizationId);this.mockLodgeTreasuryExpenses.set(organizationId,items)}const selected=items.filter(x=>x.expenseDate>=from&&x.expenseDate<=to);return{total:selected.length,items:selected.map(x=>({...x}))}}
    return this.request(`/api/gestion-logial/tesoreria/talleres/${encodeURIComponent(organizationId)}/egresos?from=${from}&to=${to}&currencyCode=${currency}`)
  }
  async createLodgeTreasuryExpense(organizationId:string,payload:{category:string;amount:number;expenseDate:string;description:string;evidenceReference?:string|null;currency?:'CLP'|'USD'}):Promise<LodgeTreasuryExpense>{
    this.assertMockTreasuryAccess(organizationId,'write')
    if(this.useMocks){if(this.mockYearIsClosed(organizationId,Number(payload.expenseDate.slice(0,4))))throw new Error('La fecha de egreso pertenece a un ejercicio cerrado.');const item:LodgeTreasuryExpense={id:crypto.randomUUID(),organizationId,...payload,evidenceReference:payload.evidenceReference?.trim()||null,approvalStatus:'pending_approval',recordedBySubject:'tesoreria-demo',approvedBySubject:null,approvedAtUtc:null,recordedAtUtc:new Date().toISOString()};const items=this.mockLodgeTreasuryExpenses.get(organizationId)??[];items.unshift(item);this.mockLodgeTreasuryExpenses.set(organizationId,items);return{...item}}
    return this.postJson(`/api/gestion-logial/tesoreria/talleres/${encodeURIComponent(organizationId)}/egresos`,payload)
  }
  async approveLodgeTreasuryExpense(expenseId:string):Promise<LodgeTreasuryExpense>{
    if(this.useMocks){const item=[...this.mockLodgeTreasuryExpenses.values()].flat().find(x=>x.id===expenseId);if(!item)throw new Error('El egreso no existe.');this.assertMockTreasuryAccess(item.organizationId,'write');if(this.mockYearIsClosed(item.organizationId,Number(item.expenseDate.slice(0,4))))throw new Error('El ejercicio del egreso está cerrado.');if(item.approvalStatus!=='pending_approval')throw new Error('El egreso ya fue resuelto.');item.approvalStatus='approved';item.approvedBySubject='venerable-demo';item.approvedAtUtc=new Date().toISOString();return{...item}}
    return this.postJson(`/api/gestion-logial/tesoreria/egresos/${encodeURIComponent(expenseId)}/aprobar`,{})
  }

  async createLodgeTreasuryIncome(organizationId:string,payload:{category:string;amount:number;incomeDate:string;description:string;evidenceReference?:string|null;currency?:'CLP'|'USD'}):Promise<LodgeTreasuryIncome>{
    this.assertMockTreasuryAccess(organizationId,'write')
    if(this.useMocks){if(this.mockYearIsClosed(organizationId,Number(payload.incomeDate.slice(0,4))))throw new Error('La fecha de ingreso pertenece a un ejercicio cerrado.');const item:LodgeTreasuryIncome={id:crypto.randomUUID(),organizationId,...payload,evidenceReference:payload.evidenceReference?.trim()||null,recordedBySubject:'tesoreria-demo',recordedAtUtc:new Date().toISOString()};const rows=this.mockLodgeTreasuryIncomes.get(organizationId)??[];rows.unshift(item);this.mockLodgeTreasuryIncomes.set(organizationId,rows);return item}
    return this.postJson(`/api/gestion-logial/tesoreria/talleres/${encodeURIComponent(organizationId)}/ingresos`,payload)
  }
  async getLodgeCashSummary(organizationId:string,asOf:string,currency='CLP'):Promise<LodgeCashSummary>{
    this.assertMockTreasuryAccess(organizationId,'view')
    if(this.useMocks){const all=await this.getLodgeTreasuryReport(organizationId,'0001-01-01',asOf,null,currency);const month=await this.getLodgeTreasuryReport(organizationId,asOf.slice(0,7)+'-01',asOf,null,currency);return {organizationId,asOf,openingBalance:all.openingBalance,cumulativeIncome:all.income,cumulativeExpense:all.authorizedExpenses,cumulativeBalance:all.closingBalance,monthIncome:month.income,monthExpense:month.authorizedExpenses,monthBalance:month.income-month.authorizedExpenses,pendingExpenses:all.movements.filter(x=>x.type==='egreso'&&x.status!=='autorizado').length}}
    return this.request(`/api/gestion-logial/tesoreria/talleres/${encodeURIComponent(organizationId)}/caja?asOf=${asOf}&currencyCode=${currency}`)
  }
  async getUnrecoveredDueCandidates(organizationId:string,currency:string):Promise<{items:UnrecoveredDueCandidate[]}>{
    this.assertMockTreasuryAccess(organizationId,'view')
    if(this.useMocks){const recorded=this.mockUnrecoveredDues.get(organizationId)??[];return{items:recorded.some(x=>x.currency===currency)?[]:[{withdrawalRequestId:'demo-forced-nonpayment',memberId:'demo-loss-member',memberDisplayName:'Hermano ficticio · deuda no recuperada',withdrawalDate:'2024-12-31',currency,outstandingAmount:currency==='USD'?9:30000}]}}
    return this.request(`/api/gestion-logial/tesoreria/talleres/${encodeURIComponent(organizationId)}/perdidas/candidatos?currencyCode=${encodeURIComponent(currency)}`)
  }
  async recognizeUnrecoveredDues(organizationId:string,payload:RecognizeUnrecoveredDuesRequest):Promise<{total:number;items:UnrecoveredDue[];alreadyRecorded:boolean}>{
    this.assertMockTreasuryAccess(organizationId,'write')
    if(this.useMocks){
      const now=new Date();const today=localDateForTreasury(now)
      if(!payload.nonPaymentConfirmed||!payload.evidenceReference.trim()||payload.evidenceReference.trim().length>500||payload.recognitionDate!==today||!['CLP','USD'].includes(payload.currency))throw new Error('Confirme la causa no pago, respaldo y fecha actual.')
      if(payload.withdrawalRequestId!=='demo-forced-nonpayment')throw new Error('Se requiere el retiro formal sintético del Taller.')
      if(this.mockYearIsClosed(organizationId,Number(payload.recognitionDate.slice(0,4))))throw new Error('El ejercicio está cerrado.')
      const all=this.mockUnrecoveredDues.get(organizationId)??[];const existing=all.filter(x=>x.currency===payload.currency)
      if(existing.length)return{total:existing.reduce((sum,x)=>sum+x.amount,0),items:existing,alreadyRecorded:true}
      const usd=payload.currency==='USD';const items=[11,12].map(month=>({id:crypto.randomUUID(),organizationId,withdrawalRequestId:payload.withdrawalRequestId,chargeId:`demo-loss-${payload.currency}-${month}`,memberId:'demo-loss-member',memberDisplayName:'Hermano ficticio · deuda no recuperada',periodYear:2024,periodMonth:month,recognitionDate:payload.recognitionDate,currency:payload.currency,chargedAmount:usd?6:20000,paidAmount:month===11?(usd?3:10000):0,amount:month===11?(usd?3:10000):(usd?6:20000),evidenceReference:payload.evidenceReference.trim(),recordedBySubject:'tesoreria-demo',recordedAtUtc:now.toISOString()}))
      this.mockUnrecoveredDues.set(organizationId,[...all,...items]);return{total:items.reduce((sum,x)=>sum+x.amount,0),items,alreadyRecorded:false}
    }
    return this.postJson(`/api/gestion-logial/tesoreria/talleres/${encodeURIComponent(organizationId)}/perdidas`,payload)
  }
  async getLodgeTreasuryReport(organizationId:string,from:string,to:string,observedBalance?:number|null,currency='CLP'):Promise<LodgeTreasuryReport>{
    this.assertMockTreasuryAccess(organizationId,'view')
    if(this.useMocks){const charges=await this.getLodgeTreasuryCharges(organizationId,Number(to.slice(0,4)),Number(to.slice(5,7)));const expenses=await this.getLodgeTreasuryExpenses(organizationId,from,to);const incomeRows=this.mockLodgeTreasuryIncomes.get(organizationId)??[];const movements=[...charges.items.flatMap(c=>c.payments.filter(p=>p.paymentDate>=from&&p.paymentDate<=to&&!(this.mockLodgeMemberReceipts.get(organizationId)??[]).some(r=>r.id===p.id)).map(p=>({transactionId:p.id,date:p.paymentDate,type:'ingreso' as const,category:'Ingreso por pago de cuotas',description:`Cuota · ${c.memberDisplayName}`,amount:p.amount,status:'registrado',reference:p.receiptNumber,recordedBySubject:'tesorero-demo',recordedAtUtc:new Date().toISOString(),approvedBySubject:null,approvedAtUtc:null}))),...(this.mockLodgeMemberReceipts.get(organizationId)??[]).filter(r=>r.currency===currency&&r.paymentDate>=from&&r.paymentDate<=to).map(r=>({transactionId:r.id,date:r.paymentDate,type:'ingreso' as const,category:'Ingreso por recepción de cuotas',description:`Pago de cuotas · ${r.memberDisplayName}`,amount:r.amount,status:'registrado',reference:r.reference??r.receiptNumber,recordedBySubject:'tesorero-demo',recordedAtUtc:new Date().toISOString(),approvedBySubject:null,approvedAtUtc:null})),...(this.mockLodgeMemberReceipts.get(organizationId)??[]).filter(r=>r.currency===currency).flatMap(r=>(r.adjustments??[]).filter(a=>a.kind==='void'&&a.effectiveDate>=from&&a.effectiveDate<=to).map(a=>({transactionId:a.id,date:a.effectiveDate,type:'ingreso' as const,category:'Anulación de recepción de cuotas',description:a.reason,amount:a.cashAmount,status:'registrado',reference:r.receiptNumber,recordedBySubject:a.recordedBySubject,recordedAtUtc:a.recordedAtUtc,approvedBySubject:null,approvedAtUtc:null}))),...incomeRows.filter(x=>x.incomeDate>=from&&x.incomeDate<=to).map(x=>({transactionId:x.id,date:x.incomeDate,type:'ingreso' as const,category:x.category,description:x.description,amount:x.amount,status:'registrado',reference:x.evidenceReference,recordedBySubject:x.recordedBySubject,recordedAtUtc:x.recordedAtUtc,approvedBySubject:null,approvedAtUtc:null})),...expenses.items.map(x=>({transactionId:x.id,date:x.expenseDate,type:'egreso' as const,category:x.category,description:x.description,amount:x.amount,status:x.approvalStatus==='approved'?'autorizado':'pendiente de autorización',reference:x.evidenceReference,recordedBySubject:x.recordedBySubject,recordedAtUtc:x.recordedAtUtc,approvedBySubject:x.approvedBySubject,approvedAtUtc:x.approvedAtUtc}))].sort((a,b)=>a.date.localeCompare(b.date));const income=movements.filter(x=>x.type==='ingreso').reduce((s,x)=>s+x.amount,0);const authorizedExpenses=movements.filter(x=>x.type==='egreso'&&x.status==='autorizado').reduce((s,x)=>s+x.amount,0);const losses=(this.mockUnrecoveredDues.get(organizationId)??[]).filter(x=>x.currency===currency&&x.recognitionDate>=from&&x.recognitionDate<=to);return{unrecoveredDues:losses,unrecoveredDuesTotal:losses.reduce((sum,x)=>sum+x.amount,0),organizationId,from,to,openingBalance:0,income,authorizedExpenses,pendingExpenses:movements.filter(x=>x.type==='egreso'&&x.status!=='autorizado').reduce((s,x)=>s+x.amount,0),closingBalance:income-authorizedExpenses,observedBalance:observedBalance??null,difference:observedBalance==null?null:observedBalance-(income-authorizedExpenses),reconciliationHistory:(this.mockLodgeTreasuryReconciliations.get(organizationId)??[]).filter(x=>x.from===from&&x.to===to).slice(0,50),movements}}
    const query=new URLSearchParams({from,to,currencyCode:currency});if(observedBalance!=null)query.set('observedBalance',String(observedBalance))
    return this.request(`/api/gestion-logial/tesoreria/talleres/${encodeURIComponent(organizationId)}/reportes?${query}`)
  }
  async saveLodgeTreasuryReconciliation(organizationId:string,payload:{from:string;to:string;observedBalance:number;evidenceReference?:string|null;notes?:string|null;currency?:string}):Promise<LodgeTreasuryReconciliation>{
    this.assertMockTreasuryAccess(organizationId,'write')
    if(this.useMocks){if(payload.to<payload.from||payload.observedBalance<0)throw new Error('El rango y saldo observado deben ser válidos.');const report=await this.getLodgeTreasuryReport(organizationId,payload.from,payload.to);const item:LodgeTreasuryReconciliation={id:crypto.randomUUID(),organizationId,from:payload.from,to:payload.to,openingBalance:report.openingBalance,income:report.income,authorizedExpenses:report.authorizedExpenses,pendingExpenses:report.pendingExpenses,closingBalance:report.closingBalance,observedBalance:payload.observedBalance,difference:payload.observedBalance-report.closingBalance,movementCount:report.movements.length,evidenceReference:payload.evidenceReference?.trim()||null,notes:payload.notes?.trim()||null,recordedBySubject:'tesoreria-demo',recordedAtUtc:new Date().toISOString()};const items=this.mockLodgeTreasuryReconciliations.get(organizationId)??[];items.unshift(item);this.mockLodgeTreasuryReconciliations.set(organizationId,items);return{...item}}
    return this.postJson(`/api/gestion-logial/tesoreria/talleres/${encodeURIComponent(organizationId)}/conciliaciones`,payload)
  }
  async getLodgeTreasuryConfiguration(organizationId:string,currency='CLP'):Promise<LodgeTreasuryConfiguration>{
    this.assertMockTreasuryAccess(organizationId,'view')
    if(this.useMocks)return this.mockLodgeTreasuryConfigurations.get(organizationId)??{organizationId,openingBalance:0,openingBalanceDate:'2026-01-01',incomeCategories:'Otros ingresos',expenseCategories:'Servicios;Materiales;Arriendo;Traslado'}
    return this.request(`/api/gestion-logial/tesoreria/talleres/${encodeURIComponent(organizationId)}/configuracion?currencyCode=${currency}`)
  }
  async getLodgeTreasuryYearClosures(organizationId:string):Promise<{total:number;items:LodgeTreasuryYearClosure[]}>{
    this.assertMockTreasuryAccess(organizationId,'view')
    if(this.useMocks){const items=this.mockLodgeTreasuryYearClosures.get(organizationId)??[];return{total:items.length,items:items.map(x=>({...x}))}}
    return this.request('/api/gestion-logial/tesoreria/talleres/'+encodeURIComponent(organizationId)+'/cierres-anuales')
  }
  async closeLodgeTreasuryYear(organizationId:string,year:number,currency='CLP'):Promise<LodgeTreasuryYearClosure>{
    this.assertMockTreasuryAccess(organizationId,'write')
    if(this.useMocks){
      if(year>=new Date().getFullYear())throw new Error('Sólo se puede cerrar un ejercicio anual ya finalizado.')
      const items=this.mockLodgeTreasuryYearClosures.get(organizationId)??[]
      if(items.some(x=>x.accountingYear===year))throw new Error('El ejercicio ya está cerrado.')
      const report=await this.getLodgeTreasuryReport(organizationId,String(year)+'-01-01',String(year)+'-12-31')
      const expenseRows=(this.mockLodgeTreasuryExpenses.get(organizationId)??[]).filter(x=>x.expenseDate.startsWith(String(year)))
      if(expenseRows.some(x=>x.approvalStatus==='pending_approval'))throw new Error('No se puede cerrar: hay egresos pendientes de autorización.')
      const item:LodgeTreasuryYearClosure={id:crypto.randomUUID(),organizationId,accountingYear:year,openingBalance:report.openingBalance,income:report.income,authorizedExpenses:report.authorizedExpenses,closingBalance:report.closingBalance,movementCount:report.movements.length,closedBySubject:'tesorero-demo',closedAtUtc:new Date().toISOString()}
      items.unshift(item);this.mockLodgeTreasuryYearClosures.set(organizationId,items);return{...item}
    }
    return this.postJson('/api/gestion-logial/tesoreria/talleres/'+encodeURIComponent(organizationId)+'/cierres-anuales/'+year+'/cerrar?currencyCode='+currency,{})
  }
  private mockYearIsClosed(organizationId:string,year:number){return(this.mockLodgeTreasuryYearClosures.get(organizationId)??[]).some(x=>x.accountingYear>=year)}
  async saveLodgeTreasuryConfiguration(organizationId:string,payload:Omit<LodgeTreasuryConfiguration,'organizationId'>):Promise<LodgeTreasuryConfiguration>{
    this.assertMockTreasuryAccess(organizationId,'edit')
    if(this.useMocks){const configuration={organizationId,...payload};this.mockLodgeTreasuryConfigurations.set(organizationId,configuration);return configuration}
    return this.request(`/api/gestion-logial/tesoreria/talleres/${encodeURIComponent(organizationId)}/configuracion`,{method:'PUT',headers:{'Content-Type':'application/json'},body:JSON.stringify(payload)})
  }

  async getRegimenInteriorSummary(filters: { organizationId?: string; asOf?: string; from?: string } = {}): Promise<RegimenInteriorSummary> {
    if (this.useMocks) return mockRegimenSummary(filters)
    const query = new URLSearchParams(); if (filters.organizationId) query.set('organizationId', filters.organizationId); if (filters.asOf) query.set('asOf', filters.asOf); if (filters.from) query.set('from', filters.from)
    return this.request<RegimenInteriorSummary>(`/api/regimen-interior/summary${query.size ? `?${query}` : ''}`)
  }
  private readonly mockRePresentationReviews:RePresentationReviewRow[] = [{
    requestId:'eeeeeeee-8888-4888-8888-888888888888',
    validationId:'eeeeeeee-7777-4777-8777-777777777777',
    organizationId:'demo-workshop-23', workshopName:'Taller Demostrativo Nº 23',
    personName:'Persona Reinsinuada Demostrativa', status:'observed',
    sourceReference:'ACTA-TALLER-DEMO-2026-001',
    recordedAtUtc:'2026-10-10T12:00:00Z', requestStatus:'draft',
    originalEvidenceId:'eeeeeeee-7777-4777-8777-777777777777',
    originalSourceReference:'ACTA-TALLER-DEMO-2026-001'
  }]

  private readonly mockAssemblies = new MockAssemblyStore()
  async getAssemblies(): Promise<AssemblyListResponse> {
    if (this.useMocks) return this.mockAssemblies.list()
    return this.request('/api/regimen-interior/asambleas')
  }
  async createAssembly(payload: CreateAssemblyPayload): Promise<AssemblySummary> {
    if (this.useMocks) return this.mockAssemblies.create(payload)
    return this.request('/api/regimen-interior/asambleas', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload) })
  }
  async getAssemblyListing(assemblyId: string): Promise<AssemblyListing> {
    if (this.useMocks) return this.mockAssemblies.listing(assemblyId)
    return this.request(`/api/regimen-interior/asambleas/${encodeURIComponent(assemblyId)}/listados`)
  }
  async getAssemblyClosureReadiness(assemblyId: string): Promise<AssemblyClosureReadiness> {
    if (this.useMocks) return this.mockAssemblies.readiness(assemblyId)
    return this.request(`/api/regimen-interior/asambleas/${encodeURIComponent(assemblyId)}/cierre/estado`)
  }
  async getAssemblyAttestations(assemblyId: string): Promise<AssemblyAttestationList> {
    if (this.useMocks) return this.mockAssemblies.attestationList(assemblyId)
    return this.request(`/api/regimen-interior/asambleas/${encodeURIComponent(assemblyId)}/constancias`)
  }
  async recordAssemblyAttestation(assemblyId: string, payload: AssemblyAttestationPayload): Promise<void> {
    if (this.useMocks) { this.mockAssemblies.recordAttestation(assemblyId, payload); return }
    await this.request(`/api/regimen-interior/asambleas/${encodeURIComponent(assemblyId)}/constancias`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload) })
  }
  async accreditAssembly(assemblyId: string): Promise<{ accredited: number }> {
    if (this.useMocks) { this.mockAssemblies.accredit(assemblyId); return { accredited: 0 } }
    return this.request(`/api/regimen-interior/asambleas/${encodeURIComponent(assemblyId)}/acreditar`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: '{}' })
  }
  async getAssemblyBalances(source?: import('./assemblyApi').AssemblyBalanceSource): Promise<import('./assemblyApi').AssemblyBalancesOverviewItem[]> {
    if (this.useMocks) return this.mockAssemblies.balancesOverview(source)
    return this.request('/api/regimen-interior/saldos-padron')
  }
  async downloadAssemblyOfficialRoster(assemblyId: string, list: import('./assemblyApi').AssemblyOfficialList, format: 'pdf' | 'csv'): Promise<{ blob: Blob; fileName: string }> {
    if (this.useMocks) return this.mockAssemblies.officialRoster(assemblyId, list, format)
    const token = await this.getAccessToken?.(); if (!token) throw new Error('Debe ingresar para descargar el padrón oficial.')
    const response = await fetch(`${this.baseUrl}/api/regimen-interior/asambleas/${encodeURIComponent(assemblyId)}/padron-oficial?listado=${list}&formato=${format}`, { credentials: 'omit', redirect: 'error', cache: 'no-store', headers: new Headers({ Authorization: `Bearer ${token}` }) })
    if (!response.ok) { if (response.status === 401) await this.onUnauthorized?.(); throw new PmgmApiHttpError(response.status, response.status === 409 ? 'El padrón oficial solo se puede descargar cuando la Asamblea está cerrada.' : response.status === 403 ? 'Su cuenta no tiene permiso para descargar el padrón oficial.' : `La API respondió ${response.status}.`) }
    const disposition = response.headers.get('Content-Disposition') ?? ''
    const match = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(disposition)
    return { blob: await response.blob(), fileName: match ? decodeURIComponent(match[1]) : `padron-${list}.${format}` }
  }
  async recordAssemblyBalances(assemblyId: string, payload: AssemblyBalancesPayload): Promise<void> {
    if (this.useMocks) { this.mockAssemblies.recordBalances(assemblyId, payload); return }
    await this.request(`/api/regimen-interior/asambleas/${encodeURIComponent(assemblyId)}/saldos`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload) })
  }
  async evaluateAssembly(assemblyId: string): Promise<AssemblyEvaluateResult> {
    if (this.useMocks) return this.mockAssemblies.evaluate(assemblyId)
    return this.request(`/api/regimen-interior/asambleas/${encodeURIComponent(assemblyId)}/evaluar`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: '{}' })
  }
  async closeAssembly(assemblyId: string, rosterReference: string): Promise<AssemblyCloseResult> {
    if (this.useMocks) return this.mockAssemblies.close(assemblyId, rosterReference)
    return this.request(`/api/regimen-interior/asambleas/${encodeURIComponent(assemblyId)}/cerrar`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ rosterReference }) })
  }
  async decideAssemblyDebtBlock(assemblyId: string, organizationId: string, payload: AssemblyDebtBlockPayload): Promise<void> {
    if (this.useMocks) { this.mockAssemblies.decideDebtBlock(organizationId, payload); return }
    await this.request(`/api/regimen-interior/asambleas/${encodeURIComponent(assemblyId)}/talleres/${encodeURIComponent(organizationId)}/bloqueo-saldo`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload) })
  }
  async decideAssemblyMember(assemblyId: string, personId: string, payload: AssemblyReviewPayload): Promise<void> {
    if (this.useMocks) { if (payload.reason.trim().length < 3 || !payload.evidenceReference.trim()) throw new Error('Indique el motivo y la referencia.'); return }
    await this.request(`/api/regimen-interior/asambleas/${encodeURIComponent(assemblyId)}/revision/${encodeURIComponent(personId)}/decision`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload) })
  }
  async getRePresentationReviews():Promise<RePresentationReviewResponse> {
    if(this.useMocks)return {total:this.mockRePresentationReviews.length,items:this.mockRePresentationReviews.map(x=>({...x}))}
    return this.request('/api/insinuados/regimen-interior/reinsinuaciones')
  }
  async resolveRePresentation(requestId:string,payload:RePresentationReviewDecision):
    Promise<{id:string;status:string;sourceReference:string;replayed:boolean}> {
    if(this.useMocks){
      const item=this.mockRePresentationReviews.find(x=>x.requestId===requestId)
      if(!item)throw new Error('No existe constancia de nueva presentación.')
      if(!['approved','observed','rejected'].includes(payload.status)||!payload.sourceReference.trim()||payload.sourceReference.trim().length>240)
        throw new Error('La resolución requiere una referencia documental válida.')
      const replayed=item.status===payload.status&&item.sourceReference===payload.sourceReference.trim()
      if(!replayed){item.status=payload.status;item.sourceReference=payload.sourceReference.trim();item.validationId=crypto.randomUUID();item.recordedAtUtc=new Date().toISOString()}
      return {id:item.validationId,status:item.status,sourceReference:item.sourceReference!,replayed}
    }
    return this.request('/api/insinuados/regimen-interior/reinsinuaciones/'+encodeURIComponent(requestId)+'/resolver',
      {method:'POST',body:JSON.stringify(payload)})
  }

  async getOrderRejectionAlerts(): Promise<OrderRejectionAlertResponse> {
    if (this.useMocks) return { total: 1, items: [{ personId: 'person-demo-blocked', firstNames: 'Persona Rechazada', lastNames: 'Demostrativa', workshopName: 'Taller Demostrativo Nº 7', workshopNumber: '7', rejectionDate: '2026-09-30', reason: 'Rechazo en Cámara del Medio / tercer grado', sourceReference: 'ACTA-RECHAZO-DEMO-2026-007', notes: 'Antecedente reservado para consulta de Régimen Interior.' }] }
    return this.request<OrderRejectionAlertResponse>('/api/insinuados/regimen-interior/alertas-rechazo')
  }

  private refreshMockCeremonyRights(date=chileToday()){
    for(const item of this.mockReviewCeremonies){const previous=item.eligibility.ceremonyRight;if(previous&&(previous.paid>0))continue;const row=tariffAt(this.mockTariffs,date);const rate=row?.ceremonyRights.find(x=>x.ceremonyType===item.ceremonyType&&x.territory===this.mockZone(item.organizationId));if(!row||!rate)throw new Error('No hay tarifa vigente para el derecho; complete Ficha y decreto.');item.eligibility.ceremonyRight={amount:rate.amount,currency:rate.currency,paid:0,balance:rate.amount,source:row.sourceReference};}
  }
  async getCeremonyReviewQueue(): Promise<CeremonyReviewQueueResponse> {
    if(this.useMocks)this.refreshMockCeremonyRights()
    if (this.useMocks) return { total: this.mockReviewCeremonies.length, items: this.mockReviewCeremonies.map(cloneCeremonyQueueItem) }
    return this.request<CeremonyReviewQueueResponse>('/api/institutional/ceremonias/bandeja')
  }
  private advancementDemo() { return import('./advancementRequestDemo').then(m => m.sharedAdvancementDemo) }
  async getAdvancementRequests(organizationId: string): Promise<{ total: number; items: AdvancementRequestItem[] }> {
    if (this.useMocks) return (await this.advancementDemo()).list()
    return this.request<{ total: number; items: AdvancementRequestItem[] }>(`/api/ceremonias/talleres/${encodeURIComponent(organizationId)}/solicitudes-ascenso`)
  }
  async createAdvancementRequest(payload: CreateAdvancementRequestPayload & { memberName?: string }): Promise<{ id: string }> {
    if (this.useMocks) return (await this.advancementDemo()).create(payload)
    const { currentDegree: _ignored, memberName: _name, ...body } = payload
    return this.postJson<{ id: string }>('/api/ceremonias/solicitudes', { ...body, candidatePersonId: null, draft: true })
  }
  async confirmAdvancementAgreement(requestId: string): Promise<unknown> {
    if (this.useMocks) return (await this.advancementDemo()).confirm(requestId)
    return this.postJson(`/api/ceremonias/solicitudes/${encodeURIComponent(requestId)}/confirmacion-venerable`, {})
  }
  async submitAdvancementRequest(requestId: string): Promise<unknown> {
    if (this.useMocks) return (await this.advancementDemo()).submit(requestId)
    return this.postJson(`/api/ceremonias/solicitudes/${encodeURIComponent(requestId)}/enviar`, {})
  }
  async registerAdvancementAnnexes(requestId: string, annexes: AdvancementAnnexSubmission[]): Promise<unknown> {
    if (this.useMocks) return (await this.advancementDemo()).registerAnnexes(requestId, annexes)
    return this.postJson(`/api/gran-secretaria/ceremonias/${encodeURIComponent(requestId)}/anexos`, { annexes })
  }
  async getAdvancementDispensation(requestId: string): Promise<AdvancementDispensationView> {
    if (this.useMocks) return (await this.advancementDemo()).getDispensation(requestId)
    return this.request<AdvancementDispensationView>(`/api/ceremonias/solicitudes/${encodeURIComponent(requestId)}/avance/dispensa`)
  }
  async declareAdvancementDispensation(requestId: string, payload: AdvancementDispensationDeclarationPayload): Promise<unknown> {
    if (this.useMocks) return (await this.advancementDemo()).declareDispensation(requestId, payload)
    return this.postJson(`/api/ceremonias/solicitudes/${encodeURIComponent(requestId)}/avance/dispensa/declaracion`, payload)
  }
  async withdrawAdvancementDispensation(requestId: string): Promise<unknown> {
    if (this.useMocks) return (await this.advancementDemo()).withdrawDispensation(requestId)
    return this.request(`/api/ceremonias/solicitudes/${encodeURIComponent(requestId)}/avance/dispensa/declaracion`, { method: 'DELETE' })
  }
  async resolveAdvancementDispensation(requestId: string, payload: { approved: boolean; resolutionReference: string; resolutionNotes?: string | null }): Promise<unknown> {
    if (this.useMocks) return (await this.advancementDemo()).resolveDispensation(requestId, payload)
    return this.postJson(`/api/ceremonias/solicitudes/${encodeURIComponent(requestId)}/avance/dispensa/resolver`, payload)
  }
  async getCeremonyEligibility(ceremonyRequestId: string): Promise<AdvancementLiveEligibility> {
    if (this.useMocks) {
      // Solicitudes de ceremonia de expedientes de admisión de la demo (sin cola de revisión): requisitos de Tesorería de ejemplo.
      if (ceremonyRequestId.startsWith('demo-') && ceremonyRequestId.endsWith('-ceremony')) {
        return { canAuthorize: false, advancement: null, requirements: [
          { code: 'gran_tesoreria', name: 'Gran Tesorería', status: 'approved', reason: 'El Taller se encuentra al día para la fecha evaluada.' },
          { code: 'ceremony_right_payment', name: 'Derecho de ceremonia', status: 'rejected', reason: 'El derecho de la ceremonia aún no está pagado.' },
        ] }
      }
      const item = this.requireMockReviewCeremony(ceremonyRequestId)
      return {
        canAuthorize: item.eligibility.canAuthorize,
        requirements: item.eligibility.requirements.map(requirement => ({ ...requirement })),
        advancement: null,
      }
    }
    return this.request<AdvancementLiveEligibility>(`/api/ceremonias/solicitudes/${encodeURIComponent(ceremonyRequestId)}/elegibilidad`)
  }
  async getAdvancementPaperCandidates(ceremonyRequestId: string): Promise<{ attestationCandidates: AdvancementPaperAttestationCandidate[] }> {
    if (this.useMocks) return { attestationCandidates: [] }
    return this.request<{ attestationCandidates: AdvancementPaperAttestationCandidate[] }>(
      `/api/ceremonias/solicitudes/${encodeURIComponent(ceremonyRequestId)}/avance/planchas`)
  }
  async getAdvancementAttestations(ceremonyRequestId: string): Promise<{ records: AdvancementPaperAttestation[] }> {
    if (this.useMocks) return { records: [] }
    return this.request<{ records: AdvancementPaperAttestation[] }>(
      `/api/ceremonias/solicitudes/${encodeURIComponent(ceremonyRequestId)}/avance/constancias`)
  }
  async submitAdvancementPresentation(ceremonyRequestId: string, payload: AdvancementPresentationRequest): Promise<unknown> {
    if (this.useMocks) throw new Error('La demostración no registra constancias institucionales.')
    return this.postJson(`/api/ceremonias/solicitudes/${encodeURIComponent(ceremonyRequestId)}/avance/constancias`, payload)
  }
  async resolveAdvancementAttestation(ceremonyRequestId: string, attestationId: string, payload: AdvancementAttestationReviewRequest): Promise<unknown> {
    if (this.useMocks) throw new Error('La demostración no resuelve constancias institucionales.')
    return this.postJson(`/api/ceremonias/solicitudes/${encodeURIComponent(ceremonyRequestId)}/avance/constancias/${encodeURIComponent(attestationId)}/resolver`, payload)
  }
  async validateAdvancementContinuity(ceremonyRequestId: string, payload: { approved: boolean; reference: string }): Promise<unknown> {
    if (this.useMocks) throw new Error('La demostración no certifica continuidad institucional.')
    return this.postJson(`/api/ceremonias/solicitudes/${encodeURIComponent(ceremonyRequestId)}/avance/continuidad/validar`, payload)
  }
  async getTreasuryCeremonyRights(): Promise<TreasuryCeremonyRightsResponse> {
    if (this.useMocks) { this.assertMockGrandTreasuryAccess('view');
      this.refreshMockCeremonyRights()
      const items = this.mockReviewCeremonies.filter(item => (item.eligibility.ceremonyRight?.balance ?? 0) > 0).map(item => ({
        id: item.id, organizationId: item.organizationId, organizationName: item.organizationName, organizationNumber: item.organizationNumber,
        ceremonyType: item.ceremonyType, proposedDate: item.proposedDate, subjectDisplayName: item.subjectDisplayName,
        ...item.eligibility.ceremonyRight!
      }))
      return { total: items.length, items }
    }
    return this.request<TreasuryCeremonyRightsResponse>('/api/tesoreria/derechos-ceremoniales')
  }
  async recordCeremonyRightPayment(ceremonyRequestId: string, payload: { amount: number; paymentMethod: 'cash'|'transfer'|'deposit'; paymentDate: string; reference: string|null; idempotencyKey: string }): Promise<{ receiptNumber: string; paidTotal: number; balance: number }> {
    if (this.useMocks) { this.assertMockGrandTreasuryAccess('write');
      const item = this.requireMockReviewCeremony(ceremonyRequestId)
      const paymentKey = `${ceremonyRequestId}:${payload.idempotencyKey}`
      const payloadFingerprint = JSON.stringify({ amount: payload.amount, paymentMethod: payload.paymentMethod, paymentDate: payload.paymentDate, reference: payload.reference })
      const existing = this.mockCeremonyRightPayments.get(paymentKey)
      if (existing) {
        if (existing.payload !== payloadFingerprint) throw new Error('El identificador de reintento ya se usó con datos distintos.')
        return { receiptNumber: existing.receiptNumber, paidTotal: existing.paidTotal, balance: existing.balance }
      }
      this.refreshMockCeremonyRights(payload.paymentDate)
      const right = item.eligibility.ceremonyRight
      if (!right || payload.amount <= 0 || payload.amount > right.balance) throw new Error('El monto supera el saldo del derecho de ceremonia.')
      right.paid += payload.amount; right.balance = Math.max(0, right.amount - right.paid)
      const requirement = item.eligibility.requirements.find(value => value.code === 'ceremony_right_payment')
      if (requirement) { requirement.status = right.balance === 0 ? 'approved' : 'rejected'; requirement.reason = right.balance === 0 ? 'El derecho de ceremonia está pagado según el libro de Tesorería.' : 'El derecho de ceremonia registra saldo pendiente en Tesorería.' }
      recomputeMockEligibility(item)
      const receiptNumber = `CER-DEMO-${payload.paymentDate.replaceAll('-', '')}-${String(this.mockCeremonyRightPayments.size + 1).padStart(4, '0')}`
      this.mockCeremonyRightPayments.set(paymentKey, { payload: payloadFingerprint, receiptNumber, paidTotal: right.paid, balance: right.balance })
      return { receiptNumber, paidTotal: right.paid, balance: right.balance }
    }
    return this.postJson(`/api/ceremonias/solicitudes/${encodeURIComponent(ceremonyRequestId)}/derecho/pagos`, payload)
  }
  async setCeremonyInternalAffairsValidation(ceremonyRequestId: string, payload: CeremonyInternalAffairsValidationRequest): Promise<unknown> {
    if (this.useMocks) {
      if (ceremonyRequestId === 'eeeeeeee-2222-2222-2222-222222222222') return { status: payload.status }
      const item = this.requireMockReviewCeremony(ceremonyRequestId)
      if (!item.actions.canValidateInternalAffairs) throw new Error('La solicitud ya no admite validación de Régimen Interior.')
      const requirement = item.eligibility.requirements.find(value => value.code === 'regimen_interior')
      if (requirement) {
        const approved = payload.status === 'approved' || payload.status === 'exception_approved'
        requirement.status = approved ? 'approved' : payload.status
        requirement.reason = approved ? 'Aprobación vigente registrada.' : payload.status === 'observed' ? 'La solicitud tiene observaciones pendientes de Régimen Interior.' : 'No existe una aprobación habilitante de Régimen Interior.'
      }
      if (payload.status === 'observed' || payload.status === 'rejected') item.status = 'observed'
      recomputeMockEligibility(item)
      return { status: payload.status }
    }
    return this.postJson<unknown>(`/api/ceremonias/solicitudes/${encodeURIComponent(ceremonyRequestId)}/validaciones/regimen-interior`, payload)
  }
  async publishCeremonyCandidate(ceremonyRequestId: string): Promise<CandidatePublicationWorkflowResponse> {
    if (this.useMocks) {
      if (ceremonyRequestId === 'eeeeeeee-2222-2222-2222-222222222222') return { id: 'publication-demo-2026-001', ceremonyRequestId, publishedFromUtc: '2026-09-21T15:00:00Z', requiredDays: 20, ruleCode: 'initiation.publication.minimum_days', status: 'published', alreadyPublished: false, notificationRecipients: 34, notificationsCreated: 34 }
      const item = this.requireMockReviewCeremony(ceremonyRequestId)
      if (!item.actions.canPublishCandidate || item.ceremonyType !== 'initiation') throw new Error('La solicitud no admite iniciar una nueva publicación del insinuado.')
      item.eligibility.publication = { status: 'published', requiredDays: 20, completedDays: 0, publishedFromUtc: new Date().toISOString(), publishedUntilUtc: null }
      const existing = item.eligibility.requirements.find(value => value.code === 'publicacion_insinuado')
      const requirement = { code: 'publicacion_insinuado', name: 'Publicación del insinuado', status: 'rejected', reason: 'Se requieren 20 días de publicación y se han cumplido 0 días válidos.' }
      if (existing) Object.assign(existing, requirement); else item.eligibility.requirements.push(requirement)
      item.actions.canPublishCandidate = false; recomputeMockEligibility(item)
      return { id: `publication-${item.id}`, ceremonyRequestId, publishedFromUtc: item.eligibility.publication.publishedFromUtc, requiredDays: 20, ruleCode: 'initiation.publication.minimum_days', status: 'published', alreadyPublished: false, notificationRecipients: 34, notificationsCreated: 34 }
    }
    return this.request<CandidatePublicationWorkflowResponse>(`/api/ceremonias/solicitudes/${encodeURIComponent(ceremonyRequestId)}/publicacion-insinuado`, { method: 'POST' })
  }
  async authorizeCeremony(ceremonyRequestId: string): Promise<{ id?: string; status: string }> {
    if (this.useMocks) {
      const item = this.requireMockReviewCeremony(ceremonyRequestId)
      if (!item.actions.canAuthorize) throw new Error('Su cuenta no puede autorizar esta ceremonia.')
      if (!item.eligibility.canAuthorize) throw new Error('La ceremonia aún tiene requisitos obligatorios pendientes.')
      item.status = 'authorized'; item.actions = { canValidateInternalAffairs: false, canPublishCandidate: false, canAuthorize: false }
      return { id: item.id, status: item.status }
    }
    return this.request<{ id?: string; status: string }>(`/api/ceremonias/solicitudes/${encodeURIComponent(ceremonyRequestId)}/autorizar`, { method: 'POST' })
  }
  async reviewAdvancementCeremony(ceremonyRequestId: string, decision: CeremonyReviewDecision, notes: string): Promise<{ id: string; ceremonyType: string; status: string; decision: string; notes: string }> {
    if (this.useMocks) {
      const item = this.requireMockReviewCeremony(ceremonyRequestId)
      if (item.ceremonyType !== 'wage_increase' && item.ceremonyType !== 'exaltation') throw new Error('Esta revisión solo aplica a Aumento de Salario y Exaltación.')
      if (!notes.trim()) throw new Error('Debe indicar el motivo o los antecedentes solicitados.')
      if (item.status === 'authorized' || item.status === 'completed' || item.status === 'rejected') throw new Error('La solicitud ya no admite esta revisión.')
      item.status = decision === 'reject' ? 'rejected' : 'observed'
      void this.advancementDemo().then(demo => demo.recordReview(ceremonyRequestId, decision, notes.trim()))
      return { id: item.id, ceremonyType: item.ceremonyType, status: item.status, decision, notes: notes.trim() }
    }
    return this.postJson(`/api/gran-secretaria/ceremonias/${encodeURIComponent(ceremonyRequestId)}/revision`, { decision, notes })
  }
  async getAdvancementCeremonyReviewHistory(ceremonyRequestId: string): Promise<CeremonyReviewHistoryResponse> {
    if (this.useMocks) {
      const item = this.requireMockReviewCeremony(ceremonyRequestId)
      if (item.status !== 'observed' && item.status !== 'rejected') return { total: 0, items: [] }
      return { total: 1, items: [{ id: `mock-review-${item.id}`, action: item.status === 'rejected' ? 'grand_secretariat.ceremony.rejected' : 'grand_secretariat.ceremony.observed', occurredAtUtc: new Date().toISOString(), actorDisplayName: 'Gran Secretaría Demo', result: item.status === 'rejected' ? 'rejected' : 'observed', metadataJson: null }] }
    }
    return this.request<CeremonyReviewHistoryResponse>(`/api/gran-secretaria/ceremonias/${encodeURIComponent(ceremonyRequestId)}/historial-revision`)
  }
  async getAdvancementCeremonyProtocol(ceremonyRequestId: string): Promise<CeremonyProtocolResponse> {
    if (this.useMocks) return { requestId:ceremonyRequestId, ceremonyType:'wage_increase', status:'under_review', recipients:['regimen_interior','gran_tesoreria','gran_hospitalaria'], annexes:[], missingAnnexes:[], approvals:{}, canIssuePlancha:false }
    return this.request<CeremonyProtocolResponse>(`/api/gran-secretaria/ceremonias/${encodeURIComponent(ceremonyRequestId)}/protocolo`)
  }
  async verifyAdvancementCeremonyAnnexes(ceremonyRequestId: string, approved: boolean, notes: string): Promise<CeremonyAnnexVerificationResponse> {
    if (this.useMocks) {
      if (!notes.trim()) throw new Error('Debe indicar el resultado de la verificación.')
      return { id: `mock-annex-verification-${ceremonyRequestId}`, validationType: 'ceremony_protocol_annexes', status: approved ? 'approved' : 'observed', complete: approved }
    }
    return this.postJson<CeremonyAnnexVerificationResponse>(`/api/gran-secretaria/ceremonias/${encodeURIComponent(ceremonyRequestId)}/anexos/verificar`, { approved, notes })
  }
  /** Decisión de Gran Tesorería o Gran Hospitalaria: validar, pedir corrección o rechazar (devuelve la solicitud al Taller). */
  async recordCeremonyDepartmentReview(ceremonyRequestId: string, department: CeremonyDepartment, decision: CeremonyDepartmentDecision, notes: string): Promise<CeremonyDepartmentReviewResponse> {
    if (decision !== 'validate' && !notes.trim()) throw new Error('Indique el motivo para que el Taller sepa qué corregir.')
    if (this.useMocks) {
      const item = this.mockReviewCeremonies.find(x => x.id === ceremonyRequestId)
      if (!item) throw new Error('La solicitud no existe.')
      const returned = decision !== 'validate'
      const requirement = item.eligibility.requirements.find(value => value.code === (department === 'treasury' ? 'treasury_review' : 'hospitalaria_review'))
      if (requirement) {
        requirement.status = returned ? 'observed' : 'approved'
        requirement.reason = returned ? 'El departamento pidió correcciones: el Taller debe subsanar y el departamento volver a validar.' : 'El departamento validó la solicitud.'
      }
      if (returned) item.status = 'observed'
      recomputeMockEligibility(item)
      return { id: `mock-department-review-${ceremonyRequestId}`, requestStatus: item.status, decision, returnedToLodge: returned, noticesCreated: returned ? 2 : 0 }
    }
    const path = department === 'treasury' ? 'gran-tesoreria' : 'gran-hospitalaria'
    return this.postJson<CeremonyDepartmentReviewResponse>(`/api/ceremonias/solicitudes/${encodeURIComponent(ceremonyRequestId)}/validaciones/${path}`, { decision, notes: notes.trim() || null })
  }
  async registerInitiation(ceremonyRequestId: string, ceremonyDate: string, minuteReference: string): Promise<InitiationCompletionResponse> {
    if (this.useMocks) return { id: ceremonyRequestId, status: 'completed', memberId: 'member-demo-2026-001', membershipStatus: 'active', degree: 'apprentice', effectiveDate: ceremonyDate, documentCode: 'AUT-CER-DEMO-2026-001' }
    return this.postJson<InitiationCompletionResponse>(`/api/ceremonias/solicitudes/${encodeURIComponent(ceremonyRequestId)}/registrar-iniciacion`, { ceremonyDate, minuteReference })
  }
  async recordInitialDeliberation(ceremonyRequestId: string, payload: InitialDeliberationRequest): Promise<InitialDeliberationResponse> {
    if (this.useMocks) return mockInitialDeliberation(ceremonyRequestId, payload)
    return this.postJson<InitialDeliberationResponse>(`/api/insinuados/solicitudes/${encodeURIComponent(ceremonyRequestId)}/deliberacion-inicial`, payload)
  }
  async uploadInterviewDocument(ceremonyRequestId: string, interviewId: string, file: File, metadata: Omit<CandidateInterviewEvidence, 'documentVersionId'>): Promise<InterviewDocumentResponse> {
    const extension = file.name.toLowerCase().split('.').pop()
    const contentType = file.type || (extension === 'pdf' ? 'application/pdf' : extension === 'docx' ? 'application/vnd.openxmlformats-officedocument.wordprocessingml.document' : '')
    if (!['application/pdf', 'application/vnd.openxmlformats-officedocument.wordprocessingml.document'].includes(contentType)) throw new Error('La entrevista debe adjuntarse en Word (.docx) o PDF.')
    if (file.size <= 0 || file.size > 52_428_800) throw new Error('El archivo debe contener información y pesar como máximo 50 MB.')
    if (this.useMocks) {
      const documentVersionId = crypto.randomUUID()
      this.mockInterviewDocuments.set(documentVersionId, { file, fileName: file.name, metadata: { ...metadata, documentVersionId } })
      return { interviewId, documentVersionId, fileName: file.name, result: metadata.result, summary: metadata.summary, sizeBytes: file.size }
    }
    return this.request<InterviewDocumentResponse>(`/api/insinuados/solicitudes/${encodeURIComponent(ceremonyRequestId)}/entrevistas/${encodeURIComponent(interviewId)}/contenido`, { method: 'PUT', headers: { 'Content-Type': contentType, 'X-File-Name': encodeURIComponent(file.name), 'X-Interviewer': encodeURIComponent(metadata.interviewerDisplayName), 'X-Interview-Summary': encodeURIComponent(metadata.summary), 'X-Interview-Result': metadata.result, 'X-Interview-Date': metadata.interviewDate }, body: file })
  }
  async recordInterviewPackage(ceremonyRequestId: string, payload: InterviewPackageRequest): Promise<InterviewPackageResponse> {
    if (this.useMocks) {
      if (payload.interviews.length < 3) return { id: ceremonyRequestId, validationStatus: 'observed', code: 'third_degree_review.interviews', reason: `El expediente requiere al menos tres entrevistas completas; actualmente registra ${payload.interviews.length}.`, completedInterviews: payload.interviews.length, ceremonyStatus: 'under_review' }
      if (payload.interviews.some(item => !item.summary.trim() || !item.documentVersionId || !['favorable', 'desfavorable'].includes(item.result))) throw new Error('Cada entrevista requiere resumen, resultado y archivo Word o PDF.')
      if (!payload.confidentialQuestionnaireAvailable) return { id: ceremonyRequestId, validationStatus: 'observed', code: 'third_degree_review.confidential_questionnaire', reason: 'Falta el Cuestionario Confidencial requerido para la revisión de tercer grado.', completedInterviews: payload.interviews.length, ceremonyStatus: 'under_review' }
      if (!payload.autobiographyAvailable) return { id: ceremonyRequestId, validationStatus: 'observed', code: 'third_degree_review.autobiography', reason: 'Falta la autobiografía requerida para la revisión de tercer grado.', completedInterviews: payload.interviews.length, ceremonyStatus: 'under_review' }
      return { id: ceremonyRequestId, validationStatus: 'approved', code: 'third_degree_review.package_complete', reason: `El expediente contiene ${payload.interviews.length} entrevistas y los antecedentes requeridos.`, completedInterviews: payload.interviews.length, ceremonyStatus: 'under_review' }
    }
    return this.postJson<InterviewPackageResponse>(`/api/insinuados/solicitudes/${encodeURIComponent(ceremonyRequestId)}/antecedentes`, payload)
  }
  async recordThirdDegreeReview(ceremonyRequestId: string, payload: ThirdDegreeReviewRequest): Promise<ThirdDegreeReviewResponse> {
    if (this.useMocks) {
      if (!payload.sourceReference.trim()) throw new Error('Debe indicar la referencia del extracto de acta.')
      if (payload.presentVoters <= 0 || payload.votesInFavor < 0 || payload.votesAgainst < 0 || payload.abstentions < 0 || payload.votesInFavor + payload.votesAgainst + payload.abstentions !== payload.presentVoters) throw new Error('La suma de votos debe coincidir con la asistencia registrada.')
      const unanimous = payload.openVoteApproved && payload.votesInFavor === payload.presentVoters
      const status = unanimous ? 'approved' : 'rejected'
      return { thirdDegree: { id: ceremonyRequestId, status, code: `third_degree_review.${status}`, reason: unanimous ? 'La votación abierta de tercer grado fue unánime entre los asistentes.' : 'La votación abierta de tercer grado requiere unanimidad de los asistentes.' }, status: payload.openVoteApproved ? 'under_review' : 'rejected' }
    }
    return this.postJson<ThirdDegreeReviewResponse>(`/api/insinuados/solicitudes/${encodeURIComponent(ceremonyRequestId)}/revision-tercer-grado`, payload)
  }
  async recordFinalBallot(ceremonyRequestId: string, payload: FinalBallotRequest): Promise<FinalBallotResponse> {
    if (this.useMocks) {
      if (!payload.sourceReference.trim()) throw new Error('Debe indicar la referencia del extracto de acta.')
      if (payload.ballots.length < 1 || payload.ballots.length > 3 || new Set(payload.ballots.map(item => item.procedureNumber)).size !== payload.ballots.length) throw new Error('Debe registrar entre uno y tres trámites distintos.')
      if (payload.ballots.some(item => item.eligibleVoters <= 0 || item.whiteBallots < 0 || item.blackBallots < 0 || item.whiteBallots + item.blackBallots !== item.eligibleVoters)) throw new Error('Las balotas blancas y negras deben coincidir con las personas habilitadas.')
      const definitiveBallot = [...payload.ballots].sort((x, y) => y.procedureNumber - x.procedureNumber)[0]
      const ballotApproved = payload.ballotApproved && definitiveBallot.blackBallots < 3
      const initiation = this.mockReviewCeremonies.find(item => item.id === ceremonyRequestId && item.ceremonyType === 'initiation')
      if (initiation) {
        const status = ballotApproved ? 'approved' : 'rejected'
        const evidence = initiation.eligibility.requirements.find(value => value.code === 'candidate_final_ballot')
        const requirement = {
          code: 'candidate_final_ballot',
          name: 'Balotaje de primer grado',
          status,
          reason: ballotApproved ? 'El balotaje definitivo fue aprobado y registrado.' : 'El último balotaje registrado no fue aprobado.',
        }
        if (evidence) Object.assign(evidence, requirement)
        else initiation.eligibility.requirements.push(requirement)
        if (!ballotApproved) initiation.status = 'rejected'
        recomputeMockEligibility(initiation)
      }
      return { id: ceremonyRequestId, validationStatus: ballotApproved ? 'approved' : 'rejected', asOfDate: payload.ballotDate, code: ballotApproved ? 'first_degree_ballot.approved' : 'first_degree_ballot.rejected', reason: ballotApproved ? 'El balotaje definitivo fue favorable.' : 'El balotaje definitivo fue desfavorable.', ceremonyStatus: ballotApproved ? 'under_review' : 'rejected' }
    }
    return this.postJson<FinalBallotResponse>(`/api/insinuados/solicitudes/${encodeURIComponent(ceremonyRequestId)}/balotaje`, payload)
  }
  async submitInitiationRequest(ceremonyRequestId: string, payload: InitiationRequestSubmission): Promise<InitiationRequestSubmissionResponse> {
    if (this.useMocks) {
      if (payload.proposedCeremonyDate < payload.submissionDate) throw new Error('La fecha propuesta no puede ser anterior a la solicitud.')
      if (!payload.venerableApproval) throw new Error('La solicitud requiere confirmación del Venerable Maestro.')
      if (!payload.secretaryDisplayName.trim() || !payload.sourceReference.trim()) throw new Error('Debe indicar Secretaría responsable y referencia documental.')
      return { id: ceremonyRequestId, validationStatus: 'approved', proposedDate: payload.proposedCeremonyDate, ceremonyStatus: 'under_review', alreadySubmitted: false }
    }
    return this.postJson<InitiationRequestSubmissionResponse>(`/api/insinuados/solicitudes/${encodeURIComponent(ceremonyRequestId)}/solicitud-iniciacion`, payload)
  }

  async getTreasuryWorkshopRegularity(organizationId: string, asOf?: string): Promise<WorkshopRegularitySnapshot | null> {
    if (this.useMocks) { if(this.canMockManageGrandTreasury())this.assertMockGrandTreasuryAccess('view'); const snapshot=mockSnapshotAsOf(this.mockTreasury.get(organizationId), asOf); return !snapshot||this.canMockManageGrandTreasury()?snapshot:{status:snapshot.status,asOfDate:snapshot.asOfDate} }
    const query = new URLSearchParams(); if (asOf) query.set('asOf', asOf)
    return this.optionalGet<WorkshopRegularitySnapshot>(`/api/tesoreria/talleres/${encodeURIComponent(organizationId)}/regularidad${query.size ? `?${query}` : ''}`)
  }
  async setTreasuryWorkshopRegularity(organizationId: string, payload: WorkshopRegularityRequest): Promise<WorkshopRegularitySnapshot> {
    if (this.useMocks) { this.assertMockGrandTreasuryAccess('write'); const snapshot = mockRegularitySnapshot(organizationId, payload, 'treasury'); this.mockTreasury.set(organizationId, snapshot); return snapshot }
    return this.postJson<WorkshopRegularitySnapshot>(`/api/tesoreria/talleres/${encodeURIComponent(organizationId)}/regularidad`, payload)
  }
  async listTreasuryStatements(organizationId: string, year?: number, month?: number): Promise<TreasuryStatementListResponse> {
    this.assertMockStatementRead(organizationId)
    if (this.useMocks) {
      const items = [...this.mockTreasuryStatements.values()]
        .filter(item => item.organizationId === organizationId && (year == null || item.periodYear === year) && (month == null || item.periodMonth === month))
        .sort((a,b) => b.periodYear - a.periodYear || b.periodMonth - a.periodMonth)
        .map(item => ({ id:item.id, organizationId:item.organizationId, periodYear:item.periodYear, periodMonth:item.periodMonth, cutoffDate:item.cutoffDate, status:item.status, sourceReference:item.sourceReference, submittedAtUtc:item.submittedAtUtc, reconciledAtUtc:item.reconciledAtUtc, closedAtUtc:item.closedAtUtc }))
      return { total:items.length, items }
    }
    const query = new URLSearchParams()
    if (year != null) query.set('year', String(year))
    if (month != null) query.set('month', String(month))
    return this.request<TreasuryStatementListResponse>(`/api/tesoreria/talleres/${encodeURIComponent(organizationId)}/cuadros${query.size ? `?${query}` : ''}`)
  }

  async createTreasuryStatement(organizationId: string, payload: CreateTreasuryStatementRequest): Promise<TreasuryStatement> {
    this.assertMockTreasuryAccess(organizationId,'create')
    if (this.useMocks) {
      const statement = mockTreasuryStatement(organizationId, payload, this.mockZone(organizationId)==='peru'?'USD':'CLP')
      this.mockTreasuryStatements.set(statement.id, statement)
      return cloneTreasuryStatement(statement)
    }
    return this.postJson<TreasuryStatement>(`/api/tesoreria/talleres/${encodeURIComponent(organizationId)}/cuadros`, payload)
  }
  async generateTreasuryStatementLines(statementId: string, payload: GenerateTreasuryLinesRequest): Promise<TreasuryStatement> {
    if (this.useMocks) {
      const statement = this.requireMockTreasuryStatement(statementId); this.assertMockTreasuryAccess(statement.organizationId,'create')
      const amounts = [payload.masterAmount, payload.masterAmount, payload.masterAmount, payload.fellowcraftAmount, payload.fellowcraftAmount, payload.apprenticeAmount, payload.apprenticeAmount]
      const degrees = ['master', 'master', 'master', 'fellowcraft', 'fellowcraft', 'apprentice', 'apprentice']
      const names = ['María Elena Rojas Demo', 'Juan Carlos Silva Demo', 'Patricia Muñoz Soto Demo', 'Roberto Paredes Demo', 'Camila Torres Demo', 'Tomás Díaz Demo', 'Elisa Fuentes Demo']
      const contributionTypes:LodgeFeeType[]=['normal','normal','senior','spouse','student','past_active','normal']
      const demoPayableAmounts = contributionTypes.map((feeType,index)=>feeType==='past_active'?0:feeType==='senior'?10000:feeType==='student'?8000:feeType==='spouse'?13000:amounts[index])
      statement.lines = amounts.map((_, index) => ({ id: crypto.randomUUID(), memberId: `demo-member-${index + 1}`, membershipId: `demo-membership-${index + 1}`, rut: `RUT-DEMO-${String(index+1).padStart(3,'0')}`, firstNames: names[index].split(' ').slice(0,-2).join(' '), lastNames: names[index].split(' ').slice(-2).join(' '), degreeCodeAtCutoff: degrees[index], officeCodeAtCutoff: index < 3 ? ['venerable_master', 'first_vigilante', 'second_vigilante'][index] : null, baseAmount: demoPayableAmounts[index], adjustmentAmount: 0, payableAmount: demoPayableAmounts[index], adjustmentType: contributionTypes[index], contributionType:contributionTypes[index], authorizationReference: ['normal','past_active'].includes(contributionTypes[index]) ? null : `Plancha DEMO-02${index+1}/2026`, observation: names[index], identityMatchStatus: 'matched' }))
      recalculateMockTreasury(statement); return cloneTreasuryStatement(statement)
    }
    return this.postJson<TreasuryStatement>(`/api/tesoreria/cuadros/${encodeURIComponent(statementId)}/generar-lineas`, payload)
  }
  async addTreasuryStatementPayment(statementId: string, payload: AddTreasuryPaymentRequest): Promise<TreasuryStatement> {
    if (this.useMocks) {
      const statement = this.requireMockTreasuryStatement(statementId); this.assertMockTreasuryAccess(statement.organizationId,'write')
      if (statement.status !== 'draft') throw new Error('Los pagos sólo pueden registrarse mientras el Cuadro está en borrador.')
      if (payload.amount <= 0 || !payload.payerDisplayName?.trim() || !payload.reference?.trim()) throw new Error('Pagador y referencia/comprobante son obligatorios para registrar el pago.')
      statement.payments.push({ id: crypto.randomUUID(), paymentMethod: payload.paymentMethod, paymentDate: payload.paymentDate, amount: payload.amount, payerDisplayName: payload.payerDisplayName.trim(), reference: payload.reference.trim(), recordedAtUtc: new Date().toISOString() })
      recalculateMockTreasury(statement); return cloneTreasuryStatement(statement)
    }
    await this.postJson<unknown>(`/api/tesoreria/cuadros/${encodeURIComponent(statementId)}/pagos`, payload)
    return this.getTreasuryStatement(statementId)
  }
  async submitTreasuryStatement(statementId: string): Promise<TreasuryStatement> {
    if (this.useMocks) {
      const statement = this.requireMockTreasuryStatement(statementId); this.assertMockTreasuryAccess(statement.organizationId,'write')
      if (statement.lines.length === 0) throw new Error('El cuadro debe contener líneas antes de enviarse.')
      if (statement.differenceAmount !== 0 || statement.unresolvedIdentities !== 0) throw new Error('El cuadro no puede enviarse mientras exista diferencia o identidades sin conciliar.')
      statement.status = 'submitted'; statement.submittedAtUtc = new Date().toISOString(); return cloneTreasuryStatement(statement)
    }
    return this.request<TreasuryStatement>(`/api/tesoreria/cuadros/${encodeURIComponent(statementId)}/enviar`, { method: 'POST' })
  }
  async reconcileTreasuryStatement(statementId: string): Promise<TreasuryStatement> {
    if (this.useMocks) { this.assertMockGrandTreasuryAccess('write'); const statement = this.requireMockTreasuryStatement(statementId); if (statement.differenceAmount !== 0) throw new Error('El cuadro mantiene una diferencia pendiente.'); statement.status = 'reconciled'; statement.reconciledAtUtc = new Date().toISOString(); return cloneTreasuryStatement(statement) }
    return this.request<TreasuryStatement>(`/api/tesoreria/cuadros/${encodeURIComponent(statementId)}/conciliar`, { method: 'POST' })
  }
  async getTreasuryStatement(statementId: string, includeMemberDetail = false): Promise<TreasuryStatement> { if (this.useMocks) { const source=this.requireMockTreasuryStatement(statementId);this.assertMockStatementRead(source.organizationId);const item=cloneTreasuryStatement(source); if(!includeMemberDetail)item.lines=item.lines.map(x=>({...x,memberId:null,membershipId:null,degreeCodeAtCutoff:'',officeCodeAtCutoff:null,observation:null,authorizationReference:null,adjustmentType:null})); return item } return this.request<TreasuryStatement>(`/api/tesoreria/cuadros/${encodeURIComponent(statementId)}?includeMemberDetail=${includeMemberDetail}`) }
  async getLodgeHospitalariaSummary(organizationId:string, from?:string, to?:string):Promise<LodgeHospitalariaSummary>{
    if(this.useMocks){this.assertMockHospitalariaAccess(organizationId,'view');
      const items=this.ensureMockHospitalariaMovements(organizationId).filter(item=>(!from||item.movementDate>=from)&&(!to||item.movementDate<=to))
      return summarizeMockHospitalaria(organizationId,from??currentMonthStart(),to??currentMonthEnd(),items)
    }
    const query=new URLSearchParams(); if(from)query.set('from',from); if(to)query.set('to',to)
    return this.request<LodgeHospitalariaSummary>(`/api/gestion-logial/hospitalaria/talleres/${encodeURIComponent(organizationId)}/resumen${query.size?`?${query}`:''}`)
  }

  async createLodgeHospitalariaMovement(organizationId:string,payload:CreateLodgeHospitalariaMovementRequest):Promise<LodgeHospitalariaMovement>{
    if(this.useMocks){this.assertMockHospitalariaAccess(organizationId,'create');
      if(payload.amount<=0)throw new Error('El monto debe ser mayor que cero.')
      if(payload.movementType==='expense'&&!payload.evidenceReference?.trim())throw new Error('Todo egreso de Hospitalaria debe conservar una referencia de respaldo.')
      const item:LodgeHospitalariaMovement={id:crypto.randomUUID(),organizationId,...payload,memberReference:payload.memberReference?.trim()||null,destination:payload.destination?.trim()||null,evidenceReference:payload.evidenceReference?.trim()||null,observation:payload.observation?.trim()||null,approvalStatus:payload.movementType==='expense'?'pending_approval':'not_required',approvalSource:null,councilDecisionId:null,approvedBySubject:null,approvedAtUtc:null,recordedAtUtc:new Date().toISOString()}
      this.ensureMockHospitalariaMovements(organizationId).push(item); return {...item}
    }
    return this.postJson<LodgeHospitalariaMovement>(`/api/gestion-logial/hospitalaria/talleres/${encodeURIComponent(organizationId)}/movimientos`,payload)
  }

  async approveLodgeHospitalariaExpense(movementId:string):Promise<LodgeHospitalariaMovement>{
    if(this.useMocks){const item=this.requireMockHospitalariaMovement(movementId);this.assertMockHospitalariaAccess(item.organizationId,'write');if(item.approvalStatus!=='pending_approval')throw new Error('El egreso no está pendiente.');item.approvalStatus='approved';item.approvalSource='venerable_master';item.approvedBySubject='venerable-demo';item.approvedAtUtc=new Date().toISOString();return {...item}}
    return this.request<LodgeHospitalariaMovement>(`/api/gestion-logial/hospitalaria/movimientos/${encodeURIComponent(movementId)}/aprobar`,{method:'POST'})
  }

  async approveLodgeHospitalariaExpenseByCouncil(movementId:string,councilDecisionId:string):Promise<LodgeHospitalariaMovement>{
    if(this.useMocks){const item=this.requireMockHospitalariaMovement(movementId);this.assertMockHospitalariaAccess(item.organizationId,'write');const decision=mockHospitalariaCouncilAidDecisions(item.organizationId).find(x=>x.id===councilDecisionId);if(!decision||decision.amount!==item.amount||item.category!=='charity_aid')throw new Error('El acuerdo del Consejo no corresponde al socorro.');item.approvalStatus='approved';item.approvalSource='lodge_council';item.councilDecisionId=decision.id;item.approvedBySubject=`council:${decision.id}`;item.approvedAtUtc=new Date().toISOString();return {...item}}
    return this.postJson<LodgeHospitalariaMovement>(`/api/gestion-logial/hospitalaria/movimientos/${encodeURIComponent(movementId)}/aprobar-consejo`,{councilDecisionId})
  }

  async getHospitalariaCouncilAidDecisions(organizationId:string):Promise<{total:number;items:HospitalariaCouncilAidDecision[]}>{
    if(this.useMocks){this.assertMockHospitalariaAccess(organizationId,'view');const items=mockHospitalariaCouncilAidDecisions(organizationId);return{total:items.length,items}}
    return this.request<{total:number;items:HospitalariaCouncilAidDecision[]}>(`/api/gestion-logial/hospitalaria/talleres/${encodeURIComponent(organizationId)}/acuerdos-socorro`)
  }

  async getHospitalariaCouncilFinancialReviews(organizationId:string):Promise<{total:number;items:HospitalariaCouncilFinancialReview[]}>{
    if(this.useMocks){this.assertMockHospitalariaAccess(organizationId,'view');const items=mockHospitalariaCouncilFinancialReviews(organizationId);return{total:items.length,items}}
    return this.request<{total:number;items:HospitalariaCouncilFinancialReview[]}>(`/api/gestion-logial/hospitalaria/talleres/${encodeURIComponent(organizationId)}/revisiones-consejo`)
  }

  async upsertHospitalariaMonthlySubmission(organizationId:string,year:number,month:number,payload:UpsertHospitalariaMonthlySubmissionRequest):Promise<HospitalariaMonthlySubmission>{
    if(this.useMocks){this.assertMockHospitalariaAccess(organizationId,'write');
      const key=`${organizationId}:${year}-${String(month).padStart(2,'0')}`;const existing=this.mockHospitalariaSubmissions.get(key)
      if(existing&&['submitted','reconciled'].includes(existing.status))throw new Error('La rendición enviada o conciliada no puede modificarse.')
      const start=`${year}-${String(month).padStart(2,'0')}-01`;const end=monthEnd(year,month);const summary=await this.getLodgeHospitalariaSummary(organizationId,start,end)
      if(payload.replenishmentPaidAmount>0&&!payload.paymentReference?.trim())throw new Error('Debe registrar la referencia/comprobante de la reposición pagada.')
      const item:HospitalariaMonthlySubmission={id:existing?.id??crypto.randomUUID(),organizationId,periodYear:year,periodMonth:month,cutoffDate:end,incomeAmount:summary.income,approvedExpenseAmount:summary.approvedExpenses,periodNetAmount:summary.periodNet,movementCount:summary.movements,pendingExpenseCount:summary.pendingExpenses,replenishmentDueAmount:payload.replenishmentDueAmount,replenishmentPaidAmount:payload.replenishmentPaidAmount,differenceAmount:payload.replenishmentDueAmount-payload.replenishmentPaidAmount,paymentReference:payload.paymentReference?.trim()||null,councilFinancialReviewId:payload.councilFinancialReviewId??null,status:'draft',sourceReference:payload.sourceReference?.trim()||null,createdAtUtc:existing?.createdAtUtc??new Date().toISOString(),submittedAtUtc:null,reviewedAtUtc:null,reviewNotes:null}
      this.mockHospitalariaSubmissions.set(key,item);return cloneHospitalariaSubmission(item)
    }
    return this.request<HospitalariaMonthlySubmission>(`/api/gestion-logial/hospitalaria/talleres/${encodeURIComponent(organizationId)}/rendiciones/${year}/${month}`,{method:'PUT',headers:{'Content-Type':'application/json'},body:JSON.stringify(payload)})
  }

  async getHospitalariaMonthlySubmissions(organizationId:string,year?:number,month?:number):Promise<HospitalariaSubmissionListResponse>{
    if(this.useMocks){this.assertMockHospitalariaAccess(organizationId,'view');const items=[...this.mockHospitalariaSubmissions.values()].filter(x=>x.organizationId===organizationId&&(year==null||x.periodYear===year)&&(month==null||x.periodMonth===month)).map(cloneHospitalariaSubmission);return{total:items.length,items}}
    const query=new URLSearchParams();if(year!=null)query.set('year',String(year));if(month!=null)query.set('month',String(month))
    return this.request<HospitalariaSubmissionListResponse>(`/api/gestion-logial/hospitalaria/talleres/${encodeURIComponent(organizationId)}/rendiciones${query.size?`?${query}`:''}`)
  }

  async submitHospitalariaMonthlySubmission(submissionId:string):Promise<HospitalariaMonthlySubmission>{
    if(this.useMocks){const item=this.requireMockHospitalariaSubmission(submissionId);this.assertMockHospitalariaAccess(item.organizationId,'write');if(item.pendingExpenseCount!==0)throw new Error('No puede enviarse la rendición mientras existan egresos pendientes de autorización.');if(!item.councilFinancialReviewId)throw new Error('Debe vincular la revisión mensual de Hospitalaria del Consejo de Administración.');item.status='submitted';item.submittedAtUtc=new Date().toISOString();return cloneHospitalariaSubmission(item)}
    return this.request<HospitalariaMonthlySubmission>(`/api/gestion-logial/hospitalaria/rendiciones/${encodeURIComponent(submissionId)}/enviar`,{method:'POST'})
  }

  async getGrandHospitalariaSubmissions(filters:{organizationId?:string;year?:number;month?:number;status?:string}={}):Promise<HospitalariaSubmissionListResponse<GrandHospitalariaSubmission>>{
    if(this.useMocks){this.assertMockGrandHospitalariaAccess('view');const items=[...this.mockHospitalariaSubmissions.values()].filter(x=>x.status!=='draft'&&(!filters.organizationId||x.organizationId===filters.organizationId)&&(filters.year==null||x.periodYear===filters.year)&&(filters.month==null||x.periodMonth===filters.month)&&(!filters.status||x.status===filters.status)).map(x=>{const org=this.mockOrganizations.find(o=>o.id===x.organizationId);return{...cloneHospitalariaSubmission(x),organizationName:org?.name??'Taller',organizationNumber:org?.number??null}});return{total:items.length,items}}
    const query=new URLSearchParams();if(filters.organizationId)query.set('organizationId',filters.organizationId);if(filters.year!=null)query.set('year',String(filters.year));if(filters.month!=null)query.set('month',String(filters.month));if(filters.status)query.set('status',filters.status)
    return this.request<HospitalariaSubmissionListResponse<GrandHospitalariaSubmission>>(`/api/hospitalaria/rendiciones${query.size?`?${query}`:''}`)
  }

  async reviewGrandHospitalariaSubmission(submissionId:string,decision:'observed'|'reconciled',notes?:string|null):Promise<{id:string;organizationId:string;status:string;reviewedAtUtc:string;reviewNotes:string|null}>{
    if(this.useMocks){this.assertMockGrandHospitalariaAccess('write');const item=this.requireMockHospitalariaSubmission(submissionId);if(item.status!=='submitted')throw new Error('Sólo una rendición enviada puede ser revisada.');if(decision==='reconciled'&&item.differenceAmount>0)throw new Error('No puede conciliarse una rendición con reposiciones pendientes.');if(decision==='observed'&&!notes?.trim())throw new Error('Una observación debe indicar motivo.');item.status=decision;item.reviewedAtUtc=new Date().toISOString();item.reviewNotes=notes?.trim()||null;if(decision==='reconciled')this.mockHospitalaria.set(item.organizationId,{id:`hospitalaria-${crypto.randomUUID()}`,organizationId:item.organizationId,status:'up_to_date',asOfDate:item.cutoffDate,sourceReference:`hospitalaria-rendicion:${item.id}`,notes:'Regularidad derivada de rendición conciliada.',recordedAtUtc:new Date().toISOString()});return{id:item.id,organizationId:item.organizationId,status:item.status,reviewedAtUtc:item.reviewedAtUtc,reviewNotes:item.reviewNotes}}
    return this.postJson(`/api/hospitalaria/rendiciones/${encodeURIComponent(submissionId)}/revision`,{decision,notes:notes??null})
  }


  async getHospitalariaContributionRates():Promise<{items:HospitalariaContributionRate[]}> {
    if(this.useMocks){this.assertMockGrandHospitalariaAccess('view');return {items:structuredClone(this.mockContributionRates)}}
    return this.request('/api/hospitalaria/aportes/tarifas')
  }
  async setHospitalariaContributionRate(input:{amount:number;effectiveFrom:string}):Promise<HospitalariaContributionRate> {
    if(this.useMocks){this.assertMockGrandHospitalariaAccess('create');if(input.amount<=0||!Number.isInteger(input.amount)||input.effectiveFrom<chileToday())throw new Error('Monto entero positivo y vigencia desde hoy o posterior.');if(this.mockContributionRates.some(x=>x.effectiveFrom>=input.effectiveFrom))throw new Error('Existe una versión en esa fecha o posterior.');const previous=this.mockContributionRates.at(-1);if(previous){const date=new Date(input.effectiveFrom+'T12:00:00Z');date.setUTCDate(date.getUTCDate()-1);previous.effectiveUntil=date.toISOString().slice(0,10)}const rate={id:crypto.randomUUID(),...input,effectiveUntil:null};this.mockContributionRates.push(rate);return {...rate}}
    return this.postJson('/api/hospitalaria/aportes/tarifas',input)
  }
  async getHospitalariaContributions(filters:{organizationId?:string;year?:number;month?:number}={}):Promise<{total:number;items:HospitalariaContributionObligation[]}> {
    if(this.useMocks){if(filters.organizationId)this.assertMockHospitalariaAccess(filters.organizationId,'view');else this.assertMockGrandHospitalariaAccess('view');this.ensureMockContributions();const items=this.mockContributions.filter(x=>(!filters.organizationId||x.organizationId===filters.organizationId)&&(!filters.year||x.periodYear===filters.year)&&(!filters.month||x.periodMonth===filters.month));return {total:items.length,items:structuredClone(items)}}
    const q=new URLSearchParams();if(filters.organizationId)q.set('organizationId',filters.organizationId);if(filters.year)q.set('year',String(filters.year));if(filters.month)q.set('month',String(filters.month));return this.request('/api/hospitalaria/aportes'+(q.size?'?'+q:''))
  }
  async payHospitalariaContribution(id:string,input:{amount:number;paymentDate:string;reference:string}):Promise<{id:string;status:string}> {
    if(this.useMocks){this.ensureMockContributions();const row=this.mockContributions.find(x=>x.id===id);if(!row)throw new Error('No existe aporte.');this.assertMockHospitalariaAccess(row.organizationId,'write');if(row.status!=='pending'&&row.status!=='observed')throw new Error('El aporte ya fue informado.');if(input.amount!==row.amountDue||input.paymentDate>chileToday()||!input.reference.trim())throw new Error('Pago completo, fecha no futura y comprobante obligatorio.');row.status='submitted';row.paymentDate=input.paymentDate;row.paymentReference=input.reference.trim();row.reviewedAtUtc=null;row.reviewNotes=null;return {id,status:row.status}}
    return this.postJson(`/api/hospitalaria/aportes/${encodeURIComponent(id)}/pago`,input)
  }
  async reviewHospitalariaContribution(id:string,decision:'observed'|'reconciled',notes?:string):Promise<{id:string;status:string}> {
    if(this.useMocks){this.assertMockGrandHospitalariaAccess('write');const row=this.mockContributions.find(x=>x.id===id);if(!row)throw new Error('No existe aporte.');if(row.status!=='submitted')throw new Error('Aporte no enviado.');if(decision==='observed'&&!notes?.trim())throw new Error('Indique motivo.');row.status=decision;row.reviewNotes=notes?.trim()??null;row.reviewedAtUtc=new Date().toISOString();return {id,status:row.status}}
    return this.postJson(`/api/hospitalaria/aportes/${encodeURIComponent(id)}/revision`,{decision,notes:notes??null})
  }
  private ensureMockContributions(){const today=chileToday(),year=Number(today.slice(0,4)),month=Number(today.slice(5,7));const rate=this.mockContributionRates.filter(x=>x.effectiveFrom<=today&&(!x.effectiveUntil||x.effectiveUntil>=today)).at(-1);if(!rate)return;for(const org of this.mockOrganizations){if(this.mockContributions.some(x=>x.organizationId===org.id&&x.periodYear===year&&x.periodMonth===month))continue;this.mockContributions.push({id:crypto.randomUUID(),organizationId:org.id,taller:org.name,rateId:rate.id,periodYear:year,periodMonth:month,currency:'CLP',amountDue:rate.amount,status:'pending',paymentDate:null,paymentReference:null,reviewedAtUtc:null,reviewNotes:null})}}
  async getHospitalariaDeathCandidates(organizationId:string):Promise<{items:Array<{id:string;displayName:string}>}> {
    if(this.useMocks){this.assertMockHospitalariaAccess(organizationId,'create');this.ensureMockDeathReplenishments();return {items:(this.mockDeathReplenishmentObligations.get(organizationId)??[]).filter(x=>x.caseId==='death-case-demo-1'&&!this.mockRecordedDeaths.has(x.memberId)).map(x=>({id:x.memberId,displayName:x.memberDisplayName}))}}
    return this.request(`/api/hospitalaria/talleres/${encodeURIComponent(organizationId)}/defunciones/candidatos`)
  }
  async recordHospitalariaDeath(organizationId:string,input:{memberId:string;deathDate:string;evidenceReference:string}):Promise<{id:string;createdCases:number}> {
    if(this.useMocks){this.assertMockHospitalariaAccess(organizationId,'create');if(this.mockRecordedDeaths.has(input.memberId))throw new Error('El fallecimiento ya fue registrado.');if(input.deathDate>chileToday()||!input.evidenceReference.trim())throw new Error('Indique fecha y respaldo.');const rate=this.mockReplenishmentRate;if(input.deathDate<rate.effectiveFrom||(rate.effectiveUntil&&input.deathDate>rate.effectiveUntil))throw new Error('Falta decreto vigente.');this.ensureMockDeathReplenishments();const id=crypto.randomUUID(),amount=rate.amountPerActiveMember;let count=0;for(const org of this.mockOrganizations){const prior=this.mockDeathReplenishmentObligations.get(org.id)??[];const rows=prior.filter(x=>x.caseId==='death-case-demo-1'&&x.memberId!==input.memberId).map(x=>({...x,id:crypto.randomUUID(),caseId:id,deathDate:input.deathDate,deceasedDisplayName:'Hermano fallecido sintético',amountDue:amount,paidAmount:0,balance:amount,status:'pending' as const,payments:[]}));count+=rows.length;this.mockDeathReplenishmentObligations.set(org.id,[...prior,...rows])}this.mockDeathReplenishmentCases.push({id,deathDate:input.deathDate,deceasedDisplayName:'Hermano fallecido sintético',amountPerActiveMember:amount,obligatedMembers:count,dueAmount:count*amount,paidAmount:0,pendingMembers:count,transfers:[]});this.mockRecordedDeaths.add(input.memberId);return {id,createdCases:1}}
    return this.postJson(`/api/hospitalaria/talleres/${encodeURIComponent(organizationId)}/defunciones`,input)
  }

  async getHospitalariaReplenishmentRate(asOf?:string):Promise<HospitalariaReplenishmentRate>{if(this.useMocks){this.assertMockGrandHospitalariaAccess('view');return {...this.mockReplenishmentRate}}return this.request(`/api/hospitalaria/reposiciones/tarifa${asOf?`?asOf=${encodeURIComponent(asOf)}`:''}`)}
  async setHospitalariaReplenishmentRate(payload:{amountPerActiveMember:number;effectiveFrom:string;sourceReference:string;decreeNumber?:string;decreeDate?:string}):Promise<HospitalariaReplenishmentRate>{if(this.useMocks){this.assertMockGrandHospitalariaAccess('create');if(payload.amountPerActiveMember<=0||!Number.isInteger(payload.amountPerActiveMember)||!payload.sourceReference.trim()||payload.sourceReference.length>500||!payload.decreeNumber?.trim()||payload.decreeNumber.length>80||!payload.decreeDate||payload.decreeDate>payload.effectiveFrom||payload.effectiveFrom<chileToday())throw new Error('El decreto requiere número, fecha, respaldo y vigencia no retroactiva.');this.mockReplenishmentRate={id:crypto.randomUUID(),...payload,effectiveUntil:null};return {...this.mockReplenishmentRate}}return this.postJson('/api/hospitalaria/reposiciones/tarifa',payload)}
  async syncDeathReplenishmentCases():Promise<{created:number}>{if(this.useMocks){this.assertMockGrandHospitalariaAccess('create');const created=this.mockDeathReplenishmentCases.length===0;this.ensureMockDeathReplenishments();return {created:created?1:0}}return this.request('/api/hospitalaria/reposiciones/sincronizar-defunciones',{method:'POST'})}
  async getDeathReplenishmentCases():Promise<{total:number;items:DeathReplenishmentCase[]}>{if(this.useMocks){this.assertMockGrandHospitalariaAccess('view');this.ensureMockDeathReplenishments();const items=this.mockDeathReplenishmentCases.map(c=>({...c,transfers:c.transfers.map(t=>({...t,organizationName:this.mockOrganizations.find(o=>o.id===t.organizationId)?.name??'Taller'}))}));return {total:items.length,items}}return this.request('/api/hospitalaria/reposiciones')}
  async getWorkshopDeathReplenishments(organizationId:string):Promise<WorkshopDeathReplenishments>{if(this.useMocks){this.assertMockHospitalariaAccess(organizationId,'view');this.ensureMockDeathReplenishments();const items=(this.mockDeathReplenishmentObligations.get(organizationId)??[]).map(x=>({...x,payments:x.payments.map(p=>({...p}))}));return {organizationId,items,cases:groupWorkshopDeathCases(organizationId,items,this.mockDeathReplenishmentCases)}}return this.request(`/api/hospitalaria/talleres/${encodeURIComponent(organizationId)}/reposiciones`)}
  async addDeathReplenishmentPayment(obligationId:string,organizationId:string,payload:{amount:number;paymentMethod:string;paymentDate:string;reference:string}):Promise<DeathReplenishmentPayment>{if(this.useMocks){this.ensureMockDeathReplenishments();const item=this.mockDeathReplenishmentObligations.get(organizationId)?.find(x=>x.id===obligationId);if(!item)throw new Error('No existe la obligación.');this.assertMockHospitalariaAccess(organizationId,'write');if(payload.amount<=0||payload.amount>item.balance)throw new Error('El pago debe ser positivo y no superar el monto pendiente.');if(!payload.reference.trim()||!payload.paymentMethod.trim())throw new Error('Debe registrar medio y referencia del comprobante.');const payment={id:crypto.randomUUID(),...payload,receiptNumber:`HOSP-DEMO-${String(item.payments.length+1).padStart(3,'0')}`};item.payments.unshift(payment);item.paidAmount+=payload.amount;item.balance-=payload.amount;item.status=item.balance===0?'paid':'partial';const c=this.mockDeathReplenishmentCases.find(x=>x.id===item.caseId);if(c){c.paidAmount+=payload.amount;c.pendingMembers=this.countPending(item.caseId)}return payment}return this.postJson(`/api/hospitalaria/reposiciones/obligaciones/${encodeURIComponent(obligationId)}/pagos`,payload)}
  async submitDeathReplenishmentTransfer(caseId:string,organizationId:string,payload:{amount:number;transferDate:string;reference:string}):Promise<DeathReplenishmentTransfer>{if(this.useMocks){this.assertMockHospitalariaAccess(organizationId,'write');this.ensureMockDeathReplenishments();const items=(this.mockDeathReplenishmentObligations.get(organizationId)??[]).filter(x=>x.caseId===caseId);if(!items.length)throw new Error('No existen obligaciones para el Taller.');if(items.some(x=>x.status!=='paid'))throw new Error('La transferencia se habilita cuando se completa la cobranza.');const c=this.mockDeathReplenishmentCases.find(x=>x.id===caseId)!;const last=c.transfers.filter(x=>x.organizationId===organizationId).sort((a,b)=>(b.submissionNumber??1)-(a.submissionNumber??1))[0];if(last&&last.status!=='observed')throw new Error('La transferencia más reciente sigue en revisión o conciliada.');const expected=items.reduce((n,x)=>n+x.amountDue,0);if(payload.amount!==expected||!payload.reference.trim())throw new Error('El monto transferido debe coincidir con lo recaudado y tener referencia.');const transfer:DeathReplenishmentTransfer={id:crypto.randomUUID(),organizationId,submissionNumber:(last?.submissionNumber??0)+1,amount:payload.amount,expectedAmount:expected,transferDate:payload.transferDate,reference:payload.reference,status:'submitted'};c.transfers.push(transfer);return {...transfer}}return this.postJson(`/api/hospitalaria/reposiciones/casos/${encodeURIComponent(caseId)}/talleres/${encodeURIComponent(organizationId)}/transferencias`,payload)}
  async reviewDeathReplenishmentTransfer(transferId:string,decision:'observed'|'reconciled',notes?:string|null):Promise<{id:string;status:string;organizationId:string}>{if(this.useMocks){this.assertMockGrandHospitalariaAccess('write');const t=this.mockDeathReplenishmentCases.flatMap(c=>c.transfers).find(x=>x.id===transferId);if(!t)throw new Error('No existe la transferencia.');if(decision==='observed'&&!notes?.trim())throw new Error('Indique el motivo de observación.');if(decision==='reconciled'&&t.amount!==t.expectedAmount)throw new Error('El pago transferido no coincide con el total esperado.');t.status=decision;t.reviewNotes=notes??null;const cases=[...new Set((this.mockDeathReplenishmentObligations.get(t.organizationId)??[]).map(x=>x.caseId))];const outstanding=cases.some(id=>(this.mockDeathReplenishmentObligations.get(t.organizationId)??[]).some(x=>x.caseId===id&&x.status!=='paid')||!this.mockDeathReplenishmentCases.find(c=>c.id===id)?.transfers.some(x=>x.organizationId===t.organizationId&&x.status==='reconciled'));this.mockHospitalaria.set(t.organizationId,{id:`hospitalaria-${crypto.randomUUID()}`,organizationId:t.organizationId,status:decision==='reconciled'&&!outstanding?'up_to_date':'overdue',asOfDate:new Date().toISOString().slice(0,10),sourceReference:`hospitalaria-reposicion:${t.id}`,notes:decision==='reconciled'&&!outstanding?'Reposición transferida y conciliada por Gran Hospitalaria.':'Existen reposiciones pendientes u observadas.',recordedAtUtc:new Date().toISOString()});return{id:t.id,status:t.status,organizationId:t.organizationId}}return this.postJson(`/api/hospitalaria/reposiciones/transferencias/${encodeURIComponent(transferId)}/revision`,{decision,notes:notes??null})}
  private countPending(caseId:string){return [...this.mockDeathReplenishmentObligations.values()].flat().filter(x=>x.caseId===caseId&&x.status!=='paid').length}
  private ensureMockDeathReplenishments(){if(this.mockDeathReplenishmentCases.length)return;const caseId='death-case-demo-1';this.mockDeathReplenishmentCases.push({id:caseId,deathDate:'2026-09-10',deceasedDisplayName:'Hermano fallecido demostrativo',amountPerActiveMember:1500,obligatedMembers:440,dueAmount:660000,paidAmount:1500,pendingMembers:439,transfers:[]});for(const org of this.mockOrganizations){const items=Array.from({length:22},(_,i)=>{const paid=org.number==='1'&&i===0?1500:0;return{id:`obligation-demo-${org.number}-${i+1}`,caseId,deathDate:'2026-09-10',deceasedDisplayName:'Hermano fallecido demostrativo',memberId:`member-demo-${org.number}-${i+1}`,memberDisplayName:`Hermano ${String(i+1).padStart(2,'0')} · Taller ${org.number}`,amountDue:1500,paidAmount:paid,balance:1500-paid,status:(paid===1500?'paid':'pending') as 'paid'|'pending',payments:paid?[{id:'hosp-pay-demo-1',amount:paid,paymentMethod:'transfer',paymentDate:'2026-09-12',receiptNumber:'HOSP-DEMO-001',reference:'TRX-HOSP-DEMO-001'}]:[]}});this.mockDeathReplenishmentObligations.set(org.id,items)}}

  async getHospitalariaWorkshopRegularity(organizationId: string, asOf?: string): Promise<WorkshopRegularitySnapshot | null> {
    if (this.useMocks) { if(getDemoProfile(this.demoAccessSubject.slice(5) as DemoProfileKey).capabilities.canManageHospitalariaRegularity)this.assertMockGrandHospitalariaAccess('view'); return mockSnapshotAsOf(this.mockHospitalaria.get(organizationId), asOf) }
    const query = new URLSearchParams(); if (asOf) query.set('asOf', asOf)
    return this.optionalGet<WorkshopRegularitySnapshot>(`/api/hospitalaria/talleres/${encodeURIComponent(organizationId)}/regularidad${query.size ? `?${query}` : ''}`)
  }
  async setHospitalariaWorkshopRegularity(organizationId: string, payload: WorkshopRegularityRequest): Promise<WorkshopRegularitySnapshot> {
    if (this.useMocks) { this.assertMockGrandHospitalariaAccess('write'); const snapshot = mockRegularitySnapshot(organizationId, payload, 'hospitalaria'); this.mockHospitalaria.set(organizationId, snapshot); return snapshot }
    return this.postJson<WorkshopRegularitySnapshot>(`/api/hospitalaria/talleres/${encodeURIComponent(organizationId)}/regularidad`, payload)
  }

  async getSecretariatAvailability(fromUtc: string, toUtc: string): Promise<SpaceAvailabilityResponse> { if (this.useMocks) { const items = this.mockSpaces.map(space => ({ ...space, isAvailable: !this.mockBusySpaces.has(space.id) && !demoTempleBookings.some(b => b.spaceId === space.id && new Date(b.startsAtUtc) < new Date(toUtc) && new Date(b.endsAtUtc) > new Date(fromUtc)) })); return { fromUtc, toUtc, total: items.length, available: items.filter(x => x.isAvailable).length, items } } const query = new URLSearchParams({ fromUtc, toUtc }); return this.request<SpaceAvailabilityResponse>(`/api/gran-secretaria/espacios/disponibilidad?${query}`) }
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
  /** Reservas del período (qué Taller reservó qué espacio y cuándo). Solo Gran Secretaría; incluye las canceladas: filtrar por estado. */
  async getSecretariatReservations(fromUtc: string, toUtc: string): Promise<SpaceReservationDetail[]> {
    if (this.useMocks) {
      return demoTempleBookings
        .filter(b => new Date(b.startsAtUtc) < new Date(toUtc) && new Date(b.endsAtUtc) > new Date(fromUtc))
        .sort((a, b) => a.startsAtUtc.localeCompare(b.startsAtUtc))
        .map(b => ({ id: b.id, spaceId: b.spaceId, spaceName: b.spaceName, organizationId: b.organizationId, ceremonyRequestId: null, purpose: 'tenida', startsAtUtc: b.startsAtUtc, endsAtUtc: b.endsAtUtc, status: 'reserved' }))
    }
    const query = new URLSearchParams({ fromUtc, toUtc })
    return (await this.request<{ items: SpaceReservationDetail[] }>(`/api/gran-secretaria/reservas?${query}`)).items
  }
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

  /** Plancha de Autorización firmada: Gran Secretaría sube el PDF firmado (en vez de que el sistema lo genere). */
  async issueSignedSecretariatCeremonyAuthorization(ceremonyRequestId: string, file: File, spaceReservationId: string | null = null): Promise<SecretariatDocument> {
    if (file.size > 15 * 1024 * 1024) throw new Error('El PDF excede 15 MB.')
    if (this.useMocks) {
      const ceremony = this.mockCeremonies.find(item => item.id === ceremonyRequestId); if (!ceremony) throw new Error('La ceremonia indicada no existe.'); if (ceremony.formalAuthorizationIssued) throw new Error('La ceremonia ya cuenta con autorización formal vigente.')
      if (file.type !== 'application/pdf' && !file.name.toLowerCase().endsWith('.pdf')) throw new Error('El archivo no es un PDF válido.')
      ceremony.formalAuthorizationIssued = true
      const document: SecretariatDocument = { id: crypto.randomUUID(), documentType: 'plancha', planchaKind: 'ceremony_authorization', documentCode: `PLA-AUT-CER-DEMO-${String(this.mockDocuments.length + 1).padStart(3, '0')}`, title: `Plancha de Autorización de Ceremonia — ${ceremonyTypeLabel(ceremony.ceremonyType)}`, content: `Plancha de Autorización firmada cargada como PDF (${file.name}).`, organizationId: ceremony.organizationId, relatedCeremonyRequestId: ceremony.id, spaceReservationId, status: 'issued', issuedAtUtc: new Date().toISOString(), issuedBySubject: 'demo', hasFile: true, fileName: file.name }; this.mockDocuments.unshift(document); return document
    }
    const form = new FormData(); form.append('file', file); if (spaceReservationId) form.append('spaceReservationId', spaceReservationId)
    return this.request<SecretariatDocument>(`/api/gran-secretaria/ceremonias/${encodeURIComponent(ceremonyRequestId)}/autorizacion-firmada`, { method: 'POST', body: form })
  }
  /** Descarga el PDF firmado (Gran Secretaría y la Secretaría del Taller de la ceremonia). */
  async downloadSecretariatSignedDocument(documentId: string): Promise<Blob> {
    if (this.useMocks) return new Blob(['%PDF-1.4\n% Plancha de Autorización firmada (demostración)\n%%EOF'], { type: 'application/pdf' })
    const token = await this.getAccessToken?.(); if (!token) throw new Error('Debe ingresar para consultar la información institucional.')
    const response = await fetch(`${this.baseUrl}/api/gran-secretaria/documentos/${encodeURIComponent(documentId)}/archivo`, { credentials: 'omit', redirect: 'error', cache: 'no-store', headers: { Authorization: `Bearer ${token}` } })
    if (!response.ok) { if (response.status === 401) await this.onUnauthorized?.(); throw new PmgmApiHttpError(response.status, response.status === 403 ? 'Su cuenta no tiene permiso para descargar este documento.' : `La API respondió ${response.status} ${response.statusText}.`) }
    return response.blob()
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
      const a22 = c.decisions.find(x => x.decisionType === 'article_2_2_review'), d22 = c.decisions.find(x => x.decisionType === 'forced_withdrawal_declared')
      if (a22 || d22?.status === 'approved') requirements.push({ code: 'article_2_2_review', status: a22 && (d22?.status !== 'approved' || c.decisions.indexOf(a22) < c.decisions.indexOf(d22)) ? a22.status : 'observed', reason: 'Reintegro tras Retiro Forzoso (art. 2.2).' })
      requirements.unshift({ code: 'affiliation_request_letter', status: c.evidence.some(x => x.evidenceType === 'affiliation_request_letter' && x.reviewStatus === 'approved') ? 'approved' : 'rejected', reason: 'La carta de solicitud de afiliación o incorporación del Hermano es obligatoria; la sube la Secretaría del Taller como evidencia.' })
      requirements.unshift({ code: 'ceremony_request_form', status: c.evidence.some(x => x.evidenceType === 'ceremony_request_form' && x.reviewStatus === 'approved') ? 'approved' : 'rejected', reason: 'El Formulario de Solicitud de Ceremonias 2026 dirigido a la Gran Secretaría es obligatorio; lo sube la Secretaría del Taller como evidencia.' })
      return { caseId, status: 'observed', canProceedToCeremonyRequest: false, requirements, actions: { canManageLodge: capabilities.canManageLodgeSecretariat === true, canReviewSignature: capabilities.canManageGrandSecretariat, canReviewArticle23: capabilities.canValidateCeremonyInternalAffairs, canProvideGrandMasterDecision: demoProfileKey === 'grandMaster' || demoProfileKey === 'grandLodge' } }
    }
    return this.request<AdmissionProcedureResponse>(`/api/admisiones/expedientes/${encodeURIComponent(caseId)}/habilitacion-procedimiento`)
  }

  async recordAdmissionProcedure(caseId: string, action: AdmissionProcedureAction, payload: AdmissionProcedurePayload): Promise<AdmissionDecisionItem> {
    if (this.useMocks) {
      if (caseId !== this.withdrawalReviewDemo.id || this.withdrawalReviewDemo.status === 'resolved') throw new Error('Seleccione el expediente sintético abierto de demostración.')
      if (!payload.sourceReference.trim() && action !== 'comision-informacion/conclusion') throw new Error('Debe indicar la referencia institucional.')
      const types: Record<AdmissionProcedureAction, string> = { 'decisiones/presentacion-primer-grado':'lodge_first_degree_presentation', 'decisiones/tercer-grado':'lodge_third_degree_approval', 'decisiones/balotaje-primer-grado':'lodge_first_degree_ballot', 'comision-informacion':'information_commission_appointed', 'comision-informacion/conclusion':'information_commission_completed', 'declaracion-retiro-forzoso':'forced_withdrawal_declared', 'revision-articulo-2-2':'article_2_2_review', 'revision-articulo-2-3':'article_2_3_review', 'decisiones/indulto-gran-maestria':'grand_master_pardon', 'decisiones/reconocimiento-regularidad':'grand_master_regularity_recognition', 'decisiones/gran-maestria-aceptacion-especial':'grand_master_special_acceptance' }
      const vote = action === 'decisiones/tercer-grado' || action === 'decisiones/balotaje-primer-grado' ? (await import('../admissionVotes')).admissionVoteOutcome(action, payload) : null
      if (vote && !vote.valid) throw new Error('Conteos incoherentes.')
      const decision = { id: crypto.randomUUID(), admissionCaseId: caseId, decisionType: types[action], status: action === 'revision-articulo-2-2' ? ((await import('../forcedWithdrawalReinstatement')).demoReinstatementStatus(payload)): vote ? (vote.approved ? 'approved' : 'rejected') : payload.status ?? ((payload.completed === false || payload.approved === false || payload.hasForcedWithdrawal === false || payload.hasRayamiento || payload.hasTribunalForcedWithdrawal) ? 'rejected' : 'approved'), asOfDate: payload.asOfDate ?? payload.appointmentDate ?? chileCivilDate(), sourceReference: payload.sourceReference.trim(), notes: payload.notes ?? null, recordedBySubject: 'synthetic-demo', recordedAtUtc: new Date().toISOString() }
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

  // La demo de cargos de la Orden se carga solo al usarla (no engorda la carga inicial).
  private orderOffice<T>(path: string, init: RequestInit | undefined, demo: (d: import('./orderOfficeDemo').OrderOfficeDemo) => T): Promise<T> {
    if (!this.useMocks) return this.request<T>(`/api/orden/cargos${path}`, init)
    return import('./orderOfficeDemo').then(m => demo(m.sharedOrderOfficeDemo))
  }
  getOrderOfficeCatalog(): Promise<OrderOfficeCatalog> { return this.orderOffice('', undefined, d => d.catalog()) }
  async searchOrderOfficeMembers(q: string): Promise<OrderOfficeMember[]> {
    return this.useMocks ? this.orderOffice('', undefined, d => d.searchMembers(q)) : (await this.request<{ items: OrderOfficeMember[] }>(`/api/orden/cargos/hermanos?q=${encodeURIComponent(q)}`)).items
  }
  registerOrderOffice(p: Record<string, unknown>): Promise<OrderOffice> { return this.orderOffice('', { method: 'POST', body: JSON.stringify(p) }, d => d.register(p)) }
  updateOrderOffice(id: string, p: Record<string, unknown>): Promise<OrderOffice> { return this.orderOffice(`/${encodeURIComponent(id)}`, { method: 'PUT', body: JSON.stringify(p) }, d => d.update(id, p)) }
  closeOrderOffice(id: string, p: { endDate?: string | null; reason?: string | null } = {}): Promise<OrderOffice> { return this.orderOffice(`/${encodeURIComponent(id)}/cerrar`, { method: 'POST', body: JSON.stringify(p) }, d => d.close(id, p)) }

  /** Delegaciones y Delegados Regionales: cliente bajo demanda; en la demo trabaja en memoria. */
  delegations(): Promise<import('./delegations').DelegationsClient> { return import('./delegations').then(m => new m.DelegationsClient((p, i) => this.request(p, i), this.useMocks)) }
  /** Talleres a cargo del Delegado Regional (solo lectura): cliente bajo demanda; en la demo usa datos sintéticos. */
  advancementRules(): Promise<import('./advancementRules').AdvancementRulesClient> { return import('./advancementRules').then(m => new m.AdvancementRulesClient((p, i) => this.request(p, i), this.useMocks)) }
  delegatedWorkshops(): Promise<import('./delegatedWorkshops').DelegatedWorkshopsClient> { return import('./delegatedWorkshops').then(m => new m.DelegatedWorkshopsClient((p, i) => this.request(p, i), this.useMocks)) }

  // Museo de la Orden: la demo se carga solo al usarla; la API real filtra por el grado del Hermano.
  /** Biblioteca física (#1323): cliente bajo demanda; en la demo administra el perfil Bibliotecario. */
  physicalLibrary(): Promise<import('./physicalLibrary').PhysicalLibraryClient> { return import('./physicalLibrary').then(m => new m.PhysicalLibraryClient((p, i) => this.request(p, i), this.useMocks, () => this.demoAccessSubject === 'demo:librarian', () => this.demoAccessSubject, (p, i, a) => this.authorizedResponse(p, i, a))) }
  /** Encabezados editables de los módulos de conocimiento: cliente bajo demanda; en la demo edita quien tiene el perfil administrador de cada módulo. */
  moduleBanners(): Promise<import('./moduleBanners').ModuleBannersClient> {
    return import('./moduleBanners').then(m => new m.ModuleBannersClient((p, i, a) => this.authorizedResponse(p, i, a), this.useMocks, module => {
      const caps = getDemoProfile(this.demoAccessSubject.slice(5) as DemoProfileKey).capabilities
      // Igual que el servidor: ambas bibliotecas las edita el perfil Bibliotecario (no cualquiera con permiso de gestión).
      return module === 'museo' ? caps.canManageMuseum === true : module === 'comunicaciones' ? caps.canManageCommunications === true : module === 'documentos-oficiales' ? caps.canManageGrandArchive === true : this.demoAccessSubject === 'demo:librarian'
    }))
  }
  private async authorizedResponse(path: string, init: RequestInit = {}, accept = 'application/json'): Promise<Response> {
    const headers = new Headers(init.headers); headers.set('Accept', accept)
    const token = await this.getAccessToken?.(); if (!token) throw new Error('Debe ingresar para consultar la información institucional.'); headers.set('Authorization', `Bearer ${token}`)
    const response = await fetch(`${this.baseUrl}${path}`, { ...init, credentials: 'omit', redirect: 'error', cache: 'no-store', headers })
    if (!response.ok) {
      if (response.status === 401) await this.onUnauthorized?.()
      let message = ''
      try { const body = await response.clone().json() as { message?: string }; message = typeof body.message === 'string' ? body.message : '' } catch { /* sin cuerpo JSON */ }
      if (response.status === 403) message = 'Su cuenta no tiene permiso para realizar esta operación.'
      throw new PmgmApiHttpError(response.status, message || `La API respondió ${response.status} ${response.statusText}.`)
    }
    return response
  }
  orderNews(): Promise<import('./orderNews').OrderNewsClient> { return import('./orderNews').then(m => new m.OrderNewsClient((p, i, a) => this.authorizedResponse(p, i, a), this.useMocks, () => m.demoNewsRights(this.demoAccessSubject, getDemoProfile(this.demoAccessSubject.slice(5) as DemoProfileKey).capabilities.canManageCommunications === true))) }
  private museum<T>(path: string, init: RequestInit | undefined, demo: (d: import('./museumDemo').MuseumDemo) => T): Promise<T> {
    if (!this.useMocks) return this.request<T>(`/api/museo${path}`, init)
    return import('./museumDemo').then(m => demo(m.sharedMuseumDemo))
  }
  async getMuseumEntries(kind?: MuseumKind): Promise<MuseumEntry[]> { return (await this.museum<{ items: MuseumEntry[] }>(kind ? `?kind=${kind}` : '', undefined, d => ({ items: d.list(kind) }))).items }
  getMuseumEntry(id: string): Promise<MuseumEntry> { return this.museum(`/${encodeURIComponent(id)}`, undefined, d => d.get(id)) }
  getMuseumManagement(f: MuseumManagementFilter = {}): Promise<MuseumManagementPage> {
    const q = new URLSearchParams(); if (f.kind) q.set('tipo', f.kind); if (f.status) q.set('estado', f.status); if (f.degree) q.set('grado', String(f.degree)); if (f.q?.trim()) q.set('q', f.q.trim()); q.set('pagina', String(f.page ?? 1)); q.set('tamano', String(f.pageSize ?? 10))
    return this.museum(`/gestion?${q}`, undefined, d => d.manage(f))
  }
  createMuseumEntry(p: MuseumEntryInput): Promise<MuseumEntry> { return this.museum('', { method: 'POST', body: JSON.stringify(p) }, d => d.create(p)) }
  updateMuseumEntry(id: string, p: MuseumEntryInput): Promise<MuseumEntry> { return this.museum(`/${encodeURIComponent(id)}`, { method: 'PUT', body: JSON.stringify(p) }, d => d.update(id, p)) }
  async publishMuseumEntry(id: string, notify: boolean): Promise<MuseumEntry> { return (await this.museum<{ entry: MuseumEntry }>(`/${encodeURIComponent(id)}/publicar`, { method: 'POST', body: JSON.stringify({ notify }) }, d => ({ entry: d.publish(id, notify) }))).entry }
  unpublishMuseumEntry(id: string): Promise<MuseumEntry> { return this.museum(`/${encodeURIComponent(id)}/despublicar`, { method: 'POST' }, d => d.unpublish(id)) }
  async deleteMuseumEntry(id: string): Promise<void> { await this.museum(`/${encodeURIComponent(id)}`, { method: 'DELETE' }, d => d.remove(id)) }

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
const mockDepartmentReviewRequirements = [
  { code: 'treasury_review', name: 'Revisión de Gran Tesorería', department: 'Gran Tesorería' },
  { code: 'hospitalaria_review', name: 'Revisión de Gran Hospitalaria', department: 'Gran Hospitalaria' },
] as const
function withMockDepartmentReviews(item: CeremonyReviewQueueItem) {
  if (['authorized', 'completed', 'rejected'].includes(item.status)) return item
  for (const entry of mockDepartmentReviewRequirements)
    if (!item.eligibility.requirements.some(value => value.code === entry.code))
      item.eligibility.requirements.push({ code: entry.code, name: entry.name, status: 'observed', reason: `Falta la validación de ${entry.department}: debe revisar la solicitud y validarla antes de que Gran Secretaría la autorice.` })
  recomputeMockEligibility(item)
  return item
}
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

