import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react'
import type { ReactNode } from 'react'

export type SocietyRoles = Readonly<Record<string, readonly string[]>>

export type Session = {
  accessToken: string
  expiresAt: number
  sessionId: string
  username: string
  displayName: string
  isPlatformAdmin: boolean
  societyRoles: SocietyRoles
}

type SessionContextValue = {
  status: 'loading' | 'signed-out' | 'signed-in' | 'error' | 'changed'
  session: Session | null
  error: string | null
  signIn: (username: string, password: string) => Promise<string | null>
  changePassword: (
    username: string,
    currentPassword: string,
    newPassword: string,
  ) => Promise<void>
  signOut: () => Promise<void>
  retry: () => void
  dismissChangedSession: () => void
}

const SessionContext = createContext<SessionContextValue | null>(null)

class RequestError extends Error {
  constructor(readonly status: number, readonly detail?: string) {
    super('The request could not be completed.')
  }
}

class SessionChangedError extends Error {
  constructor() {
    super('The session changed in another tab. Please sign in again.')
  }
}

function apiOrigin(): string {
  const configured = import.meta.env.VITE_API_ORIGIN || window.location.origin
  const url = new URL(configured)
  const sameOrigin = url.origin === window.location.origin
  const validProtocol = url.protocol === 'https:' || url.protocol === 'http:'
  if (!validProtocol || url.username || url.password || url.pathname !== '/' || url.search || url.hash) {
    throw new Error('The API origin is invalid.')
  }
  if (!sameOrigin && (window.location.protocol !== 'https:' || url.protocol !== 'https:' ||
      url.hostname !== window.location.hostname)) {
    throw new Error('Local HTTP development must use the same-origin Vite API proxy.')
  }
  return url.origin
}

export async function apiRequest(path: string, options: RequestInit = {}): Promise<Response> {
  const response = await fetch(`${apiOrigin()}/api/v1${path}`, {
    ...options,
    credentials: 'include',
    cache: 'no-store',
  })
  if (!response.ok) {
    let detail: string | undefined
    const contentType = response.headers.get('content-type') ?? ''
    if (contentType.includes('json')) {
      try {
        const problem: unknown = await response.clone().json()
        if (typeof problem === 'object' && problem !== null &&
            'detail' in problem && typeof problem.detail === 'string') {
          detail = problem.detail
        }
      } catch {
        detail = undefined
      }
    }
    throw new RequestError(response.status, detail)
  }
  return response
}

export function describeRequestError(error: unknown): string {
  if (error instanceof RequestError) {
    if (error.status === 401) return 'Your session has expired or the credentials are not valid.'
    if (error.status === 403) return 'You do not have permission for this action.'
    if (error.status === 429) return 'Too many requests. Please wait and try again.'
    if (error.detail) return error.detail
    return 'The server could not complete the request. Please try again.'
  }
  if (error instanceof SessionChangedError) return error.message
  if (error instanceof Error && (
    error.message === 'The API origin is invalid.' ||
    error.message === 'Local HTTP development must use the same-origin Vite API proxy.'
  )) return error.message
  return 'The service is unavailable or returned an invalid response. Please try again.'
}

function parseSocietyRoles(value: unknown): SocietyRoles {
  if (typeof value !== 'string') return {}
  const parsed: unknown = JSON.parse(value)
  if (typeof parsed !== 'object' || parsed === null || Array.isArray(parsed)) {
    throw new Error('Invalid society role claims.')
  }
  return Object.fromEntries(
    Object.entries(parsed).map(([societyId, roles]) => {
      if (!Array.isArray(roles) || !roles.every((role) => typeof role === 'string' && role.trim())) {
        throw new Error('Invalid society role claims.')
      }
      return [societyId, [...new Set(roles)]]
    }),
  )
}

function parseSession(value: unknown): Session {
  if (typeof value !== 'object' || value === null ||
      !('accessToken' in value) || typeof value.accessToken !== 'string' ||
      !('expiresAt' in value) || typeof value.expiresAt !== 'string') {
    throw new Error('Invalid session response.')
  }
  const expiresAt = Date.parse(value.expiresAt)
  const parts = value.accessToken.split('.')
  if (!Number.isFinite(expiresAt) || expiresAt <= Date.now() || parts.length !== 3 || !parts[1]) {
    throw new Error('Invalid session response.')
  }
  const payload: unknown = JSON.parse(atob(parts[1].replace(/-/g, '+').replace(/_/g, '/')))
  if (typeof payload !== 'object' || payload === null ||
      !('sid' in payload) || typeof payload.sid !== 'string' || !payload.sid) {
    throw new Error('Invalid session response.')
  }
  const societyRoles = parseSocietyRoles('society_roles' in payload ? payload.society_roles : undefined)
  const isPlatformAdmin = 'platform_admin' in payload && payload.platform_admin === 'true'
  const username = 'username' in payload && typeof payload.username === 'string'
    ? payload.username
    : 'User'
  const displayName = 'display_name' in payload && typeof payload.display_name === 'string'
    ? payload.display_name
    : username
  return {
    accessToken: value.accessToken,
    expiresAt,
    sessionId: payload.sid,
    username,
    displayName,
    isPlatformAdmin,
    societyRoles,
  }
}

async function csrfToken(accessToken?: string): Promise<string> {
  const options = accessToken ? { headers: { Authorization: `Bearer ${accessToken}` } } : {}
  const value: unknown = await (await apiRequest('/auth/antiforgery', options)).json()
  if (typeof value !== 'object' || value === null ||
      !('requestToken' in value) || typeof value.requestToken !== 'string' || !value.requestToken) {
    throw new Error('Invalid antiforgery response.')
  }
  return value.requestToken
}

async function withSessionLock<T>(operation: () => Promise<T>): Promise<T> {
  if (navigator.locks) {
    return navigator.locks.request('smart-society-session', operation)
  }
  return operation()
}

async function refreshUnlocked(expectedSessionId?: string): Promise<Session> {
  const token = await csrfToken()
  const response = await apiRequest('/auth/refresh', {
    method: 'POST',
    headers: { 'X-CSRF-TOKEN': token },
  })
  const session = parseSession(await response.json())
  if (expectedSessionId && session.sessionId !== expectedSessionId) {
    throw new SessionChangedError()
  }
  return session
}

async function refresh(expectedSessionId?: string): Promise<Session> {
  return withSessionLock(() => refreshUnlocked(expectedSessionId))
}

let initialRefresh: Promise<Session> | null = null
function restoreSession(): Promise<Session> {
  if (!initialRefresh) {
    initialRefresh = refresh().finally(() => { initialRefresh = null })
  }
  return initialRefresh
}

export function SessionProvider({ children }: { children: ReactNode }) {
  const [status, setStatus] = useState<SessionContextValue['status']>('loading')
  const [session, setSession] = useState<Session | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    let active = true
    setStatus('loading')
    setError(null)
    restoreSession().then(
      (restored) => {
        if (active) {
          setSession(restored)
          setStatus('signed-in')
        }
      },
      (reason: unknown) => {
        if (active) {
          setSession(null)
          if (reason instanceof RequestError && reason.status === 401) {
            setStatus('signed-out')
          } else {
            setError(describeRequestError(reason))
            setStatus('error')
          }
        }
      },
    )
    return () => { active = false }
  }, [attempt])

  useEffect(() => {
    if (!session) return
    let active = true
    const delay = Math.max(1000, session.expiresAt - Date.now() - 60_000)
    const timer = window.setTimeout(() => {
      refresh(session.sessionId).then(
        (renewed) => { if (active) setSession(renewed) },
        (reason: unknown) => {
          if (active) {
            setSession(null)
            setError(describeRequestError(reason))
            setStatus(reason instanceof SessionChangedError ? 'changed' : 'error')
          }
        },
      )
    }, delay)
    return () => {
      active = false
      window.clearTimeout(timer)
    }
  }, [session])

  const signIn = useCallback(async (username: string, password: string) => {
    const result = await withSessionLock(async () => {
      const token = await csrfToken()
      const response = await apiRequest('/auth/login', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
        body: JSON.stringify({ username, password }),
      })
      const body: unknown = await response.json()
      if (
        typeof body === 'object' &&
        body !== null &&
        'passwordChangeRequired' in body &&
        body.passwordChangeRequired === true &&
        'username' in body &&
        typeof body.username === 'string'
      ) {
        return { requiredUsername: body.username }
      }
      return { session: parseSession(body) }
    })
    if ('requiredUsername' in result) {
      setSession(null)
      setStatus('signed-out')
      return result.requiredUsername
    }
    setSession(result.session)
    setError(null)
    setStatus('signed-in')
    return null
  }, [])

  const changePassword = useCallback(async (
    username: string,
    currentPassword: string,
    newPassword: string,
  ) => {
    const token = await csrfToken()
    await apiRequest('/auth/password/change', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
      body: JSON.stringify({ username, currentPassword, newPassword }),
    })
    setSession(null)
    setError(null)
    setStatus('signed-out')
  }, [])

  const signOut = useCallback(async () => {
    if (!session) throw new Error('No active session.')
    try {
      await withSessionLock(async () => {
        const current = await refreshUnlocked(session.sessionId)
        const token = await csrfToken(current.accessToken)
        await apiRequest('/auth/logout', {
          method: 'POST',
          headers: { 'X-CSRF-TOKEN': token, Authorization: `Bearer ${current.accessToken}` },
        })
      })
    } catch (reason) {
      if (reason instanceof SessionChangedError) {
        setSession(null)
        setError(reason.message)
        setStatus('changed')
      }
      throw reason
    }
    setSession(null)
    setError(null)
    setStatus('signed-out')
  }, [session])

  const retry = useCallback(() => setAttempt((current) => current + 1), [])
  const dismissChangedSession = useCallback(() => {
    setError(null)
    setStatus('signed-out')
  }, [])
  const value = useMemo(
    () => ({
      status,
      session,
      error,
      signIn,
      changePassword,
      signOut,
      retry,
      dismissChangedSession,
    }),
    [
      status,
      session,
      error,
      signIn,
      changePassword,
      signOut,
      retry,
      dismissChangedSession,
    ],
  )
  return <SessionContext.Provider value={value}>{children}</SessionContext.Provider>
}

export function useSession(): SessionContextValue {
  const context = useContext(SessionContext)
  if (!context) throw new Error('SessionProvider is required.')
  return context
}

export function rolesForSociety(session: Session | null, societyId: string): readonly string[] {
  return session?.societyRoles[societyId] ?? []
}
