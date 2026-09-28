import http from 'k6/http';
import { check, sleep } from 'k6';

// Soak test: Sustained concurrency over duration
export const options = {
  stages: [
    { duration: '30s', target: 50 },  // Ramp up
    { duration: '2m', target: 50 },   // Sustained load
    { duration: '30s', target: 0 },   // Ramp down
  ],
  thresholds: {
    http_req_failed: ['rate<0.01'],
    http_req_duration: ['p(95)<100'],
  },
};

const BASE_URL = __ENV.API_URL || 'http://localhost:5100';

export function setup() {
  const tokenRes = http.get(`${BASE_URL}/api/dev/token`);
  let token = '';
  if (tokenRes.status === 200) {
    const body = JSON.parse(tokenRes.body);
    token = body.token;
  }
  return { token };
}

export default function (data) {
  const userId = `soak-user-${__VU}-${__ITER}`;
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
  });

  sleep(0.01);
}
