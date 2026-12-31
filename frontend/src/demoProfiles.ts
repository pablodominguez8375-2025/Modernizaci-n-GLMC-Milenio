import type { SessionProfile } from './api/pmgmApi'

export type DemoProfileKey = 'regionalDelegate' | 'brother' | 'lodge' | 'lodgeTreasurer' | 'lodgeSecretary' | 'lodgeHospitalaria' | 'lodgeOrator' | 'lodgeMasterOfCeremonies' | 'lodgeFirstWarden' | 'lodgeSecondWarden' | 'lodgePastMaster' | 'grandFirstWarden' | 'grandSecondWarden' | 'grandOrator' | 'immediatePastGrandMaster' | 'instructionDepartmentHead' | 'regimen' | 'treasury' | 'hospitalaria' | 'secretariat' | 'grandMaster' | 'grandArchivist' | 'librarian' | 'communications' | 'museum' | 'systemAdmin' | 'supportUser' | 'grandLodge'

type ExtendedDemoCapabilities = SessionProfile['capabilities'] & {
  canBootstrapInstitutional?: boolean
  canManageLodgeOperations?: boolean
  canManageDocuments?: boolean
  canReadLibrary?: boolean
  canManageGrandArchive?: boolean
  canReadLodgeSecretariat?: boolean
  canManageLodgeSecretariat?: boolean
  canConfigureSystem?: boolean
  canManageAccessProfiles?: boolean
  canManageLodgeTreasury?: boolean
  canReadLodgeTreasury?: boolean
  canReadLodgeHospitalaria?: boolean
  canManageLodgeHospitalaria?: boolean
  canApproveLodgeExpenses?: boolean
  canConfirmCeremonyAgreement?: boolean
  canReadLodgeCouncilSummary?: boolean
  canManageLodgeCouncilSummaryAccess?: boolean
  canManageAnyWorkshopProfile?: boolean
  canReadLodgeInventory?: boolean
  canManageLodgeInventory?: boolean
  canEditLodgeOffices?: boolean
  canEditOrderOffices?: boolean
  canReadOrderOffices?: boolean
}

export type DemoSessionProfile = Omit<SessionProfile, 'capabilities'> & {
  capabilities: ExtendedDemoCapabilities
}

const deniedCoreCapabilities: SessionProfile['capabilities'] = {
  canApproveTransfers: false,
  canRunRegimenInteriorReports: false,
  canManageGrandSecretariat: false,
  canManageTreasuryRegularity: false,
  canManageHospitalariaRegularity: false,
  canEvaluateCeremonies: false,
  canReviewCeremonies: false,
  canValidateCeremonyInternalAffairs: false,
  canAuthorizeCeremonies: false,
  canManagePrivacy: false,
  canReadLodgeSecretariat: false,
  canManageLodgeSecretariat: false,
  canReadOfficialDocuments: true,
  canReadMuseum: true,
  canViewDelegatedWorkshops: false,
  canManageAdvancementRules: false,
}

export const demoProfiles: Record<DemoProfileKey, DemoSessionProfile> = {
  brother: {
    displayName: 'Hermano · Demostración',
    accessScope: 'authenticated',
    capabilities: {
      ...deniedCoreCapabilities,
      canReadLibrary: true,
      canManageLodgeOperations: false,
      canManageDocuments: false,
      canManageGrandArchive: false,
      canBootstrapInstitutional: false,
      canReadLodgeCouncilSummary: false,
      canManageLodgeCouncilSummaryAccess: false,
    },
  },
  lodge: {
    displayName: 'Venerable Maestro · Demostración',
    accessScope: 'organization',
    capabilities: {
      canReadOrderOffices: true,
      ...deniedCoreCapabilities,
      canReadLibrary: true,
      canManageAnyWorkshopProfile: true,
      canManageLodgeOperations: true,
      canReadLodgeSecretariat: true,
      canManageLodgeSecretariat: false,
      canReadLodgeHospitalaria: true,
      canReadLodgeTreasury: true,
      canApproveLodgeExpenses: true,
      canConfirmCeremonyAgreement: true,
      canReadLodgeInventory: true,
      canEditLodgeOffices: true,
      canManageDocuments: true,
      canManageGrandArchive: false,
      canBootstrapInstitutional: false,
      canReadLodgeCouncilSummary: true,
      canManageLodgeCouncilSummaryAccess: true,
    },
  },
  lodgeTreasurer: {
    displayName: 'Tesorero del Taller · Demostración', accessScope: 'organization',
    capabilities: { canReadOrderOffices: true, ...deniedCoreCapabilities, canReadLibrary: true, canManageLodgeOperations: false, canManageLodgeTreasury: true, canManageDocuments: false, canReadLodgeCouncilSummary: true, canReadLodgeInventory: true },
  },
  lodgeSecretary: {
    displayName: 'Secretaría del Taller · Demostración', accessScope: 'organization',
    capabilities: { canReadOrderOffices: true, ...deniedCoreCapabilities, canReadLibrary: true, canManageLodgeOperations: true, canReadLodgeSecretariat: true, canManageLodgeSecretariat: true, canEditLodgeOffices: true, canReviewCeremonies: true, canManageDocuments: true, canReadLodgeCouncilSummary: true, canManageAnyWorkshopProfile: true },
  },
  lodgeHospitalaria: {
    displayName: 'Hospitalaria del Taller · Demostración', accessScope: 'organization',
    capabilities: { canReadOrderOffices: true, ...deniedCoreCapabilities, canReadLibrary: true, canManageLodgeOperations: false, canReadLodgeHospitalaria: true, canManageLodgeHospitalaria: true, canManageDocuments: true, canReadLodgeCouncilSummary: true },
  },
  lodgeOrator: {
    displayName: 'Orador del Taller · Demostración', accessScope: 'organization',
    capabilities: { ...deniedCoreCapabilities, canReadLibrary: true, canManageLodgeOperations: true, canReadLodgeSecretariat: true, canManageLodgeSecretariat: false, canManageDocuments: true, canReadLodgeCouncilSummary: true, canReadLodgeInventory: true, canReadLodgeTreasury: true, canReadLodgeHospitalaria: true },
  },
  lodgeMasterOfCeremonies: {
    displayName: 'Maestro de Ceremonias · Demostración', accessScope: 'organization',
    capabilities: { ...deniedCoreCapabilities, canReadLibrary: true, canReadLodgeInventory: true, canManageLodgeInventory: true },
  },
  lodgeFirstWarden: {
    displayName: 'Primer Vigilante · Demostración', accessScope: 'organization',
    capabilities: { ...deniedCoreCapabilities, canReadLibrary: true, canManageLodgeOperations: true, canManageDocuments: true, canReadLodgeCouncilSummary: true, canManageFellowcraftInstruction: true },
  },
  lodgeSecondWarden: {
    displayName: 'Segundo Vigilante · Demostración', accessScope: 'organization',
    capabilities: { ...deniedCoreCapabilities, canReadLibrary: true, canManageLodgeOperations: true, canManageDocuments: true, canReadLodgeCouncilSummary: true, canManageApprenticeInstruction: true },
  },
  lodgePastMaster: {
    displayName: 'Ex Venerable Maestro · Demostración', accessScope: 'organization',
    capabilities: { ...deniedCoreCapabilities, canReadLibrary: true, canManageLodgeOperations: true, canManageDocuments: true, canReadLodgeCouncilSummary: true, canManageMasterInstruction: true },
  },
  grandFirstWarden: {
    displayName: 'Gran Primer Vigilante · Demostración', accessScope: 'order',
    capabilities: { ...deniedCoreCapabilities, canReadLibrary: true, canReadOrderFellowcraftInstructions: true },
  },
  grandOrator: {
    displayName: 'Gran Orador · Demostración', accessScope: 'order',
    capabilities: { ...deniedCoreCapabilities, canReadLibrary: true, canManageLodgeOperations: true, canReadLodgeSecretariat: true, canManageDocuments: false, canReadLodgeCouncilSummary: true, canReadLodgeInventory: true },
  },
  grandSecondWarden: {
    displayName: 'Gran Segundo Vigilante · Demostración', accessScope: 'order',
    capabilities: { ...deniedCoreCapabilities, canReadLibrary: true, canReadOrderApprenticeInstructions: true },
  },
  immediatePastGrandMaster: {
    displayName: 'Inmediato Ex Gran Maestro · Demostración', accessScope: 'order',
    capabilities: { ...deniedCoreCapabilities, canReadLibrary: true, canReadOrderMasterInstructions: true },
  },
  instructionDepartmentHead: {
    displayName: 'Jefatura de Docencia · Demostración', accessScope: 'order',
    capabilities: { ...deniedCoreCapabilities, canReadLibrary: true, canReadAllOrderInstructions: true, canReadOrderApprenticeInstructions: true, canReadOrderFellowcraftInstructions: true, canReadOrderMasterInstructions: true },
  },
  regimen: {
    displayName: 'Régimen Interior · Demostración', accessScope: 'order',
    capabilities: { canReadOrderOffices: true, ...deniedCoreCapabilities, canRunRegimenInteriorReports: true, canApproveTransfers: true, canEvaluateCeremonies: true, canReviewCeremonies: true, canValidateCeremonyInternalAffairs: true, canReadLibrary: true, canManageAnyWorkshopProfile: true, canEditOrderOffices: true },
  },
  treasury: {
    displayName: 'Gran Tesorero · Demostración', accessScope: 'order',
    capabilities: { canReadOrderOffices: true, ...deniedCoreCapabilities, canManageTreasuryRegularity: true, canReviewCeremonies: true, canReadLibrary: true },
  },
  hospitalaria: {
    displayName: 'Gran Hospitalaria · Demostración', accessScope: 'order',
    capabilities: { canReadOrderOffices: true, ...deniedCoreCapabilities, canManageHospitalariaRegularity: true, canReviewCeremonies: true, canReadLibrary: true },
  },
  secretariat: {
    displayName: 'Gran Secretaría · Demostración', accessScope: 'order',
    capabilities: { canReadOrderOffices: true, ...deniedCoreCapabilities, canManageGrandSecretariat: true, canAuthorizeCeremonies: true, canEvaluateCeremonies: true, canReviewCeremonies: true, canManageDocuments: true, canReadLibrary: true, canManageAnyWorkshopProfile: true, canEditOrderOffices: true },
  },
  grandMaster: {
    displayName: 'Gran Maestra · Demostración', accessScope: 'order',
    capabilities: { canReadOrderOffices: true, ...deniedCoreCapabilities, canAuthorizeCeremonies: true, canEvaluateCeremonies: true, canReviewCeremonies: true, canReadLibrary: true, canEditOrderOffices: true },
  },
  systemAdmin: {
    displayName: 'Administrador del Sistema · Demostración', accessScope: 'order',
    capabilities: { ...deniedCoreCapabilities, canConfigureSystem: true, canManageAccessProfiles: true, canBootstrapInstitutional: true, canManageAdvancementRules: true, canEditOrderOffices: true, canReadOrderOffices: true, canManageDocuments: true, canReadLibrary: true, canManageLibrary: true, canManageCommunications: true },
  },
  supportUser: {
    displayName: 'Superusuario de soporte · Demostración', accessScope: 'order',
    capabilities: { ...deniedCoreCapabilities, canConfigureSystem: true, canManageAccessProfiles: true, canReadLibrary: true },
  },
  grandArchivist: {
    displayName: 'Gran Archivero · Demostración',
    accessScope: 'order',
    capabilities: { ...deniedCoreCapabilities, canManageGrandArchive: true, canPublishOfficialDocuments: true },
  },
  librarian: {
    displayName: 'Bibliotecario · Demostración',
    accessScope: 'order',
    capabilities: { ...deniedCoreCapabilities, canReadLibrary: true, canManageLibrary: true, canManagePhysicalLibrary: true, canManageCommunications: false, canManageDocuments: false, canManageGrandArchive: false },
  },
  communications: {
    displayName: 'Comunicaciones · Demostración',
    accessScope: 'order',
    capabilities: { ...deniedCoreCapabilities, canReadLibrary: true, canManageCommunications: true, canManageLibrary: false, canManageDocuments: false, canManageGrandArchive: false },
  },
  museum: {
    displayName: 'Administración de Museo · Demostración',
    accessScope: 'order',
    capabilities: { ...deniedCoreCapabilities, canReadLibrary: true, canManageMuseum: true, canManageCommunications: false, canManageLibrary: false, canManageDocuments: false, canManageGrandArchive: false },
  },
  regionalDelegate: {
    displayName: 'Delegado Regional · Demostración',
    accessScope: 'order',
    capabilities: { ...deniedCoreCapabilities, canReadLibrary: true, canManageMuseum: false, canViewDelegatedWorkshops: true, canManageCommunications: false, canManageLibrary: false, canManageDocuments: false, canManageGrandArchive: false },
  },
  grandLodge: {
    displayName: 'Autoridad de Gran Logia · Demostración',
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
      canReadLibrary: true,
      canManageLodgeOperations: true,
      canReadLodgeSecretariat: true,
      canManageLodgeSecretariat: true,
      canManageDocuments: true,
      canManageGrandArchive: true,
      canBootstrapInstitutional: true,
      canConfigureSystem: true,
      canManageLibrary: true,
      canManageCommunications: true,
      canManageMuseum: true,
    },
  },
}

export function getDemoProfile(key: DemoProfileKey): DemoSessionProfile {
  return demoProfiles[key]
}
