export interface TrackSummary {
  id: string
  title: string
  artist: string | null
  durationMs: number
  audioUrl: string
}

export interface Segment {
  programId: string
  index: number
  startsAt: string
  endsAt: string
  offsetAtStartMs: number
  track: TrackSummary
}

export type StationStatus = 'notStarted' | 'onAir' | 'closed' | 'paused'

export interface NowPlaying {
  stationSlug: string
  stationName: string
  serverTime: string
  status: StationStatus
  programId: string | null
  current: Segment | null
  segments: Segment[]
  nextOpening: string | null
  validUntil: string
  timeZoneId: string
}

export interface Track {
  id: string
  title: string
  artist: string | null
  durationMs: number
  contentType: string
  sizeBytes: number
  licenseSource: string
  licenseUrl: string | null
  status: 'active' | 'archived'
  uploadedAt: string
  uploadedBy: string
  audioUrl: string
}

export interface Paged<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
}

export interface PlaylistSummary {
  id: string
  name: string
  description: string | null
  trackCount: number
  totalDurationMs: number
  updatedAt: string
  version: number
}

export interface PlaylistItem {
  position: number
  trackId: string
  title: string
  artist: string | null
  durationMs: number
  isActive: boolean
}

export interface Playlist {
  id: string
  name: string
  description: string | null
  items: PlaylistItem[]
  totalDurationMs: number
  version: number
}

export interface Branch {
  id: string
  name: string
  city: string | null
  code: string
  isActive: boolean
  openingHours: string | null
}

export interface Listener {
  clientId: string
  branchCode: string | null
  branchName: string | null
  state: string
  trackId: string | null
  driftMs: number | null
  roundTripMs: number | null
  device: string | null
  lastSeen: string
}

export interface Dashboard {
  generatedAt: string
  listenerCount: number
  inSyncCount: number
  medianAbsDriftMs: number | null
  listeners: Listener[]
  branches: { id: string; code: string; name: string; city: string | null; isActive: boolean; isOnline: boolean; devices: number }[]
}

export interface OperatingWindow {
  day: number
  opens: string
  closes: string
}

export interface Me {
  email: string
  displayName: string
  roles: string[]
  canEdit: boolean
}

export interface AuditEntry {
  occurredAt: string
  actor: string
  action: string
  entityType: string
  entityId: string | null
  details: string | null
}

export interface ProgramHistory {
  programId: string
  sequence: number
  reason: string
  anchorUtc: string
  createdAt: string
  endedAt: string | null
  trackCount: number
  cycleDurationMs: number
}
