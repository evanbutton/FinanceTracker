import { useCallback, useEffect, useState } from 'react';
import { api, loadSession, saveSession } from './api.js';
import DocumentList from './components/DocumentList.jsx';
import FieldManager from './components/FieldManager.jsx';
import CategoryWheel from './components/CategoryWheel.jsx';
import CsvExport from './components/CsvExport.jsx';
import Insights from './components/Insights.jsx';
import LoginForm from './components/LoginForm.jsx';
import UploadForm from './components/UploadForm.jsx';

export default function App() {
  const [session, setSession] = useState(loadSession);
  const [fields, setFields] = useState([]);
  const [data, setData] = useState({ items: [], totalCount: 0, totalPages: 0 });
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [version, setVersion] = useState(0); // bumped after any change, to reload
  const [error, setError] = useState('');
  const token = session?.token;

  const signOut = useCallback(() => {
    saveSession(null);
    setSession(null);
    setFields([]);
    setData({ items: [], totalCount: 0, totalPages: 0 });
  }, []);

  const fail = useCallback(
    (err) => (err.status === 401 ? signOut() : setError(err.message)),
    [signOut],
  );

  // Debounced so typing in the search box doesn't fire a request per keystroke.
  useEffect(() => {
    if (!token) return undefined;
    let stale = false;
    const id = setTimeout(() => {
      Promise.all([api.listFields(token), api.listDocuments(token, { search, page })])
        .then(([f, d]) => {
          if (stale) return;
          setFields(f);
          setData(d);
          if (page > 1 && d.items.length === 0) setPage(page - 1);
        })
        .catch((err) => !stale && fail(err));
    }, 200);
    return () => {
      stale = true;
      clearTimeout(id);
    };
  }, [token, search, page, version, fail]);

  // Runs a change, then reloads. Rethrows so forms can show the message next to themselves.
  const change = async (fn) => {
    setError('');
    try {
      await fn();
      setVersion((v) => v + 1);
    } catch (err) {
      if (err.status === 401) signOut();
      // A cancelled upload may have finished just before the cancel arrived, so reload.
      if (err.name === 'AbortError') setVersion((v) => v + 1);
      throw err;
    }
  };
  const run = (fn) => change(fn).catch(fail);

  if (!session) {
    return (
      <main className="shell narrow">
        <h1>DocLedger</h1>
        <LoginForm onAuthenticated={(s) => { saveSession(s); setSession(s); }} />
      </main>
    );
  }

  return (
    <main className="shell">
      <header className="topbar">
        <h1>DocLedger</h1>
        <div>
          <span className="muted">{session.displayName}</span>
          <button className="link" onClick={signOut}>Sign out</button>
        </div>
      </header>

      {error && <p className="error" role="alert">{error}</p>}

      <div className="layout">
        <aside className="stack">
          <UploadForm onUpload={(file, signal) => change(() => api.uploadDocument(token, file, signal))} />
          <CsvExport token={token} onError={fail} />
          <FieldManager
            fields={fields}
            onCreate={(body) => change(() => api.createField(token, body))}
            onDelete={(f) =>
              window.confirm(`Remove "${f.name}" and every value collected for it?`) &&
              run(() => api.deleteField(token, f.id))
            }
          />
        </aside>

        <div className="stack">
          <Insights token={token} fields={fields} version={version} onError={fail} />

          <CategoryWheel token={token} version={version} onError={fail} />

          <section className="card">
            <div className="head">
              <h2>Documents</h2>
              <input type="search" placeholder="Search file names and found lines" value={search}
                onChange={(e) => { setSearch(e.target.value); setPage(1); }} />
            </div>
            <DocumentList
              items={data.items}
              onDateChange={(d, date) => run(() => api.setDocumentDate(token, d.id, date))}
              onDelete={(d) => window.confirm(`Delete "${d.fileName}"?`) && run(() => api.deleteDocument(token, d.id))}
            />
            <footer className="pager">
              <span className="muted">{data.totalCount} total</span>
              <div>
                <button disabled={page <= 1} onClick={() => setPage(page - 1)}>Previous</button>
                <span>Page {page} of {Math.max(data.totalPages, 1)}</span>
                <button disabled={page >= data.totalPages} onClick={() => setPage(page + 1)}>Next</button>
              </div>
            </footer>
          </section>
        </div>
      </div>
    </main>
  );
}
