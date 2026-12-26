export type SocietyRole =
  | 'PlatformAdministrator'
  | 'SocietyAdministrator'
  | 'Treasurer'
  | 'CommitteeMember'
  | 'FlatOwner'
  | 'Tenant'
  | 'MaintenanceStaff'

export type WorkspaceDestination =
  | 'security'
  | 'account-profile'
  | 'profile'
  | 'buildings'
  | 'wings'
  | 'floors'
  | 'flats'
  | 'memberships'
  | 'permissions'
  | 'residents'
  | 'resident-history'
  | 'household'
  | 'tenant-onboarding'
  | 'tenant-approvals'
  | 'directory-privacy'
  | 'documents'
  | 'billing'
  | 'charge-rules'
  | 'billing-cycles'
  | 'payments'
  | 'dashboard'
  | 'reports'
  | 'notifications'
  | 'my-flats'
  | 'platform-dashboard'
  | 'platform-societies'
  | 'platform-register'

export type WorkspaceNavigationItem = {
  id: WorkspaceDestination
  label: string
  audience: readonly SocietyRole[]
  destination: WorkspaceDestination
  mobileState: 'collapse-after-select'
  group: 'Administration' | 'User Management' | 'Records' | 'Finance' | 'Insights'
  direct?: boolean
  hidden?: boolean
}

const destinations: readonly WorkspaceNavigationItem[] = [
  { id: 'security', label: 'Change password', audience: ['SocietyAdministrator', 'Treasurer', 'CommitteeMember', 'FlatOwner', 'Tenant', 'MaintenanceStaff'], destination: 'security', mobileState: 'collapse-after-select', group: 'User Management', hidden: true },
  { id: 'account-profile', label: 'My profile', audience: ['SocietyAdministrator', 'Treasurer', 'CommitteeMember', 'FlatOwner', 'Tenant', 'MaintenanceStaff'], destination: 'account-profile', mobileState: 'collapse-after-select', group: 'User Management', hidden: true },
  { id: 'profile', label: 'Society profile', audience: ['SocietyAdministrator'], destination: 'profile', mobileState: 'collapse-after-select', group: 'Administration' },
  { id: 'buildings', label: 'Buildings', audience: ['SocietyAdministrator'], destination: 'buildings', mobileState: 'collapse-after-select', group: 'Administration' },
  { id: 'wings', label: 'Wings', audience: ['SocietyAdministrator'], destination: 'wings', mobileState: 'collapse-after-select', group: 'Administration' },
  { id: 'floors', label: 'Floors', audience: ['SocietyAdministrator'], destination: 'floors', mobileState: 'collapse-after-select', group: 'Administration' },
  { id: 'flats', label: 'Units', audience: ['SocietyAdministrator'], destination: 'flats', mobileState: 'collapse-after-select', group: 'Administration' },
  { id: 'memberships', label: 'Accounts', audience: ['SocietyAdministrator'], destination: 'memberships', mobileState: 'collapse-after-select', group: 'User Management' },
  { id: 'permissions', label: 'User permissions', audience: ['PlatformAdministrator'], destination: 'permissions', mobileState: 'collapse-after-select', group: 'Administration' },
  { id: 'residents', label: 'Person profiles', audience: ['SocietyAdministrator'], destination: 'residents', mobileState: 'collapse-after-select', group: 'User Management' },
  { id: 'resident-history', label: 'Household assignments', audience: ['SocietyAdministrator'], destination: 'resident-history', mobileState: 'collapse-after-select', group: 'User Management' },
  { id: 'household', label: 'Household members', audience: ['FlatOwner'], destination: 'household', mobileState: 'collapse-after-select', group: 'User Management' },
  { id: 'tenant-onboarding', label: 'Tenant onboarding', audience: ['SocietyAdministrator', 'FlatOwner'], destination: 'tenant-onboarding', mobileState: 'collapse-after-select', group: 'User Management' },
  { id: 'tenant-approvals', label: 'Tenant approvals', audience: ['CommitteeMember'], destination: 'tenant-approvals', mobileState: 'collapse-after-select', group: 'User Management' },
  { id: 'directory-privacy', label: 'Directory privacy', audience: ['SocietyAdministrator'], destination: 'directory-privacy', mobileState: 'collapse-after-select', group: 'User Management' },
  { id: 'documents', label: 'Documents', audience: ['SocietyAdministrator'], destination: 'documents', mobileState: 'collapse-after-select', group: 'Records' },
  { id: 'my-flats', label: 'My units', audience: ['FlatOwner'], destination: 'my-flats', mobileState: 'collapse-after-select', group: 'Records' },
  { id: 'charge-rules', label: 'Charge rules', audience: ['SocietyAdministrator'], destination: 'charge-rules', mobileState: 'collapse-after-select', group: 'Finance' },
  { id: 'billing-cycles', label: 'Billing cycles', audience: ['SocietyAdministrator'], destination: 'billing-cycles', mobileState: 'collapse-after-select', group: 'Finance' },
  { id: 'billing', label: 'Invoices', audience: ['SocietyAdministrator', 'Treasurer', 'FlatOwner'], destination: 'billing', mobileState: 'collapse-after-select', group: 'Finance' },
  { id: 'payments', label: 'Payments', audience: ['Treasurer', 'FlatOwner'], destination: 'payments', mobileState: 'collapse-after-select', group: 'Finance' },
  { id: 'dashboard', label: 'Dashboard', audience: ['SocietyAdministrator', 'Treasurer', 'FlatOwner'], destination: 'dashboard', mobileState: 'collapse-after-select', group: 'Insights', direct: true },
  { id: 'reports', label: 'Reports', audience: ['SocietyAdministrator', 'Treasurer'], destination: 'reports', mobileState: 'collapse-after-select', group: 'Insights' },
  { id: 'notifications', label: 'Notifications', audience: ['SocietyAdministrator', 'Treasurer', 'CommitteeMember', 'FlatOwner', 'Tenant', 'MaintenanceStaff'], destination: 'notifications', mobileState: 'collapse-after-select', group: 'Insights' },
]

const societyRoles = new Set<SocietyRole>([
  'SocietyAdministrator',
  'Treasurer',
  'CommitteeMember',
  'FlatOwner',
  'Tenant',
  'MaintenanceStaff',
])

export function getWorkspaceNavigation(
  roleNames: readonly string[],
  isPlatformAdmin: boolean,
): readonly WorkspaceNavigationItem[] {
  const roles = new Set<SocietyRole>()
  roleNames.forEach((role) => {
    if (societyRoles.has(role as SocietyRole)) roles.add(role as SocietyRole)
  })
  if (isPlatformAdmin) roles.add('PlatformAdministrator')
  return destinations.filter((item) => item.audience.some((role) => roles.has(role)))
    .sort((left, right) => (left.id === 'dashboard' ? -1 : right.id === 'dashboard' ? 1 : 0))
}

export function getPlatformNavigation(): readonly WorkspaceNavigationItem[] {
  return [
    { id: 'platform-dashboard', label: 'Dashboard', audience: ['PlatformAdministrator'], destination: 'platform-dashboard', mobileState: 'collapse-after-select', group: 'Administration', direct: true },
    { id: 'platform-societies', label: 'Societies', audience: ['PlatformAdministrator'], destination: 'platform-societies', mobileState: 'collapse-after-select', group: 'Administration', direct: true },
    { id: 'platform-register', label: 'Register society', audience: ['PlatformAdministrator'], destination: 'platform-register', mobileState: 'collapse-after-select', group: 'Administration', direct: true },
    { id: 'security', label: 'Change password', audience: ['PlatformAdministrator'], destination: 'security', mobileState: 'collapse-after-select', group: 'User Management', hidden: true },
    { id: 'account-profile', label: 'My profile', audience: ['PlatformAdministrator'], destination: 'account-profile', mobileState: 'collapse-after-select', group: 'User Management', hidden: true },
  ]
}
