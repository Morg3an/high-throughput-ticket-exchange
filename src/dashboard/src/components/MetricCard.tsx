import React from 'react';

interface MetricCardProps {
  label: string;
  value: number | string;
  tag?: string;
  subtext?: string;
  unit?: string;
  isDanger?: boolean;
}

export const MetricCard: React.FC<MetricCardProps> = ({
  label,
  value,
  tag,
  subtext,
  unit,
  isDanger = false,
}) => {
  return (
    <div
      className="metric-card-massive"
      style={isDanger ? { borderColor: '#CC0000', boxShadow: '4px 4px 0px #CC0000' } : undefined}
    >
      <div className="metric-card-header">
        <span className="metric-label">{label}</span>
        {tag && <span className="metric-tag">{tag}</span>}
      </div>

      <div className="metric-value-huge">
        {typeof value === 'number' ? value.toLocaleString() : value}
        {unit && <span style={{ fontSize: '20px', marginLeft: '6px', fontWeight: 600 }}>{unit}</span>}
      </div>

      <div className="metric-footer">
        <span>{subtext || 'REALTIME_TELEMETRY'}</span>
        <span>SNAP_MODE</span>
      </div>
    </div>
  );
};
