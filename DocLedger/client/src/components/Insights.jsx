import { useEffect, useState } from 'react';
import { Bar, BarChart, CartesianGrid, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import { api } from '../api.js';
import { formatDate, formatMonth, formatTick, formatValue, toTime } from '../format.js';

const axis = { stroke: 'var(--border)', tick: { fill: 'var(--muted)', fontSize: 12 }, tickLine: false };

function ChartTooltip({ active, payload, kind, title }) {
  if (!active || !payload?.length) return null;
  const point = payload[0].payload;
  return (
    <div className="tooltip">
      <strong>{formatValue(payload[0].value, kind)}</strong>
      <div className="muted">{title(point)}</div>
    </div>
  );
}

export default function Insights({ token, fields, version, onError }) {
  const numeric = fields.filter((f) => f.kind === 'Money' || f.kind === 'Number');
  const [selected, setSelected] = useState(null);
  const field = numeric.find((f) => f.id === selected) ?? numeric[0];
  const [result, setResult] = useState(null);

  useEffect(() => {
    if (!field) return undefined;
    let stale = false;
    api.insights(token, field.id)
      .then((data) => !stale && setResult({ fieldId: field.id, data }))
      .catch((err) => !stale && onError(err));
    return () => {
      stale = true;
    };
  }, [token, field?.id, version, onError]);

  if (!field) return <section className="card"><p className="empty">Add a Money or Number field to see charts.</p></section>;

  const data = result?.fieldId === field.id ? result.data : null;
  const series = data?.series.map((p) => ({ ...p, time: toTime(p.date) })) ?? [];
  const tiles = data && [
    ['Latest', data.latest],
    ...(field.isAdditive ? [['Total', data.total]] : []),
    ['Average', data.average],
    ['Low', data.min],
    ['High', data.max],
  ];

  return (
    <section className="card">
      <div className="head">
        <h2>{field.name}</h2>
        <select value={field.id} onChange={(e) => setSelected(Number(e.target.value))} aria-label="Field to chart">
          {numeric.map((f) => (
            <option key={f.id} value={f.id}>{f.name}</option>
          ))}
        </select>
      </div>

      {!data || data.count === 0 ? (
        <p className="empty">{data ? 'No values found for this field yet.' : 'Loading…'}</p>
      ) : (
        <>
          <div className="tiles">
            {tiles.map(([label, value]) => (
              <div className="tile" key={label}>
                <span className="muted">{label}</span>
                <strong>{formatValue(value, field.kind)}</strong>
              </div>
            ))}
          </div>

          {data.undatedCount > 0 && (
            <p className="muted">{data.undatedCount} value(s) have no document date. Set it below to chart them.</p>
          )}

          <h3>By document date</h3>
          <ResponsiveContainer width="100%" height={240}>
            <LineChart data={series} margin={{ top: 8, right: 32, left: 0, bottom: 0 }}>
              <CartesianGrid stroke="var(--border)" vertical={false} />
              <XAxis dataKey="time" type="number" scale="time" domain={['dataMin', 'dataMax']} tickFormatter={formatDate} minTickGap={24} {...axis} />
              <YAxis tickFormatter={(v) => formatTick(v, field.kind)} width={56} {...axis} />
              <Tooltip content={<ChartTooltip kind={field.kind} title={(p) => `${formatDate(p.time)} · ${p.fileName}`} />} />
              <Line dataKey="value" stroke="var(--series)" strokeWidth={2} dot={{ r: 4, fill: 'var(--series)' }} isAnimationActive={false} />
            </LineChart>
          </ResponsiveContainer>

          {data.monthly.length > 0 && (
            <>
              <h3>Monthly totals</h3>
              <ResponsiveContainer width="100%" height={220}>
                <BarChart data={data.monthly} margin={{ top: 8, right: 32, left: 0, bottom: 0 }}>
                  <CartesianGrid stroke="var(--border)" vertical={false} />
                  <XAxis dataKey="month" tickFormatter={formatMonth} {...axis} />
                  <YAxis tickFormatter={(v) => formatTick(v, field.kind)} width={56} {...axis} />
                  <Tooltip cursor={{ fill: 'var(--border)', opacity: 0.3 }} content={<ChartTooltip kind={field.kind} title={(p) => `${formatMonth(p.month)} · ${p.count} document(s)`} />} />
                  <Bar dataKey="total" fill="var(--series)" radius={[4, 4, 0, 0]} maxBarSize={40} isAnimationActive={false} />
                </BarChart>
              </ResponsiveContainer>
              <p className="muted">Months with no documents are not shown.</p>
            </>
          )}
        </>
      )}
    </section>
  );
}
