const TOKEN_KEY = 'docledger.session';

export const KINDS = ['Money', 'Number', 'Date', 'Text'];

export function loadSession() {
  try {
    const raw = sessionStorage.getItem(TOKEN_KEY);
    return raw ? JSON.parse(raw) : null;
  } catch {
    return null;
  }
}

export function saveSession(session) {
  try {
    if (session) sessionStorage.setItem(TOKEN_KEY, JSON.stringify(session));
    else sessionStorage.removeItem(TOKEN_KEY);
  } catch {
    // Storage can be unavailable (private mode); the app still works for this page load.
  }
}

export class ApiError extends Error {
  constructor(status, message, errors) {
    super(message);
    this.status = status;
    this.errors = errors ?? null;
  }
}

async function request(path, { method = 'GET', body, token, signal } = {}) {
  const headers = {};
  // For FormData the browser sets the multipart Content-Type itself.
  const isForm = body instanceof FormData;
  if (body !== undefined && !isForm) headers['Content-Type'] = 'application/json';
  if (token) headers.Authorization = `Bearer ${token}`;

  const response = await fetch(path, {
    method,
    headers,
    signal,
    body: isForm ? body : body !== undefined ? JSON.stringify(body) : undefined,
  });

  if (response.status === 204) return null;

  const text = await response.text();
  let data = null;
  try {
    data = text ? JSON.parse(text) : null;
  } catch {
    // Proxy and server errors aren't always JSON.
  }

  if (!response.ok) {
    // ASP.NET Core returns ProblemDetails; validation failures add an `errors` map.
    const message = data?.title ?? `Request failed (${response.status})`;
    throw new ApiError(response.status, message, data?.errors);
  }
  return data;
}

export const api = {
  login: (email, password) => request('/api/auth/login', { method: 'POST', body: { email, password } }),
  register: (email, displayName, password) =>
    request('/api/auth/register', { method: 'POST', body: { email, displayName, password } }),

  listFields: (token) => request('/api/fields', { token }),
  createField: (token, body) => request('/api/fields', { method: 'POST', body, token }),
  deleteField: (token, id) => request(`/api/fields/${id}`, { method: 'DELETE', token }),
  insights: (token, id) => request(`/api/fields/${id}/insights`, { token }),

  transactions: (token, month) => request(`/api/transactions${month ? `?month=${month}` : ''}`, { token }),

  tablesCsv: (token, files) => {
    const form = new FormData();
    for (const file of files) form.append('files', file);
    return request('/api/tables/csv', { method: 'POST', body: form, token });
  },

  listDocuments: (token, { search, page = 1, pageSize = 10 } = {}) => {
    const params = new URLSearchParams({ page, pageSize });
    if (search) params.set('search', search);
    return request(`/api/documents?${params}`, { token });
  },
  uploadDocument: (token, file, signal) => {
    const form = new FormData();
    form.append('file', file);
    return request('/api/documents', { method: 'POST', body: form, token, signal });
  },
  setDocumentDate: (token, id, documentDate) =>
    request(`/api/documents/${id}/date`, { method: 'PUT', body: { documentDate }, token }),
  deleteDocument: (token, id) => request(`/api/documents/${id}`, { method: 'DELETE', token }),
};
