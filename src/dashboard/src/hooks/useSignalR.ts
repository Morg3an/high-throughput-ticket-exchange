import { useEffect, useState, useRef, useCallback } from 'react';
import * as signalR from '@microsoft/signalr';
import type { TelemetryEvent, TelemetryLogEntry, ConnectionState } from '../types/telemetry';

const HUB_URL = 'http://localhost:5200/hubs/telemetry';

export function useSignalR() {
  const [connectionState, setConnectionState] = useState<ConnectionState>('DISCONNECTED');
  const [ticketsAvailable, setTicketsAvailable] = useState<number>(5);
  const [queueDepth, setQueueDepth] = useState<number>(0);
  const [totalRejections, setTotalRejections] = useState<number>(0);
  const [totalSuccesses, setTotalSuccesses] = useState<number>(0);
  const [lockAcquisitions, setLockAcquisitions] = useState<number>(0);
  const [lockFailures, setLockFailures] = useState<number>(0);
  const [currentRps, setCurrentRps] = useState<number>(0);
  const [rpsHistory, setRpsHistory] = useState<number[]>(() => Array(40).fill(0));
  const [logs, setLogs] = useState<TelemetryLogEntry[]>([]);

  const connectionRef = useRef<signalR.HubConnection | null>(null);

  const formatTimestamp = (ms: number): string => {
    const d = new Date(ms);
    const h = String(d.getHours()).padStart(2, '0');
    const m = String(d.getMinutes()).padStart(2, '0');
    const s = String(d.getSeconds()).padStart(2, '0');
    const millis = String(d.getMilliseconds()).padStart(3, '0');
    return `${h}:${m}:${s}.${millis}`;
  };

  const handleTelemetryEvent = useCallback((event: TelemetryEvent) => {
    const now = event.timestamp || Date.now();
    const timeFormatted = formatTimestamp(now);

    setTicketsAvailable(event.ticketsAvailable);
    setQueueDepth(event.queueDepth);
    setTotalRejections(event.totalRejections);
    setTotalSuccesses(event.totalSuccesses);
    setLockAcquisitions(event.lockAcquisitions);
    setLockFailures(event.lockFailures);
    setCurrentRps(event.requestsPerSecond);

    setRpsHistory((prev) => {
      const next = [...prev.slice(1), event.requestsPerSecond];
      return next;
    });

    if (event.detail) {
      let action = 'OPERATION';
      let target = 'SYSTEM';
      let outcome: TelemetryLogEntry['outcome'] = 'INFO';
      let latencyMs: number | undefined;

      const detail = event.detail;
      if (detail.startsWith('CONFIRMED')) {
        action = 'SEAT_ALLOCATED';
        outcome = 'SUCCESS';
        target = detail.includes('seat=') ? detail.split('|')[2]?.trim() || 'VIP' : 'VIP';
      } else if (detail.startsWith('REJECTED')) {
        action = 'CAPACITY_EXCEEDED';
        outcome = 'REJECTED';
        target = 'CATEGORY:1 (VIP)';
      } else if (detail.startsWith('LOCK_FAIL')) {
        action = 'REDLOCK_ACQUIRE';
        outcome = 'LOCK_FAILED';
        target = 'lock:category:1';
      } else if (detail.startsWith('LOCK_ACQUIRED')) {
        action = 'REDLOCK_ACQUIRE';
        outcome = 'LOCK_ACQUIRED';
        target = 'lock:category:1';
      }

      if (detail.includes('ms')) {
        const match = detail.match(/(\d+)ms/);
        if (match) latencyMs = parseInt(match[1], 10);
      }

      const newLog: TelemetryLogEntry = {
        id: `${now}-${Math.random()}`,
        timestamp: now,
        timeFormatted,
        action,
        target,
        outcome,
        latencyMs,
        raw: detail,
      };

      setLogs((prev) => [newLog, ...prev.slice(0, 49)]); // keep last 50 entries
    }
  }, []);

  useEffect(() => {
    const connection = new signalR.HubConnectionBuilder()
      .withUrl(HUB_URL, {
        skipNegotiation: false,
        transport: signalR.HttpTransportType.WebSockets | signalR.HttpTransportType.LongPolling,
      })
      .withAutomaticReconnect([0, 1000, 2000, 5000])
      .configureLogging(signalR.LogLevel.Warning)
      .build();

    connectionRef.current = connection;

    connection.on('ReceiveTelemetry', (event: TelemetryEvent) => {
      handleTelemetryEvent(event);
    });

    connection.onreconnecting(() => {
      setConnectionState('RECONNECTING');
    });

    connection.onreconnected(() => {
      setConnectionState('CONNECTED');
    });

    connection.onclose(() => {
      setConnectionState('DISCONNECTED');
    });

    setConnectionState('CONNECTING');
    connection
      .start()
      .then(() => {
        setConnectionState('CONNECTED');
      })
      .catch((err) => {
        console.warn('SignalR connection failed, will retry or idle:', err);
        setConnectionState('DISCONNECTED');
      });

    return () => {
      connection.stop();
    };
  }, [handleTelemetryEvent]);

  // Method to push mock/manual telemetry for testing the UI
  const pushManualEvent = useCallback((event: TelemetryEvent) => {
    handleTelemetryEvent(event);
  }, [handleTelemetryEvent]);

  return {
    connectionState,
    hubUrl: HUB_URL,
    ticketsAvailable,
    queueDepth,
    totalRejections,
    totalSuccesses,
    lockAcquisitions,
    lockFailures,
    currentRps,
    rpsHistory,
    logs,
    pushManualEvent,
  };
}
