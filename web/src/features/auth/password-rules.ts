/**
 * Hints while typing, not the rules themselves: the API checks the password (Passwords:MinLength and
 * Passwords:RequireLetterAndDigit in its configuration, src/Punchcard.Api/Security/PasswordRules.cs) and its refusal
 * is shown as it comes. The minimum length is configuration the page cannot read, so it is not listed.
 */
export function passwordHints(password: string, repeat: string, username: string) {
  return [
    { ok: /\p{L}/u.test(password) && /\d/.test(password), text: 'At least one letter and one digit' },
    { ok: password.length > 0 && password.toLowerCase() !== username.toLowerCase(), text: 'Not your username' },
    { ok: password.length > 0 && password === repeat, text: 'Both typed the same' },
  ]
}
