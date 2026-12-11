const money = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' });
const number = new Intl.NumberFormat('en-US', { maximumFractionDigits: 4 });
const compact = new Intl.NumberFormat('en-US', { notation: 'compact', maximumFractionDigits: 1 });

export const formatValue = (value, kind) =>
  value === null || value === undefined ? '—' : (kind === 'Money' ? money : number).format(value);

export const formatTick = (value, kind) => (kind === 'Money' ? '$' : '') + compact.format(value);

// Dates arrive as "YYYY-MM-DD"; format in UTC so they don't shift a day.
export const toTime = (iso) => Date.parse(`${iso}T00:00:00Z`);

export const formatDate = (time) =>
  new Date(time).toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: '2-digit', timeZone: 'UTC' });

export const formatMonth = (month) =>
  new Date(`${month}-01T00:00:00Z`).toLocaleDateString('en-US', { month: 'short', year: '2-digit', timeZone: 'UTC' });
