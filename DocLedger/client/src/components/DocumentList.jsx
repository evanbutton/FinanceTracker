import { formatValue } from '../format.js';

export default function DocumentList({ items, onDateChange, onDelete }) {
  if (items.length === 0) return <p className="empty">No documents match.</p>;

  return items.map((d) => (
    <article className="doc" key={d.id}>
      <div className="doc-head">
        <strong>{d.fileName}</strong>
        <div className="check">
          <input
            type="date"
            // Uncontrolled and saved on blur, so a half-typed year isn't submitted.
            key={d.documentDate ?? 'none'}
            defaultValue={d.documentDate ?? ''}
            onBlur={(e) => e.target.value !== (d.documentDate ?? '') && onDateChange(d, e.target.value || null)}
            aria-label={`Document date for ${d.fileName}`}
          />
          <button className="danger" onClick={() => onDelete(d)}>Delete</button>
        </div>
      </div>
      {d.values.length === 0 ? (
        <p className="muted">No tracked fields were found.</p>
      ) : (
        <div className="table-wrap">
          <table>
            <thead>
              <tr><th>Field</th><th>Value</th><th>Found in</th></tr>
            </thead>
            <tbody>
              {d.values.map((v) => (
                <tr key={v.fieldId}>
                  <td>{v.field}</td>
                  <td>{v.number !== null ? formatValue(v.number, v.kind) : v.rawText}</td>
                  <td className="muted">p.{v.page}: {v.sourceLine}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </article>
  ));
}
