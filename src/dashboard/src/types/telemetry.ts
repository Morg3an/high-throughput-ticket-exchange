export interface TelemetryEvent {
  type: string;
  timestamp: number;
  ticketsAvailable: number;
  queueDepth: number;
  totalRejections: number;
  totalSuccesses: number;
  lockAcquisitions: number;
  lockFailures: number;
  requestsPerSecond: number;
  detail?: string | null;
}

export interface TelemetryLogEntry {
  id: string;
  timestamp: number;
  timeFormatted: string;
  action: string;
  target: string;
  outcome: 'SUCCESS' | 'REJECTED' | 'LOCK_ACQUIRED' | 'LOCK_FAILED' | 'INFO';
  latencyMs?: number;
  raw: string;
}

export type ConnectionState = 'DISCONNECTED' | 'CONNECTING' | 'CONNECTED' | 'RECONNECTING';
