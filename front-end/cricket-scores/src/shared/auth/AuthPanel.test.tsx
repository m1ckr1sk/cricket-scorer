import React from 'react';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import AuthPanel from './AuthPanel';

const session = { token: 't', username: 'admin', role: 'admin', expiresAtUtc: '2026-05-02T10:00:00Z' };

async function submit(response: Partial<Response>) {
  const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(response as Response);
  render(<AuthPanel authSession={session} onAuthChanged={() => undefined} />);
  await userEvent.click(screen.getByRole('button', { name: /change password/i }));
  await userEvent.type(screen.getByLabelText(/current password/i), 'old-password');
  await userEvent.type(screen.getByLabelText(/new password/i), 'new-password-123');
  await userEvent.click(screen.getByRole('button', { name: /save password/i }));
  return fetchMock;
}

afterEach(() => vi.restoreAllMocks());

test('changes the password and confirms it', async () => {
  const fetchMock = await submit({ ok: true, status: 204 });

  expect(await screen.findByText('Password changed.')).toBeInTheDocument();
  const [url, init] = fetchMock.mock.calls[0];
  expect(url).toBe('/api/auth/password');
  expect(JSON.parse(init?.body as string)).toEqual({ currentPassword: 'old-password', newPassword: 'new-password-123' });
});

test('keeps the form open and shows why a change was refused', async () => {
  await submit({ ok: false, status: 400, json: async () => ({ message: 'The current password is not correct.' }) });

  expect(await screen.findByRole('alert')).toHaveTextContent('The current password is not correct.');
  expect(screen.getByLabelText(/new password/i)).toBeInTheDocument();
});
