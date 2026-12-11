import { useEffect, useState } from 'react';

// The model doesn't report progress, so it is estimated from how long recent uploads took.
const KEY = 'docledger.uploadSeconds';
const FIRST_GUESS = 60;

function loadTimes() {
  try {
    const times = JSON.parse(localStorage.getItem(KEY));
    return Array.isArray(times) ? times.filter((t) => t > 0) : [];
  } catch {
    return [];
  }
}

export function recordDuration(seconds) {
  try {
    localStorage.setItem(KEY, JSON.stringify([...loadTimes(), seconds].slice(-5)));
  } catch {
    // Without storage every estimate is just the first guess.
  }
}

const clock = (seconds) => {
  const s = Math.ceil(seconds);
  return s < 60 ? `${s}s` : `${Math.floor(s / 60)}m ${s % 60}s`;
};

export default function UploadProgress({ startedAt }) {
  const [now, setNow] = useState(startedAt);
  const [times] = useState(loadTimes);

  useEffect(() => {
    const id = setInterval(() => setNow(Date.now()), 500);
    return () => clearInterval(id);
  }, []);

  const expected = times.length ? times.reduce((a, b) => a + b, 0) / times.length : FIRST_GUESS;
  const elapsed = Math.max(0, now - startedAt) / 1000;
  const ratio = elapsed / expected;

  // Steady up to 90%, then creep toward 99%. Only a finished upload is 100%.
  const percent = Math.floor(ratio < 0.9 ? ratio * 100 : 99 - 9 * Math.exp(-(ratio - 0.9) * 2));

  const remaining =
    ratio < 1 ? `about ${clock(expected - elapsed)} left` : 'taking longer than expected';

  return (
    <div>
      <progress max="100" value={percent} aria-label="Estimated reading progress" />
      <div className="progress-text muted">
        <span>{percent}% (estimated)</span>
        <span>{remaining}</span>
      </div>
      {times.length === 0 && <p className="muted">First upload, so this is a rough guess.</p>}
    </div>
  );
}
