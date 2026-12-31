import { LodgeCouncilApiProvider, useLodgeCouncilApi } from './LodgeCouncilApiContext'
import { useViewAccess } from './useViewAccess'
import { shouldReturnHomeForDeniedView, systemNavigationGate } from './systemNavigationGate'
import { restrictClient } from './api/dynamicViewAccess'
import { useTreasuryNavigationAccess } from './useTreasuryAccess'
import { useFinancialNavigationAccess } from './useFinancialNavigationAccess'
import { lazy, Suspense, useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { useCollapsibleNavGroups } from './navGroups'
import type { HelpAccess, HelpTarget } from './help/helpGuides'
import { guideSearchEntries } from './guideSearch'
import type { MySupportCorrection } from './api/userAccounts'
import type { WorkbenchItem } from './WorkbenchPage'
import DashboardPage from './DashboardPage'
import DemoProfileSwitcher from './DemoProfileSwitcher'
import GlobalSearch, { type SearchEntry } from './GlobalSearch'
import InstitutionalIcon, { type InstitutionalIconName } from './InstitutionalIcon'
import MobileTabBar, { type MobileTabId } from './MobileTabBar'
import PublishedCandidatePhoto from './PublishedCandidatePhoto'
import UserMenu from './UserMenu'
import { WorkspaceTabs } from './actionKit'
import TextSizeControl, { TextSizeMenu } from './TextSizeControl'
import { type BootstrapApiClient } from './api/bootstrapApi'
import { type CalendarApiClient } from './api/calendarApi'
import { type CandidateIntakeApiClient } from './api/candidateIntakeApi'
import { type DataQualityCaseApiClient } from './api/dataQualityCaseApi'
import { type DocumentApiClient } from './api/documentApi'
import { type GrandArchiveApiClient } from './api/grandArchiveApi'
import { type InternalAffairsApiClient } from './api/internalAffairsApi'
import { type LodgeApiClient } from './api/lodgeApi'
import { type MembershipApiClient } from './api/membershipApi'
import { type NotificationApiClient } from './api/notificationApi'
import { type LodgeInventoryApiClient } from './api/lodgeInventoryApi'
import { type OrganizationProfileApiClient } from './api/organizationProfileApi'
import { defaultPrivacyContactEmail, type CandidatePublication, type CandidatePortalResponse, type PmgmApiClient, type SessionProfile, type SystemInfo } from './api/pmgmApi'
import { type ReportingApiClient } from './api/reportingApi'
import { getDemoProfile, type DemoProfileKey } from './demoProfiles'
import { organizationDisplayName } from './displayFormat'
import { SupportViewBanner, useSupportViewAs } from './SupportViewBanner'
import { setSupportViewAs } from './api/supportViewAs'
import { SupportViewProfileMenu } from './SupportViewProfileMenu'
import { buildPendingTasks, isOperationalProfile, isSystemAdministrator, navigationBadges, totalPending, type PendingCounts, type PendingTarget, type PendingTaskFlags } from './rolePendingTasks'
import ViewErrorBoundary from './ViewErrorBoundary'

// Cada módulo se descarga recién cuando se abre (carga inicial más liviana).
const ReportsHub = lazy(() => import('./ReportsHub'))
const PrivacyPage = lazy(() => import('./PrivacyPage'))
const PlatformAccountPage = lazy(() => import('./PlatformAccountPage'))
const NewFeaturesCard = lazy(() => import('./NewFeaturesCard'))
const HelpCenterPage = lazy(() => import('./HelpCenterPage'))
const InventoryPage = lazy(() => import('./InventoryPage'))
const AdmissionsPage = lazy(() => import('./AdmissionsPage'))
const BootstrapPage = lazy(() => import('./BootstrapPage'))
const CalendarPage = lazy(() => import('./CalendarPage'))
const CandidateProfilePage = lazy(() => import('./CandidateProfilePage'))
const CandidateWorkshopIntakePage = lazy(() => import('./CandidateWorkshopIntakePage'))
const CandidateInterviewAssignmentsPage = lazy(() => import('./CandidateInterviewAssignmentsPage'))
const CeremoniesPage = lazy(() => import('./CeremoniesPage'))
const AdvancementRequestPanel = lazy(() => import('./AdvancementRequestPanel'))
const DataQualityCaseQueuePage = lazy(() => import('./DataQualityCaseQueuePage'))
const DocumentManagementPage = lazy(() => import('./DocumentManagementPage'))
const ExecutiveReportingPage = lazy(() => import('./ExecutiveReportingPage'))
const GrandArchivePage = lazy(() => import('./GrandArchivePage'))
const OfficialDocumentsPage = lazy(() => import('./OfficialDocumentsPage'))
const GrandSecretariatPage = lazy(() => import('./GrandSecretariatPage'))
const GrandTreasuryPage = lazy(() => import('./GrandTreasuryPage'))
const HospitalariaPage = lazy(() => import('./HospitalariaPage'))
const InternalAffairsDataQualityPage = lazy(() => import('./InternalAffairsDataQualityPage'))
const InternalAffairsMemberControlPage = lazy(() => import('./InternalAffairsMemberControlPage'))
const InitiationCircuitPage = lazy(() => import('./InitiationCircuitPage'))
const LibraryPage = lazy(() => import('./LibraryPage'))
const LodgeManagementPage = lazy(() => import('./LodgeManagementPage'))
const LodgeInstructionPage = lazy(() => import('./LodgeInstructionPage'))
const OrderInstructionReportPage = lazy(() => import('./OrderInstructionReportPage'))
const LodgeProfilePage = lazy(() => import('./LodgeProfilePage'))
const LodgeTreasuryPage = lazy(() => import('./LodgeTreasuryPage'))
const MemberDirectoryPage = lazy(() => import('./MemberDirectoryPage'))
const MemberPortalPage = lazy(() => import('./MemberPortalPage'))
const NotificationsPage = lazy(() => import('./NotificationsPage'))
const RegimenInteriorPage = lazy(() => import('./RegimenInteriorPage'))
const RegularityPage = lazy(() => import('./RegularityPage'))
const SystemConfigurationPage = lazy(() => import('./SystemConfigurationPage'))
const WorkbenchPage = lazy(() => import('./WorkbenchPage'))
const OrderOfficePage = lazy(() => import('./OrderOfficePage'))
const MuseumPage = lazy(() => import('./MuseumPage'))
const OrderNewsPage = lazy(() => import('./OrderNewsPage'))
const DelegatedWorkshopsPage = lazy(() => import('./DelegatedWorkshopsPage'))
const MasterCandidatesPage = lazy(() => import('./MasterCandidatesPage'))
const PhysicalLibraryPage = lazy(() => import('./PhysicalLibraryPage'))
const PhysicalLibraryMine = lazy(() => import('./PhysicalLibraryMine'))
const PhysicalLibraryDesk = lazy(() => import('./PhysicalLibraryDesk'))
const PhysicalLibraryReports = lazy(() => import('./PhysicalLibraryReports'))

type View = 'magazine' | 'bulletins' | 'orderNews' | 'delegatedWorkshops' | 'museum' | 'physicalLibrary' | 'physicalLibraryReports' | 'physicalLibraryDesk' | 'myBooks' | 'interviews' | 'admissions' | 'memberPortal' | 'memberPayments' | 'memberAttendance' | 'dashboard' | 'bootstrap' | 'system' | 'candidates' | 'candidateProfile' | 'initiationCircuit' | 'members' | 'lodgeProfile' | 'reporting' | 'memberControl' | 'dataQuality' | 'caseQueue' | 'calendar' | 'notifications' | 'ceremonies' | 'regimen' | 'reports' | 'treasury' | 'lodgeTreasury' | 'hospitalaria' | 'secretariat' | 'lodge' | 'lodgeInstruction' | 'orderInstructionReport' | 'library' | 'documents' | 'grandArchive' | 'officialDocuments' | 'workbench' | 'privacy' | 'platformAccount' | 'help' | 'orderOffices' | 'inventory'
type ExtendedCapabilities = SessionProfile['capabilities'] & { canBootstrapInstitutional?: boolean; canConfigureSystem?: boolean; canManageAccessProfiles?: boolean; canManageLodgeOperations?: boolean; canReadLodgeSecretariat?: boolean; canManageLodgeSecretariat?: boolean; canManageDocuments?: boolean; canReadLibrary?: boolean; canReadOfficialDocuments?: boolean; canPublishOfficialDocuments?: boolean; canManageGrandArchive?: boolean; canReadLodgeHospitalaria?: boolean; canManageLodgeHospitalaria?: boolean; canApproveLodgeExpenses?: boolean; canConfirmCeremonyAgreement?: boolean; canReadLodgeCouncilSummary?: boolean; canManageLodgeCouncilSummaryAccess?: boolean; canManageAnyWorkshopProfile?: boolean; canEditOrderOffices?: boolean }

interface AppProps {
  api: PmgmApiClient
  bootstrapApi: BootstrapApiClient
  lodgeApi: LodgeApiClient
  membershipApi: MembershipApiClient
  organizationProfileApi: OrganizationProfileApiClient
  reportingApi: ReportingApiClient
  internalAffairsApi: InternalAffairsApiClient
  dataQualityCaseApi: DataQualityCaseApiClient
  documentApi: DocumentApiClient
  grandArchiveApi: GrandArchiveApiClient
  calendarApi: CalendarApiClient
  notificationApi: NotificationApiClient
  lodgeInventoryApi: LodgeInventoryApiClient
  candidateIntakeApi: CandidateIntakeApiClient
  onLogout?: () => void
}

export default function App({ api: rawApi, bootstrapApi: rawBootstrapApi, lodgeApi: rawLodgeApi, membershipApi: rawMembershipApi, organizationProfileApi: rawOrganizationProfileApi, reportingApi: rawReportingApi, internalAffairsApi: rawInternalAffairsApi, dataQualityCaseApi: rawDataQualityCaseApi, documentApi: rawDocumentApi, grandArchiveApi: rawGrandArchiveApi, calendarApi: rawCalendarApi, notificationApi: rawNotificationApi, lodgeInventoryApi: rawLodgeInventoryApi, candidateIntakeApi: rawCandidateIntakeApi, onLogout }: AppProps) {
  const [view, setView] = useState<View>('dashboard')
  const [supportCorrections, setSupportCorrections] = useState<MySupportCorrection[]>([])
  const [menuOpen, setMenuOpen] = useState(false)
  const [memberQuery, setMemberQuery] = useState('')
  const [memberQueryRevision, setMemberQueryRevision] = useState(0)
  const [helpGuide, setHelpGuide] = useState<{ id: string | null; revision: number }>({ id: null, revision: 0 })
  const [sidebarCollapsed, setSidebarCollapsed] = useState(readSidebarPreference)
  const [pendingCounts, setPendingCounts] = useState<PendingCounts>({})
  const [unreadCount, setUnreadCount] = useState(0)
  const [portal, setPortal] = useState<CandidatePortalResponse | null>(null)
  const [privacyEmail, setPrivacyEmail] = useState(defaultPrivacyContactEmail)
  const [systemInfo, setSystemInfo] = useState<SystemInfo | null>(null)
  const [profile, setProfile] = useState<SessionProfile | null>(null)
  const [demoProfileKey, setDemoProfileKey] = useState<DemoProfileKey>('brother')
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)

  const viewAccess = useViewAccess(rawApi, demoProfileKey)
  const accessRef = useRef(viewAccess)
  accessRef.current = viewAccess
  const api = useMemo(() => restrictClient(rawApi, 'pmgmApi', rawApi, () => accessRef.current), [rawApi])
  useEffect(() => {
    if (view !== 'privacy') return
    let live = true
    void api.getMySupportCorrections().then(items => { if (live) setSupportCorrections(items) }).catch(() => { if (live) setSupportCorrections([]) })
    return () => { live = false }
  }, [view, api, api.demoAccessSubject])
  const bootstrapApi = useMemo(() => restrictClient(rawBootstrapApi, 'bootstrapApi', rawApi, () => accessRef.current), [rawBootstrapApi, rawApi])
  const lodgeApi = useMemo(() => restrictClient(rawLodgeApi, 'lodgeApi', rawApi, () => accessRef.current), [rawLodgeApi, rawApi])
  const membershipApi = useMemo(() => restrictClient(rawMembershipApi, 'membershipApi', rawApi, () => accessRef.current), [rawMembershipApi, rawApi])
  const organizationProfileApi = useMemo(() => restrictClient(rawOrganizationProfileApi, 'organizationProfileApi', rawApi, () => accessRef.current), [rawOrganizationProfileApi, rawApi])
  const reportingApi = useMemo(() => restrictClient(rawReportingApi, 'reportingApi', rawApi, () => accessRef.current), [rawReportingApi, rawApi])
  const internalAffairsApi = useMemo(() => restrictClient(rawInternalAffairsApi, 'internalAffairsApi', rawApi, () => accessRef.current), [rawInternalAffairsApi, rawApi])
  const dataQualityCaseApi = useMemo(() => restrictClient(rawDataQualityCaseApi, 'dataQualityCaseApi', rawApi, () => accessRef.current), [rawDataQualityCaseApi, rawApi])
  const documentApi = useMemo(() => restrictClient(rawDocumentApi, 'documentApi', rawApi, () => accessRef.current), [rawDocumentApi, rawApi])
  const grandArchiveApi = useMemo(() => restrictClient(rawGrandArchiveApi, 'grandArchiveApi', rawApi, () => accessRef.current), [rawGrandArchiveApi, rawApi])
  const calendarApi = useMemo(() => restrictClient(rawCalendarApi, 'calendarApi', rawApi, () => accessRef.current), [rawCalendarApi, rawApi])
  const lodgeInventoryApi = useMemo(() => restrictClient(rawLodgeInventoryApi, 'lodgeInventoryApi', rawApi, () => accessRef.current), [rawLodgeInventoryApi, rawApi])
  const notificationApi = useMemo(() => restrictClient(rawNotificationApi, 'notificationApi', rawApi, () => accessRef.current), [rawNotificationApi, rawApi])
  const candidateIntakeApi = useMemo(() => restrictClient(rawCandidateIntakeApi, 'candidateIntakeApi', rawApi, () => accessRef.current), [rawCandidateIntakeApi, rawApi])
  const rawCouncilApi = useLodgeCouncilApi()
  const councilApi = useMemo(() => restrictClient(rawCouncilApi, 'lodgeCouncilApi', rawApi, () => accessRef.current), [rawCouncilApi, rawApi])
  const canView = (code: string) => viewAccess?.views[code]?.includes('view') ?? false
  const viewCodes: Partial<Record<View,string>> = { memberPortal:'member', interviews:'member', memberPayments:'member', memberAttendance:'member', calendar:'calendar', notifications:'notifications', bootstrap:'system', system:'system', candidates:'candidates', candidateProfile:'candidateprofile', initiationCircuit:'initiationcircuit', admissions:'admissions', members:'members', lodge:'lodge', lodgeInstruction:'lodge', orderInstructionReport:'lodge', lodgeProfile:'lodgeprofile', reporting:'regimen', memberControl:'regimen', dataQuality:'regimen', caseQueue:'regimen', regimen:'regimen', ceremonies:'ceremonies', secretariat:'secretariat', library:'library', documents:'documentmanager', grandArchive:'grandarchive', inventory:'inventory' }
  const activeViewAllowed = !viewCodes[view] || canView(viewCodes[view]!)
  // Una lectura de permisos sin resultado no es una denegación. No expulsar de la vista por un refresh.
  useEffect(() => {
    if (shouldReturnHomeForDeniedView(view, Boolean(viewCodes[view]), viewAccess !== null, activeViewAllowed)) setView('dashboard')
  }, [view, viewAccess, activeViewAllowed])
  useEffect(() => { if (view !== 'privacy') return; let active = true; api.getPrivacyContact().then(contact => { if (active) setPrivacyEmail(contact.email) }).catch(() => undefined); return () => { active = false } }, [view, api])
  useEffect(() => {
    let active = true
    Promise.all([rawApi.getSystemInfo(), rawApi.getSessionProfile()])
      .then(([systemResponse, session]) => { if (!active) return; setSystemInfo(systemResponse); setProfile(session) })
      .catch((reason: unknown) => { if (active) setError(reason instanceof Error ? reason.message : 'No fue posible cargar la plataforma.') })
      .finally(() => { if (active) setLoading(false) })
    return () => { active = false }
  }, [rawApi])

  const canCandidates = canView('candidates')
  useEffect(() => {
    let active = true
    if (!canCandidates) { setPortal(null); return }
    candidateIntakeApi.getPublishedCandidates().then(response => { if(active)setPortal(response) }).catch(() => { if(active)setPortal(null) })
    return () => { active = false }
  }, [candidateIntakeApi, canCandidates, demoProfileKey])

  if (api.useMocks) rawNotificationApi.setMockProfile?.(demoProfileKey)
  const effectiveProfile = api.useMocks ? getDemoProfile(demoProfileKey) : profile
  const capabilities = effectiveProfile?.capabilities as ExtendedCapabilities | undefined
  const hasInstitutionalScope = effectiveProfile?.accessScope === 'organization' || effectiveProfile?.accessScope === 'order'
  const canMemberPortal = (effectiveProfile !== null) && canView('member')
  const canBootstrap = (capabilities?.canBootstrapInstitutional ?? false) && canView('system')
  const canConfigureSystem = (capabilities?.canConfigureSystem ?? canBootstrap) && canView('system')
  const systemGate = systemNavigationGate(view, viewAccess !== null, activeViewAllowed && (canConfigureSystem || canBootstrap))
  const canCalendar = (effectiveProfile !== null) && canView('calendar')
  const canNotifications = (effectiveProfile !== null) && canView('notifications')
  const canLodgeOperations = (capabilities?.canManageLodgeOperations ?? false) && canView('lodge')
  const canLodgeTreasury = capabilities?.canManageLodgeTreasury ?? false
  const canOpenLodgeTreasury=useTreasuryNavigationAccess(api,canLodgeTreasury||(capabilities?.canApproveLodgeExpenses??false)||(capabilities?.canReadLodgeTreasury??false),demoProfileKey)
  const isLodgeTreasurerWorkspace = canLodgeTreasury && !canLodgeOperations
  const canMembers = (hasInstitutionalScope && !isLodgeTreasurerWorkspace) && canView('members')
  const canManageWorkshopProfile = capabilities?.canManageAnyWorkshopProfile ?? false
  const canInventory = ((capabilities as { canReadLodgeInventory?: boolean } | undefined)?.canReadLodgeInventory ?? false) && canView('inventory')
  const canManageInventory = ((capabilities as { canManageLodgeInventory?: boolean } | undefined)?.canManageLodgeInventory ?? false) && canView('inventory')
  const canLodgeProfile = ((capabilities?.canReadLodgeCouncilSummary ?? false) || canManageWorkshopProfile || (capabilities?.canManageTreasuryRegularity ?? false)) && canView('lodgeprofile')
  const canManageLodgeSummaryAccess = capabilities?.canManageLodgeCouncilSummaryAccess ?? false
  useEffect(() => {
    if (window.location.hash === '#ficha-del-taller' && canLodgeProfile) setView('lodgeProfile')
  }, [canLodgeProfile])
  const canCeremonies = (capabilities?.canReviewCeremonies ?? false) && canView('ceremonies')
  const canRegimen = (capabilities?.canRunRegimenInteriorReports ?? false) && canView('regimen')
  const canReporting = canRegimen
  const canMemberControl = canRegimen
  const canDataQuality = canRegimen
  const canCaseQueue = canRegimen
  /* Vista previa PO 09-10-2026: Reportería, Control de miembros y Calidad de datos se reúnen en una sola opción «Informes». */
  const reportViews: View[] = ['reporting', 'memberControl', 'dataQuality', 'caseQueue']
  const useReportsHub = [canReporting, canMemberControl, canDataQuality || canCaseQueue].filter(Boolean).length >= 2
  const canTreasury = capabilities?.canManageTreasuryRegularity ?? false
  const canHospitalaria = capabilities?.canManageHospitalariaRegularity ?? false
  const canReadLodgeHospitalaria = capabilities?.canReadLodgeHospitalaria ?? false
  const canManageLodgeHospitalaria = capabilities?.canManageLodgeHospitalaria ?? false
  const canApproveLodgeExpenses = capabilities?.canApproveLodgeExpenses ?? false
  const financialNavigation = useFinancialNavigationAccess(api, { treasury: canTreasury, grandHospitalaria: canHospitalaria, lodgeHospitalaria: canReadLodgeHospitalaria }, demoProfileKey)
  const canOpenGrandTreasury = canTreasury && financialNavigation.treasury
  const canOpenGrandHospitalaria = canHospitalaria && financialNavigation.grandHospitalaria
  const canOpenLodgeHospitalaria = canReadLodgeHospitalaria && financialNavigation.lodgeHospitalaria
  const canHospitalariaWorkspace = canOpenGrandHospitalaria || canOpenLodgeHospitalaria
  const canSecretariat = (capabilities?.canManageGrandSecretariat ?? false) && canView('secretariat')
  // El Máster (superusuario de plataforma, `canBootstrapInstitutional`) registra, edita y asigna cargos de la Orden aunque su matriz de vistas no incluya Gran Secretaría (Sponsor, 31-12-2026).
  const canOrderOffices = (capabilities?.canEditOrderOffices ?? false) && (canView('secretariat') || !(capabilities?.canManageGrandSecretariat ?? false) || (capabilities?.canBootstrapInstitutional ?? false))
  const canOrderOfficesView = canOrderOffices || (capabilities?.canReadOrderOffices ?? false)
  const canLodge = canLodgeOperations
  const instructionGrades = useMemo(() => [
    ...(capabilities?.canManageApprenticeInstruction ? ['apprentice' as const] : []),
    ...(capabilities?.canManageFellowcraftInstruction ? ['fellowcraft' as const] : []),
    ...(capabilities?.canManageMasterInstruction ? ['master' as const] : []),
  ], [capabilities?.canManageApprenticeInstruction, capabilities?.canManageFellowcraftInstruction, capabilities?.canManageMasterInstruction])
  const canManageAnyInstruction = (instructionGrades.length > 0) && canView('lodge')
  const orderInstructionGrades = useMemo(() => [
    ...(capabilities?.canReadOrderApprenticeInstructions ? ['apprentice' as const] : []),
    ...(capabilities?.canReadOrderFellowcraftInstructions ? ['fellowcraft' as const] : []),
    ...(capabilities?.canReadOrderMasterInstructions ? ['master' as const] : []),
  ], [capabilities?.canReadOrderApprenticeInstructions, capabilities?.canReadOrderFellowcraftInstructions, capabilities?.canReadOrderMasterInstructions])
  const canReadOrderInstructions = (orderInstructionGrades.length > 0) && canView('lodge')
  const canReadAllOrderInstructions = capabilities?.canReadAllOrderInstructions ?? false
  const canReadLodgeSecretariat = (capabilities?.canReadLodgeSecretariat ?? false) && canView('lodge')
  const canManageLodgeSecretariat = (capabilities?.canManageLodgeSecretariat ?? false) && canView('lodge')
  const canEditOffices = (((capabilities as { canEditLodgeOffices?: boolean } | undefined)?.canEditLodgeOffices ?? false) && canView('lodge')) || canManageLodgeSecretariat
  const isPlatformMaster = capabilities?.canBootstrapInstitutional ?? false
  const canCandidateProfile = (canSecretariat || canLodge || isPlatformMaster) && canView('candidateprofile')
  const initiationEntry: View | null = canCandidates ? 'candidates' : canCandidateProfile ? 'candidateProfile' : canCeremonies && canView('initiationcircuit') ? 'initiationCircuit' : null
  const initiationViews: View[] = ['candidates', 'candidateProfile', 'initiationCircuit']
  const isInitiationView = initiationViews.includes(view)
  const canLibrary = (effectiveProfile !== null && (capabilities?.canReadLibrary ?? false)) && canView('library')
  // Perfil institucional que administra la Biblioteca: el Bibliotecario (todo) o Comunicaciones (revista y Boletín).
  const libraryEditorRole: 'librarian' | 'communications' | null = capabilities?.canManageLibrary ? 'librarian' : capabilities?.canManageCommunications ? 'communications' : null
  const canDocuments = (capabilities?.canManageDocuments ?? false) && canView('documentmanager')
  const canGrandArchive = (capabilities?.canManageGrandArchive ?? false) && canView('grandarchive')
  const canOfficialDocuments = effectiveProfile !== null && (capabilities?.canReadOfficialDocuments ?? false)
  const canDelegatedWorkshops = effectiveProfile !== null && (capabilities?.canViewDelegatedWorkshops ?? false)
  const canMuseum = effectiveProfile !== null && (capabilities?.canReadMuseum ?? false)
  const canMyBooks = canMemberPortal && canLibrary
  const canPhysicalReports = canLibrary && (capabilities?.canManagePhysicalLibrary ?? false)
  const canManageMuseum = capabilities?.canManageMuseum ?? false
  const canPublishOfficial = capabilities?.canPublishOfficialDocuments ?? false
  const isLodgeSecretaryWorkspace = canManageLodgeSecretariat && !canSecretariat
  const isGrandSecretaryWorkspace = canSecretariat
  /* PMGM-UX 06-10-2026 (opción B del PO): las autoridades de la Orden ven Gestión Logial como supervisión de Talleres, en solo lectura. */
  const isGrandSupervision = canLodge && !isLodgeSecretaryWorkspace && !canOpenLodgeTreasury && (canSecretariat || canTreasury || canHospitalaria || canRegimen || canMemberControl)
  const lodgeMenuLabel = isLodgeSecretaryWorkspace ? 'Secretaría' : isGrandSupervision ? 'Talleres (supervisión)' : 'Gestión Logial'
  const grandSecretariatViews: View[] = ['secretariat', 'candidateProfile', 'initiationCircuit', 'admissions', 'ceremonies', 'members', 'documents']
  const hasInstitutionalManagement = canMembers || canReporting || canMemberControl || canDataQuality || canCaseQueue || canCeremonies || canRegimen || canTreasury || canHospitalaria || canSecretariat || canGrandArchive || canManageAnyInstruction

  const pendingFlags: PendingTaskFlags = useMemo(() => ({ canApproveLodgeExpenses:canApproveLodgeExpenses&&canOpenLodgeTreasury, canLodgeTreasury:canLodgeTreasury&&canOpenLodgeTreasury, canSecretariat, canCeremonies, canLodge, canManageLodgeSecretariat, canConfigureSystem, canBootstrap }), [canApproveLodgeExpenses, canLodgeTreasury, canSecretariat, canCeremonies, canLodge, canManageLodgeSecretariat, canConfigureSystem, canBootstrap, canOpenLodgeTreasury])
  const operational = isOperationalProfile(pendingFlags)
  const navRef = useRef<HTMLElement>(null)
  useCollapsibleNavGroups(navRef, [view, effectiveProfile?.displayName, sidebarCollapsed, operational, canOpenLodgeTreasury])
  const pendingTasks = useMemo(() => buildPendingTasks(pendingFlags, pendingCounts), [pendingFlags, pendingCounts])
  const badges = useMemo(() => navigationBadges(pendingTasks), [pendingTasks])
  const pendingTotal = totalPending(pendingTasks)
  /* PO 10-10-2026: «Mi mesa de trabajo» — los perfiles con muchas opciones de gestión las ven agrupadas en tarjetas con íconos, en una sola opción del menú. */
  const workbenchCandidates: Array<WorkbenchItem & { show: boolean; views: View[] }> = [
    { group: 'Personas', icon: 'candidate', label: 'Insinuaciones e Iniciación', hint: 'Candidatos, revisión y circuito de iniciación', show: initiationEntry !== null, views: initiationViews, onOpen: () => initiationEntry && setView(initiationEntry) },
    { group: 'Personas', icon: 'member', label: 'Afiliación e incorporación', hint: 'Solicitudes de ingreso y traslado', show: (isLodgeSecretaryWorkspace || isGrandSecretaryWorkspace) && canView('admissions'), views: ['admissions'], onOpen: () => setView('admissions') },
    { group: 'Personas', icon: 'members', label: 'Fichas de miembros', hint: 'Buscar y consultar a los hermanos', show: (canMembers || isLodgeSecretaryWorkspace || isGrandSecretaryWorkspace) && canView('members'), views: ['members'], onOpen: () => setView('members') },
    { group: 'Ceremonias y régimen', icon: 'ceremony', label: 'Ceremonias', hint: 'Revisar y autorizar ceremonias', show: (canCeremonies || isGrandSecretaryWorkspace) && canView('ceremonies'), views: ['ceremonies'], onOpen: () => setView('ceremonies') },
    { group: 'Ceremonias y régimen', icon: 'shield', label: 'Régimen Interior', hint: 'Casos y procedimientos del régimen', show: canRegimen, views: ['regimen'], onOpen: () => setView('regimen') },
    { group: 'Ceremonias y régimen', icon: 'report', label: 'Informes', hint: 'Reportería, control de miembros y calidad de datos', show: useReportsHub, views: ['reports', ...reportViews], onOpen: () => setView('reports') },
    { group: 'Finanzas', icon: 'treasury', label: 'Gran Tesorería', hint: 'Cuotas, decretos y recaudación', show: canOpenGrandTreasury, views: ['treasury'], onOpen: () => setView('treasury') },
    { group: 'Finanzas', icon: 'hospitalaria', label: 'Gran Hospitalaria', hint: 'Rendiciones y reposición por fallecimiento', show: canOpenGrandHospitalaria, views: ['hospitalaria'], onOpen: () => setView('hospitalaria') },
    { group: 'Secretaría y Orden', icon: 'secretariat', label: 'Gran Secretaría', hint: 'Bandeja, Talleres y documentos', show: canSecretariat, views: ['secretariat'], onOpen: () => setView('secretariat') },
    { group: 'Secretaría y Orden', icon: 'archive', label: 'Gran Archivero', hint: 'Archivo de la Orden', show: canGrandArchive, views: ['grandArchive'], onOpen: () => setView('grandArchive') },
    { group: 'Docencia', icon: 'library', label: 'Docencia', hint: 'Instrucción por grado en todos los Talleres', show: canReadOrderInstructions, views: ['orderInstructionReport'], onOpen: () => setView('orderInstructionReport') },
  ]
  const workbenchItems = workbenchCandidates.filter(item => item.show).map(item => ({ ...item, badge: ({ 'Ceremonias': badges.ceremonies, 'Insinuaciones e Iniciación': badges.candidateProfile } as Record<string, number | undefined>)[item.label] }))
  const useWorkbench = workbenchItems.length >= 5
  const workbenchViews: View[] = ['workbench', ...(useWorkbench ? [...workbenchCandidates.flatMap(item => item.views), ...grandSecretariatViews] : [])]

  useEffect(() => {
    if (!effectiveProfile) return
    let active = true
    const today = new Date().toISOString().slice(0, 10)
    const firstOrganization = (canApproveLodgeExpenses || canLodgeTreasury || canLodge || canManageLodgeSecretariat)
      ? api.getOrganizationOptions().then(response => response.items[0]?.id ?? null)
      : Promise.resolve(null)
    Promise.allSettled([
      notificationApi.getMine({ unreadOnly: true, limit: 50 }),
      firstOrganization.then(id => id && (canApproveLodgeExpenses || canLodgeTreasury) ? api.getLodgeTreasuryExpenses(id, `${today.slice(0, 4)}-01-01`, today).then(response => response.items.filter(item => item.approvalStatus === 'pending_approval').length) : null),
      canSecretariat ? candidateIntakeApi.getGrandSecretariatQueue('pending_grand_secretariat').then(response => response.total) : Promise.resolve(null),
      canCeremonies ? api.getCeremonyReviewQueue().then(response => response.total) : Promise.resolve(null),
      canLodge && !canSecretariat ? candidateIntakeApi.getWorkshopQueue().then(response => response.total) : Promise.resolve(null),
      firstOrganization.then(id => id && (canLodge || canManageLodgeSecretariat) ? lodgeApi.getSecretariatTasks(id).then(response => response.items.filter(item => item.status === 'pending' || item.status === 'in_progress').length) : null),
    ]).then(([unread, expenses, secretariat, ceremonies, workshop, tasks]) => {
      if (!active) return
      const value = <T,>(result: PromiseSettledResult<T>) => (result.status === 'fulfilled' ? result.value : null)
      const unreadItems = value(unread)
      setUnreadCount(Array.isArray(unreadItems) ? unreadItems.filter(item => item.readAtUtc === null).length : 0)
      setPendingCounts({ expensesToApprove: value(expenses), secretariatReviews: value(secretariat), ceremonyReviews: value(ceremonies), workshopCandidates: value(workshop), secretariatTasks: value(tasks) })
    })
    return () => { active = false }
  }, [api, candidateIntakeApi, lodgeApi, notificationApi, effectiveProfile, canApproveLodgeExpenses, canLodgeTreasury, canSecretariat, canCeremonies, canLodge, canManageLodgeSecretariat])

  useEffect(() => {
    if ((view === 'lodgeTreasury' && !canOpenLodgeTreasury) || (view === 'treasury' && !canOpenGrandTreasury) || (view === 'hospitalaria' && !canHospitalariaWorkspace)) setView('dashboard')
  }, [view, canOpenLodgeTreasury, canOpenGrandTreasury, canHospitalariaWorkspace])
  useEffect(() => { setMenuOpen(false) }, [view])
  useEffect(() => {
    if (!menuOpen) return
    const onKey = (event: KeyboardEvent) => { if (event.key === 'Escape') setMenuOpen(false) }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [menuOpen])

  const openPendingTarget = useCallback((target: PendingTarget) => { setView(target) }, [])
  const openPendingInbox = () => {
    setView('dashboard')
    setMenuOpen(false)
    window.setTimeout(() => document.getElementById('mis-pendientes')?.scrollIntoView({ block: 'start', behavior: 'smooth' }), 60)
  }
  const activeTab: MobileTabId | null = view === 'dashboard' ? 'home' : view === 'calendar' ? 'calendar' : view === 'notifications' ? 'notifications' : (view === 'memberPortal' || view === 'memberPayments' || view === 'memberAttendance') && !operational ? 'second' : null

  /** «Designar entrevistadores» es un trámite del Taller (no personal): el Venerable Maestro lo ve junto a «Insinuaciones e Iniciación». */
  const designateInTramites = canManageLodgeSummaryAccess && !useWorkbench
  const toggleSidebar = () => setSidebarCollapsed(current => { const next = !current; writeSidebarPreference(next); return next })
  const openMembersSearch = (query: string) => { setMemberQuery(query); setMemberQueryRevision(revision => revision + 1); setView('members') }

  const supportViewEnabled = api.useMocks ? demoProfileKey === 'systemAdmin' || demoProfileKey === 'supportUser' : canConfigureSystem
  // «Mi cuenta de plataforma»: solo Máster y Superusuarios de soporte (en la demo, sus perfiles).
  const canPlatformAccount = api.useMocks ? demoProfileKey === 'systemAdmin' || demoProfileKey === 'supportUser' : profile?.canChangeOwnEmail === true
  const helpAccess: HelpAccess = {
    lodgeInstruction: canManageAnyInstruction, regionalDelegate: canDelegatedWorkshops, workshopProfile: canManageWorkshopProfile && canLodge,
    advancementRules: canConfigureSystem && (capabilities?.canManageAdvancementRules ?? false), everyone: true, member: canMemberPortal, calendar: canCalendar, notifications: canNotifications,
    lodgeSecretariat: isLodgeSecretaryWorkspace && canLodge, grandSecretariat: canSecretariat, systemAdmin: canConfigureSystem,
    supportView: supportViewEnabled, library: canLibrary, regimen: canRegimen,
    inventory: canInventory, orderOffices: canOrderOffices, orderOfficesRead: canOrderOfficesView && !canOrderOffices, museumManage: canMuseum && canManageMuseum, communicationsManage: canLibrary && (capabilities?.canManageCommunications ?? false), physicalLibraryManage: canPhysicalReports,
    lodgeTreasury: canOpenLodgeTreasury, lodgeHospitalaria: canOpenLodgeHospitalaria && !canOpenGrandHospitalaria,
    calendarPublish: canCalendar && (canSecretariat || (capabilities?.canManageCommunications ?? false) || canManageLodgeSecretariat),
  }
  const helpCanOpen = (target: HelpTarget): boolean => {
    switch (target) {
      case 'memberPortal': case 'memberPayments': case 'memberAttendance': return canMemberPortal
      case 'calendar': return canCalendar
      case 'notifications': return canNotifications
      case 'lodge': return canLodge
      case 'secretariat': return canSecretariat
      case 'system': return canConfigureSystem
      case 'platformAccount': return canPlatformAccount
      case 'library': case 'physicalLibrary': case 'magazine': case 'bulletins': case 'orderNews': return canLibrary
      case 'physicalLibraryReports': case 'physicalLibraryDesk': return canPhysicalReports
      case 'myBooks': return canMyBooks
      case 'lodgeInstruction': return canManageAnyInstruction
      case 'regimen': return canRegimen
      case 'inventory': return canInventory
      case 'museum': return canMuseum
      case 'delegatedWorkshops': return canDelegatedWorkshops
      case 'lodgeTreasury': return canOpenLodgeTreasury
      case 'hospitalaria': return canHospitalariaWorkspace
      case 'candidates': return initiationEntry !== null
      default: return true
    }
  }

  /** PMGM-UX-003 · Catálogo para la búsqueda global: solo módulos que el perfil puede abrir. */
  const searchEntries: SearchEntry[] = useMemo(() => {
    const entry = (allowed: boolean, id: View, label: string, section: string, icon: InstitutionalIconName, keywords = ''): SearchEntry[] => allowed ? [{ id, label, section, icon, keywords, onSelect: () => setView(id) }] : []
    return [
      ...entry(true, 'dashboard', 'Inicio', 'General', 'home', 'pendientes resumen'),
      ...entry(canMemberPortal, 'memberPortal', 'Mi ficha', 'Portal del Hermano', 'member', 'perfil datos personales mis datos'),
      ...entry(canMemberPortal, 'interviews', canManageLodgeSummaryAccess ? 'Designar entrevistadores' : 'Mis entrevistas', 'Mi Taller', 'candidate', 'designar maestros entrevistas insinuados informes'),
      ...entry(canMemberPortal, 'memberPayments', 'Mis pagos', 'Portal del Hermano', 'treasury', 'cuotas tesoreria estado de cuenta hospitalaria'),
      ...entry(canMemberPortal, 'memberAttendance', 'Mis asistencias', 'Portal del Hermano', 'calendar', 'asistencia tenidas instruccion justificada'),
      ...entry(true, 'help', 'Ayuda', 'General', 'help', 'ayuda guia como se hace paso a paso manual instrucciones'),
      ...entry(true, 'privacy', 'Privacidad y mis datos', 'Portal del Hermano', 'shield', 'ley 21.719 derechos datos personales politica proteccion'),
      ...entry(canCalendar, 'calendar', 'Agenda', 'Portal del Hermano', 'calendar', 'agenda tenidas eventos'),
      ...entry(canNotifications, 'notifications', 'Avisos', 'Portal del Hermano', 'bell', 'avisos alertas'),
      ...entry(canConfigureSystem, 'system', 'Parámetros del sistema', 'Sistema', 'settings', 'configuracion plazos reglas'),
      ...entry(canPlatformAccount, 'platformAccount', 'Mi cuenta de plataforma', 'Sistema', 'member', 'mi cuenta nombre correo celular telefono master superusuario soporte datos propios'),
      ...entry(canBootstrap && !canConfigureSystem, 'bootstrap', 'Configuración inicial', 'Sistema', 'settings', 'carga institucional'),
      ...entry(initiationEntry !== null, initiationEntry ?? 'candidates', 'Insinuaciones e Iniciación', 'Procesos', 'candidate', `insinuados publicados publicacion${canCandidateProfile ? ' carga revision insinuacion expediente' : ''}${canCandidateProfile || canCeremonies ? ' circuito iniciacion entrevistas balotaje plancha' : ''}`),
      ...entry(canMembers, 'members', 'Fichas de miembros', 'Gestión institucional', 'members', 'hermanos cuadro'),
      ...entry(canReporting, 'reporting', 'Reportería Ejecutiva', 'Gestión institucional', 'report', 'reportes'),
      ...entry(canMemberControl, 'memberControl', 'Control de miembros', 'Gestión institucional', 'memberControl'),
      ...entry(canDataQuality, 'dataQuality', 'Calidad de datos', 'Gestión institucional', 'dataQuality'),
      ...entry(canCaseQueue && !canDataQuality, 'caseQueue', 'Cola de corroboración', 'Gestión institucional', 'check'),
      ...entry(canCeremonies, 'ceremonies', 'Ceremonias', 'Gestión institucional', 'ceremony', 'autorizaciones'),
      ...entry(canRegimen, 'regimen', 'Régimen Interior', 'Gestión institucional', 'shield'),
      ...entry(canOpenGrandTreasury, 'treasury', 'Gran Tesorería', 'Gestión institucional', 'treasury', 'cuotas pagos'),
      ...entry(canHospitalariaWorkspace, 'hospitalaria', canOpenGrandHospitalaria ? 'Gran Hospitalaria' : 'Hospitalaria del Taller', canOpenGrandHospitalaria ? 'Gestión institucional' : 'Taller', 'hospitalaria'),
      ...entry(canSecretariat, 'secretariat', 'Gran Secretaría', 'Gestión institucional', 'secretariat', 'planchas templos salas'),
      ...entry(canGrandArchive, 'grandArchive', 'Gran Archivero', 'Gestión institucional', 'archive', 'archivo'),
      ...entry(canReadOrderInstructions, 'orderInstructionReport', 'Docencia', 'Docencia', 'library', 'instruccion grado talleres'),
      ...entry(canDelegatedWorkshops, 'delegatedWorkshops', 'Talleres a mi cargo', 'Delegación', 'lodge', 'delegado regional delegacion talleres supervisar hermanos cargos asistencia docencia'),
      ...entry(canLodgeProfile && !canLodge, 'lodgeProfile', 'Ficha del Taller', 'Taller', 'lodge'),
      ...entry(canLodge, 'lodge', lodgeMenuLabel, 'Taller', 'lodge', 'tenidas actas asistencia'),
      ...entry(canManageAnyInstruction, 'lodgeInstruction', 'Docencia del Taller', 'Taller', 'library', 'instruccion'),
      ...entry(canOpenLodgeTreasury, 'lodgeTreasury', 'Tesorería', 'Taller', 'treasury', 'egresos cuotas recibos'),
      ...entry(canInventory, 'inventory', 'Inventario del Taller', 'Taller', 'archive', 'bienes altas bajas maestro de ceremonias'),
      ...entry(canLibrary, 'magazine', 'Revista Corporativa', 'Comunicaciones', 'documents', 'revista horizonte masonico comunicaciones'),
      ...entry(canLibrary, 'bulletins', 'Boletines', 'Comunicaciones', 'documents', 'boletin mensual actividades comunicaciones'),
      ...entry(canLibrary, 'orderNews', 'Novedades', 'Comunicaciones', 'mail', 'noticias comunicaciones orden'),
      ...entry(canLibrary, 'library', 'Biblioteca Virtual', 'Conocimiento', 'library', 'libros planchas'),
      ...entry(canLibrary, 'physicalLibrary', 'Biblioteca física', 'Conocimiento', 'library', 'libros papel estante ubicacion prestamo'),
      ...entry(canMyBooks, 'myBooks', 'Mis libros', 'Portal del Hermano', 'library', 'libros prestados pedidos devolver renovar biblioteca fisica'),
      ...entry(canPhysicalReports, 'physicalLibraryDesk', 'Mesa de préstamos', 'Conocimiento', 'tasks', 'prestar devolver renovar pedidos parametros libros'),
      ...entry(canPhysicalReports, 'physicalLibraryReports', 'Reportes de libros', 'Conocimiento', 'report', 'inventario libros nuevos bajas'),
      ...entry(canMuseum, 'museum', 'Museo', 'Conocimiento', 'archive', 'historia del museo personas destacadas personajes biografias linea de tiempo noticias museo masonico'),
      ...entry(canOfficialDocuments, 'officialDocuments', 'Documentos oficiales', 'Conocimiento', 'archive', 'decretos comunicados reglamentos resoluciones'),
      ...entry(canDocuments, 'documents', 'Gestor Documental', 'Conocimiento', 'documents', 'pdf archivos'),
    ]
  }, [initiationEntry, viewAccess, canPhysicalReports, canMyBooks, canMemberPortal, canCalendar, canNotifications, canConfigureSystem, canBootstrap, canCandidateProfile, canSecretariat, canCeremonies, canMembers, canReporting, canMemberControl, canDataQuality, canCaseQueue, canRegimen, canTreasury, canHospitalariaWorkspace, canHospitalaria, canGrandArchive, canReadOrderInstructions, canLodgeProfile, canLodge, isLodgeSecretaryWorkspace, canManageAnyInstruction, canLodgeTreasury, canManageLodgeSummaryAccess, canApproveLodgeExpenses, canLibrary, canOfficialDocuments, canDocuments, canOpenLodgeTreasury, canOpenGrandTreasury, canOpenGrandHospitalaria])

  // Buscador de funciones: las guías paso a paso que esta persona puede usar (según su cargo) también salen en el buscador de arriba.
  const guideEntries = guideSearchEntries(helpAccess, guideId => { setHelpGuide(current => ({ id: guideId, revision: current.revision + 1 })); setView('help'); setMenuOpen(false) })

  const changeDemoProfile = (next: DemoProfileKey) => {
    api.demoAccessSubject=`demo:${next}`
    setDemoProfileKey(next)
    setPendingCounts({})
    setView('dashboard')
  }

  // «Ver como» (#574): en la demostración cambia el perfil; en producción el servidor ya responde como el objetivo.
  const supportView = useSupportViewAs()
  const supportDemoProfile = supportView?.demoProfile as DemoProfileKey | undefined
  useEffect(() => { if (api.useMocks && supportDemoProfile) changeDemoProfile(supportDemoProfile) }, [supportDemoProfile])
  const exitSupportView = useCallback(() => {
    const session = supportView
    setSupportViewAs(null)
    if (api.useMocks) { changeDemoProfile('systemAdmin'); return }
    void (session ? rawApi.endSupportView(session.sessionId) : Promise.resolve()).catch(() => undefined).finally(() => window.location.reload())
  }, [supportView, api, rawApi])

  const openNotificationAction = (actionUrl: string) => {
    const path = actionUrl.split(/[?#]/, 1)[0]
    if (path === '/initiation-circuit') return setView('initiationCircuit')
    if (path === '/candidates') return setView('candidates')
    if (path === '/interviews' && canMemberPortal) return setView('interviews')
    if (path === '/calendar' && canCalendar) return setView('calendar')
    if (path === '/ceremonies' && canCeremonies) return setView('ceremonies')
    if (path === '/lodge' && canLodge) return setView('lodge')
    if (path === '/documents' && canDocuments) return setView('documents')
    if (path === '/novedades' && canLibrary) return setView('orderNews')
    if (path === '/museo' && canMuseum) return setView('museum')
    if (path === '/my-books' && canMyBooks) return setView('myBooks')
    if (path === '/official-documents' && canOfficialDocuments) return setView('officialDocuments')
  }

  const versionLabel = api.useMocks ? `UI QA v0.${import.meta.env.VITE_SHOWCASE_BUILD || '192'}` : `API v${systemInfo?.version ?? '—'}`
  return <LodgeCouncilApiProvider api={councilApi}><div className="app-shell">
    <SupportViewBanner onExit={exitSupportView} />
    {api.useMocks && <div className="demo-strip" role="region" aria-label="Controles de la demostración"><span className="demo-badge">QA demostración</span><DemoProfileSwitcher value={demoProfileKey} onChange={changeDemoProfile} /><span className="demo-version">{versionLabel}</span></div>}
    <header className="topbar">
      <button className="brand" type="button" onClick={() => setView('dashboard')} aria-label="Proyecto Centenario — Gran Logia Mixta de Chile; ir a Inicio"><span className="brand-mark brand-mark-reduced"><img className="brand-logo" src={`${import.meta.env.BASE_URL}brand/logo-glmch-reducido-v2-azul.svg`} alt="Gran Logia Mixta de Chile" /></span><span><strong>Proyecto Centenario</strong></span></button>
      <span className="product-motto">Camino al centenario 1929-2029</span>
      <div className="topbar-meta"><SupportViewProfileMenu api={rawApi} enabled={supportViewEnabled} onExit={exitSupportView} />{effectiveProfile && <GlobalSearch entries={[...searchEntries, ...guideEntries]} onSearchMembers={canMembers ? openMembersSearch : undefined} />}{effectiveProfile && <span className="environment-badge role-chip">{effectiveProfile.displayName}</span>}{effectiveProfile && <TextSizeMenu />}{effectiveProfile && <button className={view === 'help' ? 'topbar-help is-active' : 'topbar-help'} type="button" aria-label="Abrir la ayuda" title="Ayuda" onClick={() => { setHelpGuide(current => ({ id: null, revision: current.revision + 1 })); setView('help'); setMenuOpen(false) }}><InstitutionalIcon name="help" size={18} /><span className="topbar-help-label">Ayuda</span></button>}{canNotifications && <button className="topbar-icon-button" type="button" aria-label="Abrir notificaciones" title="Notificaciones" data-badge={unreadCount > 0 ? (unreadCount > 99 ? '99+' : String(unreadCount)) : undefined} onClick={() => setView('notifications')}><InstitutionalIcon name="bell" size={18} /></button>}{effectiveProfile ? <UserMenu displayName={effectiveProfile.displayName} versionLabel={versionLabel} onOpenProfile={canMemberPortal ? () => setView('memberPortal') : undefined} onLogout={onLogout} /> : onLogout && <button type="button" onClick={onLogout}>Cerrar sesión</button>}</div>
    </header>
    <div className={sidebarCollapsed ? 'workspace is-sidebar-collapsed' : 'workspace'}>
      <nav ref={navRef} className={menuOpen ? 'sidebar is-open' : 'sidebar'} id="navegacion-principal" aria-label="Navegación principal" onClick={event => { if ((event.target as HTMLElement).closest('button')) setMenuOpen(false) }}>
        <button className="sidebar-collapse" type="button" aria-pressed={sidebarCollapsed} aria-label={sidebarCollapsed ? 'Expandir menú lateral' : 'Contraer menú lateral'} title={sidebarCollapsed ? 'Expandir menú' : 'Contraer menú'} onClick={toggleSidebar}><InstitutionalIcon name={sidebarCollapsed ? 'sidebarExpand' : 'sidebarCollapse'} size={18} /><span>{sidebarCollapsed ? 'Expandir' : 'Contraer menú'}</span></button>
        <button className={view === 'dashboard' ? 'nav-item active' : 'nav-item'} type="button" title="Inicio" data-in-tabbar="true" onClick={() => setView('dashboard')}><NavIcon name="home" /> <span className="nav-text" data-hint={navHint('Inicio')}>Inicio</span></button>
        <div className="nav-section" data-in-tabbar={operational ? undefined : 'true'}>Mi espacio</div>
        {!designateInTramites && <ModuleAccess icon="candidate" label={canManageLodgeSummaryAccess ? 'Designar entrevistadores' : 'Mis entrevistas'} allowed={canMemberPortal} active={view === 'interviews'} onOpen={canMemberPortal ? () => setView('interviews') : undefined} />}
        <ModuleAccess icon="member" label="Mi ficha" inTabbar={!operational} allowed={canMemberPortal} active={view === 'memberPortal'} onOpen={canMemberPortal ? () => setView('memberPortal') : undefined} />
        <ModuleAccess icon="treasury" label="Mis pagos" allowed={canMemberPortal} active={view === 'memberPayments'} onOpen={canMemberPortal ? () => setView('memberPayments') : undefined} />
        <ModuleAccess icon="calendar" label="Mis asistencias" allowed={canMemberPortal} active={view === 'memberAttendance'} onOpen={canMemberPortal ? () => setView('memberAttendance') : undefined} />
        <ModuleAccess icon="library" label="Mis libros" allowed={canMyBooks} active={view === 'myBooks'} onOpen={canMyBooks ? () => setView('myBooks') : undefined} />
        <ModuleAccess icon="shield" label="Privacidad y mis datos" allowed active={view === 'privacy'} onOpen={() => setView('privacy')} />
        <ModuleAccess icon="calendar" label="Agenda" inTabbar allowed={canCalendar} active={view === 'calendar'} onOpen={canCalendar ? () => setView('calendar') : undefined} />
        <ModuleAccess icon="bell" label="Avisos" inTabbar badge={unreadCount} allowed={canNotifications} active={view === 'notifications'} onOpen={canNotifications ? () => setView('notifications') : undefined} />
        {(canBootstrap||canConfigureSystem) && <><div className="nav-section">Sistema</div><ModuleAccess icon="settings" label={canConfigureSystem ? 'Parámetros del sistema' : 'Configuración inicial'} allowed active={view === 'system' || view === 'bootstrap'} onOpen={() => setView(canConfigureSystem ? 'system' : 'bootstrap')} /></>}
        {canPlatformAccount && !(canBootstrap||canConfigureSystem) && <div className="nav-section">Sistema</div>}
        {canPlatformAccount && <ModuleAccess icon="member" label="Mi cuenta de plataforma" allowed active={view === 'platformAccount'} onOpen={() => setView('platformAccount')} />}
        {useWorkbench && <><div className="nav-section">Gestión</div><ModuleAccess icon="tasks" label="Mi mesa de trabajo" allowed active={workbenchViews.includes(view)} onOpen={() => setView('workbench')} /></>}
        {!useWorkbench && <div className="nav-section">Trámites</div>}
        {!useWorkbench && <ModuleAccess icon="candidate" label="Insinuaciones e Iniciación" allowed={initiationEntry !== null} active={isInitiationView} onOpen={initiationEntry ? () => setView(initiationEntry) : undefined} />}
        {designateInTramites && <ModuleAccess icon="candidate" label="Designar entrevistadores" allowed={canMemberPortal} active={view === 'interviews'} onOpen={canMemberPortal ? () => setView('interviews') : undefined} />}
            {!useWorkbench && (isLodgeSecretaryWorkspace || isGrandSecretaryWorkspace) && canView('admissions') && <ModuleAccess icon="member" label="Afiliación e incorporación" allowed active={view === 'admissions'} onOpen={() => setView('admissions')} />}
        {hasInstitutionalManagement && !useWorkbench && <>
          <div className="nav-section">Gestión y consultas</div>
          <ModuleAccess icon="members" label="Fichas de miembros" allowed={(canMembers || isLodgeSecretaryWorkspace || isGrandSecretaryWorkspace) && canView('members')} active={view === 'members'} onOpen={canMembers || isLodgeSecretaryWorkspace || isGrandSecretaryWorkspace ? () => setView('members') : undefined} />
          {useReportsHub
            ? <ModuleAccess icon="report" label="Informes" allowed active={view === 'reports' || reportViews.includes(view)} onOpen={() => setView('reports')} />
            : <>
            <ModuleAccess icon="report" label="Reportería Ejecutiva" allowed={canReporting} active={view === 'reporting'} onOpen={canReporting ? () => setView('reporting') : undefined} />
            <ModuleAccess icon="memberControl" label="Control de miembros" allowed={canMemberControl} active={view === 'memberControl'} onOpen={canMemberControl ? () => setView('memberControl') : undefined} />
            <ModuleAccess icon="dataQuality" label={canDataQuality ? 'Calidad de datos' : 'Cola de corroboración'} allowed={canDataQuality || canCaseQueue} active={view === 'dataQuality' || view === 'caseQueue'} onOpen={() => setView(canDataQuality ? 'dataQuality' : 'caseQueue')} />
            </>}
          <ModuleAccess icon="ceremony" label="Ceremonias" badge={badges.ceremonies} allowed={(canCeremonies || isGrandSecretaryWorkspace) && canView('ceremonies')} active={view === 'ceremonies'} onOpen={canCeremonies || isGrandSecretaryWorkspace ? () => setView('ceremonies') : undefined} />
          <ModuleAccess icon="shield" label="Régimen Interior" allowed={canRegimen} active={view === 'regimen'} onOpen={canRegimen ? () => setView('regimen') : undefined} />
          <ModuleAccess icon="treasury" label="Gran Tesorería" allowed={canOpenGrandTreasury} active={view === 'treasury'} onOpen={canOpenGrandTreasury ? () => setView('treasury') : undefined} />
          <ModuleAccess icon="hospitalaria" label="Gran Hospitalaria" allowed={canOpenGrandHospitalaria} active={view === 'hospitalaria'} onOpen={canOpenGrandHospitalaria ? () => setView('hospitalaria') : undefined} />
          <ModuleAccess icon="secretariat" label="Gran Secretaría" allowed={canSecretariat} active={!isInitiationView && (isGrandSecretaryWorkspace ? grandSecretariatViews.includes(view) : view === 'secretariat')} onOpen={canSecretariat ? () => setView('secretariat') : undefined} />
          {canOrderOfficesView && <ModuleAccess icon="members" label="Cargos de la Orden" allowed active={view === 'orderOffices'} onOpen={() => setView('orderOffices')} />}
          <ModuleAccess icon="archive" label="Gran Archivero" allowed={canGrandArchive} active={view === 'grandArchive'} onOpen={canGrandArchive ? () => setView('grandArchive') : undefined} />
        </>}
        {canOrderOfficesView && (!hasInstitutionalManagement || useWorkbench) && <><div className="nav-section">La Orden</div><ModuleAccess icon="members" label="Cargos de la Orden" allowed active={view === 'orderOffices'} onOpen={() => setView('orderOffices')} /></>}
        {!useWorkbench && canReadOrderInstructions && <div className="nav-section">Docencia</div>}
        {!useWorkbench && <ModuleAccess icon="library" label="Docencia" allowed={canReadOrderInstructions} active={view === 'orderInstructionReport'} onOpen={canReadOrderInstructions ? () => setView('orderInstructionReport') : undefined} />}
        {canDelegatedWorkshops && <><div className="nav-section">Delegación</div><ModuleAccess icon="lodge" label="Talleres a mi cargo" allowed active={view === 'delegatedWorkshops'} onOpen={() => setView('delegatedWorkshops')} /></>}
        {(canLodgeProfile || canLodge || canInventory || canLodgeTreasury || canApproveLodgeExpenses || canReadLodgeHospitalaria || canManageAnyInstruction) && <>
          <div className="nav-section">Mi Taller</div>
          <ModuleAccess icon="lodge" label="Ficha del Taller" allowed={canLodgeProfile && !canLodge} active={view === 'lodgeProfile'} onOpen={canLodgeProfile ? () => setView('lodgeProfile') : undefined} />
          {isLodgeSecretaryWorkspace ? <ModuleAccess icon="secretariat" label="Secretaría del Taller" badge={badges.lodge} allowed active={view === 'lodge' || view === 'lodgeProfile'} onOpen={() => setView('lodge')} /> : <ModuleAccess icon="lodge" label={lodgeMenuLabel} badge={badges.lodge} allowed={canLodge} active={view === 'lodge' || view === 'lodgeProfile'} onOpen={canLodge ? () => setView('lodge') : undefined} />}
          {!isLodgeSecretaryWorkspace && <ModuleAccess icon="library" label="Docencia del Taller" allowed={canManageAnyInstruction} active={view === 'lodgeInstruction'} onOpen={canManageAnyInstruction ? () => setView('lodgeInstruction') : undefined} />}
          <ModuleAccess icon="archive" label="Inventario del Taller" allowed={canInventory} active={view === 'inventory'} onOpen={canInventory ? () => setView('inventory') : undefined} />
          <ModuleAccess icon="treasury" label="Tesorería del Taller" badge={badges.lodgeTreasury} allowed={canOpenLodgeTreasury} active={view === 'lodgeTreasury'} onOpen={canOpenLodgeTreasury ? () => setView('lodgeTreasury') : undefined} />
          {canOpenLodgeHospitalaria && !canOpenGrandHospitalaria && <ModuleAccess icon="hospitalaria" label="Hospitalaria del Taller" allowed active={view === 'hospitalaria'} onOpen={() => setView('hospitalaria')} />}
        </>}
        {canLibrary && <>
          <div className="nav-section">Comunicaciones</div>
          <ModuleAccess icon="documents" label="Revista Corporativa" allowed active={view === 'magazine'} onOpen={() => setView('magazine')} />
          <ModuleAccess icon="documents" label="Boletines" allowed active={view === 'bulletins'} onOpen={() => setView('bulletins')} />
          <ModuleAccess icon="mail" label="Novedades" allowed active={view === 'orderNews'} onOpen={() => setView('orderNews')} />
        </>}
        {(canLibrary || canDocuments || canOfficialDocuments || canMuseum) && <>
          <div className="nav-section">Biblioteca y documentos</div>
          <ModuleAccess icon="library" label="Biblioteca Virtual" allowed={canLibrary} active={view === 'library'} onOpen={canLibrary ? () => setView('library') : undefined} />
          <ModuleAccess icon="library" label="Biblioteca física" allowed={canLibrary} active={view === 'physicalLibrary'} onOpen={canLibrary ? () => setView('physicalLibrary') : undefined} />
          {canPhysicalReports && <ModuleAccess icon="tasks" label="Mesa de préstamos" allowed active={view === 'physicalLibraryDesk'} onOpen={() => setView('physicalLibraryDesk')} />}
          {canPhysicalReports && <ModuleAccess icon="report" label="Reportes de libros" allowed active={view === 'physicalLibraryReports'} onOpen={() => setView('physicalLibraryReports')} />}
          <ModuleAccess icon="archive" label="Museo" allowed={canMuseum} active={view === 'museum'} onOpen={canMuseum ? () => setView('museum') : undefined} />
          <ModuleAccess icon="archive" label="Documentos oficiales" allowed={canOfficialDocuments} active={view === 'officialDocuments'} onOpen={canOfficialDocuments ? () => setView('officialDocuments') : undefined} />
          <ModuleAccess icon="documents" label="Gestor Documental" allowed={(canDocuments || isLodgeSecretaryWorkspace || isGrandSecretaryWorkspace) && canView('documentmanager')} active={view === 'documents'} onOpen={canDocuments || isLodgeSecretaryWorkspace || isGrandSecretaryWorkspace ? () => setView('documents') : undefined} />
        </>}
        <TextSizeControl className="in-sidebar" />
      </nav>
      <main className="content" id="contenido-principal">
        {effectiveProfile?.accessScope === 'retired_workshop' && <p className="panel" role="status"><strong>Taller de baja.</strong> Su Taller está dado de baja: puede consultar su historia personal, pero no realizar operaciones. Si cree que es un error, contacte a la Gran Secretaría.</p>}
        {error && <ErrorBanner message={error} />}
        <ViewErrorBoundary resetKey={view} onGoHome={() => setView('dashboard')}>
        <Suspense fallback={<p className="panel" role="status">Cargando…</p>}>
         {(systemGate === 'checking' || systemGate === 'denied') && <section className="panel" role={systemGate === 'denied' ? 'alert' : 'status'}>
           <h2>{systemGate === 'checking' ? 'Verificando acceso a Sistema…' : 'Acceso a Sistema no confirmado'}</h2>
           <p>{systemGate === 'checking'
             ? 'Estamos comprobando los permisos de esta sesión. La vista administrativa permanecerá protegida hasta recibir una respuesta.'
             : 'La sesión no tiene autorización confirmada para abrir Sistema. No se han cambiado permisos ni datos; solicita una revisión de acceso QA.'}</p>
           <button type="button" className="secondary" onClick={() => setView('dashboard')}>Volver a Inicio</button>
         </section>}
        {view === 'help' && <HelpCenterPage key={helpGuide.revision} initialGuideId={helpGuide.id} access={helpAccess} canOpen={helpCanOpen} onOpenView={target => setView(target)} build={{ demo: api.useMocks, versionLabel, sha: import.meta.env.VITE_BUILD_SHA || import.meta.env.VITE_SHOWCASE_SHA, environment: import.meta.env.VITE_APP_ENV }} />}
        {view === 'platformAccount' && canPlatformAccount && <Suspense fallback={null}><PlatformAccountPage api={api} demoKind={demoProfileKey === 'supportUser' ? 'superuser' : 'master'} /></Suspense>}
        {view === 'privacy' && <PrivacyPage contactEmail={privacyEmail} corrections={supportCorrections} onOpenProfile={canMemberPortal ? () => setView('memberPortal') : undefined} />}
        {activeViewAllowed && (view === 'memberPortal' || view === 'memberPayments' || view === 'memberAttendance') && canMemberPortal && <MemberPortalPage section={view === 'memberPayments' ? 'pagos' : view === 'memberAttendance' ? 'asistencias' : 'datos'} profile={effectiveProfile} useMocks={api.useMocks} membershipApi={membershipApi} documentApi={documentApi} onOpenCalendar={canCalendar ? () => setView('calendar') : undefined} onOpenNotifications={canNotifications ? () => setView('notifications') : undefined} onOpenLodge={canLodge ? () => setView('lodge') : undefined} />}
        {view === 'dashboard' && <Suspense fallback={null}><NewFeaturesCard access={helpAccess} seeAll={canConfigureSystem || supportViewEnabled} canOpen={helpCanOpen} onOpenView={target => setView(target)} onOpenHelp={() => setView('help')} /></Suspense>}
        {view === 'dashboard' && <DashboardPage membershipApi={membershipApi} pendingTasks={pendingTasks} operational={operational} administrator={isSystemAdministrator(pendingFlags)} onOpenPending={openPendingTarget} portal={portal} systemInfo={systemInfo} profile={effectiveProfile} loading={loading} calendarApi={calendarApi} notificationApi={notificationApi} onOpenCandidates={() => setView('candidates')} onOpenCalendar={() => setView('calendar')} onOpenNotifications={() => setView('notifications')} onOpenSecretariat={canSecretariat ? () => setView('secretariat') : undefined} onOpenLodge={canLodge ? () => setView('lodge') : undefined} />}
        {activeViewAllowed && <>
        {/* PMGM-UX menús sin repetir: módulos relacionados como pestañas de una sola opción del menú. */}
        {(view === 'system' || view === 'bootstrap') && canConfigureSystem && <SystemConfigurationPage api={api} bootstrapApi={bootstrapApi} documentApi={documentApi} canManageProfiles={capabilities?.canManageAccessProfiles === true} canManageAdvancementRules={capabilities?.canManageAdvancementRules === true} bootstrapSlot={canBootstrap ? <BootstrapPage bootstrapApi={bootstrapApi} /> : undefined} />}
        {view === 'bootstrap' && canBootstrap && !canConfigureSystem && <BootstrapPage bootstrapApi={bootstrapApi} />}
        {isInitiationView && (canCandidateProfile || canCeremonies) && <WorkspaceTabs label="Secciones de Insinuaciones e Iniciación" active={view} onChange={setView} hub={{ title: 'Insinuaciones e Iniciación', hints: {
          candidates: 'Consulta de insinuados publicados',
          candidateProfile: canSecretariat ? 'Revisión de antecedentes y documentación' : 'Carga de antecedentes y documentación',
          initiationCircuit: 'Seguimiento de hitos hasta la ceremonia',
        } }} tabs={[
          ...(canCandidates ? [{ id: 'candidates' as View, label: 'Publicados', icon: 'candidate' as const }] : []),
          ...(canCandidateProfile ? [{ id: 'candidateProfile' as View, label: canSecretariat ? 'Revisión' : isPlatformMaster ? 'Fichas y plazos' : 'Carga', badge: badges.candidateProfile, icon: 'documents' as const }] : []),
          ...(((canCandidateProfile && !isPlatformMaster) || canCeremonies) && canView('initiationcircuit') ? [{ id: 'initiationCircuit' as View, label: 'Circuito de Iniciación', icon: 'ceremony' as const }] : []),
        ]} />}
        {view === 'interviews' && canMemberPortal && <CandidateInterviewAssignmentsPage api={candidateIntakeApi} canDesignate={canManageLodgeSummaryAccess} />}
        {view === 'candidates' && <CandidatePortal portal={portal} loading={loading} api={candidateIntakeApi} />}
        {view === 'candidateProfile' && canCandidateProfile && (canSecretariat ? <CandidateProfilePage api={candidateIntakeApi} canReview={canSecretariat} onBack={() => setView('candidates')} /> : isPlatformMaster ? <MasterCandidatesPage api={candidateIntakeApi} membershipApi={membershipApi} onBack={() => setView('candidates')} /> : <CandidateWorkshopIntakePage api={candidateIntakeApi} membershipApi={membershipApi} onBack={() => setView('candidates')} />)}
        {view === 'initiationCircuit' && (canCandidateProfile || canCeremonies) && <InitiationCircuitPage api={api} candidateApi={candidateIntakeApi} />}
        {view === 'admissions' && (canManageLodgeSecretariat || canSecretariat) && <AdmissionsPage candidateIntakeApi={candidateIntakeApi} demoProfileKey={api.useMocks ? demoProfileKey : undefined} api={api} membershipApi={membershipApi} documentApi={documentApi} />}
        {view === 'inventory' && canInventory && <Suspense fallback={null}><InventoryPage key={demoProfileKey} api={api} inventoryApi={lodgeInventoryApi} canManage={canManageInventory} /></Suspense>}
        {view === 'members' && canMembers && <MemberDirectoryPage key={memberQueryRevision} api={api} membershipApi={membershipApi} initialQuery={memberQuery} canExport={canSecretariat || canManageLodgeSecretariat || canConfigureSystem} allowTableView={canSecretariat || canConfigureSystem} canProposeHistory={canManageLodgeSecretariat} canEditOffices={canEditOffices} />}
        {view === 'lodgeProfile' && canLodgeProfile && !canLodge && <LodgeProfilePage api={api} organizationProfileApi={organizationProfileApi} canManageAccess={canManageLodgeSummaryAccess} canEditWorkshopProfile={canManageWorkshopProfile} />}
        {useWorkbench && view !== 'workbench' && workbenchViews.includes(view) && !reportViews.includes(view) && <button type="button" className="secondary reports-back" onClick={() => setView('workbench')}>← Volver a Mi mesa de trabajo</button>}
        {view === 'workbench' && useWorkbench && <WorkbenchPage items={workbenchItems} />}
        {useReportsHub && reportViews.includes(view) && <button type="button" className="secondary reports-back" onClick={() => setView('reports')}>← Volver a Informes</button>}
        {view === 'reports' && useReportsHub && <ReportsHub items={[
          ...(canReporting ? [{ icon: 'report' as InstitutionalIconName, label: 'Reportería Ejecutiva', hint: 'Indicadores y reportes de la Orden', onOpen: () => setView('reporting') }] : []),
          ...(canMemberControl ? [{ icon: 'memberControl' as InstitutionalIconName, label: 'Control de miembros', hint: 'Altas, bajas y cambios de estado', onOpen: () => setView('memberControl') }] : []),
          ...(canDataQuality ? [{ icon: 'dataQuality' as InstitutionalIconName, label: 'Calidad de datos', hint: 'Hallazgos de la base de miembros', onOpen: () => setView('dataQuality') }] : []),
          ...(canCaseQueue ? [{ icon: 'check' as InstitutionalIconName, label: 'Cola de corroboración', hint: 'Casos por verificar y corregir', onOpen: () => setView('caseQueue') }] : []),
        ]} />}
        {view === 'reporting' && canReporting && <ExecutiveReportingPage reportingApi={reportingApi} />}
        {view === 'memberControl' && canMemberControl && <InternalAffairsMemberControlPage api={api} internalAffairsApi={internalAffairsApi} />}
        {view === 'dataQuality' && canDataQuality && <InternalAffairsDataQualityPage api={api} internalAffairsApi={internalAffairsApi} caseApi={dataQualityCaseApi} onOpenCases={() => setView('caseQueue')} />}
        {view === 'caseQueue' && canCaseQueue && <DataQualityCaseQueuePage api={api} caseApi={dataQualityCaseApi} />}
        {view === 'notifications' && canNotifications && <NotificationsPage key={demoProfileKey} notificationApi={notificationApi} calendarApi={calendarApi} onAction={openNotificationAction} />}
        {view === 'orderOffices' && canOrderOfficesView && <OrderOfficePage api={api} canEdit={canOrderOffices} />}
        {view === 'calendar' && canCalendar && <CalendarPage api={api} calendarApi={calendarApi} membershipApi={membershipApi} canManage={canSecretariat} canPublishOrder={canSecretariat || (capabilities?.canManageCommunications ?? false)} canPublishLodge={canSecretariat || canManageLodgeSecretariat} />}
        {view === 'ceremonies' && canCeremonies && <CeremoniesPage api={api} membershipApi={membershipApi} candidateIntakeApi={candidateIntakeApi} canRequestAdvancement={canManageLodgeSecretariat} />}
        {view === 'regimen' && canRegimen && <RegimenInteriorPage api={api} lodgeApi={lodgeApi} />}
        {view === 'treasury' && canOpenGrandTreasury && <GrandTreasuryPage api={api} />}
        {view === 'lodgeTreasury' && canOpenLodgeTreasury && <LodgeTreasuryPage api={api} canManage={canLodgeTreasury} canRead={capabilities?.canReadLodgeTreasury ?? false} canApproveExpenses={canApproveLodgeExpenses} />}
        {view === 'hospitalaria' && canHospitalariaWorkspace && <HospitalariaPage api={api} canReadLocal={canOpenLodgeHospitalaria} canManageLocal={canManageLodgeHospitalaria} canApproveExpenses={canApproveLodgeExpenses} canManageGrand={canOpenGrandHospitalaria} regularitySlot={canOpenGrandHospitalaria ? <RegularityPage api={api} kind="hospitalaria" /> : undefined} />}
        {view === 'secretariat' && canSecretariat && <GrandSecretariatPage api={api} />}
        {view === 'grandArchive' && canGrandArchive && <GrandArchivePage archiveApi={grandArchiveApi} canPublish={canPublishOfficial} />}
        {view === 'physicalLibrary' && canLibrary && <PhysicalLibraryPage key={demoProfileKey} api={api} onMyBooks={canMyBooks ? () => setView('myBooks') : undefined} />}
        {view === 'myBooks' && canMyBooks && <PhysicalLibraryMine key={demoProfileKey} api={api} onBrowse={() => setView('physicalLibrary')} />}
        {view === 'physicalLibraryDesk' && canPhysicalReports && <PhysicalLibraryDesk api={api} />}
        {view === 'physicalLibraryReports' && canPhysicalReports && <PhysicalLibraryReports api={api} />}
        {view === 'delegatedWorkshops' && canDelegatedWorkshops && <DelegatedWorkshopsPage api={api} />}
        {view === 'museum' && canMuseum && <MuseumPage api={api} documentApi={documentApi} canManage={canManageMuseum} />}
        {view === 'officialDocuments' && canOfficialDocuments && <OfficialDocumentsPage archiveApi={grandArchiveApi} api={api} />}
        {view === 'lodge' && canLodge && (capabilities?.canConfirmCeremonyAgreement ?? false) && <Suspense fallback={null}><AdvancementRequestPanel api={api} membershipApi={membershipApi} mode="venerable" /></Suspense>}
        {(view === 'lodge' || (view === 'lodgeProfile' && canLodgeProfile)) && canLodge && <LodgeManagementPage key={view} api={api} lodgeApi={lodgeApi} documentApi={documentApi} canReadSecretariat={canReadLodgeSecretariat} canManageSecretariat={canManageLodgeSecretariat && !isGrandSupervision} instructionGrades={isGrandSupervision ? [] : instructionGrades} pageTitle={isLodgeSecretaryWorkspace ? 'Secretaría del Taller' : lodgeMenuLabel === 'Secretaría' ? 'Gestión Logial' : lodgeMenuLabel} initialTab={view === 'lodgeProfile' ? 'ficha' : undefined} profileSlot={canLodgeProfile ? <LodgeProfilePage api={api} organizationProfileApi={organizationProfileApi} canManageAccess={canManageLodgeSummaryAccess} canEditWorkshopProfile={canManageWorkshopProfile} /> : undefined} />}
        {view === 'lodgeInstruction' && canManageAnyInstruction && <LodgeInstructionPage api={api} lodgeApi={lodgeApi} allowedGrades={instructionGrades} />}
        {view === 'orderInstructionReport' && canReadOrderInstructions && <OrderInstructionReportPage lodgeApi={lodgeApi} allowedGrades={orderInstructionGrades} canReadAll={canReadAllOrderInstructions} />}
        {(view === 'magazine' || view === 'bulletins') && canLibrary && <LibraryPage key={view} editorial={view === 'magazine' ? 'magazine' : 'bulletin'} api={api} documentApi={documentApi} editorRole={libraryEditorRole} demoProfileKey={api.useMocks ? demoProfileKey : undefined} />}
        {view === 'orderNews' && canLibrary && <OrderNewsPage key={demoProfileKey} api={api} canManage={capabilities?.canManageCommunications ?? false} />}
        {view === 'library' && canLibrary && <LibraryPage api={api} documentApi={documentApi} editorRole={libraryEditorRole} demoProfileKey={api.useMocks ? demoProfileKey : undefined} />}
        {view === 'documents' && canDocuments && <DocumentManagementPage api={api} documentApi={documentApi} />}
        </>}
        </Suspense>
        </ViewErrorBoundary>
      </main>
    </div>
    {effectiveProfile && <MobileTabBar active={activeTab} menuOpen={menuOpen} operational={operational} pendingCount={pendingTotal} unreadCount={unreadCount} onHome={() => setView('dashboard')} onSecond={operational ? openPendingInbox : () => setView('memberPortal')} onCalendar={() => setView('calendar')} onNotifications={() => setView('notifications')} onToggleMenu={() => setMenuOpen(open => !open)} />}
  </div></LodgeCouncilApiProvider>
}

function NavIcon({ name }: { name: InstitutionalIconName }) {
  return <span className="nav-icon" aria-hidden="true"><InstitutionalIcon name={name} size={18} /></span>
}

function ModuleAccess({ icon, label, allowed, active = false, onOpen, badge, inTabbar = false, sub = false }: { icon: InstitutionalIconName; label: string; allowed: boolean; active?: boolean; onOpen?: () => void; badge?: number; inTabbar?: boolean; sub?: boolean }) {
  if (!allowed || !onOpen) return null
  const count = badge && badge > 0 ? (badge > 99 ? '99+' : String(badge)) : undefined
  const hint = navHint(label)
  return <button className={[active ? 'nav-item active' : 'nav-item', sub ? 'nav-subitem' : ''].filter(Boolean).join(' ')} type="button" onClick={onOpen} data-badge={count} data-in-tabbar={inTabbar ? 'true' : undefined} title={[label, hint, count ? `${count} pendientes` : ''].filter(Boolean).join(' — ')}><NavIcon name={icon} /> <span className="nav-text" data-hint={hint}>{label}</span></button>
}

/** PMGM-UX-004 · Una línea de ayuda en lenguaje simple por opción del menú (visible en tablet y celular; tooltip en escritorio). */
const NAV_HINTS: Record<string, string> = {
  'Insinuaciones e Iniciación': 'Publicaciones y seguimiento de la iniciación según tus permisos',
  'Inicio': 'Resumen del día y tus pendientes',
  'Mi ficha': 'Tus datos personales y masónicos',
  'Mis pagos': 'Tus cuotas y tu situación de pagos',
  'Mis asistencias': 'Tus asistencias a tenidas e instrucción',
  'Agenda': 'Tenidas, reuniones y actividades',
  'Avisos': 'Avisos y mensajes para ti',
  'Parámetros del sistema': 'Ajustes generales, respaldos y perfiles',
  'Configuración inicial': 'Puesta en marcha del sistema',
  'Fichas de miembros': 'Buscar y consultar hermanos',
  'Reportería Ejecutiva': 'Indicadores y reportes de la Orden',
  'Informes': 'Reportería, control de miembros y calidad de datos',
  'Control de miembros': 'Altas, bajas y cambios de estado',
  'Calidad de datos': 'Datos incompletos por corregir',
  'Cola de corroboración': 'Casos por verificar',
  'Ceremonias': 'Solicitar y autorizar ceremonias',
  'Régimen Interior': 'Normas y disciplina',
  'Gran Tesorería': 'Cuotas y finanzas de la Orden',
  'Gran Hospitalaria': 'Ayuda solidaria de la Orden',
  'Gran Secretaría': 'Planchas, documentos y templos',
  'Gran Archivero': 'Archivo histórico de la Orden',
  'Docencia': 'Instrucción por grado en todos los Talleres',
  'Ficha del Taller': 'Datos y cargos de tu Taller',
  'Secretaría': 'Tenidas, actas y correspondencia',
  'Gestión Logial': 'Administración del Taller',
  'Docencia del Taller': 'Instrucción de tu Taller',
  'Tesorería': 'Cuotas, pagos y gastos del Taller',
  'Hospitalaria del Taller': 'Ayuda solidaria del Taller',
  'Revista Corporativa': 'Horizonte Masónico en PDF',
  'Boletines': 'Actividades de cada mes',
  'Novedades': 'Noticias de nuestra Orden',
  'Biblioteca Virtual': 'Libros y trabajos para leer',
  'Biblioteca física': 'Libros de papel y dónde están',
  'Reportes de libros': 'Inventario, préstamos y bajas',
  'Mesa de préstamos': 'Prestar, devolver y renovar',
  'Mis libros': 'Pedidos y préstamos suyos',
  'Gestor Documental': 'Documentos y respaldos firmados',
}

function navHint(label: string): string | undefined {
  return NAV_HINTS[label]
}

function CandidatePortal({ portal, loading, api }: { portal: CandidatePortalResponse | null; loading: boolean; api: CandidateIntakeApiClient }) {
  const [query, setQuery] = useState('')
  const filtered = useMemo(() => {
    const normalized = normalize(query)
    return !normalized ? portal?.items ?? [] : (portal?.items ?? []).filter(item => normalize(`${item.displayName} ${item.workshopName} ${item.workshopNumber ?? ''} ${item.commune ?? ''}`).includes(normalized))
  }, [portal, query])
  return <><section className="page-heading"><div><p className="eyebrow">Transparencia institucional controlada</p><h1>Insinuados en período de publicación</h1><p>Publicaciones vigentes según el plazo configurado para solicitudes de iniciación.</p></div><span className="count-badge">{loading ? '…' : `${filtered.length} registros`}</span></section><section className="panel"><label className="search-field"><span>Buscar por nombre o Taller</span><input type="search" value={query} onChange={event => setQuery(event.target.value)} placeholder="Ej.: Taller 23" /></label>{loading ? <LoadingRows /> : filtered.length === 0 ? <div className="empty-state"><strong>No hay coincidencias.</strong></div> : <div className="candidate-list">{filtered.map(candidate => <CandidateCard key={`${candidate.displayName}-${candidate.publishedFromUtc}`} candidate={candidate} api={api} />)}</div>}</section></>
}

const CANDIDATE_ORIGIN_LABELS: Record<string, string> = { internet: 'Web', brother: 'Referido', social_media: 'Redes sociales', other: 'Otro' }

/** Mini ficha pública del insinuado: sin RUT, fecha de nacimiento ni descarga de ficha. */
function CandidateCard({ candidate, api }: { candidate: CandidatePublication; api: CandidateIntakeApiClient }) {
  const percentage = Math.min(100, Math.round(candidate.elapsedDays / Math.max(1, candidate.requiredDays) * 100))
  const complete = candidate.elapsedDays >= candidate.requiredDays
  const origin = candidate.originKind ? CANDIDATE_ORIGIN_LABELS[candidate.originKind] : null
  return <article className="candidate-card candidate-mini-card">
    <div className="candidate-avatar" style={{ overflow: 'hidden' }}><PublishedCandidatePhoto candidate={candidate} api={api} /></div>
    <div className="candidate-main">
      <div className="candidate-title-row"><h3>{candidate.displayName}</h3><span className={complete ? 'status-pill complete' : 'status-pill active'}>{complete ? 'Plazo cumplido' : 'En publicación'}</span></div>
      <dl className="candidate-meta candidate-mini-meta">
        {candidate.commune && <div><dt>Comuna de residencia</dt><dd>{candidate.commune}</dd></div>}
        <div><dt>Logia</dt><dd>{organizationDisplayName(candidate.workshopName, candidate.workshopNumber)}</dd></div>
        {origin && <div><dt>Procedencia</dt><dd>{origin}</dd></div>}
        <div><dt>Fecha publicación</dt><dd>{formatDate(candidate.publishedFromUtc)}</dd></div>
        <div><dt>Días de publicación</dt><dd>{candidate.elapsedDays} de {candidate.requiredDays}</dd></div>
      </dl>
      <div className="progress-row"><div className="progress-track" role="progressbar" aria-label={`Plazo de publicación de ${candidate.displayName ?? 'la persona insinuada'}`} aria-valuenow={percentage} aria-valuemin={0} aria-valuemax={100} aria-valuetext={`${candidate.elapsedDays} de ${candidate.requiredDays} días`}><span style={{ width: `${percentage}%` }} /></div></div>
    </div>
  </article>
}

function LoadingRows() { return <div className="loading-rows"><span /><span /><span /></div> }
function ErrorBanner({ message }: { message: string }) { return <div className="error-banner" role="alert"><strong>No fue posible conectar con la información institucional.</strong><span>{message}</span></div> }
function normalize(value: string) { return value.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().trim() }
function formatDate(value: string) { const date = new Date(value); return Number.isNaN(date.getTime()) ? value : new Intl.DateTimeFormat('es-CL', { dateStyle: 'medium', timeZone: 'America/Santiago' }).format(date) }

const SIDEBAR_PREFERENCE_KEY = 'pmgm.sidebarCollapsed'
function readSidebarPreference(): boolean {
  try { return window.localStorage.getItem(SIDEBAR_PREFERENCE_KEY) === '1' } catch { return false }
}
function writeSidebarPreference(collapsed: boolean) {
  try { window.localStorage.setItem(SIDEBAR_PREFERENCE_KEY, collapsed ? '1' : '0') } catch { /* preferencia opcional */ }
}
