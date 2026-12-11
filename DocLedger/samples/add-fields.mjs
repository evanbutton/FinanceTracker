// Adds the bank-statement fields to your DocLedger account. Needs the API running.
const api = 'http://localhost:5080';
const { DL_EMAIL: email, DL_PASSWORD: password } = process.env;
const fields = [
  {
    "name": "Member Number",
    "kind": "Text",
    "isAdditive": false,
    "hint": "The value after \"Member Number:\""
  },
  {
    "name": "Statement Period",
    "kind": "Text",
    "isAdditive": false,
    "hint": "The full date range after \"Statement Period:\""
  },
  {
    "name": "Primary Savings Credit Amount",
    "kind": "Money",
    "isAdditive": true,
    "hint": "The \"Total Credits\" line inside the \"Primary Savings\" section only"
  },
  {
    "name": "Primary Savings Debit Amount",
    "kind": "Money",
    "isAdditive": true,
    "hint": "The \"Total Debits\" line inside the \"Primary Savings\" section only"
  },
  {
    "name": "Primary Savings Balance",
    "kind": "Money",
    "isAdditive": false,
    "hint": "The \"Ending Balance\" line inside the \"Primary Savings\" section only"
  },
  {
    "name": "Advantage Checking Credit Amount",
    "kind": "Money",
    "isAdditive": true,
    "hint": "The \"Total Credits\" line inside the \"Advantage Checking\" section only"
  },
  {
    "name": "Advantage Checking Debit Amount",
    "kind": "Money",
    "isAdditive": true,
    "hint": "The \"Total Debits\" line inside the \"Advantage Checking\" section only"
  },
  {
    "name": "Advantage Checking Balance",
    "kind": "Money",
    "isAdditive": false,
    "hint": "The \"Ending Balance\" line inside the \"Advantage Checking\" section only"
  },
  {
    "name": "Reserve Line of Credit Credit Amount",
    "kind": "Money",
    "isAdditive": true,
    "hint": "The \"Total Credits\" line inside the \"Reserve Line of Credit\" section only"
  },
  {
    "name": "Reserve Line of Credit Debit Amount",
    "kind": "Money",
    "isAdditive": true,
    "hint": "The \"Total Debits\" line inside the \"Reserve Line of Credit\" section only"
  },
  {
    "name": "Reserve Line of Credit Balance",
    "kind": "Money",
    "isAdditive": false,
    "hint": "The \"Ending Balance\" line inside the \"Reserve Line of Credit\" section only"
  },
  {
    "name": "Recreational Credit Amount",
    "kind": "Money",
    "isAdditive": true,
    "hint": "The \"Total Credits\" line inside the \"Recreational\" section only"
  },
  {
    "name": "Recreational Debit Amount",
    "kind": "Money",
    "isAdditive": true,
    "hint": "The \"Total Debits\" line inside the \"Recreational\" section only"
  },
  {
    "name": "Recreational Balance",
    "kind": "Money",
    "isAdditive": false,
    "hint": "The \"Ending Balance\" line inside the \"Recreational\" section only"
  }
];

const post = (path, body, token) =>
  fetch(api + path, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...(token && { Authorization: `Bearer ${token}` }) },
    body: JSON.stringify(body),
  });

const login = await post('/api/auth/login', { email, password });
if (!login.ok) throw new Error(`Sign-in failed (${login.status})`);
const { token } = await login.json();

for (const field of fields) {
  const res = await post('/api/fields', field, token);
  console.log(res.status === 201 ? 'added ' : res.status === 409 ? 'exists' : `error ${res.status}`, field.name);
}
