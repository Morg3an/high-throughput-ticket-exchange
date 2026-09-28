import React from 'react';
import type { ConnectionState } from '../types/telemetry';

interface ConnectionStatusProps {
  state: ConnectionState;
  endpoint: string;
}

export const ConnectionStatus: React.FC<ConnectionStatusProps> = ({ state, endpoint }) => {
  let badgeClass = 'badge-disconnected';
  if (state === 'CONNECTED') {
    badgeClass = 'badge-connected';
  } else if (state === 'CONNECTING' || state === 'RECONNECTING') {
    badgeClass = 'badge-connecting';
  }

  return (
    <div className="system-badges">
      <span className="mono" style={{ fontSize: '11px', color: '#555555' }}>
        ENDPOINT: {endpoint}
      </span>
      <span className={`badge ${badgeClass}`}>
        [{state}]
      </span>
    </div>
  );
};
