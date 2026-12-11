import { useRef, useState } from 'react';
import UploadProgress, { recordDuration } from './UploadProgress.jsx';

export default function UploadForm({ onUpload }) {
  const [busy, setBusy] = useState('');
  const [errors, setErrors] = useState([]);
  const [startedAt, setStartedAt] = useState(null);
  const [notice, setNotice] = useState('');
  const controller = useRef(null);

  async function handleChange(e) {
    const input = e.target;
    const files = [...input.files];
    setErrors([]);
    setNotice('');
    // One controller per batch: Cancel stops this file and the ones queued after it.
    const { signal } = (controller.current = new AbortController());
    // One at a time: a local model handles a single request best.
    for (const [i, file] of files.entries()) {
      setBusy(`Reading ${i + 1} of ${files.length}: ${file.name}`);
      const start = Date.now();
      setStartedAt(start);
      try {
        await onUpload(file, signal);
        recordDuration((Date.now() - start) / 1000);
      } catch (err) {
        if (signal.aborted) {
          setNotice(`Cancelled while reading ${file.name}.`);
          break;
        }
        setErrors((list) => [...list, `${file.name}: ${err.message}`]);
      }
    }
    setStartedAt(null);
    setBusy('');
    input.value = '';
  }

  return (
    <div className="card form">
      <h2>Upload PDFs</h2>
      <input type="file" accept="application/pdf,.pdf" multiple disabled={!!busy} onChange={handleChange} aria-label="Choose PDF files" />
      {startedAt && <UploadProgress key={startedAt} startedAt={startedAt} />}
      {startedAt && (
        <button type="button" className="danger" onClick={() => controller.current.abort()}>
          Cancel
        </button>
      )}
      <p className="muted" role="status">{busy || notice || 'Processed on this machine. The PDF itself is not saved.'}</p>
      {errors.map((message) => (
        <p className="error" role="alert" key={message}>{message}</p>
      ))}
    </div>
  );
}
