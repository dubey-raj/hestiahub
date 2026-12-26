import { apiRequest } from '../../auth/SessionProvider'

export type FlatOption = {
  id: string
  label: string
  building: string | null
  wing: string | null
}

export type HouseholdAssignment = {
  id: string
  personName: string
  username: string | null
  kind: string
  effectiveFrom: string
  effectiveUntil: string | null
  reason: string | null
  status: string
}

export type HouseholdMember = {
  id: string
  name: string
  relationship: string
  contactEmail: string | null
  contactPhone: string | null
  effectiveFrom: string
  effectiveUntil: string | null
}

export type Household = {
  primary: HouseholdAssignment | null
  history: HouseholdAssignment[]
  members: HouseholdMember[]
}

export function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value)
}

export function stringValue(value: unknown, key: string): string | null {
  return isRecord(value) && typeof value[key] === 'string' ? value[key] : null
}

export function requiredString(value: unknown, key: string): string {
  const result = stringValue(value, key)?.trim()
  if (!result) throw new Error('Invalid response.')
  return result
}

export async function requestJson(
  token: string,
  path: string,
  options: RequestInit = {},
): Promise<unknown> {
  const response = await apiRequest(path, {
    ...options,
    headers: { Authorization: `Bearer ${token}`, ...options.headers },
  })
  return response.status === 204 ? null : response.json()
}

export function parseFlats(value: unknown): FlatOption[] {
  if (!isRecord(value) || !Array.isArray(value.items)) throw new Error('Invalid unit response.')
  return value.items.map((item) => ({
    id: requiredString(item, 'id'),
    label: stringValue(item, 'identifier') ??
      stringValue(item, 'number') ??
      stringValue(item, 'name') ??
      stringValue(item, 'label') ??
      requiredString(item, 'id'),
    building: stringValue(item, 'buildingName') ?? stringValue(item, 'building'),
    wing: stringValue(item, 'wingName') ?? stringValue(item, 'wing'),
  }))
}

function nested(value: Record<string, unknown>, ...keys: string[]) {
  for (const key of keys) {
    const candidate = value[key]
    if (isRecord(candidate)) return candidate
  }
  return null
}

function parseAssignment(value: unknown): HouseholdAssignment | null {
  if (!isRecord(value)) return null
  const person = nested(value, 'person', 'personProfile', 'resident')
  const account = nested(value, 'account')
  const id = stringValue(value, 'id') ?? 'assignment'
  const personName = person && (
    stringValue(person, 'fullName') ?? stringValue(person, 'name')
  ) || stringValue(value, 'fullName') || stringValue(value, 'personName')
  const effectiveFrom = stringValue(value, 'effectiveFrom') ??
    stringValue(value, 'startDate') ?? ''
  return {
    id,
    personName: personName ?? 'Unnamed person',
    username: account && stringValue(account, 'username') || stringValue(value, 'username'),
    kind: stringValue(value, 'kind') ?? stringValue(value, 'occupantType') ?? 'Owner',
    effectiveFrom,
    effectiveUntil: stringValue(value, 'effectiveUntil') ?? stringValue(value, 'endDate'),
    reason: stringValue(value, 'reason') ?? stringValue(value, 'endReason'),
    status: stringValue(value, 'status') ??
      (value.isCurrent === false || stringValue(value, 'endedAt') || stringValue(value, 'effectiveUntil')
        ? 'Historical'
        : 'Current'),
  }
}

function parseMember(value: unknown): HouseholdMember | null {
  if (!isRecord(value)) return null
  const id = stringValue(value, 'id')
  const name = stringValue(value, 'name') ?? stringValue(value, 'fullName')
  const relationship = stringValue(value, 'relationship')
  const effectiveFrom = stringValue(value, 'effectiveFrom') ?? ''
  if (!id || !name || !relationship) return null
  return {
    id,
    name,
    relationship,
    contactEmail: stringValue(value, 'contactEmail') ?? stringValue(value, 'email'),
    contactPhone: stringValue(value, 'contactPhone') ?? stringValue(value, 'phone'),
    effectiveFrom,
    effectiveUntil: stringValue(value, 'effectiveUntil'),
  }
}

export function parseHousehold(value: unknown): Household {
  if (!isRecord(value)) throw new Error('Invalid household response.')
  const primaryValue = value.primaryAssignment ?? value.primaryResidentAssignment ??
    value.assignment ?? value.currentAssignment ?? value.primary
  const historyValue = value.historicalAssignments ?? value.assignmentHistory ??
    value.history ?? value.assignments
  const memberValue = value.householdMembers ?? value.members
  const primary = parseAssignment(primaryValue)
  if (primary && !primary.username) primary.username = stringValue(value, 'primaryUsername')
  const history = Array.isArray(historyValue)
    ? historyValue.map(parseAssignment).filter((item): item is HouseholdAssignment => item !== null)
    : []
  const members = Array.isArray(memberValue)
    ? memberValue.map(parseMember).filter((item): item is HouseholdMember => item !== null)
    : []
  return { primary, history, members }
}
