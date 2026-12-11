import { useState } from 'react';
import { api } from '../api.js';

function download(csv) {
  // The byte-order mark tells Excel the file is UTF-8.
  const url = URL.createObjectURL(new Blob(['﻿', csv], { type: 'text/csv;charset=utf-8' }));
  const link = document.createElement('a');
  link.href = url;
  link.download = 'transactions.csv';
  link.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

export default function CsvExport({ token, onError }) {
  const [busy, setBusy] = useState(false);
  const [result, setResult] = useState(null);
  const [error, setError] = useState('');

  async function handleChange(e) {
    const input = e.target;
    let files = [...input.files];
    // Where both name.pdf and name-ocr.pdf were picked, send only the OCR copy.
    const names = new Set(files.map((f) => f.name.toLowerCase()));
    files = files.filter((f) => !names.has(f.name.toLowerCase().replace(/\.pdf$/, '-ocr.pdf')));
    if (!files.length) return;

    setBusy(true);
    setError('');
    setResult(null);
    try {
      setResult(await api.tablesCsv(token, files));
    } catch (err) {
      if (err.status === 401) onError(err);
      else setError(err.message);
    } finally {
      setBusy(false);
      input.value = '';
    }
  }

  const problems = result?.files.filter((f) => f.error || f.toCheck) ?? [];
  const rows = result?.files.reduce((sum, f) => sum + f.rows, 0) ?? 0;

  return (
    <div className="card form">
      <h2>Statements to CSV</h2>
      <input type="file" accept="application/pdf,.pdf" multiple disabled={busy} onChange={handleChange} aria-label="Choose statements to convert" />
      <p className="muted" role="status">
        {busy ? 'Reading tables…' : result ? `${rows} rows from ${result.files.length} file(s).` : 'Uses no model. Nothing is saved.'}
      </p>
      {problems.map((f, i) => (
        <p className="error" key={i}>
          {f.fileName}: {f.error ?? `${f.toCheck} row(s) marked CHECK`}
        </p>
      ))}
      {error && <p className="error" role="alert">{error}</p>}
      {result?.csv && (
        <button type="button" onClick={() => download(result.csv)}>Download CSV</button>
      )}
    </div>
  );
}
