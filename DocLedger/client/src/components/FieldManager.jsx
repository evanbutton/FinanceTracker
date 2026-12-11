import { useState } from 'react';
import { KINDS } from '../api.js';

const empty = { name: '', hint: '', kind: 'Money', isAdditive: true };

export default function FieldManager({ fields, onCreate, onDelete }) {
  const [form, setForm] = useState(empty);
  const [error, setError] = useState('');
  const update = (key) => (e) => setForm({ ...form, [key]: e.target.type === 'checkbox' ? e.target.checked : e.target.value });
  const numeric = form.kind === 'Money' || form.kind === 'Number';

  async function handleSubmit(e) {
    e.preventDefault();
    setError('');
    try {
      await onCreate({ ...form, hint: form.hint || null, isAdditive: numeric && form.isAdditive });
      setForm(empty);
    } catch (err) {
      setError(err.message);
    }
  }

  return (
    <form className="card form" onSubmit={handleSubmit}>
      <h2>Fields to find</h2>
      <ul className="fields">
        {fields.map((f) => (
          <li key={f.id}>
            <span>{f.name} <span className="muted">{f.kind}</span></span>
            <button type="button" className="link" onClick={() => onDelete(f)} aria-label={`Remove ${f.name}`}>Remove</button>
          </li>
        ))}
      </ul>
      <label>
        Name or phrase
        <input required maxLength={100} placeholder="e.g. Federal Withholding" value={form.name} onChange={update('name')} />
      </label>
      <label>
        Hint for the model (optional)
        <input maxLength={300} value={form.hint} onChange={update('hint')} />
      </label>
      <label>
        Type
        <select value={form.kind} onChange={update('kind')}>
          {KINDS.map((k) => <option key={k}>{k}</option>)}
        </select>
      </label>
      {numeric && (
        <label className="check">
          <input type="checkbox" checked={form.isAdditive} onChange={update('isAdditive')} />
          Add up across documents
        </label>
      )}
      {error && <p className="error" role="alert">{error}</p>}
      <button type="submit">Add field</button>
      <p className="muted">New fields apply to later uploads. To re-read a PDF, delete it and upload it again.</p>
    </form>
  );
}
