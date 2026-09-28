import http from 'k6/http';
import { check, sleep } from 'k6';

// Spike test: 10,000 requests competing for 5 VIP seats
export const options = {
  scenarios: {
    spike_bombardment: {
      executor: 'shared-iterations',
      vus: 100,
      iterations: 10000,
      maxDuration: '1m',
    },
  },
  thresholds: {
    http_req_failed: ['rate<0.01'], // 99% HTTP requests must succeed with 202
    http_req_duration: ['p(95)<50'], // Ingestion API must be sub-50ms non-blocking
  },
};

const BASE_URL = __ENV.API_URL || 'http://localhost:5100';

export function setup() {
  // Obtain dev token from ingestion API
  const tokenRes = http.get(`${BASE_URL}/api/dev/token`);
  let token = '';
  if (tokenRes.status === 200) {
    const body = JSON.parse(tokenRes.body);
    token = body.token;
  }
  return { token };
}

export default function (data) {
  const userId = `k6-user-${__VU}-${__ITER}`;
  const payload = JSON.stringify({
    categoryId: 1,
    userId: userId,
  });

  const params = {
    headers: {
      'Content-Type': 'application/json',
      Authorization: `Bearer ${data.token}`,
    },
  };

  const res = http.post(`${BASE_URL}/api/tickets/request`, payload, params);

  check(res, {
    'status is 202 Accepted': (r) => r.status === 202,
    'has trackingId': (r) => {
      try {
        const body = JSON.parse(r.body);
        return body.trackingId && body.trackingId.length > 0;
      } catch {
        return false;
      }
    },
  });
}
