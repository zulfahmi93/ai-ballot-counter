import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, fireEvent } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { LoginForm } from '../login-form';

const signInWithOtp = vi.fn().mockResolvedValue({ data: {}, error: null });
vi.mock('@/lib/supabase/client', () => ({
  createClient: () => ({ auth: { signInWithOtp } }),
}));

describe('LoginForm', () => {
  beforeEach(() => {
    signInWithOtp.mockClear();
    signInWithOtp.mockResolvedValue({ data: {}, error: null });
  });

  it('submits email → calls signInWithOtp with redirect URL pointing to /auth/callback?next=/elections', async () => {
    render(<LoginForm />);
    await userEvent.type(screen.getByLabelText(/email/i), 'voter@example.com');
    await userEvent.click(screen.getByRole('button', { name: /send.*link/i }));
    expect(signInWithOtp).toHaveBeenCalledWith(expect.objectContaining({
      email: 'voter@example.com',
      options: expect.objectContaining({
        emailRedirectTo: expect.stringMatching(/\/auth\/callback\?next=%2Felections|\/auth\/callback\?next=\/elections/),
      }),
    }));
  });

  // REFACTOR #2 / NIT #1: signInWithOtp error → inline error displayed
  it('shows inline error when signInWithOtp returns an error', async () => {
    signInWithOtp.mockResolvedValue({ data: {}, error: { message: 'rate limit exceeded' } });
    render(<LoginForm />);
    await userEvent.type(screen.getByLabelText(/email/i), 'voter@example.com');
    await userEvent.click(screen.getByRole('button', { name: /send.*link/i }));
    expect(await screen.findByRole('alert')).toHaveTextContent('rate limit exceeded');
  });

  // Cycle-spec REFACTOR: zod validation — invalid email rejected before calling signInWithOtp
  it('shows validation error and does not call signInWithOtp for invalid email', async () => {
    render(<LoginForm />);
    const input = screen.getByLabelText(/email/i);
    // jsdom does not enforce type=email constraint validation, so typing 'notanemail'
    // sets the React state to that string, and fireEvent.submit triggers handleSubmit
    // which hits the zod validation guard before calling signInWithOtp.
    await userEvent.type(input, 'notanemail');
    fireEvent.submit(input.closest('form')!);
    expect(await screen.findByRole('alert')).toBeInTheDocument();
    expect(signInWithOtp).not.toHaveBeenCalled();
  });
});
