import { useEffect, useState } from 'react';
import { Cell, Pie, PieChart, ResponsiveContainer, Tooltip } from 'recharts';
import { api } from '../api.js';
import { formatMonth, formatValue } from '../format.js';

// Colors belong to categories, not to rank, so they stay put from month to month.
const COLORED = {
  out: ['Housing', 'Groceries', 'Restaurants', 'Utilities', 'Shopping', 'Transfer', 'Transportation'],
  in: ['Paycheck', 'Direct Deposit', 'Transfer', 'Interest & Dividends', 'Deposit', 'Loan Payment', 'Refund'],
};
const INTERNAL = ['Transfer', 'Loan Payment', 'Credit Advance'];
const REST = 'All others';

export default function CategoryWheel({ token, version, onError }) {
  const [month, setMonth] = useState('');
  const [data, setData] = useState(null);
  const [direction, setDirection] = useState('out');
  const [account, setAccount] = useState('');
  const [hideInternal, setHideInternal] = useState(false);

  useEffect(() => {
    let stale = false;
    api.transactions(token, month)
      .then((d) => !stale && setData(d))
      .catch((err) => !stale && onError(err));
    return () => {
      stale = true;
    };
  }, [token, month, version, onError]);

  const all = data?.transactions ?? [];
  const accounts = [...new Set(all.map((t) => t.account))];
  const selectedAccount = accounts.includes(account) ? account : '';
  const rows = all.filter(
    (t) =>
      t.isCredit === (direction === 'in') &&
      (!selectedAccount || t.account === selectedAccount) &&
      !(hideInternal && INTERNAL.includes(t.category)),
  );

  // Sum in cents to avoid floating point drift.
  const sums = new Map();
  for (const t of rows) sums.set(t.category, (sums.get(t.category) ?? 0) + Math.round(t.amount * 100));
  const total = [...sums.values()].reduce((a, b) => a + b, 0);
  const color = (category) => {
    const i = COLORED[direction].indexOf(category);
    return i < 0 ? 'var(--cat-rest)' : `var(--cat-${i + 1})`;
  };
  const categories = [...sums]
    .map(([category, cents]) => ({ category, value: cents / 100 }))
    .sort((a, b) => b.value - a.value);

  const slices = COLORED[direction]
    .filter((c) => sums.has(c))
    .map((c) => ({ category: c, value: sums.get(c) / 100 }));
  const rest = categories.filter((c) => !COLORED[direction].includes(c.category));
  if (rest.length) slices.push({ category: REST, value: rest.reduce((a, c) => a + c.value, 0) });

  return (
    <section className="card">
      <div className="head">
        <h2>Transaction categories</h2>
        {data?.month && (
          <select value={data.month} onChange={(e) => setMonth(e.target.value)} aria-label="Month">
            {data.months.map((m) => <option key={m} value={m}>{formatMonth(m)}</option>)}
          </select>
        )}
      </div>

      {!data?.month ? (
        <p className="empty">{data ? 'Upload a statement to see categories.' : 'Loading…'}</p>
      ) : (
        <>
          <div className="controls">
            <select value={direction} onChange={(e) => setDirection(e.target.value)} aria-label="Money in or out">
              <option value="out">Money out (debits)</option>
              <option value="in">Money in (credits)</option>
            </select>
            <select value={selectedAccount} onChange={(e) => setAccount(e.target.value)} aria-label="Account">
              <option value="">All accounts</option>
              {accounts.map((a) => <option key={a}>{a}</option>)}
            </select>
            <label className="check">
              <input type="checkbox" checked={hideInternal} onChange={(e) => setHideInternal(e.target.checked)} />
              Hide transfers and loan movements
            </label>
          </div>

          {rows.length === 0 ? (
            <p className="empty">No transactions for this selection.</p>
          ) : (
            <>
              <div className="wheel">
                <ResponsiveContainer width="100%" height={240}>
                  <PieChart>
                    <Pie data={slices} dataKey="value" nameKey="category" innerRadius={70} outerRadius={110}
                      startAngle={90} endAngle={-270} stroke="var(--surface)" strokeWidth={2} isAnimationActive={false}>
                      {slices.map((s) => <Cell key={s.category} fill={color(s.category)} />)}
                    </Pie>
                    <text x="50%" y="50%" textAnchor="middle" dominantBaseline="middle" fill="var(--text)" fontWeight="600">
                      {formatValue(total / 100, 'Money')}
                    </text>
                    <Tooltip content={({ active, payload }) =>
                      active && payload?.length ? (
                        <div className="tooltip">
                          <strong>{formatValue(payload[0].value, 'Money')}</strong>
                          <div className="muted">{payload[0].name}</div>
                        </div>
                      ) : null} />
                  </PieChart>
                </ResponsiveContainer>

                <table>
                  <thead>
                    <tr><th>Category</th><th className="num">Amount</th><th className="num">Share</th></tr>
                  </thead>
                  <tbody>
                    {categories.map((c) => (
                      <tr key={c.category}>
                        <td><span className="swatch" style={{ background: color(c.category) }} />{c.category}</td>
                        <td className="num">{formatValue(c.value, 'Money')}</td>
                        <td className="num">{Math.round((c.value * 10000) / total)}%</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>

              <details>
                <summary>Check the {rows.length} transactions</summary>
                <div className="table-wrap">
                  <table>
                    <thead>
                      <tr><th>Date</th><th>Account</th><th>Description</th><th>Category</th><th className="num">Amount</th></tr>
                    </thead>
                    <tbody>
                      {rows.map((t) => (
                        <tr key={t.id}>
                          <td>{t.date.slice(5)}</td>
                          <td>{t.account}</td>
                          <td>{t.description}</td>
                          <td>{t.category}</td>
                          <td className="num">{formatValue(t.amount, 'Money')}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </details>
            </>
          )}
        </>
      )}
    </section>
  );
}
