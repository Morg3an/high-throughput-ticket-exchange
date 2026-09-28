import React from 'react';
import type { TelemetryLogEntry } from '../types/telemetry';

interface TelemetryTableProps {
  logs: TelemetryLogEntry[];
}

export const TelemetryTable: React.FC<TelemetryTableProps> = ({ logs }) => {
  return (
    <div className="table-scroll-wrapper">
      <table className="telemetry-table">
        <thead>
          <tr>
            <th style={{ width: '130px' }}>TIMESTAMP (MS)</th>
            <th style={{ width: '140px' }}>OPERATION</th>
            <th>TARGET / RESOURCE</th>
            <th style={{ width: '100px' }}>OUTCOME</th>
            <th style={{ width: '80px', textAlign: 'right' }}>LATENCY</th>
          </tr>
        </thead>
        <tbody>
          {logs.length === 0 ? (
            <tr>
              <td colSpan={5} style={{ textAlign: 'center', padding: '24px', color: '#888888' }}>
                AWAITING_TELEMETRY_STREAM...
              </td>
            </tr>
          ) : (
            logs.map((entry) => {
              let outcomeClass = 'status-cell-lock';
              if (entry.outcome === 'SUCCESS' || entry.outcome === 'LOCK_ACQUIRED') {
                outcomeClass = 'status-cell-ok';
              } else if (entry.outcome === 'REJECTED' || entry.outcome === 'LOCK_FAILED') {
                outcomeClass = 'status-cell-err';
              }

              return (
                <tr key={entry.id}>
                  <td className="mono" style={{ color: '#555555' }}>
                    {entry.timeFormatted}
                  </td>
                  <td className="mono" style={{ fontWeight: 600 }}>
                    {entry.action}
                  </td>
                  <td className="mono" style={{ overflow: 'hidden', textOverflow: 'ellipsis' }}>
                    {entry.target}
                  </td>
                  <td className={`mono ${outcomeClass}`}>
                    [{entry.outcome}]
                  </td>
                  <td className="mono" style={{ textAlign: 'right' }}>
                    {entry.latencyMs !== undefined ? `${entry.latencyMs}ms` : '--'}
                  </td>
                </tr>
              );
            })
          )}
        </tbody>
      </table>
    </div>
  );
};
