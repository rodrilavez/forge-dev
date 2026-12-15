# Security review

Use when a change touches input handling, authentication, configuration, data access or dependencies.

## Checklist
- [ ] No secrets in code or config committed to git (passwords, API keys, tokens, connection strings). Secrets come from environment variables or a secret store.
- [ ] All external input is validated at the boundary (type, length, format, allowed values).
- [ ] Database access uses parameterized queries or an ORM; no string-concatenated SQL.
- [ ] Output shown in a browser is encoded; no raw HTML from user input.
- [ ] Errors returned to clients do not leak stack traces, SQL or internal paths.
- [ ] Authorization is checked on the server for every protected action, not only in the UI.
- [ ] New dependencies are maintained, pinned, and have no known critical vulnerabilities.
- [ ] Logs do not contain personal data or secrets.

## How to report
For each problem: file and line, severity (High/Medium/Low), why it matters, and the smallest fix.
