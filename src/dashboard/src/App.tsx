import React, { useState } from 'react';
import { useSignalR } from './hooks/useSignalR';
import { MetricCard } from './components/MetricCard';
import { SparklineChart } from './components/SparklineChart';
import { TelemetryTable } from './components/TelemetryTable';
import { ConnectionStatus } from './components/ConnectionStatus';

export const App: React.FC = () => {
  const {
    connectionState,
    hubUrl,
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
  } = useSignalR();

  const [isSubmitting, setIsSubmitting] = useState(false);
  const [testResult, setTestResult] = useState<string | null>(null);

  // Function to dispatch HTTP POST to the Minimal API Ingestion Layer
  const sendTicketRequest = async (count: number = 1) => {
    setIsSubmitting(true);
    setTestResult(null);

    try {
      // First get a dev token from the API
      let token = '';
      try {
        const tokenRes = await fetch('http://localhost:5100/api/dev/token');
        if (tokenRes.ok) {
          const tokenJson = await tokenRes.json();
          token = tokenJson.token;
        }
      } catch {
        // Dev token endpoint may not be reachable if backend is offline
      }

      const promises = Array.from({ length: count }).map(async (_, idx) => {
        const userId = `web-user-${Date.now()}-${idx}`;
        const headers: Record<string, string> = {
          'Content-Type': 'application/json',
        };
        if (token) {
          headers['Authorization'] = `Bearer ${token}`;
        }

        const res = await fetch('http://localhost:5100/api/tickets/request', {
          method: 'POST',
          headers,
          body: JSON.stringify({
            categoryId: 1,
            userId,
          }),
        });

        return res.status;
      });

      const results = await Promise.all(promises);
      const accepted = results.filter((s) => s === 202).length;
      setTestResult(`DISPATCHED ${count} REQ // ACCEPTED: ${accepted} (HTTP 202)`);
    } catch {
      setTestResult(`API OFFLINE: START THE INGESTION API AT PORT 5100`);
    } finally {
      setIsSubmitting(false);
    }
  };

  // Manual simulation tick for instant UI verification without live backend
  const triggerSimulationTick = () => {
    const isSuccess = ticketsAvailable > 0 && Math.random() > 0.4;
    const newAvailable = isSuccess ? Math.max(0, ticketsAvailable - 1) : ticketsAvailable;
    const newSuccesses = isSuccess ? totalSuccesses + 1 : totalSuccesses;
    const newRejections = !isSuccess ? totalRejections + 1 : totalRejections;
    const simulatedRps = Math.floor(Math.random() * 850) + 150;
    const latency = Math.floor(Math.random() * 15) + 3;

    pushManualEvent({
      type: 'metrics',
      timestamp: Date.now(),
      ticketsAvailable: newAvailable,
      queueDepth: Math.floor(Math.random() * 25),
      totalRejections: newRejections,
      totalSuccesses: newSuccesses,
      lockAcquisitions: lockAcquisitions + 1,
      lockFailures: lockFailures + (isSuccess ? 0 : 1),
      requestsPerSecond: simulatedRps,
      detail: isSuccess
        ? `CONFIRMED | uuid-${Date.now().toString().slice(-6)} | seat=${6 - newAvailable} | ${latency}ms`
        : `REJECTED | uuid-${Date.now().toString().slice(-6)} | category=1 | ${latency}ms`,
    });
  };

  return (
    <div className="telemetry-app">
      {/* Header Bar */}
      <header className="system-header">
        <div className="system-title-block">
          <div className="system-title">TICKET EXCHANGE // TELEMETRY CONSOLE</div>
          <div className="system-subtitle">
            ARCHITECTURE: .NET 8 MINIMAL API // REDIS STREAMS // REDLOCK // POSTGRESQL ROW LOCKS
          </div>
        </div>

        <ConnectionStatus state={connectionState} endpoint={hubUrl} />
      </header>

      {/* Three Massive Hard-Edged Metric Cards */}
      <section className="massive-metrics-grid">
        <MetricCard
          label="TICKETS AVAILABLE"
          value={ticketsAvailable}
          tag="CATEGORY: VIP (ID: 1)"
          subtext="HARD LIMIT: 5 SEATS"
          isDanger={ticketsAvailable === 0}
        />

        <MetricCard
          label="QUEUE DEPTH"
          value={queueDepth}
          tag="REDIS STREAM: XREADGROUP"
          subtext="PENDING CONSUMPTION"
        />

        <MetricCard
          label="REJECTIONS"
          value={totalRejections}
          tag="ZERO DOUBLE-BOOKING SHIELD"
          subtext="CONCURRENCY SAFETY NET"
          isDanger={totalRejections > 0}
        />
      </section>

      {/* Secondary Metrics Strip */}
      <section className="secondary-metrics-strip">
        <div className="secondary-card">
          <div className="secondary-label">CONFIRMED BOOKINGS</div>
          <div className="secondary-value" style={{ color: '#008800' }}>
            {totalSuccesses}
          </div>
        </div>

        <div className="secondary-card">
          <div className="secondary-label">LOCK ACQUISITIONS</div>
          <div className="secondary-value">
            {lockAcquisitions}
          </div>
        </div>

        <div className="secondary-card">
          <div className="secondary-label">LOCK CONTENTIONS / FAILS</div>
          <div className="secondary-value" style={{ color: lockFailures > 0 ? '#CC0000' : '#000000' }}>
            {lockFailures}
          </div>
        </div>

        <div className="secondary-card">
          <div className="secondary-label">INGESTION VELOCITY</div>
          <div className="secondary-value">
            {currentRps.toFixed(1)} <span style={{ fontSize: '13px', fontWeight: 500 }}>REQ/S</span>
          </div>
        </div>
      </section>

      {/* Operational Panels */}
      <section className="operational-grid">
        {/* Left: Sparkline Chart */}
        <div className="panel-container">
          <div className="panel-header">
            <span className="panel-title">REQUESTS PER SECOND [RPS]</span>
            <span className="panel-status">[SNAP_VIEW]</span>
          </div>
          <div className="panel-body">
            <SparklineChart data={rpsHistory} currentRps={currentRps} />
          </div>
        </div>

        {/* Right: Raw Telemetry Table */}
        <div className="panel-container">
          <div className="panel-header">
            <span className="panel-title">RAW TELEMETRY AUDIT LOG</span>
            <span className="panel-status">[MS_PRECISION]</span>
          </div>
          <div className="panel-body">
            <TelemetryTable logs={logs} />
          </div>
        </div>
      </section>

      {/* Control & Dispatch Bar */}
      <section className="control-bar">
        <div className="control-info">
          <div className="control-label">DISPATCH CONCURRENCY PROBE</div>
          <div className="control-subtext">
            SUBMITS DIRECT HTTP POSTS TO INGESTION API [PORT 5100] // ZERO PROCESSING INGESTION
          </div>
          {testResult && (
            <div className="mono" style={{ fontSize: '11px', fontWeight: 700, marginTop: '4px' }}>
              &gt; {testResult}
            </div>
          )}
        </div>

        <div className="control-actions">
          <button
            type="button"
            className="btn-brutalist"
            onClick={() => sendTicketRequest(1)}
            disabled={isSubmitting}
          >
            DISPATCH 1X REQ
          </button>

          <button
            type="button"
            className="btn-brutalist btn-primary"
            onClick={() => sendTicketRequest(10)}
            disabled={isSubmitting}
          >
            BURST 10X CONCURRENT
          </button>

          <button
            type="button"
            className="btn-brutalist"
            onClick={triggerSimulationTick}
          >
            SIMULATE TELEMETRY TICK
          </button>
        </div>
      </section>
    </div>
  );
};

export default App;
