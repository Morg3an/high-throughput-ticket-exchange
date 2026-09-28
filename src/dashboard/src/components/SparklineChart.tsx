import React, { useMemo } from 'react';

interface SparklineChartProps {
  data: number[];
  currentRps: number;
  maxPoints?: number;
}

export const SparklineChart: React.FC<SparklineChartProps> = ({
  data,
  currentRps,
  maxPoints = 40,
}) => {
  const points = useMemo(() => {
    // Fill to maxPoints if needed
    const padded = data.length < maxPoints 
      ? [...Array(maxPoints - data.length).fill(0), ...data]
      : data.slice(-maxPoints);

    const maxVal = Math.max(...padded, 10);
    const minVal = 0;
    const range = maxVal - minVal || 1;

    const width = 600;
    const height = 180;
    const padding = 10;
    const chartHeight = height - padding * 2;
    const chartWidth = width - padding * 2;

    const coords = padded.map((val, idx) => {
      const x = padding + (idx / (maxPoints - 1)) * chartWidth;
      const y = height - padding - ((val - minVal) / range) * chartHeight;
      return `${x.toFixed(1)},${y.toFixed(1)}`;
    });

    return {
      pointsString: coords.join(' '),
      maxVal,
      minVal,
      lastCoord: coords[coords.length - 1],
    };
  }, [data, maxPoints]);

  return (
    <div>
      <div className="chart-container" style={{ height: '180px' }}>
        <svg
          viewBox="0 0 600 180"
          preserveAspectRatio="none"
          style={{ width: '100%', height: '100%', border: '1px solid #000000', backgroundColor: '#FFFFFF' }}
        >
          {/* Brutalist Grid Lines */}
          <line x1="0" y1="45" x2="600" y2="45" stroke="#E5E5E5" strokeWidth="1" strokeDasharray="4 2" />
          <line x1="0" y1="90" x2="600" y2="90" stroke="#E5E5E5" strokeWidth="1" strokeDasharray="4 2" />
          <line x1="0" y1="135" x2="600" y2="135" stroke="#E5E5E5" strokeWidth="1" strokeDasharray="4 2" />

          {/* Stark Black Sparkline */}
          <polyline
            fill="none"
            stroke="#000000"
            strokeWidth="2.5"
            strokeLinejoin="miter"
            strokeLinecap="square"
            points={points.pointsString}
          />
        </svg>
      </div>

      <div className="chart-stats">
        <span>CURRENT: {currentRps.toFixed(1)} REQ/S</span>
        <span>PEAK: {points.maxVal.toFixed(1)} REQ/S</span>
        <span>WINDOW: {maxPoints * 2}S</span>
      </div>
    </div>
  );
};
