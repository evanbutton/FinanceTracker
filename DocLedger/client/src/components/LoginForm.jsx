import { useState } from 'react';
import { api } from '../api.js';

export default function LoginForm({ onAuthenticated }) {
  const [mode, setMode] = useState('login');
  const [form, setForm] = useState({ email: '', displayName: '', password: '' });
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  const update = (field) => (e) => setForm({ ...form, [field]: e.target.value });

  async function handleSubmit(e) {
    e.preventDefault();
    setError('');
    setBusy(true);
    try {
      // Registering returns a token too, so the user lands signed in either way.
      const session =
        mode === 'login'
          ? await api.login(form.email, form.password)
          : await api.register(form.email, form.displayName, form.password);
      onAuthenticated(session);
    } catch (err) {
      const details = err.errors ? Object.values(err.errors).flat().join(' ') : '';
      setError([err.message, details].filter(Boolean).join(' '));
    } finally {
      setBusy(false);
    }
  }

  return (
    <form className="card auth" onSubmit={handleSubmit}>
      <h2>{mode === 'login' ? 'Sign in' : 'Create account'}</h2>

      <label>
        Email
        <input type="email" required value={form.email} onChange={update('email')} autoComplete="email" />
      </label>

      {mode === 'register' && (
        <label>
          Display name
          <input required maxLength={100} value={form.displayName} onChange={update('displayName')} />
        </label>
      )}

      <label>
        Password
        <input
          type="password"
          required
          minLength={mode === 'register' ? 8 : undefined}
          value={form.password}
          onChange={update('password')}
          autoComplete={mode === 'login' ? 'current-password' : 'new-password'}
        />
      </label>

      {error && <p className="error" role="alert">{error}</p>}

      <button type="submit" disabled={busy}>
        {busy ? 'Working…' : mode === 'login' ? 'Sign in' : 'Create account'}
      </button>

      <button
        type="button"
        className="link"
        onClick={() => {
          setMode(mode === 'login' ? 'register' : 'login');
          setError('');
        }}
      >
        {mode === 'login' ? 'Need an account? Register' : 'Have an account? Sign in'}
      </button>
    </form>
  );
}
